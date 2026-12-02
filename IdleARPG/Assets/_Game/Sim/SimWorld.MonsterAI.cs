using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>An elite's one signature skill (E3).</summary>
    public enum EliteSkill { None, Charge, Ground, Summon }

    /// <summary>
    /// 11-25 E3 몬스터 AI (docs/design/1125_nightmare_dungeon.md §4; 희승: "AI도 빡세게 설계 해주고. 쉽게 잡히지 않게 몬스터들도
    /// 설정 해주고."). Every heavy blow is drawn on the floor first (§4 예고: light 0.5 s, medium 0.8 s, area 1.2–1.5 s), and
    /// every hero — alone or in a party — steps out of what it can see; in tough play to the nearest spot no drawn danger
    /// covers, a reaction time after it appears, and only when it is worth it (the campaign keeps its old dodge: measured,
    /// the smarter one halved the act bosses' pressure on ranged heroes that docs/design/1125_boss_balance.md set).
    /// <para>Everywhere (the campaign's light version): an elite has one signature skill (charge, ground or summon) and
    /// enrages once at half life (+30% move and attack speed).</para>
    /// <para>From the act VI loops (past the last act) and in nightmare dungeons, the full kit: pack tactics — flankers
    /// circle to the hero's side and back (in a party some dive the back line), shield-bearers hold in front of their
    /// archers, archers and casters keep their distance and fall back, casters hex the ground and mend the elites they
    /// stand behind, heavy bodies telegraph a crushing blow, packs keep apart (nightmare tier 30+, the loops); bosses have
    /// three phases (100/66/33%), each calling minions behind the hero and adding a skill (a ranged barrage, then an area
    /// nova), and enrage after 120 s. Nightmare tiers 25/50/75/100 end on a nemesis; 벽 세우기 raises walls.</para>
    /// </summary>
    public sealed partial class SimWorld
    {
        /// <summary>Master switch (tests and proofs: off plays exactly as before E3).</summary>
        public static bool MonsterAi = true;

        /// <summary>§4 예고 lengths: a light blow, a medium one (charges, barrages, pulls), an area, the widest area.</summary>
        public const double TeleLight = 0.5, TeleMedium = 0.8, TeleArea = 1.2, TeleWide = 1.5;

        /// <summary>The act VI loops (past the last act) and nightmare dungeons play the full kit; the campaign the light one.</summary>
        bool ToughAi => _run != null || ActLoop >= EnemyRoster.Acts.Length;

        /// <summary>Packs keep apart so one blast does not catch them all: nightmare tier 30+, and the loops.</summary>
        bool PackSpacing => _run != null ? _run.Tier >= SpacingTier : ActLoop >= EnemyRoster.Acts.Length;

        // ---------- knobs (measured: docs/design/1125_nightmare_dungeon.md §7.5) ----------

        public static int SpacingTier = 30;
        public static float EliteEnrageAt = 0.5f, EliteEnrageMul = 1.3f;
        public static double ChargeEvery = 7.0, GroundEvery = 8.0, SummonEvery = 14.0, HexEvery = 5.0;
        public static float ChargeDmg = 1.5f, GroundDmg = 1.8f, CrushDmg = 1.8f, HexDmg = 1.8f;
        public static float KeepAway = 2.2f, FlankSpeed = 2.2f, SpreadDist = 1.1f;
        public static double FlankSeconds = 1.5;
        /// <summary>
        /// A party: this share of the flankers (by the enemy) goes for the back line instead of the threat target. Kept low:
        /// with the shades behind the back line and the barrage at the farthest hero the tank's share of the blows already
        /// fell from about 73% to 35–40% (8 seeds, tier 8).
        /// </summary>
        public static float DiveShare = 0.25f;
        public static float MendRadius = 3.5f, MendSmall = 0.04f, MendBig = 0.015f, MendWard = 0.03f, MendWardCap = 0.12f, PhaseWard = 0.05f;
        public static double MendEvery = 5.0;
        public static double BossEnrageSeconds = 120.0, BarrageEvery = 6.5, NovaEvery = 9.0;
        public static float BossEnrageDmg = 1.5f, BossEnrageSpeed = 1.3f, BarrageDmg = 1.3f, NovaDmg = 2.0f;
        /// <summary>
        /// What an elite or a boss calls: a pack monster's life and bite at these shares, and hollow (its death pops no
        /// chain). Measured: as ordinary pack monsters the calls fed the death chain and the boss died to its own minions
        /// (nightmare tier 10 alone went from 0–2/20 to 15/20 for the ranged; 70% of a boss's life came from the pops).
        /// </summary>
        public static float MinionHp = 0.6f, MinionDmg = 1.3f;

        // ---------- the act VI loops ----------

        /// <summary>
        /// Past the six acts the monsters' bite is ×entry on the first loop floor and ×step more on each floor after (life
        /// likewise), over one act's length; a pack is led by an elite this often (the campaign: 0.3). The smarter dodge
        /// alone made the loops easier (deaths per hour 16·0·43·65 → 12·0·49·25), so the monsters themselves are set harder
        /// here. Measured: a bigger jump at the loop's first floor walled the ashknight there (it cannot step back out of
        /// the act: 400 deaths an hour on one seed), a ramp does not. Nightmare dungeons are untouched (their tier sets the
        /// strength), and so is the campaign (loops start at floor 78; 20 h runs reach floor 58–74).
        /// </summary>
        public static float LoopDmgEntry = 1.1f, LoopDmgStep = 1.07f, LoopHpEntry = 1.0f, LoopHpStep = 1.03f, LoopEliteChance = 0.45f;

        /// <summary>Floors into the loops (the first loop floor is 0); -1 in the campaign and in nightmare dungeons.</summary>
        int LoopFloor => _run == null && MonsterAi ? FloorIndex - EnemyRoster.Acts.Length * ActLength : -1;

        (float hp, float dmg) LoopScaling()
        {
            int n = Math.Min(LoopFloor, ActLength); // the ramp runs over the first loop, then the floors' own growth goes on
            return n < 0 ? (1f, 1f) : (LoopHpEntry * (float)Math.Pow(LoopHpStep, n), LoopDmgEntry * (float)Math.Pow(LoopDmgStep, n));
        }

        float PackEliteChance => LoopFloor >= 0 ? LoopEliteChance : 0.3f;

        /// <summary>A loop's floor and act bosses bite harder still (the ranged heroes die to them, the melee to the packs).</summary>
        public static float LoopBossDmg = 2.0f;
        float LoopBossBite => LoopFloor >= 0 ? LoopBossDmg : 1f;

        // ---------- elites (everywhere) ----------

        static readonly Dictionary<string, (EliteSkill kind, string name)> EliteKits = new Dictionary<string, (EliteSkill, string)>
        {
            { "brute", (EliteSkill.Ground, "무덤 내려치기") },
            { "bronze_veiled_general", (EliteSkill.Charge, "청동 돌격") },
            { "antler_knight", (EliteSkill.Charge, "가지뿔 돌진") },
            { "fleshmail_warden", (EliteSkill.Summon, "간수의 호출") },
            { "frost_lord_knight", (EliteSkill.Ground, "서리 낙인") },
            { "guild_enforcer", (EliteSkill.Ground, "집행의 망치") },
            { "ash_herald", (EliteSkill.Summon, "재의 부름") },
        };

        /// <summary>
        /// The elite's signature: its own in the campaign; in tough play any of the three (by the elite), so a nightmare
        /// floor of one act's elites still varies. Splits, champions' copies and bosses have none.
        /// </summary>
        public static EliteSkill EliteSkillOf(Enemy e, bool tough)
        {
            if (!e.Elite || e.Copy || e.Boss) return EliteSkill.None;
            if (tough) return (EliteSkill)(1 + Math.Min(2, (int)(Hash01(e.Id, 41) * 3f)));
            return EliteKits.TryGetValue(e.Def.Id, out var k) ? k.kind : EliteSkill.None;
        }

        static string EliteSkillName(Enemy e, EliteSkill kind) =>
            EliteKits.TryGetValue(e.Def.Id, out var k) && k.kind == kind ? k.name
            : kind == EliteSkill.Charge ? "돌진" : kind == EliteSkill.Ground ? "낙인" : "부름";

        /// <summary>
        /// EnemyThink for an awake, unstunned enemy (<see cref="Hero"/> is its target). True when the turn was spent here;
        /// false leaves the usual chase, shot or swing.
        /// </summary>
        bool MobThink(Enemy e, float dist)
        {
            if (e.Boss) return false; // bosses: BossPhaseThink
            if (e.Elite && !e.Enraged && e.Stats.Hp <= e.Stats.MaxHp * EliteEnrageAt) EnrageElite(e);
            if (Time < e.GapLandAt) { RushStep(e); return true; } // an elite's charge carries it
            bool tough = ToughAi;
            if (EliteSignature(e, dist, tough)) return true;
            return tough && !e.Elite && PackThink(e, dist);
        }

        void EnrageElite(Enemy e)
        {
            e.Enraged = true;
            e.Stats.MoveSpeed *= EliteEnrageMul;
            e.Stats.AttackSpeed *= EliteEnrageMul;
            Events.Add(new SimEvent { Type = SimEventType.BossCast, SourceId = e.Id, Pos = e.Pos, SkillId = "mob_enrage", Text = "격노" });
        }

        /// <summary>The charge covers the drawn distance evenly, so it arrives as the circle lands (as the boss rush does).</summary>
        void RushStep(Enemy e)
        {
            double left = e.GapLandAt - Time;
            float step = Vec2.Dist(e.Pos, e.GapTo) * (float)Math.Min(1.0, Dt / Math.Max(Dt, left));
            e.Pos = Vec2.MoveToward(e.Pos, e.GapTo, step);
            if ((e.GapTo - e.Pos).LengthSq > 1e-6f) e.Facing = (e.GapTo - e.Pos).Normalized;
        }

        bool EliteSignature(Enemy e, float dist, bool tough)
        {
            var kind = EliteSkillOf(e, tough);
            if (kind == EliteSkill.None) return false;
            if (e.SigReadyAt == 0) { e.SigReadyAt = Time + 2.0 + Hash01(e.Id, 43) * 2.0; return false; }
            if (Time < e.SigReadyAt) return false;
            string fx;
            switch (kind)
            {
                case EliteSkill.Charge:
                    // 돌진 (medium): drawn where the hero stands, the elite crosses the gap as it lands.
                    if (dist < 2.5f || dist > 7f || !Floor.IsWalkable(Hero.Pos) || !Pathfinder.ClearLine(Floor, e.Pos, Hero.Pos)) return false;
                    e.GapFrom = e.Pos;
                    e.GapTo = Hero.Pos;
                    e.GapLandAt = Time + TeleMedium;
                    e.SigReadyAt = e.GapLandAt + ChargeEvery;
                    AddTelegraph(e, Hero.Pos, 1.2f, e.Stats.Damage * ChargeDmg, TeleMedium, fx = "mob_charge");
                    break;
                case EliteSkill.Ground:
                    // 낙인 (area): a wide mark under the hero; the elite winds up instead of swinging.
                    if (dist > 6f || !InSight(e.Pos, Hero.Pos)) return false;
                    e.SigReadyAt = Time + GroundEvery;
                    e.AttackReadyAt = Math.Max(e.AttackReadyAt, Time + 0.5);
                    AddTelegraph(e, Hero.Pos, 1.6f, e.Stats.Damage * GroundDmg, TeleArea, fx = "mob_ground");
                    break;
                default:
                    // 부름: two of the act's quick ones climb out beside it (four at most in its room).
                    if (dist > 8f) return false;
                    e.SigReadyAt = Time + SummonEvery;
                    if (!CallAdds(e, e.Pos, 2, 4, ActNow.Ranks[Math.Min(1, ActNow.Ranks.Length - 1)])) return false;
                    fx = "mob_summon";
                    break;
            }
            Events.Add(new SimEvent { Type = SimEventType.BossCast, SourceId = e.Id, Pos = e.Pos, SkillId = fx, Text = EliteSkillName(e, kind) });
            return true;
        }

        bool CallAdds(Enemy e, Vec2 near, int n, int cap, EnemyDef def)
        {
            int mine = 0;
            foreach (var o in _enemies) if (o.Alive && o.Summoned && o.HomeRoom == e.HomeRoom) mine++;
            if (mine >= cap) return false;
            var (hpMul, dmgMul) = FloorScaling();
            for (int i = 0; i < n; i++)
            {
                float a = Hash01(e.Id, TickCount + i) * (float)Math.PI * 2f;
                var p = near + new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * 0.9f;
                var s = SpawnEnemy(def, Floor.IsWalkable(p) ? p : e.Pos, hpMul * PackHp * MinionHp, dmgMul * PackDmg * MinionDmg, true);
                s.Aggro = true;
                s.Summoned = true;
                s.Hollow = true;
                s.HomeRoom = e.HomeRoom;
            }
            return true;
        }

        // ---------- pack tactics (tough) ----------

        bool PackThink(Enemy e, float dist)
        {
            if (e.Def.Range > 0f) return RangedThink(e, dist);
            bool inReach = dist <= MeleeRange * 0.9f;
            if (e.Def.Armor >= 0.25f)
            {
                // Heavy bodies: every third swing is a crushing blow, drawn first (light).
                if (inReach && Time >= e.AttackReadyAt && ++e.Swings % 3 == 0)
                {
                    e.AttackReadyAt = Time + 1.0 / e.Stats.AttackSpeed;
                    AddTelegraph(e, Hero.Pos, 1.1f, e.Stats.Damage * CrushDmg, TeleLight, "mob_crush");
                    return true;
                }
                // Shield-bearers hold the line in front of their archers until the hero comes close.
                if (!inReach && dist > 2.5f && GuardPost(e, out var post))
                {
                    if (Vec2.Dist(e.Pos, post) > 0.4f) MoveMob(e, post, dist);
                    return true;
                }
            }
            else if (e.Def.MoveSpeed >= FlankSpeed && !inReach)
            {
                // Flankers: close by, circle once to the hero's side and back before biting — not the one it is fighting
                // (measured: re-circling after every step back kept them orbiting instead of biting).
                if (dist < 3.5f && e.Id != _engagedId)
                {
                    if (e.FlankSince < 0) e.FlankSince = Time;
                    if (Time - e.FlankSince < FlankSeconds && Circle(e, dist)) return true;
                }
            }
            if (inReach) return false;
            // The usual chase, then keep apart.
            float step = e.Stats.MoveSpeed * (dist > 2.5f ? ChargeMul : 1f) * Dt;
            e.Pos = ChaseStep(e, step);
            Separate(e);
            if (PackSpacing && dist > 1.8f) SpreadOut(e);
            return true;
        }

        bool Circle(Enemy e, float dist)
        {
            if (dist < 1e-3f) return false;
            var rel = (e.Pos - Hero.Pos) * (1f / dist);
            var f = Hero.Facing.LengthSq > 1e-4f ? Hero.Facing.Normalized : new Vec2(1f, 0f);
            float side = (e.Id & 1) == 0 ? 1f : -1f;
            var want = (new Vec2(-f.X, -f.Y) + new Vec2(-f.Y, f.X) * side).Normalized; // behind, to one side
            if (rel.X * want.X + rel.Y * want.Y > 0.8f) return false; // already round the back: go in
            float turn = rel.X * want.Y - rel.Y * want.X >= 0f ? 1f : -1f;
            var tangent = new Vec2(-rel.Y, rel.X) * turn;
            var goal = Hero.Pos + (rel + tangent * 1.2f).Normalized * Math.Max(1.3f, dist - 0.6f);
            var next = Slide(e.Pos, Vec2.MoveToward(e.Pos, goal, e.Stats.MoveSpeed * ChargeMul * Dt));
            if (Vec2.DistSq(next, e.Pos) < 1e-8f) return false; // blocked: come straight
            e.Facing = (next - e.Pos).Normalized;
            e.Pos = next;
            Separate(e);
            return true;
        }

        bool RangedThink(Enemy e, float dist)
        {
            bool caster = e.Def.AttackSpeed <= 0.45f;
            if (caster && MendThink(e, dist)) return true;
            // Fall back from a hero that comes close: a short scramble, then it stands its ground a while.
            if (Time < e.RetreatUntil)
            {
                if (StepAway(e)) return true;
                e.RetreatUntil = 0;
            }
            else if (dist < KeepAway && Time >= e.RetreatReadyAt)
            {
                e.RetreatUntil = Time + 1.0;
                e.RetreatReadyAt = Time + 3.5;
                if (StepAway(e)) return true;
                e.RetreatUntil = 0;
            }
            bool canShoot = dist <= e.Def.Range && InSight(e.Pos, Hero.Pos);
            // Casters hex the ground under the hero (area) every few seconds, on top of their bolts.
            if (caster && canShoot)
            {
                if (e.SigReadyAt == 0) e.SigReadyAt = Time + 1.5 + Hash01(e.Id, 59) * 2.0;
                else if (Time >= e.SigReadyAt && HexOnHero()) e.SigReadyAt = Time + 1.0; // one hex at a time on a hero
                else if (Time >= e.SigReadyAt)
                {
                    e.SigReadyAt = Time + HexEvery;
                    AddTelegraph(e, Hero.Pos, 1.2f, e.Stats.Damage * HexDmg, TeleArea, "mob_hex");
                    return true;
                }
            }
            // Between shots (or out of reach) an archer takes cover behind a shield-bearer.
            if ((!canShoot || Time < e.AttackReadyAt) && CoverSpot(e, out var cover) && Vec2.Dist(e.Pos, cover) > 0.4f)
            {
                MoveMob(e, cover, dist);
                return true;
            }
            return false;
        }

        /// <summary>A hex already drawn round the hero (measured: eight casters hexing in turn kept a melee hero dodging for minutes).</summary>
        bool HexOnHero()
        {
            foreach (var t in _telegraphs) if (t.Fx == "mob_hex" && Vec2.DistSq(t.Pos, Hero.Pos) < 2.5f * 2.5f) return true;
            return false;
        }

        /// <summary>
        /// A caster tends the elite (or boss) it stands behind: every few seconds a pulse mends the hurt round it (4% of
        /// life, 1.5% on an elite or boss; never itself) and wards that elite (a barrier of 3% of its life, up to 12%), and
        /// between shots it keeps behind that elite.
        /// </summary>
        bool MendThink(Enemy e, float dist)
        {
            // Only beside an elite or a boss it tends (§4: 정예 근처에 붙음). Measured: mending every hurt pack in reach kept
            // a loop floor's packs standing for half an hour against a melee hero.
            Enemy ward = null;
            float wd = 8f * 8f;
            foreach (var o in _enemies)
            {
                if (o == e || !o.Alive || !o.Aggro || !(o.Elite || o.Boss)) continue;
                float d = Vec2.DistSq(o.Pos, e.Pos);
                if (d < wd) { wd = d; ward = o; }
            }
            if (ward == null) return false;
            if (Time >= e.MendReadyAt && Vec2.DistSq(ward.Pos, e.Pos) <= MendRadius * MendRadius)
            {
                bool healed = false;
                foreach (var o in _enemies)
                {
                    // Measured: thirteen casters round one elite mended each body 13 times a pulse, and a loop floor's
                    // first room held the ashknight for over an hour; one mend per body per pulse length.
                    if (o == e || !o.Alive || !o.Aggro || Time < o.MendedUntil || o.Stats.Hp >= o.Stats.MaxHp * 0.95f || Vec2.DistSq(o.Pos, e.Pos) > MendRadius * MendRadius) continue;
                    o.Stats.Hp = Math.Min(o.Stats.MaxHp, o.Stats.Hp + o.Stats.MaxHp * (o.Elite || o.Boss ? MendBig : MendSmall));
                    o.MendedUntil = Time + MendEvery;
                    healed = true;
                }
                // …and wards the elite it tends (a barrier that soaks blows before life).
                float cap = ward.Stats.MaxHp * MendWardCap;
                if (ward.AffixShield < cap) { ward.AffixShield = Math.Min(cap, ward.AffixShield + ward.Stats.MaxHp * MendWard); healed = true; }
                if (healed)
                {
                    e.MendReadyAt = Time + MendEvery;
                    e.AttackReadyAt = Math.Max(e.AttackReadyAt, Time + 0.6);
                    Events.Add(new SimEvent { Type = SimEventType.Ground, SourceId = e.Id, Pos = e.Pos, Value = MendRadius, Depth = 6, SkillId = "mob_mend" });
                    return true;
                }
            }
            if (dist <= e.Def.Range && Time >= e.AttackReadyAt && InSight(e.Pos, Hero.Pos)) return false; // a shot is ready
            var back = ward.Pos - Hero.Pos;
            var post = ward.Pos + (back.LengthSq > 1e-4f ? back.Normalized : new Vec2(1f, 0f)) * 1.6f;
            if (!Floor.IsWalkable(post) || Vec2.Dist(e.Pos, post) <= 0.6f) return false;
            MoveMob(e, post, dist);
            return true;
        }

        bool StepAway(Enemy e)
        {
            var away = e.Pos - Hero.Pos;
            away = away.LengthSq > 1e-4f ? away.Normalized : new Vec2(1f, 0f);
            var next = Slide(e.Pos, e.Pos + away * (e.Stats.MoveSpeed * 1.6f * Dt));
            if (Vec2.DistSq(next, e.Pos) < 1e-8f) return false;
            e.Facing = new Vec2(-away.X, -away.Y); // backs off facing the hero
            e.Pos = next;
            Separate(e);
            return true;
        }

        void MoveMob(Enemy e, Vec2 goal, float dist)
        {
            float step = e.Stats.MoveSpeed * (dist > 2.5f ? ChargeMul : 1f) * Dt;
            var next = Pathfinder.ClearLine(Floor, e.Pos, goal) ? Slide(e.Pos, Vec2.MoveToward(e.Pos, goal, step)) : ChaseStep(e, step);
            if ((next - e.Pos).LengthSq > 1e-8f) e.Facing = (next - e.Pos).Normalized;
            e.Pos = next;
            Separate(e);
            if (PackSpacing) SpreadOut(e);
        }

        /// <summary>Keeps an approaching enemy a little apart from the pack (wider than <see cref="Separate"/>'s shoulder room).</summary>
        void SpreadOut(Enemy e)
        {
            foreach (var o in _enemies)
            {
                if (o == e || !o.Alive || !o.Aggro) continue;
                var d = e.Pos - o.Pos;
                float len = d.Length;
                if (len >= SpreadDist || len < 1e-4f) continue;
                e.Pos = Slide(e.Pos, e.Pos + d * ((SpreadDist - len) * 0.25f / len));
            }
        }

        /// <summary>Where an archer stands to shoot from behind the nearest shield-bearer (within its reach of the hero).</summary>
        bool CoverSpot(Enemy e, out Vec2 cover)
        {
            cover = default;
            Enemy shield = null;
            float bd = 5f * 5f;
            foreach (var o in _enemies)
            {
                if (!o.Alive || !o.Aggro || o.Boss || o.Def.Range > 0f || o.Def.Armor < 0.25f) continue;
                float d = Vec2.DistSq(o.Pos, e.Pos);
                if (d < bd) { bd = d; shield = o; }
            }
            if (shield == null) return false;
            var back = shield.Pos - Hero.Pos;
            if (back.LengthSq < 1e-4f) return false;
            cover = shield.Pos + back.Normalized * 1.4f;
            return Floor.IsWalkable(cover) && Vec2.Dist(cover, Hero.Pos) <= e.Def.Range * 0.95f;
        }

        /// <summary>Where a shield-bearer stands: before the nearest archer or caster, facing the hero.</summary>
        bool GuardPost(Enemy e, out Vec2 post)
        {
            post = default;
            Enemy ward = null;
            float bd = 4f * 4f;
            foreach (var o in _enemies)
            {
                if (!o.Alive || !o.Aggro || o.Def.Range <= 0f) continue;
                float d = Vec2.DistSq(o.Pos, e.Pos);
                if (d < bd) { bd = d; ward = o; }
            }
            if (ward == null) return false;
            var front = Hero.Pos - ward.Pos;
            if (front.LengthSq < 1e-4f) return false;
            post = ward.Pos + front.Normalized * 1.3f;
            return Floor.IsWalkable(post);
        }

        // ---------- the party: flankers dive the back line ----------

        /// <summary>A flanker of the dive share goes for the nearest back-line hero (taunts still win: checked first).</summary>
        bool DivesBackline(Enemy e, out int slot)
        {
            slot = -1;
            if (e.Boss || e.Elite || e.Def.Range > 0f || e.Def.MoveSpeed < FlankSpeed || Hash01(e.Id, 53) >= DiveShare) return false;
            float bd = float.MaxValue;
            foreach (var m in _run.Members)
            {
                if (m.Down || (m.Role != PartyRole.Ranged && m.Role != PartyRole.Support)) continue;
                float d = Vec2.DistSq(m.Hero.Pos, e.Pos);
                if (d < bd) { bd = d; slot = m.Slot; }
            }
            return slot >= 0;
        }

        // ---------- bosses (tough) ----------

        static readonly Dictionary<string, (string barrage, string nova)> BossSkillNames = new Dictionary<string, (string, string)>
        {
            { "gravelord", ("뼈 화살비", "무덤의 숨") },
            { "sarcophagus_king", ("모래 화살비", "사막의 숨") },
            { "crowned_great_tree", ("가시 씨앗", "뿌리 파동") },
            { "pulse_lord", ("핏방울 비", "심장 파동") },
            { "giant_in_ice", ("고드름 비", "혹한 파동") },
            { "molten_giant", ("불씨 비", "용광로 파동") },
            { "dead_star_apostle", ("별똥 비", "꺼진 별의 숨") },
            { "nemesis_mother", ("눈물 비", "그리움의 파동") },
            { "nemesis_promise", ("부서진 맹세", "약속의 무게") },
            { "nemesis_song", ("끊긴 음표", "마지막 화음") },
            { "nemesis_swallower", ("꺼진 불씨 비", "삼킨 빛") },
        };

        static (string barrage, string nova) SkillNamesOf(Enemy e) => BossSkillNames.TryGetValue(e.Def.Id, out var n) ? n : ("돌 세례", "충격파");

        /// <summary>Phases, minions behind the hero, the barrage and the nova, the 120 s enrage, a nemesis's own technique.</summary>
        void BossPhaseThink(Enemy e)
        {
            if (e.Summoned) return;
            if (e.FightSince < 0) e.FightSince = Time;
            int want = e.Stats.Hp <= e.Stats.MaxHp / 3f ? 2 : e.Stats.Hp <= e.Stats.MaxHp * 2f / 3f ? 1 : 0;
            while (e.BossPhase < want) PhaseShift(e);
            if (!e.BossEnraged && Time - e.FightSince >= BossEnrageSeconds)
            {
                e.BossEnraged = true;
                e.Stats.Damage *= BossEnrageDmg;
                e.Stats.MoveSpeed *= BossEnrageSpeed;
                e.Stats.AttackSpeed *= BossEnrageSpeed;
                Events.Add(new SimEvent { Type = SimEventType.BossCast, SourceId = e.Id, Pos = e.Pos, SkillId = "boss_enrage", Text = $"격노 · {e.Def.Name}" });
            }
            if (Time < e.StunUntil) return;
            if (e.BossPhase >= 1 && Time >= e.BarrageAt) { e.BarrageAt = Time + BarrageEvery; Barrage(e); }
            if (e.BossPhase >= 2 && Time >= e.NovaAt) { e.NovaAt = Time + NovaEvery; Nova(e); }
            NemesisThink(e);
        }

        void PhaseShift(Enemy e)
        {
            e.BossPhase++;
            e.AffixShield += e.Stats.MaxHp * PhaseWard; // research §4-4: a breath of safety as it changes (a ward, not immunity)
            e.BarrageAt = Time + 2.0;
            if (e.BossPhase == 2) e.NovaAt = Time + 3.0;
            // Minions behind the hero farthest from it (the back line in a party): the way out is cut.
            var h = FarthestHero(e.Pos);
            var back = h.Pos - e.Pos;
            back = back.LengthSq > 1e-4f ? back.Normalized : new Vec2(1f, 0f);
            var side = new Vec2(-back.Y, back.X);
            int n = (IsActBossFloor ? 1 : 0) + e.BossPhase; // act boss 2 then 3, floor boss 1 then 2 (7 shades mauled the back line)
            var def = MinionDef();
            var (hpMul, dmgMul) = FloorScaling();
            for (int i = 0; i < n; i++)
            {
                var off = side * ((i - (n - 1) * 0.5f) * 1.1f);
                var p = h.Pos + back * 2.0f + off;
                if (!Floor.IsWalkable(p)) p = h.Pos + back * 1.0f + off;
                if (!Floor.IsWalkable(p)) p = e.Pos;
                var s = SpawnEnemy(def, p, hpMul * PackHp * MinionHp, dmgMul * PackDmg * MinionDmg, true);
                s.Aggro = true;
                s.Summoned = true;
                s.Hollow = true;
                s.HomeRoom = e.HomeRoom;
            }
            Events.Add(new SimEvent { Type = SimEventType.BossCast, SourceId = e.Id, Pos = e.Pos, SkillId = "boss_phase", Value = e.BossPhase + 1, Text = e.Def.Name + " · " + (e.BossPhase + 1) + "단계" });
        }

        /// <summary>The act's hardest quick melee (the flanker kind) answers a boss's call.</summary>
        EnemyDef MinionDef()
        {
            EnemyDef best = null;
            foreach (var d in ActNow.Ranks)
                if (d.Range <= 0f && d.MoveSpeed >= FlankSpeed && (best == null || d.MaxHp > best.MaxHp)) best = d;
            return best ?? ActNow.Ranks[Math.Min(1, ActNow.Ranks.Length - 1)];
        }

        /// <summary>The hero standing farthest from <paramref name="from"/> (alone: the hero).</summary>
        Hero FarthestHero(Vec2 from)
        {
            if (_run == null) return Hero;
            Hero far = Hero;
            float fd = -1f;
            foreach (var m in _run.Members)
            {
                if (m.Down) continue;
                float d = Vec2.DistSq(m.Hero.Pos, from);
                if (d > fd) { fd = d; far = m.Hero; }
            }
            return far;
        }

        /// <summary>
        /// Phase 2's ranged skill (medium): four drawn shots on the farthest hero and behind and beside it, so the only way
        /// out is toward the boss. Measured: shots spread round the hero made it dodge away, which kited the boss for it
        /// (nightmare tier 10 alone 0/12 → 6/12 for the staff).
        /// </summary>
        void Barrage(Enemy e)
        {
            var h = FarthestHero(e.Pos);
            var p = h.Pos;
            var dir = p - e.Pos;
            dir = dir.LengthSq > 1e-4f ? dir.Normalized : new Vec2(1f, 0f);
            var side = new Vec2(-dir.Y, dir.X);
            var spots = new[] { p, p + dir * 1.4f, p + side * 1.4f, p - side * 1.4f };
            foreach (var s in spots)
                if (Floor.IsWalkable(s)) AddTelegraph(e, s, 1.1f, e.Stats.Damage * BarrageDmg, TeleMedium, "boss_barrage");
            Events.Add(new SimEvent { Type = SimEventType.BossCast, SourceId = e.Id, Pos = e.Pos, SkillId = "boss_barrage", Text = SkillNamesOf(e).barrage });
        }

        /// <summary>Phase 3's area skill (widest): the floor round the boss erupts; only distance saves.</summary>
        void Nova(Enemy e)
        {
            AddTelegraph(e, e.Pos, 3.0f, e.Stats.Damage * NovaDmg, TeleWide, "boss_nova");
            Events.Add(new SimEvent { Type = SimEventType.BossCast, SourceId = e.Id, Pos = e.Pos, SkillId = "boss_nova", Text = SkillNamesOf(e).nova });
        }

        // ---------- nemeses (nightmare tiers 25/50/75/100) ----------

        /// <summary>The boss floor of a nemesis tier: the act VI boss takes the nemesis's shape, kit and strength.</summary>
        void MakeNemesis()
        {
            var def = Nightmare.NemesisFor(_run.Tier);
            if (def == null) return;
            foreach (var e in _enemies)
            {
                if (!e.Boss || e.Summoned) continue;
                float hp = def.MaxHp / Math.Max(1f, e.Def.MaxHp), dmg = def.Damage / Math.Max(0.01f, e.Def.Damage);
                e.Def = def;
                e.Stats.MaxHp *= hp;
                e.Stats.Hp *= hp;
                e.Stats.Damage *= dmg;
                e.Stats.MoveSpeed = def.MoveSpeed;
                e.Stats.AttackSpeed = def.AttackSpeed;
            }
        }

        void NemesisThink(Enemy e)
        {
            string id = e.Def.Id;
            if (!id.StartsWith("nemesis_", StringComparison.Ordinal)) return;
            if (e.PullAt >= 0 && Time >= e.PullAt) LandEmbrace(e);
            if (e.NemesisAt == 0) { e.NemesisAt = Time + 6.0; return; }
            if (Time < e.NemesisAt) return;
            var h = FarthestHero(e.Pos);
            string text;
            switch (id)
            {
                case "nemesis_mother":
                    // 품으로 (medium): the one who keeps away is drawn into her arms unless it steps out in time.
                    e.NemesisAt = Time + 11.0;
                    if (Vec2.Dist(h.Pos, e.Pos) <= 3f) return;
                    AddTelegraph(e, h.Pos, 1.3f, e.Stats.Damage * 0.8f, TeleMedium, "nem_embrace");
                    e.PullAt = Time + TeleMedium;
                    e.PullFrom = h.Pos;
                    e.PullSlot = _run != null ? _run.Members.FindIndex(m => m.Hero == h) : -1;
                    text = "품으로";
                    break;
                case "nemesis_promise":
                    // 깨진 약속: a wall between him and the one farthest away.
                    e.NemesisAt = Time + 12.0;
                    if (_run == null) return;
                    _run.World.RaiseWall(h.Pos, e.Pos);
                    text = "깨진 약속";
                    break;
                case "nemesis_song":
                    // 마지막 노래: the floor at her feet sings first, then a ring round her — in, then out.
                    e.NemesisAt = Time + 10.0;
                    AddTelegraph(e, e.Pos, 2.0f, e.Stats.Damage * 1.6f, TeleArea, "nem_song");
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * (float)Math.PI / 4f;
                        var p = e.Pos + new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * 3.4f;
                        if (Floor.IsWalkable(p)) AddTelegraph(e, p, 1.2f, e.Stats.Damage * 1.6f, TeleArea + 0.7, "nem_song");
                    }
                    text = "마지막 노래";
                    break;
                default: // nemesis_swallower
                    // 삼킨 빛 (widest): the light round him goes out; walls cut the way back; the dark sends its own.
                    e.NemesisAt = Time + 14.0;
                    AddTelegraph(e, e.Pos, 4.2f, e.Stats.Damage * 2.2f, TeleWide, "nem_swallow");
                    if (_run != null) _run.World.RaiseWall(h.Pos, e.Pos);
                    CallAdds(e, h.Pos + (h.Pos - e.Pos).Normalized * 2f, 2, 6, MinionDef());
                    text = "삼킨 빛";
                    break;
            }
            Events.Add(new SimEvent { Type = SimEventType.BossCast, SourceId = e.Id, Pos = e.Pos, SkillId = id, Text = text });
        }

        void LandEmbrace(Enemy e)
        {
            e.PullAt = -1;
            var w = _run != null && e.PullSlot >= 0 && e.PullSlot < _run.Members.Count ? _run.Members[e.PullSlot].World : _run == null ? this : null;
            if (w == null || !w.Hero.Alive || Vec2.Dist(w.Hero.Pos, e.PullFrom) > 1.6f) return; // stepped out in time
            var dir = w.Hero.Pos - e.Pos;
            var p = e.Pos + (dir.LengthSq > 1e-4f ? dir.Normalized : new Vec2(1f, 0f)) * 1.2f;
            if (!Floor.IsWalkable(p) || !Pathfinder.ClearLine(Floor, e.Pos, p)) return;
            Events.Add(new SimEvent { Type = SimEventType.Pull, SourceId = e.Id, TargetId = w.Hero.Id, From = w.Hero.Pos, Pos = p, SkillId = "nem_embrace" });
            w.Hero.Pos = w.Hero.PrevPos = p;
            w._path.Clear();
        }

        // ---------- 벽 세우기 (walls on the shared floor; dungeon world only) ----------

        sealed class Wall
        {
            public readonly List<(int x, int y)> Cells = new List<(int, int)>();
            public double Until;
        }

        readonly List<Wall> _walls = new List<Wall>();
        public static int WallCells = 5;
        public static double WallSeconds = 4.0;

        /// <summary>
        /// A short wall across the way from <paramref name="hero"/> to <paramref name="toward"/>, 1.6 cells in front of
        /// the hero, for <see cref="WallSeconds"/>. Never on a cell anyone stands in, so nobody is walled inside.
        /// </summary>
        void RaiseWall(Vec2 hero, Vec2 toward)
        {
            var dir = toward - hero;
            if (dir.LengthSq < 1e-4f) return;
            dir = dir.Normalized;
            var side = new Vec2(-dir.Y, dir.X);
            var c = hero + dir * 1.6f;
            var wall = new Wall { Until = Time + WallSeconds };
            for (int k = -WallCells; k <= WallCells; k++)
            {
                var p = c + side * (k * 0.5f); // half-cell steps: a diagonal wall leaves no gap
                int x = (int)Math.Floor(p.X), y = (int)Math.Floor(p.Y);
                if (wall.Cells.Contains((x, y)) || !Floor.IsWalkable(x, y) || Occupied(x, y)) continue;
                wall.Cells.Add((x, y));
            }
            if (wall.Cells.Count == 0) return;
            foreach (var (x, y) in wall.Cells)
            {
                Floor.Set(x, y, false);
                Events.Add(new SimEvent { Type = SimEventType.Ground, Pos = new Vec2(x + 0.5f, y + 0.5f), Value = 0.5f, Depth = (int)Math.Round(WallSeconds / Dt), SkillId = "nm_wall" });
            }
            _walls.Add(wall);
            WallsChanged();
        }

        bool Occupied(int x, int y)
        {
            var c = new Vec2(x + 0.5f, y + 0.5f);
            foreach (var h in PartyHeroes) if (Vec2.DistSq(h.Pos, c) < 1.1f * 1.1f) return true;
            foreach (var e in _enemies) if (e.Alive && Vec2.DistSq(e.Pos, c) < 0.9f * 0.9f) return true;
            return false;
        }

        void TickWalls()
        {
            bool changed = false;
            for (int i = _walls.Count - 1; i >= 0; i--)
            {
                if (Time < _walls[i].Until) continue;
                foreach (var (x, y) in _walls[i].Cells) Floor.Set(x, y, true);
                _walls.RemoveAt(i);
                changed = true;
            }
            if (changed) WallsChanged();
        }

        /// <summary>Every world's cached paths and flow fields were built for the old floor.</summary>
        void WallsChanged()
        {
            if (_run == null) return;
            foreach (var m in _run.Members)
            {
                var w = m.World;
                w._flowCell = -1;
                w._path.Clear();
                w._bossStepsFloor = null;
            }
        }

        // ---------- the heroes: dodge to the nearest safe spot ----------

        /// <summary>
        /// The hero sees a drawn danger this long after it appears (research §4-4 ②: the AI reads the warnings but not
        /// perfectly). So a light blow (0.5 s) is sometimes still caught and a 1.2 s area almost never.
        /// </summary>
        public static double ReactSeconds = 0.2;

        /// <summary>A drawn danger is stepped out of when it would take at least this share of the hero's life.</summary>
        public static float DodgeWorth = 0.04f;

        /// <summary>
        /// §4: the hero steps out of the soonest drawn danger it stands in (once it has seen it), to the nearest spot (16
        /// ways, up to 4 cells) that no drawn danger covers and that it can walk to in a straight line; with none, straight
        /// away as before. True while dodging (the turn is spent).
        /// </summary>
        bool DodgeSmart()
        {
            if (Stance == Stance.Charge || _telegraphs.Count == 0) return false;
            Telegraph threat = null;
            foreach (var t in _telegraphs)
                if (Time - t.Born >= ReactSeconds - 1e-6 && Vec2.Dist(Hero.Pos, t.Pos) <= t.Radius + 0.3f && (threat == null || t.At < threat.At)) threat = t;
            if (threat == null) return false;
            // Only what is worth it: the seen dangers covering the hero must add up to DodgeWorth of its life, or it fights
            // on through them (a player shrugs off a weak hex too; measured: dodging every hex locked a melee hero).
            float stake = 0f;
            foreach (var t in _telegraphs)
                if (Time - t.Born >= ReactSeconds - 1e-6 && Vec2.Dist(Hero.Pos, t.Pos) <= t.Radius + 0.3f) stake += t.Damage;
            if (stake * (1f - Hero.Derived.DamageReduction) < Hero.Stats.MaxHp * DodgeWorth) return false;
            var away = Hero.Pos - threat.Pos;
            away = away.LengthSq > 1e-4f ? away.Normalized : new Vec2(-Hero.Facing.Y, Hero.Facing.X);
            var goal = threat.Pos + away * (threat.Radius + 0.8f);
            float best = float.MaxValue;
            for (int k = 0; k < 16; k++)
            {
                float a = (k % 2 == 0 ? 1f : -1f) * ((k + 1) / 2) * (float)Math.PI / 8f; // 0, ∓22.5°, ∓45°, … 180°
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                var dir = new Vec2(away.X * cos - away.Y * sin, away.X * sin + away.Y * cos);
                for (float s = 0.5f; s <= 4.01f; s += 0.5f)
                {
                    var p = Hero.Pos + dir * s;
                    if (!Floor.IsWalkable(p)) break;
                    if (InTelegraph(p)) continue;
                    float cost = s + Math.Abs(a) * 0.15f; // equal reach: straight away first
                    if (cost < best && Pathfinder.ClearLine(Floor, Hero.Pos, p)) { best = cost; goal = p; }
                    break;
                }
            }
            var step = Slide(Hero.Pos, Vec2.MoveToward(Hero.Pos, goal, Hero.Stats.MoveSpeed * ShrineMoveMul * Dt));
            if (Vec2.Dist(step, Hero.Pos) < 1e-4f) return false; // cornered: fight on
            Hero.Facing = (step - Hero.Pos).Normalized;
            Hero.Pos = step;
            return true;
        }
    }
}
