using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// 파티 (docs/design/1125_nightmare_dungeon.md §3, E1). Every hero of a party is a whole <see cref="SimWorld"/> of its
    /// own, built from its own save, so its gear, ring, tree, glyphs, stance, lantern, powers and every per-hero timer are
    /// exactly what it plays with alone, and the skill and combat code runs unchanged with that world's <see cref="Hero"/>.
    /// The worlds share one floor, one enemy list and the telegraphs; the dungeon world (the leader's, slot 0) runs the tick
    /// and lets each enemy think inside the world of the hero it is after (threat table), so "the hero" in the enemy code is
    /// its target. Roles: tank (서약기사) holds threat, bruiser (잿불기사) fights beside it, the back line (바람사냥꾼, 별점술사)
    /// stands behind at reach and shoots the focus target; all step out of drawn dangers.
    /// </summary>
    public sealed partial class SimWorld
    {
        /// <summary>The dungeon this world plays in (dungeon worlds only; null for the idle hunt).</summary>
        NightmareRun _run;
        Hero[] _soloHeroes;

        /// <summary>Every hero on this floor: the party in a dungeon, else just <see cref="Hero"/>. For the View.</summary>
        public IReadOnlyList<Hero> PartyHeroes
        {
            get
            {
                if (_run == null) return _soloHeroes ??= new[] { Hero };
                if (_partyHeroes == null || _partyHeroes.Length != _run.Members.Count)
                {
                    _partyHeroes = new Hero[_run.Members.Count];
                    for (int i = 0; i < _partyHeroes.Length; i++) _partyHeroes[i] = _run.Members[i].Hero;
                }
                return _partyHeroes;
            }
        }
        Hero[] _partyHeroes;

        // ---------- threat (§3 위협 테이블) ----------

        /// <summary>Per enemy: threat by party slot, the slot it is after, when it may change its mind, a taunt.</summary>
        sealed class ThreatRow
        {
            public readonly float[] T = new float[4];
            public int Target = -1, TauntBy = -1;
            public double SwitchAt, TauntUntil;
        }

        public const double TargetSwitchCooldown = 2.0;
        /// <summary>Threat fades by this share a second, so an old grudge does not pin an enemy for the whole floor.</summary>
        public const float ThreatDecayPerSecond = 0.05f;
        /// <summary>A new top threat must beat the current target by this factor (no flicker between two close heroes).</summary>
        public const float ThreatSwitchMargin = 1.1f;
        /// <summary>§3: a boss sometimes aims a technique at the back line instead of the threat target.</summary>
        public const float BossBacklineChance = 0.35f;
        /// <summary>The tank's body in the pack: this many of its own hits in threat every half second on what stands beside it.</summary>
        public const float PresenceThreat = 1.5f;

        readonly Dictionary<int, ThreatRow> _threat = new Dictionary<int, ThreatRow>();

        ThreatRow RowFor(Enemy e)
        {
            if (!_threat.TryGetValue(e.Id, out var r)) _threat[e.Id] = r = new ThreatRow();
            return r;
        }

        /// <summary>Tests and the View: the party slot this enemy is after (−1 none yet).</summary>
        public int ThreatTargetOf(Enemy e) => _threat.TryGetValue(e.Id, out var r) ? r.Target : -1;
        public float ThreatOf(Enemy e, int slot) => _threat.TryGetValue(e.Id, out var r) && slot >= 0 && slot < 4 ? r.T[slot] : 0f;

        PartyMember NearestMember(Vec2 p)
        {
            PartyMember best = null;
            float bd = float.MaxValue;
            foreach (var m in _run.Members)
            {
                if (m.Down) continue;
                float d = Vec2.DistSq(m.Hero.Pos, p);
                if (d < bd) { bd = d; best = m; }
            }
            return best;
        }

        /// <summary>The world the enemy thinks in this tick: its threat target's (the nearest hero before it has one).</summary>
        SimWorld EnemyWorld(Enemy e)
        {
            var nearest = NearestMember(e.Pos);
            if (nearest == null) return this;
            if (!e.Aggro || _run.Members.Count == 1) return nearest.World;
            var row = RowFor(e);
            var ms = _run.Members;
            if (row.TauntUntil > Time && row.TauntBy >= 0 && row.TauntBy < ms.Count && !ms[row.TauntBy].Down) { row.Target = row.TauntBy; return ms[row.TauntBy].World; }
            if (MonsterAi && DivesBackline(e, out int dive)) { row.Target = dive; return ms[dive].World; } // E3: flankers go round the tank
            int best = -1;
            float bt = 0f;
            for (int i = 0; i < ms.Count; i++)
                if (!ms[i].Down && row.T[i] > bt) { bt = row.T[i]; best = i; }
            if (best < 0) best = nearest.Slot;
            bool targetGone = row.Target < 0 || row.Target >= ms.Count || ms[row.Target].Down;
            if (targetGone) { row.Target = best; row.SwitchAt = Time + TargetSwitchCooldown; }
            else if (best != row.Target && Time >= row.SwitchAt && row.T[best] > row.T[row.Target] * ThreatSwitchMargin)
            {
                row.Target = best;
                row.SwitchAt = Time + TargetSwitchCooldown;
            }
            return ms[row.Target].World;
        }

        /// <summary>
        /// The world a boss's techniques are aimed from: its target's, or (§3, 35% of the time a technique comes due) the
        /// hero farthest from it, so the back line cannot simply trust the tank.
        /// </summary>
        SimWorld BossWorld(Enemy e, SimWorld target)
        {
            if (!e.Boss || _run.Members.Count == 1 || (Time < e.NextSlam && Time < e.NextSpecial) || e.NextSlam == 0) return target;
            if (!_run.Rng.Chance(BossBacklineChance)) return target;
            PartyMember far = null;
            float fd = -1f;
            foreach (var m in _run.Members)
            {
                if (m.Down) continue;
                float d = Vec2.DistSq(m.Hero.Pos, e.Pos);
                if (d > fd) { fd = d; far = m; }
            }
            return far?.World ?? target;
        }

        /// <summary>
        /// After every hero acted: damage dealt becomes threat (× role), the tank's 도발 pins enemies to it for its duration,
        /// party buffs spread (별의 축복 to allies within 6, 도발의 외침's guard within 4, 성역 within its circle), and the
        /// 반사 / 흡혈 omens answer the blows.
        /// </summary>
        void ReadPartyEvents()
        {
            float decay = 1f - ThreatDecayPerSecond * Dt;
            foreach (var row in _threat.Values) for (int i = 0; i < 4; i++) row.T[i] *= decay;
            var ms = _run.Members;
            foreach (var m in ms)
            {
                var w = m.World;
                float mul = Nightmare.ThreatMul(m.Role);
                float reflected = 0f;
                foreach (var ev in w.Events)
                {
                    if (ev.Type == SimEventType.Hit && ev.SourceId == w.Hero.Id && ev.Value > 0f)
                    {
                        var e = EnemyById(ev.TargetId);
                        if (e == null) continue;
                        RowFor(e).T[m.Slot] += ev.Value * mul;
                        if (_run.Has(OmenId.Reflect) && (e.Elite || e.Boss) && _run.Rng.Chance(0.2f)) reflected += ev.Value * 0.1f;
                    }
                    else if (ev.Type == SimEventType.Hit && ev.TargetId == w.Hero.Id && ev.Value > 0f && _run.Has(OmenId.Vampiric))
                    {
                        var e = EnemyById(ev.SourceId);
                        if (e != null && e.Alive) e.Stats.Hp = Math.Min(e.Stats.MaxHp, e.Stats.Hp + ev.Value * (e.Boss ? 0.25f : 1f));
                    }
                    else if (ev.Type == SimEventType.Cast && ev.SourceId == w.Hero.Id && ms.Count > 1) SharePartyBuff(m, ev);
                }
                // 반사: at most a sting every half second (4% of life), so a hero with many small hits is not shredded.
                if (reflected > 0f && !m.Down && Time >= m.ReflectReadyAt)
                {
                    m.ReflectReadyAt = Time + 0.5;
                    float hit = w.IncomingDamage(Math.Min(reflected, w.Hero.Stats.MaxHp * 0.04f));
                    w.Hero.Stats.Hp -= hit;
                    w.Events.Add(new SimEvent { Type = SimEventType.Hit, SourceId = 0, TargetId = w.Hero.Id, Pos = w.Hero.Pos, Value = hit, SkillId = "nm_reflect" });
                }
                // The tank's body in the pack: a little threat every half second on what stands next to it.
                if (m.Role == PartyRole.Tank && !m.Down && TickCount % 5 == 0)
                    foreach (var e in _enemies)
                        if (e.Alive && e.Aggro && Vec2.DistSq(e.Pos, m.Hero.Pos) <= 2.5f * 2.5f) RowFor(e).T[m.Slot] += m.Hero.Stats.Damage * PresenceThreat * mul;
            }
        }

        void SharePartyBuff(PartyMember from, SimEvent ev)
        {
            var s = SkillBook.Get(ev.SkillId);
            if (s == null) return;
            var h = from.Hero;
            if (s.Taunt)
            {
                // 도발: the enemies it caught are the tank's for its duration, and the guard spreads to the allies beside it.
                foreach (var e in _enemies)
                {
                    if (!e.Alive || Vec2.Dist(e.Pos, h.Pos) > ev.Value + 0.5f) continue;
                    var row = RowFor(e);
                    float top = 0f;
                    for (int i = 0; i < 4; i++) top = Math.Max(top, row.T[i]);
                    row.T[from.Slot] = Math.Max(row.T[from.Slot], top * 1.2f + 1f);
                    row.TauntBy = from.Slot;
                    row.TauntUntil = Time + Math.Max(1f, s.Duration);
                    row.Target = from.Slot;
                }
                foreach (var m in _run.Members)
                    if (m != from && !m.Down && Vec2.Dist(m.Hero.Pos, h.Pos) <= 4f) m.Hero.GuardUntil = Math.Max(m.Hero.GuardUntil, h.GuardUntil);
            }
            else if (s.BaseId == "star_blessing")
            {
                from.HoldSince = -1;
                foreach (var m in _run.Members)
                    if (m != from && !m.Down && Vec2.Dist(m.Hero.Pos, h.Pos) <= 6f) m.Hero.BlessUntil = Math.Max(m.Hero.BlessUntil, h.BlessUntil);
            }
            else if (s.Id == "sanctuary")
            {
                foreach (var m in _run.Members)
                    if (m != from && !m.Down && Vec2.Dist(m.Hero.Pos, h.Pos) <= Math.Max(2.5f, ev.Value)) m.Hero.SanctuaryUntil = Math.Max(m.Hero.SanctuaryUntil, h.SanctuaryUntil);
            }
        }

        Enemy EnemyById(int id)
        {
            foreach (var e in _enemies) if (e.Id == id) return e;
            return null;
        }

        // ---------- focus fire (§3 집중 사격) ----------

        /// <summary>
        /// §3: healers and summoners first, then ranged, then elites (and the boss), then the rest. E3: the casters are the
        /// menders (they heal the elites they stand behind, SimWorld.MonsterAI), and an elite whose signature is 부름 summons.
        /// </summary>
        public static int FocusPriority(Enemy e)
        {
            if (e.Def.Range > 0f && e.Def.AttackSpeed <= 0.45f) return 3; // casters: 사제·직조자·점술사 (the support kind)
            if (EliteSkillOf(e, true) == EliteSkill.Summon) return 3; // E3: a summoning elite
            if (e.Def.Range > 0f) return 2;
            if (e.Elite || e.Boss || e.Champion) return 1;
            return 0;
        }

        /// <summary>How far from the anchor the party fights; past this it regroups instead of chasing.</summary>
        public const float PartyFightRadius = 9f;

        /// <summary>Picks the back line's focus target (sticky while it lives and is still the best kind near the party).</summary>
        void UpdateFocus(PartyMember anchor)
        {
            var tank = _run.Members.Find(m => m.Role == PartyRole.Tank && !m.Down);
            _run.TankTarget = tank != null ? AliveById(tank.World._engagedId) : null;
            var c = anchor.Hero.Pos;
            Enemy best = null;
            int bestCls = -1;
            float bestD = float.MaxValue;
            foreach (var e in _enemies)
            {
                if (!e.Alive || !e.Aggro) continue;
                float d = Vec2.Dist(e.Pos, c);
                if (d > PartyFightRadius) continue;
                int cls = FocusPriority(e);
                if (e == _run.TankTarget) d -= 2f; // "탱커가 잡은 대상에 딜러가 맞춘다": the tank's pick wins a near tie
                if (cls > bestCls || (cls == bestCls && d < bestD)) { best = e; bestCls = cls; bestD = d; }
            }
            var cur = _run.Focus;
            if (cur != null && cur.Alive && Vec2.Dist(cur.Pos, c) <= PartyFightRadius + 1f && FocusPriority(cur) >= bestCls) return;
            _run.Focus = best;
        }

        Enemy AliveById(int id)
        {
            if (id < 0) return null;
            var e = EnemyById(id);
            return e != null && e.Alive ? e : null;
        }

        /// <summary>Who leads the walk: the tank, else the leader, else whoever stands.</summary>
        PartyMember Anchor()
        {
            foreach (var m in _run.Members) if (m.Role == PartyRole.Tank && !m.Down) return m;
            if (!_run.Members[0].Down) return _run.Members[0];
            foreach (var m in _run.Members) if (!m.Down) return m;
            return null;
        }

        // ---------- hero AI in a party ----------

        /// <summary>
        /// The anchor plays the solo AI (sweep the rooms, fight what it meets) but waits between packs for anyone left
        /// behind, so the party walks in together.
        /// </summary>
        void AnchorThink(PartyMember me)
        {
            // The tank leads, and still turns to whatever is hitting an ally (§3: 탱커는 위협 최고 유지).
            if (me.Role == PartyRole.Tank && _run.Members.Count > 1)
            {
                if (DodgeTelegraph() || WhirlThink() || Time < _castLock) return;
                var peel = PeelTarget(me, Hero);
                if (peel != null) { Engage(me, peel, me); return; }
            }
            if (_run.Members.Count > 1 && !InTelegraph(Hero.Pos) && !Whirling && PickTarget() == null)
                foreach (var m in _run.Members)
                    if (!m.Down && m.World != this && Vec2.DistSq(m.Hero.Pos, Hero.Pos) > 6f * 6f) return;
            HeroThink();
        }

        /// <summary>
        /// A follower (§3): dangers first, then — if low — back behind the tank, then its role's target (the tank peels what
        /// hits the back line, the bruiser takes the tank's target from the side, the back line shoots the focus from behind
        /// the tank at 80% of its reach), else its place in the formation around the anchor.
        /// </summary>
        void MemberThink(PartyMember me, PartyMember anchor)
        {
            if (DodgeTelegraph()) return;
            if (WhirlThink()) return;
            if (Time < _castLock) return;
            var a = anchor.Hero;
            var tank = _run.Members.Find(m => m.Role == PartyRole.Tank && !m.Down);

            // Low on life: step back behind the tank (or away) and let the others hold.
            if (me.Role != PartyRole.Tank && Hero.Stats.Hp < Hero.Stats.MaxHp * 0.3f)
            {
                var threat = NearestAggro(Hero.Pos, 3f);
                if (threat != null)
                {
                    var from = tank != null && tank != me ? tank.Hero.Pos : Hero.Pos;
                    var away = from - threat.Pos;
                    away = away.LengthSq > 1e-4f ? away.Normalized : new Vec2(-Hero.Facing.Y, Hero.Facing.X);
                    var goal = from + away * 1.8f;
                    if (!Floor.IsWalkable(goal)) goal = from;
                    if (Vec2.Dist(goal, Hero.Pos) > 0.5f && !InTelegraph(goal)) { _engagedId = -1; MoveHeroToward(goal, 1.2f); return; }
                }
            }
            if (KiteFromBoss()) return;

            var target = MemberTarget(me, a);
            if (target != null) { Engage(me, target, tank); return; }
            _engagedId = -1;
            FollowFormation(me, a);
        }

        /// <summary>Walk to where this role hits from, or hit (the solo engage, with the role's standing point).</summary>
        void Engage(PartyMember me, Enemy target, PartyMember tank)
        {
            _lastFightAt = Time;
            HoldBuffForMoment(me);
            float dist = Vec2.Dist(Hero.Pos, target.Pos);
            float slack = target.Id == _engagedId ? 0.5f : 0f;
            float reach = EngageReach();
            if (dist > reach + slack)
            {
                _engagedId = -1;
                var goal = ApproachPoint(me, target, reach, tank);
                if (!HoldOutsideTelegraph(goal)) MoveHeroToward(goal);
            }
            else { _engagedId = target.Id; _path.Clear(); TryCast(target, dist - slack); }
        }

        Enemy NearestAggro(Vec2 p, float within)
        {
            Enemy best = null;
            float bd = within * within;
            foreach (var e in _enemies)
            {
                if (!e.Alive || !e.Aggro) continue;
                float d = Vec2.DistSq(e.Pos, p);
                if (d <= bd) { bd = d; best = e; }
            }
            return best;
        }

        /// <summary>Peel: of the enemies after an ally (not the tank), the one nearest the tank, within the fight.</summary>
        Enemy PeelTarget(PartyMember me, Hero anchor)
        {
            Enemy best = null;
            float bd = float.MaxValue;
            foreach (var e in _enemies)
            {
                if (!e.Alive || !e.Aggro) continue;
                int t = ThreatTargetOfParty(e);
                if (t < 0 || t == me.Slot || t >= _run.Members.Count || _run.Members[t].Down) continue;
                if (Vec2.Dist(e.Pos, anchor.Pos) > PartyFightRadius) continue;
                float d = Vec2.DistSq(e.Pos, Hero.Pos);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        Enemy MemberTarget(PartyMember me, Hero anchor)
        {
            switch (me.Role)
            {
                case PartyRole.Tank:
                    return PeelTarget(me, anchor) ?? _run.Focus ?? PickTarget();
                case PartyRole.Bruiser:
                {
                    var t = _run.TankTarget;
                    if (t != null && t.Alive && Vec2.Dist(t.Pos, Hero.Pos) <= 7f) return t;
                    return _run.Focus ?? NearestAggro(Hero.Pos, 4f);
                }
                default:
                {
                    // E3: a diver biting this hero is answered first (the tank peels it too).
                    var biter = MonsterAi ? NearestAggro(Hero.Pos, 1.5f) : null;
                    if (biter != null && ThreatTargetOfParty(biter) == me.Slot) return biter;
                    return _run.Focus ?? NearestAggro(Hero.Pos, 4f);
                }
            }
        }

        int ThreatTargetOfParty(Enemy e) => _run.World._threat.TryGetValue(e.Id, out var r) ? r.Target : -1;

        /// <summary>
        /// Where to stand to hit: melee walks in (the bruiser on the tank's flank); the back line stays on the tank's side of
        /// the target at 80% of its reach.
        /// </summary>
        Vec2 ApproachPoint(PartyMember me, Enemy target, float reach, PartyMember tank)
        {
            if (me.Role == PartyRole.Tank) return target.Pos;
            Vec2 back = tank != null && tank != me ? tank.Hero.Pos - target.Pos : Hero.Pos - target.Pos;
            back = back.LengthSq > 1e-4f ? back.Normalized : new Vec2(1f, 0f);
            if (me.Role == PartyRole.Bruiser)
            {
                var flank = target.Pos + new Vec2(-back.Y, back.X) * 0.9f;
                return Floor.IsWalkable(flank) ? flank : target.Pos;
            }
            var p = target.Pos + back * Math.Max(1.2f, reach * 0.8f);
            return Floor.IsWalkable(p) && !InTelegraph(p) ? p : target.Pos;
        }

        /// <summary>
        /// §3 진형: the tank before the anchor, the bruiser at its side, the back line behind it, spread left and right. Far
        /// behind they run (as the anchor's stride between fights does).
        /// </summary>
        void FollowFormation(PartyMember me, Hero a)
        {
            var f = a.Facing.LengthSq > 1e-4f ? a.Facing.Normalized : new Vec2(1f, 0f);
            var side = new Vec2(-f.Y, f.X);
            Vec2 off;
            switch (me.Role)
            {
                case PartyRole.Tank: off = f * 1.2f; break;
                case PartyRole.Bruiser: off = side * 1.4f - f * 0.3f; break;
                case PartyRole.Ranged: off = f * -2.6f + side * 0.9f; break;
                default: off = f * -2.6f - side * 0.9f; break;
            }
            var slot = a.Pos + off;
            if (!Floor.IsWalkable(slot) || !Pathfinder.ClearLine(Floor, a.Pos, slot)) slot = a.Pos;
            float d = Vec2.Dist(Hero.Pos, slot);
            if (d <= 0.8f) return;
            float mul = d > 4f ? TravelMul * 1.15f : d > 2f ? 1.6f : 1f;
            MoveHeroToward(slot, mul);
        }

        /// <summary>
        /// §3 버프 타이밍: 별의 축복 waits (up to 6 s) for a boss or elite in the fight and two allies close enough to share it.
        /// Held by pushing its slot back 0.3 s, so the cast choice itself is the usual one.
        /// </summary>
        void HoldBuffForMoment(PartyMember me)
        {
            if (me.Role != PartyRole.Support) return;
            for (int i = 0; i < Hero.Ring.Slots.Length; i++)
            {
                var s = Hero.Ring.Slots[i];
                if (s == null || s.BaseId != "star_blessing" || Hero.Ring.CooldownLeft(i, Time) > 0.0) continue;
                bool big = false;
                foreach (var e in _enemies) if (e.Alive && e.Aggro && (e.Boss || e.Elite) && Vec2.DistSq(e.Pos, Hero.Pos) <= 64f) { big = true; break; }
                int near = 0, standing = 0;
                foreach (var m in _run.Members)
                {
                    if (m == me || m.Down) continue;
                    standing++;
                    if (Vec2.DistSq(m.Hero.Pos, Hero.Pos) <= 25f) near++;
                }
                if (big && near >= Math.Min(2, standing)) { me.HoldSince = -1; return; }
                if (me.HoldSince < 0) me.HoldSince = Time;
                if (Time - me.HoldSince < 6.0) Hero.Ring.MarkUsed(i, Time, 0.3);
            }
        }
    }
}
