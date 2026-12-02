using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// 11-25 신화 효과 (docs/design/1125_endgame_gear.md §1): the twelve mythics' own powers, on top of the unique power each
    /// mythic keeps. Hooked from SimWorld.Powers (chain pops, kills, resonances, blows taken, the grand resonance) and from
    /// the damage roll (<see cref="MythicDamageMul"/>, the B bucket) and the damage taken (<see cref="MythicTakenMul"/>).
    /// Two of them reach the party in the 악몽 던전 (영혼을 삼킨 사슬띠, 종지기의 성채). Ids and texts: ItemData.Essences.
    /// Without a mythic worn every hook returns at once and every multiplier is exactly 1 (no rng is drawn here).
    /// </summary>
    public sealed partial class SimWorld
    {
        double _decreeUntil, _tideUntil, _soulFeastUntil, _firstFlameReady, _bastionReady, _graveReady, _stormReady;
        int _tideStacks;

        void ResetMythicState()
        {
            _decreeUntil = _tideUntil = _soulFeastUntil = _firstFlameReady = _bastionReady = _graveReady = _stormReady = 0;
            _tideStacks = 0;
        }

        // Measured with PowerMeasureTests.MeasureMythic (Lv30 rares, act III; docs/design/1125_endgame_gear.md §1 표).
        public const float DecreeDamage = 0.40f, TidePerStack = 0.02f, SoulFeastDamage = 0.15f;
        public const int TideMax = 15;
        public const double DecreeSeconds = 8.0, TideSeconds = 5.0, SoulFeastSeconds = 4.0;

        /// <summary>The 신화 damage multiplier on every hero blow (죽은 왕의 칙령, 영원히 돌아오는 불씨, 영혼을 삼킨 사슬띠).</summary>
        float MythicDamageMul()
        {
            if (Time >= _decreeUntil && Time >= _tideUntil && Time >= _soulFeastUntil) return 1f;
            float m = 1f;
            if (Time < _decreeUntil) m *= 1f + DecreeDamage;
            if (Time < _tideUntil && _tideStacks > 0) m *= 1f + TidePerStack * _tideStacks;
            if (Time < _soulFeastUntil) m *= 1f + SoulFeastDamage;
            return m;
        }

        /// <summary>The 신화 share of damage taken: 대용광로 while whirling, the 성채 on its wearer, and on the 성채's party.</summary>
        float MythicTakenMul()
        {
            float m = 1f;
            if (Whirling && Hero.Has("my_forge_core")) m *= 0.8f;
            if (Hero.Has("my_bell_bastion")) m *= 0.85f;
            else if (_run != null)
                foreach (var pm in _run.Members)
                    if (pm.World != this && !pm.Down && pm.Hero.Has("my_bell_bastion")) { m *= 0.9f; break; }
            return m;
        }

        /// <summary>Once a tick: the 대용광로's pulse while whirling, the tide going out after five quiet seconds.</summary>
        void TickMythic()
        {
            if (_tideStacks > 0 && Time >= _tideUntil) _tideStacks = 0;
            if (Whirling && TickCount % 5 == 1 && Hero.Has("my_forge_core"))
            {
                if (InRadius(Hero.Pos, 2.5f).Count > 0) FireHeroBlast(Hero.Pos, 2.5f, 0.8f, Element.Ember, "cinder_echo_burst");
            }
        }

        /// <summary>꺼지지 않는 첫 등불: a chain pop sends two flames on (five times a second at most), marking with ember.</summary>
        void MythicChainPop(Vec2 pos)
        {
            if (Time < _firstFlameReady || !Hero.Has("my_first_flame")) return;
            _firstFlameReady = Time + 0.15;
            var hit = new List<Enemy>();
            for (int k = 0; k < 3; k++)
            {
                var t = NearestExcept(pos, 5f, hit);
                if (t == null) break;
                hit.Add(t);
                Events.Add(new SimEvent { Type = SimEventType.Shot, SourceId = Hero.Id, TargetId = t.Id, From = pos, Pos = t.Pos, SkillId = "star_orb", Elem = Element.Ember, Depth = 1 });
                ApplyHit(t, RollHeroDamage(2f, Element.None, SkillMods.Neutral, t), Element.None, false, 0, 0, PowerCtx(pos, "star_orb"));
                if (t.Alive && t.Mark == Element.None) { t.Mark = Element.Ember; t.MarkSlot = -1; }
            }
        }

        /// <summary>죽은 왕의 칙령: a 대공명 opens six seconds of +30% damage.</summary>
        void MythicGrand()
        {
            if (Hero.Has("my_kings_decree")) _decreeUntil = Time + DecreeSeconds;
        }

        /// <summary>영원히 돌아오는 불씨: every resonance adds an ember (up to 15), each +2% damage, gone after five quiet seconds.</summary>
        void MythicResonance()
        {
            if (!Hero.Has("my_ember_tide")) return;
            _tideStacks = Math.Min(TideMax, _tideStacks + 1);
            _tideUntil = Time + TideSeconds;
        }

        /// <summary>영혼을 삼킨 사슬띠: a kill gives four seconds of +15% damage — to the whole party in the 악몽 던전.</summary>
        void MythicKill(Enemy e)
        {
            if (e.Mark != Element.None) MythicChainPop(e.Pos); // 첫 등불: a marked kill sends the flames too
            // 묘지기의 마지막 맹세: a kill (three times a second at most) bursts graves under the three nearest.
            if (Time >= _graveReady && Hero.Has("my_grave_legion"))
            {
                _graveReady = Time + 0.3;
                var near = new List<Enemy>();
                for (int k = 0; k < 3; k++)
                {
                    var t = NearestExcept(e.Pos, 4f, near);
                    if (t == null) break;
                    near.Add(t);
                    _blasts.Add(new Blast { AtTick = TickCount + 2 + 2 * k, Pos = t.Pos, Radius = 2f, Power = 1.5f, Elem = Element.Ember, Slot = -1, Mods = SkillMods.Neutral, Fx = "cinder_echo_burst" });
                }
            }
            if (!Hero.Has("my_soul_feast")) return;
            double until = Time + SoulFeastSeconds;
            _soulFeastUntil = until;
            if (_run != null) foreach (var pm in _run.Members) pm.World._soulFeastUntil = Math.Max(pm.World._soulFeastUntil, until);
        }

        /// <summary>종지기의 성채: a blow taken rings back (once a second, 2.5 cells, 150% shock).</summary>
        void MythicHeroHit()
        {
            if (Time < _bastionReady || !Hero.Has("my_bell_bastion")) return;
            _bastionReady = Time + 1.0;
            FireHeroBlast(Hero.Pos, 2.5f, 1.5f, Element.Shock, "bell_of_judgment");
        }

        /// <summary>After one blow of a skill: 최후 심판자의 맹세 brands what judgment hits.</summary>
        void MythicStrike(string skill, Enemy e)
        {
            if (skill == "judgment" && e.Alive && Hero.Has("my_last_judgment"))
            {
                e.HuntedPct = Time < e.HuntedUntil ? Math.Max(e.HuntedPct, 0.2f) : 0.2f;
                e.HuntedUntil = Math.Max(e.HuntedUntil, Time + 4.0);
            }
        }

        /// <summary>떨어진 첫 별의 지팡이: four small stars come down with each star, on the nearest others.</summary>
        void MythicStarStorm(Vec2 at)
        {
            var near = new List<Enemy>();
            for (int k = 0; k < 4; k++)
            {
                var t = NearestExcept(at, 4f, near);
                if (t == null) break;
                near.Add(t);
                _blasts.Add(new Blast { AtTick = TickCount + 8 + 2 * k, Pos = t.Pos, Radius = 1.5f, Power = 1.2f, Elem = Element.Ember, Slot = -1, Mods = SkillMods.Neutral, Fx = "meteor" });
            }
        }

        /// <summary>The trophy hall keeps the first of each mythic.</summary>
        void NoteMythicTrophy(Item it)
        {
            if (it == null || it.Rarity != Rarity.Mythic || string.IsNullOrEmpty(it.MythicId)) return;
            AddTrophy(TrophyKind.Mythic, it.MythicId, it.Name, it.BaseId, it.MythicId, (int)Rarity.Mythic);
        }
    }
}
