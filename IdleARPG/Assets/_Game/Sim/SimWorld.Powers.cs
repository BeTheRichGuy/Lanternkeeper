using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// 고유·전설 효과 (희승 11-24: "디아블로에서 먹었을 때는 기분 좋았는데, 이건 양산형 RPG 아이템 같아"): powers that change
    /// how a class's skills play — a burst, extra bolts, a burning trail — instead of a hidden stat. Each one shows through
    /// events the view already draws (Cast blasts, Shot, Ground, Hit). Ids and texts: <see cref="ItemData.Essences"/>.
    /// </summary>
    public sealed partial class SimWorld
    {
        /// <summary>Fields the powers lay stop here (a dense pack's chain pops could otherwise pave the room).</summary>
        const int PowerGroundCap = 24;
        int _hawkId, _silentHits, _starCasts, _kingsEchoTick = -1;
        Element _kingsEchoMark;
        double _timeEaterReady;
        // 2차 확장 (P2-24)
        int _castCount, _thunderCount, _soulKills, _resEchoCount, _shardTick = -1, _shardsThisTick;
        double _resEchoReady, _censerReady, _bellReady, _voidHeartReady, _voidMarkReady, _motesReady, _prayerUntil;
        /// <summary>썩음 (역병을 나르는 자): enemy id → until when it rots. Lookup only, never iterated (determinism).</summary>
        readonly Dictionary<int, double> _rotUntil = new Dictionary<int, double>();
        /// <summary>Resonances a power answers, answered on the next tick so no blow lands inside another's ApplyHit.</summary>
        readonly List<(Enemy e, Vec2 pos, Resonance res, Element elem)> _powerRes = new List<(Enemy, Vec2, Resonance, Element)>();

        void ResetPowerState()
        {
            _hawkId = 0;
            _kingsEchoTick = -1;
            _rotUntil.Clear();
            _powerRes.Clear();
            ResetMythicState();
        }

        /// <summary>11-25 유물: a legendary power's number, ×1.5 when a worn relic carries it (exactly <paramref name="v"/> otherwise).</summary>
        float P(string essence, float v) => Hero.OnRelic(essence) ? v * Hero.RelicPowerMul : v;

        /// <summary>A burst in an element's own look (pack names the view already draws).</summary>
        static string BurstFx(Element e) =>
            e == Element.Frost ? "frost_nova" : e == Element.Shock ? "unbroken_vow_burst" : e == Element.Rot ? "viper_burst" : e == Element.Void ? "black_hole_burst" : "cinder_echo_burst";

        static HitCtx PowerCtx(Vec2 from, string skillId)
        {
            var c = HitCtx.None;
            c.From = from;
            c.SkillId = skillId;
            return c;
        }

        /// <summary>Powers that work by themselves, once a tick.</summary>
        void TickPowers()
        {
            if (_kingsEchoTick >= 0 && TickCount >= _kingsEchoTick) { _kingsEchoTick = -1; KingsEcho(); }
            // 식지 않는 용광로: the whirl leaves fire where it passed.
            if (Whirling && TickCount % 6 == 0 && Hero.Has("furnace_trail") && _grounds.Count < PowerGroundCap)
                AddGround(Hero.Pos, 1.2f, 0.2f, Element.Ember, 3f, fx: "evo_meteor_burn");
            if (TickCount % 15 == 0 && Hero.Has("gale_ward")) GaleWard();
            if (TickCount % 10 == 7 && Hero.Has("orbit_stars"))
            {
                bool mantle = Hero.Has("my_constellation"); // 신화 별자리 왕의 법의: five stars, twice as bright
                PowerShots(Hero.Pos, null, mantle ? 5 : 3, 7f, mantle ? 2f : 1f, Element.None, "star_orb", 1.2f);
            }
            TickMythic();
            if (TickCount % 40 == 0 && Hero.Has("hawk_mark")) HawkMark();
            if (_powerRes.Count > 0) AnswerResonances();
            // 공허를 딛는 철갑화: the whirl drags the pack in and leaves void on it for the ember to collapse.
            if (Whirling && TickCount % 10 == 3 && Hero.Has("void_vortex")) VoidVortex();
            // 벼락 내리는: the holy aura calls a bolt down every second.
            if (TickCount % 10 == 5 && Time < Hero.AuraUntil && Hero.Has("aura_smite"))
            {
                var t = Nearest(Hero.Pos, Hero.AuraRadius, null);
                if (t != null) FireHeroBlast(t.Pos, 1.2f, P("aura_smite", 1f), Element.Shock, "thunderstorm_bolt");
            }
            // 폭풍 부르는: the storm's eye throws lightning every half second.
            if (TickCount % 5 == 2 && Time < Hero.StormEyeUntil && Hero.Has("tempest_eye"))
            {
                var t = Nearest(Hero.Pos, 6f, null);
                if (t != null) FireHeroBlast(t.Pos, 1.3f, P("tempest_eye", 1f), Element.Shock, "thunderstorm_bolt");
            }
        }

        void VoidVortex()
        {
            var near = InRadius(Hero.Pos, 3f);
            if (near.Count == 0) return;
            Events.Add(new SimEvent { Type = SimEventType.Cast, SourceId = 0, Pos = Hero.Pos, From = Hero.Pos, SkillId = "gravity_well", Elem = Element.Void, Value = 3f });
            PullToward(Hero.Pos, 3f, 0.6f, null);
            // A void hit leaves a void mark (or answers one already there), so the next ember turn of the whirl collapses it.
            var ctx = PowerCtx(Hero.Pos, "gravity_well");
            foreach (var e in near) ApplyHit(e, RollHeroDamage(1.2f, Element.Void, SkillMods.Neutral, e), Element.Void, false, 0, 0, ctx);
        }

        /// <summary>After a ring skill, the ultimate or the basic attack went off.</summary>
        void PowerCast(Cast c, bool scorch)
        {
            // 떨어진 별의 지팡이: every third ring skill calls a star down on its target.
            if (c.Slot >= 0 && Hero.Has("star_fall") && ++_starCasts >= (Hero.Has("my_star_storm") ? 2 : 3))
            {
                _starCasts = 0;
                _blasts.Add(new Blast { AtTick = TickCount + 6, Pos = c.Target.Pos, Radius = 2.2f, Power = 3f, Elem = Element.Ember, Slot = -1, Mods = SkillMods.Neutral, Fx = "meteor" });
                if (Hero.Has("my_star_storm")) MythicStarStorm(c.Target.Pos);
            }
            // 심판자의 맹세: judgment comes round a second sooner.
            if (c.Skill.BaseId == "judgment" && c.Slot >= 0 && Hero.Has("judges_verdict")) Hero.Ring.Reduce(c.Slot, 1.0);
            // 재의 왕관: a scorching cast rains cinders on three around.
            if (scorch && Hero.Has("cinder_crown"))
            {
                var near = new List<Enemy>();
                for (int k = 0; k < 3; k++)
                {
                    var t = NearestExcept(Hero.Pos, 5f, near);
                    if (t == null) break;
                    near.Add(t);
                    _blasts.Add(new Blast { AtTick = TickCount + 5 + 2 * k, Pos = t.Pos, Radius = 1.6f, Power = 1.8f, Elem = Element.Ember, Slot = -1, Mods = SkillMods.Neutral, Fx = "meteor" });
                }
            }
            // 순례자의 손아귀: the blessed hammer comes round twice more.
            if (c.Skill.BaseId == "blessed_hammer" && Hero.Has("pilgrim_hammers"))
                for (int k = 1; k <= 2; k++)
                    _blasts.Add(new Blast { AtTick = TickCount + 3 * k, Pos = Hero.Pos, Radius = c.Radius, Power = 0.5f, Elem = c.Elem, Slot = c.Slot, Mods = c.Mods, Fx = c.Skill.Id + "_echo" });

            // ---- 2차 확장 (P2-24) ----
            bool basic = c.Slot == -1;
            // 되새기는: every fifth skill bursts in its own element where it went.
            if (c.Slot >= 0 && Hero.Has("cast_echo") && ++_castCount >= 5)
            {
                _castCount = 0;
                var elem = c.Elem != Element.None ? c.Elem : Element.Ember;
                _blasts.Add(new Blast { AtTick = TickCount + 3, Pos = c.Target.Pos, Radius = 2.5f, Power = P("cast_echo", 2f), Elem = elem, Slot = -1, Mods = SkillMods.Neutral, Fx = BurstFx(elem) });
            }
            // 마지막 기도의 묵주: for a while after the ultimate every damaging skill echoes at half.
            if (c.Slot >= 0 && Time < _prayerUntil && Damaging(c.Skill.Shape) && !c.Mods.Echo && !c.Skill.AlwaysEcho)
            {
                var at = c.Skill.Shape == SkillShape.Circle && !c.Skill.AtTarget ? Hero.Pos : c.Target.Pos;
                _blasts.Add(new Blast { AtTick = TickCount + 6, Pos = at, Radius = Math.Max(1.2f, c.Radius * 0.8f), Power = c.Power * 0.5f, Elem = c.Elem, Slot = c.Slot, Mods = c.Mods, Fx = c.Skill.Id + "_echo" });
            }
            // 공허의 눈: a skill leaves void on what it aims at (twice a second), for the ember to collapse.
            if (c.Slot >= 0 && Hero.Has("void_heart") && Time >= _voidMarkReady && c.Target.Alive)
            {
                _voidMarkReady = Time + 0.5;
                c.Target.Mark = Element.Void;
                c.Target.MarkSlot = -1;
            }
            // 단층의 주먹: the slash splits the ground ahead, three cracks one after another.
            if (c.Skill.BaseId == "ember_slash" && Hero.Has("fault_rend"))
            {
                var dir = c.Target.Pos - Hero.Pos;
                dir = dir.LengthSq > 1e-6f ? dir.Normalized : Hero.Facing;
                for (int k = 0; k < 3; k++)
                {
                    var at = Hero.Pos + dir * (1.4f + 1.2f * k);
                    if (!Floor.IsWalkable(at)) break;
                    _blasts.Add(new Blast { AtTick = TickCount + 1 + 2 * k, Pos = at, Radius = 1.2f, Power = 0.7f, Elem = Element.Ember, Slot = -1, Mods = SkillMods.Neutral, Fx = "fissure_burst" });
                }
            }
            // 서리 향로: a skill leaves frost smoke where it went (once a second).
            if (c.Slot >= 0 && Hero.Has("frost_censer") && Time >= _censerReady && _grounds.Count < PowerGroundCap)
            {
                _censerReady = Time + 1.0;
                Events.Add(new SimEvent { Type = SimEventType.Cast, SourceId = 0, Pos = c.Target.Pos, From = Hero.Pos, SkillId = "warding_sigil", Elem = Element.Frost, Value = 2f });
                AddGround(c.Target.Pos, 2f, 0.25f, Element.Frost, 2f);
            }
            // 마지막 기도의 묵주: the ultimate opens eight seconds of echoes.
            if (c.Slot == -2 && Hero.Has("last_prayer"))
            {
                _prayerUntil = Time + 8.0;
                Events.Add(new SimEvent { Type = SimEventType.Cast, SourceId = 0, Pos = Hero.Pos, From = Hero.Pos, SkillId = "rewind", Elem = Element.Void, Value = 1.5f });
            }
            // 물결치는: the supernova rolls out once more.
            if (c.Skill.BaseId == "supernova" && Hero.Has("nova_wave"))
                _blasts.Add(new Blast { AtTick = TickCount + 5, Pos = c.Skill.AtTarget ? c.Target.Pos : Hero.Pos, Radius = c.Radius * 1.5f, Power = P("nova_wave", c.Power * 0.6f), Elem = c.Elem, Slot = c.Slot, Mods = c.Mods, Fx = c.Skill.Id + "_echo" });
            // 천둥을 부르는 팔찌: every second bow shot throws a forking bolt.
            bool king = Hero.Has("my_thunder_king"); // 신화 천둥왕의 팔찌: every shot, half again as strong
            if (basic && Hero.Has("thunder_bracers") && ++_thunderCount >= (king ? 1 : 2))
            {
                _thunderCount = 0;
                PowerShots(c.Target.Pos, null, 4, 4.5f, king ? 1.8f : 1.2f, Element.Shock, "chain_lightning");
            }
            // 신화 폭풍왕의 시위: every shot or skill (twice a second at most) looses a storm arrow that leaps through five.
            if (Time >= _stormReady && Hero.Has("my_storm_quiver"))
            {
                _stormReady = Time + 0.5;
                PowerShots(c.Target.Pos, null, 5, 5f, 1.2f, Element.None, "chain_lightning"); // no element: the marks stay the class's own
            }
        }

        /// <summary>After one blow of a skill landed on <paramref name="e"/> (it may have died).</summary>
        void PowerStrike(Cast c, Enemy e)
        {
            var id = c.Skill.BaseId;
            if ((id == "ember_slash" || id == "forge_strike") && Hero.Has("grave_burst"))
                FireHeroBlast(e.Pos, 2f, e.Alive ? 1f : 2f, Element.Ember, "cinder_echo_burst");
            else if (id == "judgment" && Hero.Has("judges_verdict"))
            {
                var near = new List<Enemy> { e };
                for (int k = 0; k < 4; k++)
                {
                    var t = NearestExcept(e.Pos, 4.5f, near);
                    if (t == null) break;
                    near.Add(t);
                    _blasts.Add(new Blast { AtTick = TickCount + 2 + 2 * k, Pos = t.Pos, Radius = 1.5f, Power = 1.6f, Elem = Element.Shock, Slot = -1, Mods = SkillMods.Neutral, Fx = "thunderstorm_bolt" });
                }
            }
            else if (id == "frost_brand" && Hero.Has("brand_burst"))
                FireHeroBlast(e.Pos, 1.8f, P("brand_burst", 0.5f), Element.Frost, "frost_nova");
            else if (id == "ice_bolt" && Hero.Has("ice_splinter"))
                PowerShots(e.Pos, e, 3, 3f, P("ice_splinter", 0.6f), Element.Frost, "ice_bolt");
            MythicStrike(id, e);
            // 역병을 나르는 자: the forking arrow leaves its mark rotting.
            if (id == "chain_arrow" && e.Alive && Hero.Has("plague_harvest")) Rot(e);
        }

        /// <summary>썩음: 30% of attack a second for three seconds; a rotting kill bursts (<see cref="PowerKill"/>).</summary>
        void Rot(Enemy e)
        {
            e.DotPerTick = Math.Max(e.DotTicks > 0 ? e.DotPerTick : 0f, Hero.Stats.Damage * 0.9f / 30f);
            e.DotTicks = 30;
            _rotUntil[e.Id] = Time + 3.0;
        }

        /// <summary>After a single-target skill's blows (melee or a shot) are done.</summary>
        void PowerSingle(Cast c)
        {
            var id = c.Skill.BaseId;
            if (id == "zeal" && Hero.Has("zeal_arc")) PowerShots(c.Target.Pos, c.Target, 4, 3.5f, P("zeal_arc", 0.8f), Element.Shock, "shock_arc");
            else if (id == "shield_bash" && Hero.Has("bash_ricochet")) PowerShots(c.Target.Pos, c.Target, 3, 3.5f, P("bash_ricochet", 0.8f), Element.Frost, "shield_throw");
            else if (id == "gale_volley" && Hero.Has("volley_pierce"))
            {
                // The arrow goes through: the two behind take the same.
                var hit = new List<Enemy> { c.Target };
                var from = c.Target.Pos;
                for (int k = 0, pierce = Hero.OnRelic("volley_pierce") ? 3 : 2; k < pierce; k++) // 유물: one more behind
                {
                    var next = NearestExcept(from, 2.5f, hit);
                    if (next == null) return;
                    hit.Add(next);
                    Events.Add(new SimEvent { Type = SimEventType.Shot, SourceId = Hero.Id, TargetId = next.Id, From = from, Pos = next.Pos, SkillId = c.Skill.Id, Depth = 1 });
                    var ctx = c.Ctx; ctx.From = from;
                    Strike(c, next, 1f, ctx);
                    from = next.Pos;
                }
            }
        }

        /// <summary>After a delayed blast went off.</summary>
        void PowerBlast(Blast b)
        {
            // 혜성의 관: a cast meteor brings three small ones down on the nearest others (theirs never do).
            if (b.Fx == "meteor" && b.Slot >= 0 && Hero.Has("meteor_shower"))
            {
                var near = new List<Enemy>();
                for (int k = 0; k < 3; k++)
                {
                    var t = NearestExcept(b.Pos, 3.5f, near);
                    if (t == null) break;
                    near.Add(t);
                    _blasts.Add(new Blast { AtTick = TickCount + 4 + 3 * k, Pos = t.Pos, Radius = 1.5f, Power = 1.5f, Elem = Element.Ember, Slot = -1, Mods = SkillMods.Neutral, Fx = "meteor" });
                }
            }
            if (_grounds.Count >= PowerGroundCap) return;
            if (b.Fx == "meteor" && Hero.Has("meteor_scorch")) AddGround(b.Pos, b.Radius, P("meteor_scorch", 0.3f), Element.Ember, 3f, fx: "evo_meteor_burn");
            else if (b.Fx == "arrow_rain_hit" && Hero.Has("rain_rot")) AddGround(b.Pos, 1f, P("rain_rot", 0.25f), Element.Rot, 2f, fx: "viper");
        }

        /// <summary>A death-chain link went off at <paramref name="pos"/>.</summary>
        void PowerChainPop(Vec2 pos, Element mark)
        {
            if (Hero.Has("wick_flame") && _grounds.Count < PowerGroundCap) AddGround(pos, 1.5f, 0.5f, Element.None, 2f, fx: "evo_meteor_burn");
            MythicChainPop(pos);
            // 파편 튀는: two shards fly at the nearest and carry the pop's mark (six a tick at most).
            if (mark == Element.None || !Hero.Has("chain_shards")) return;
            if (TickCount != _shardTick) { _shardTick = TickCount; _shardsThisTick = 0; }
            var hit = new List<Enemy>();
            for (int k = 0; k < 2 && _shardsThisTick < 6; k++)
            {
                Enemy best = null;
                float bd = 4.5f * 4.5f;
                foreach (var e in _enemies)
                {
                    if (!e.Alive || hit.Contains(e)) continue;
                    float d = Vec2.DistSq(e.Pos, pos);
                    if (d > bd || !InSight(pos, e.Pos)) continue;
                    bd = d;
                    best = e;
                }
                if (best == null) return;
                hit.Add(best);
                _shardsThisTick++;
                Events.Add(new SimEvent { Type = SimEventType.Shot, SourceId = Hero.Id, TargetId = best.Id, From = pos, Pos = best.Pos, SkillId = "star_orb", Elem = mark, Depth = 1 });
                var at = best.Pos;
                var splash = InRadius(at, 1f);
                float shard = P("chain_shards", 1f);
                ApplyHit(best, RollHeroDamage(shard, Element.None, SkillMods.Neutral, best), Element.None, false, 0, 0, PowerCtx(pos, "star_orb"));
                if (best.Alive) { best.Mark = mark; best.MarkSlot = -1; }
                foreach (var o in splash) if (o != best) ApplyHit(o, RollHeroDamage(shard, Element.None, SkillMods.Neutral, o), Element.None, false, 0, 0, PowerCtx(at, "star_orb"));
            }
        }

        void PowerKill(Enemy e)
        {
            MythicKill(e);
            if (e.Id == _hawkId)
            {
                _hawkId = 0;
                if (Hero.Has("hawk_mark")) PowerShots(e.Pos, null, 5, 5f, 0.6f, Element.None, "chain_arrow");
            }
            if (Hero.Has("time_eater") && Time >= _timeEaterReady)
            {
                // 시간을 삼킨 허리띠: time stops around the kill (bosses shrug it off).
                _timeEaterReady = Time + 8.0;
                Events.Add(new SimEvent { Type = SimEventType.Cast, SourceId = 0, Pos = e.Pos, From = Hero.Pos, SkillId = "time_stop", Elem = Element.Void, Value = 4f });
                foreach (var o in InRadius(e.Pos, 4f))
                {
                    if (o.Boss) continue;
                    o.FrozenUntil = Math.Max(o.FrozenUntil, Time + 2.0);
                    o.StunUntil = Math.Max(o.StunUntil, Time + 2.0);
                    o.StoredMul = Math.Max(o.StoredMul, 1.5f);
                }
            }
            // 역병을 나르는 자: a rotting kill bursts and passes the rot on.
            if (_rotUntil.TryGetValue(e.Id, out var rotUntil))
            {
                _rotUntil.Remove(e.Id);
                if (Time <= rotUntil && Hero.Has("plague_harvest"))
                {
                    var near = InRadius(e.Pos, 2f);
                    FireHeroBlast(e.Pos, 2f, 1.2f, Element.Rot, "viper_burst");
                    foreach (var o in near) if (o.Alive) Rot(o);
                }
            }
            // 영혼 거두는 허리띠: every third kill lets a soul loose on three.
            if (Hero.Has("soul_harvest") && ++_soulKills >= 3)
            {
                _soulKills = 0;
                PowerShots(e.Pos, null, 3, 6f, 1.2f, Element.Void, "star_bolt", 1.5f);
            }
        }

        /// <summary>A resonance went off on <paramref name="e"/>: note it for the powers that answer (next tick).</summary>
        void PowerResonance(Enemy e, Resonance res, Element elem)
        {
            if (Hero.Derived.Essences.Count == 0) return;
            MythicResonance();
            bool forward = Elements.IsForward(res);
            if ((res == Resonance.Overload && Hero.Has("overload_bells")) || (res == Resonance.Collapse && Hero.Has("void_heart"))
                || (forward && (Hero.Has("resonance_motes") || Hero.Has("res_echo"))))
                _powerRes.Add((e, e.Pos, res, elem));
        }

        void AnswerResonances()
        {
            var due = _powerRes.ToArray();
            _powerRes.Clear();
            foreach (var (e, pos, res, elem) in due)
            {
                // 종지기의 판금: an overload rings the judgment bell.
                if (res == Resonance.Overload && Time >= _bellReady && Hero.Has("overload_bells"))
                {
                    _bellReady = Time + 1.0;
                    FireHeroBlast(pos, 2.5f, 0.9f, Element.Shock, "bell_of_judgment");
                }
                // 공허의 눈: a collapse opens a small black hole that drags and then shuts.
                if (res == Resonance.Collapse && Time >= _voidHeartReady && Hero.Has("void_heart"))
                {
                    _voidHeartReady = Time + 0.5;
                    Events.Add(new SimEvent { Type = SimEventType.Cast, SourceId = 0, Pos = pos, From = Hero.Pos, SkillId = "black_hole", Elem = Element.Void, Value = 2f });
                    PullToward(pos, 2.5f, 0.6f, null);
                    _blasts.Add(new Blast { AtTick = TickCount + 15, Pos = pos, Radius = 2f, Power = 2f, Elem = Element.Void, Slot = -1, Mods = SkillMods.Neutral, Pull = 0.5f, Fx = "black_hole_burst" });
                }
                if (!Elements.IsForward(res)) continue;
                // 돌아오는 불씨: three motes of the resonance's element leap on (five times a second at most).
                if (Time >= _motesReady && Hero.Has("resonance_motes"))
                {
                    _motesReady = Time + 0.2;
                    var skip = e != null && e.Alive ? e : null;
                    PowerShots(pos, skip, 3, 4f, 0.8f, elem, "star_orb");
                }
                // 울려 퍼지는: every sixth resonance (every two seconds at most) rings out around the hero.
                if (Hero.Has("res_echo") && Time >= _resEchoReady && ++_resEchoCount >= 6)
                {
                    _resEchoCount = 0;
                    _resEchoReady = Time + 2.0;
                    FireHeroBlast(Hero.Pos, 3.5f, P("res_echo", 1.5f), elem, BurstFx(elem));
                }
            }
        }

        void PowerHeroHit()
        {
            MythicHeroHit();
            // 침묵의 서약: ten blows taken break the silence.
            if (!Hero.Has("silent_bastion") || ++_silentHits < 10) return;
            _silentHits = 0;
            Hero.Stats.Hp = Math.Min(Hero.Stats.MaxHp, Hero.Stats.Hp + Hero.Stats.MaxHp * 0.05f);
            FireHeroBlast(Hero.Pos, 3f, 2.5f, Element.Shock, "unbroken_vow_burst");
        }

        /// <summary>죽은 왕의 인장: after a 대공명, mark it to ring again a second later.</summary>
        void PowerGrand(Element mark)
        {
            MythicGrand();
            if (!Hero.Has("kings_echo")) return;
            _kingsEchoTick = TickCount + 10;
            _kingsEchoMark = mark;
        }

        void KingsEcho()
        {
            _inGrand = true;
            var hit = Elements.Next(_kingsEchoMark);
            Events.Add(new SimEvent { Type = SimEventType.GrandResonance, SourceId = Hero.Id, Pos = Hero.Pos, Elem = _kingsEchoMark, Value = GrandRadius });
            foreach (var e in InRadius(Hero.Pos, GrandRadius))
            {
                e.Mark = _kingsEchoMark;
                e.MarkSlot = -1;
                ApplyHit(e, RollHeroDamage(2f, hit, SkillMods.Neutral, e), hit, false, 0, 0, HitCtx.None);
            }
            _inGrand = false;
        }

        /// <summary>바람을 걷는 자: whoever comes within two cells is blown a cell back.</summary>
        void GaleWard()
        {
            var near = InRadius(Hero.Pos, 2f);
            if (near.Count == 0) return;
            Events.Add(new SimEvent { Type = SimEventType.Cast, SourceId = 0, Pos = Hero.Pos, From = Hero.Pos, SkillId = "whirling_blades", Elem = Element.Shock, Value = 2f });
            PullToward(Hero.Pos, 2f, -1f, null);
            var ctx = PowerCtx(Hero.Pos, "whirling_blades");
            foreach (var e in near) ApplyHit(e, RollHeroDamage(1.2f, Element.Shock, SkillMods.Neutral, e), Element.Shock, false, 0, 0, ctx);
        }

        /// <summary>매의 눈: the toughest enemy near is marked (+25% damage taken) and pays out arrows when it dies.</summary>
        void HawkMark()
        {
            Enemy best = null;
            foreach (var e in InRadius(Hero.Pos, 7f)) if (best == null || e.Stats.Hp > best.Stats.Hp) best = e;
            if (best == null) return;
            _hawkId = best.Id;
            best.HuntedPct = Time < best.HuntedUntil ? Math.Max(best.HuntedPct, 0.25f) : 0.25f;
            best.HuntedUntil = Math.Max(best.HuntedUntil, Time + 4.0);
            Events.Add(new SimEvent { Type = SimEventType.Cast, SourceId = 0, TargetId = best.Id, Pos = best.Pos, From = Hero.Pos, SkillId = "hunters_mark", Elem = Element.Void, Value = 1f });
        }

        /// <summary>
        /// Up to <paramref name="count"/> shots from <paramref name="from"/> at the nearest enemies other than <paramref name="skip"/>;
        /// with <paramref name="splash"/> each also hits the others that close to where it lands.
        /// </summary>
        void PowerShots(Vec2 from, Enemy skip, int count, float range, float power, Element elem, string shot, float splash = 0f)
        {
            var hit = new List<Enemy>();
            if (skip != null) hit.Add(skip);
            for (int k = 0; k < count; k++)
            {
                var t = NearestExcept(from, range, hit);
                if (t == null) break;
                hit.Add(t);
                Events.Add(new SimEvent { Type = SimEventType.Shot, SourceId = Hero.Id, TargetId = t.Id, From = from, Pos = t.Pos, SkillId = shot, Depth = 1 });
                var at = t.Pos;
                ApplyHit(t, RollHeroDamage(power, elem, SkillMods.Neutral, t), elem, false, 0, 0, PowerCtx(from, shot));
                if (splash > 0f)
                    foreach (var o in InRadius(at, splash))
                        if (o != t) ApplyHit(o, RollHeroDamage(power, elem, SkillMods.Neutral, o), elem, false, 0, 0, PowerCtx(at, shot));
            }
        }
    }
}
