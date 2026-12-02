using System;
using System.Collections.Generic;
using System.Text;
using Lanternkeeper.Sim;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// P2-24 A/B (docs/design/1124_uniques_legendaries.md "효과 크기"): the same seed with the power on the belt and without,
    /// Lv30 in rares in act III, enemy life ×1 and ×3. Prints the change in the hero's total damage (Hit events) and kills.
    /// Explicit: a measuring tool, not a check.
    /// </summary>
    public class PowerMeasureTests
    {
        const int Seeds = 8, Ticks = 6000;

        static readonly object[] Cases =
        {
            // new (P2-24)
            new object[] { "fault_rend", "ashknight", 1 }, new object[] { "void_vortex", "ashknight", 0 },
            new object[] { "frost_censer", "oathknight", 2 }, new object[] { "overload_bells", "oathknight", 2 }, new object[] { "aura_smite", "oathknight", 0 },
            new object[] { "plague_harvest", "windhunter", 0 }, new object[] { "thunder_bracers", "windhunter", 0 }, new object[] { "tempest_eye", "windhunter", 0 },
            new object[] { "void_heart", "starseer", 0 }, new object[] { "void_heart", "starseer", 3 }, new object[] { "meteor_shower", "starseer", 0 }, new object[] { "nova_wave", "starseer", 5 },
            new object[] { "resonance_motes", "ashknight", 1 }, new object[] { "last_prayer", "ashknight", 1 }, new object[] { "soul_harvest", "ashknight", 1 },
            new object[] { "chain_shards", "ashknight", 1 }, new object[] { "res_echo", "ashknight", 1 }, new object[] { "cast_echo", "ashknight", 1 },
            new object[] { "resonance_motes", "oathknight", 2 }, new object[] { "last_prayer", "windhunter", 0 }, new object[] { "soul_harvest", "starseer", 0 },
            new object[] { "chain_shards", "starseer", 0 }, new object[] { "res_echo", "oathknight", 2 }, new object[] { "cast_echo", "starseer", 0 },
            // references (11-24 first pass)
            new object[] { "furnace_trail", "ashknight", 0 }, new object[] { "grave_burst", "ashknight", 1 }, new object[] { "whirl_finale", "ashknight", 0 },
            new object[] { "judges_verdict", "oathknight", 0 }, new object[] { "hawk_mark", "windhunter", 0 }, new object[] { "star_fall", "starseer", 0 },
            new object[] { "meteor_scorch", "starseer", 0 },
        };

        [Explicit, TestCaseSource(nameof(Cases))]
        public void Measure(string essence, string cls, int preset)
        {
            var sb = new StringBuilder();
            foreach (int hpMul in new[] { 1, 3 })
            {
                double offDmg = 0, onDmg = 0;
                int offKills = 0, onKills = 0;
                for (int s = 0; s < Seeds; s++)
                {
                    Run(cls, preset, null, 100 + s, hpMul, out var d0, out var k0);
                    Run(cls, preset, essence, 100 + s, hpMul, out var d1, out var k1);
                    offDmg += d0; onDmg += d1; offKills += k0; onKills += k1;
                }
                sb.AppendFormat("POWER {0} {1} p{2} hp×{3}: damage {4:+0.0;-0.0}% kills {5:+0.0;-0.0}%  ", essence, cls, preset, hpMul,
                    (onDmg / offDmg - 1) * 100, (onKills / (double)Math.Max(1, offKills) - 1) * 100);
            }
            UnityEngine.Debug.Log(sb.ToString());
            TestContext.WriteLine(sb.ToString());
        }

        /// <summary>11-25 신화 효과 A/B: its unique's power on the belt both times, the mythic's own power added in the second run.</summary>
        static readonly object[] MythicCases =
        {
            new object[] { "first_lantern", "ashknight", 1 }, new object[] { "kings_decree", "ashknight", 1 }, new object[] { "ember_tide", "ashknight", 1 },
            new object[] { "soul_chain", "ashknight", 1 }, new object[] { "grave_legion", "ashknight", 1 }, new object[] { "forge_core", "ashknight", 0 },
            new object[] { "last_judgment", "oathknight", 0 }, new object[] { "bell_bastion", "oathknight", 2 },
            new object[] { "storm_quiver", "windhunter", 0 }, new object[] { "thunder_king", "windhunter", 0 },
            new object[] { "first_star", "starseer", 0 }, new object[] { "star_mantle", "starseer", 0 },
        };

        [Explicit, TestCaseSource(nameof(MythicCases))]
        public void MeasureMythic(string mythic, string cls, int preset)
        {
            var m = ItemData.Mythic(mythic);
            var sb = new StringBuilder();
            foreach (int hpMul in new[] { 1, 3 })
            {
                double none = 0, unique = 0, both = 0;
                for (int s = 0; s < Seeds; s++)
                {
                    Run(cls, preset, null, 100 + s, hpMul, out var d0, out _);
                    Run(cls, preset, m.EssenceId, 100 + s, hpMul, out var d1, out _);
                    Run(cls, preset, m.EssenceId, 100 + s, hpMul, out var d2, out _, m.MythicEssenceId);
                    none += d0; unique += d1; both += d2;
                }
                sb.AppendFormat("MYTHIC {0} {1} p{2} hp×{3}: unique power {4:+0.0;-0.0}% · mythic power on top {5:+0.0;-0.0}%  ", mythic, cls, preset, hpMul,
                    (unique / none - 1) * 100, (both / unique - 1) * 100);
            }
            UnityEngine.Debug.Log(sb.ToString());
            TestContext.WriteLine(sb.ToString());
        }

        /// <summary>11-25 유물 A/B: the same legendary power on a legendary belt and on a relic belt (×1.5 in combat).</summary>
        [Explicit, TestCaseSource(nameof(Cases))]
        public void MeasureRelic(string essence, string cls, int preset)
        {
            if (ItemData.Essence(essence).UniqueOnly) Assert.Ignore("a unique's power never rolls on a relic");
            double none = 0, leg = 0, relic = 0;
            for (int s = 0; s < Seeds; s++)
            {
                Run(cls, preset, null, 100 + s, 1, out var d0, out _);
                Run(cls, preset, essence, 100 + s, 1, out var d1, out _);
                Run(cls, preset, essence, 100 + s, 1, out var d2, out _, relic: true);
                none += d0; leg += d1; relic += d2;
            }
            var line = string.Format("RELIC {0} {1} p{2}: legendary {3:+0.0;-0.0}% · relic {4:+0.0;-0.0}%", essence, cls, preset, (leg / none - 1) * 100, (relic / none - 1) * 100);
            UnityEngine.Debug.Log(line);
            TestContext.WriteLine(line);
        }

        /// <summary>P2-25 affix A/B: every line at its Lv30 max roll (T4) on the class it is tagged for (else 잿불기사 and 별점술사).</summary>
        static IEnumerable<object[]> AffixCases()
        {
            foreach (var def in ItemData.Affixes)
            {
                if (def.Stat == Stat.XpPct || def.Stat == Stat.MagicFindPct || def.Stat == Stat.MoveSpeedPct) continue; // not combat
                var classes = def.Classes ?? new[] { "ashknight", "starseer" };
                foreach (var cls in classes) yield return new object[] { def.Stat, cls, 0 };
                // stun / freeze builds: 서약기사 방패 강타 (p2), 별점술사 서리 (p1)
                if (def.Stat == Stat.ControlDamagePct) { yield return new object[] { def.Stat, "oathknight", 2 }; yield return new object[] { def.Stat, "starseer", 1 }; }
            }
            // the strongest old lines on the stun / freeze builds, for the same comparison
            foreach (var s in new[] { Stat.DamagePct, Stat.FlatDamage, Stat.CritDamagePct })
            {
                yield return new object[] { s, "oathknight", 2 };
                yield return new object[] { s, "starseer", 1 };
            }
        }

        [Explicit, TestCaseSource(nameof(AffixCases))]
        public void MeasureAffix(Stat stat, string cls, int preset)
        {
            var def = ItemData.Affix(stat);
            float value = stat == Stat.ProjectileCount ? 1f : def.Max * ItemData.TierScale[ItemData.MaxTier(30) - 1];
            var sb = new StringBuilder();
            foreach (int hpMul in new[] { 1, 3 })
            {
                double d0 = 0, d1 = 0, t0 = 0, t1 = 0;
                int k0 = 0, k1 = 0, x0 = 0, x1 = 0;
                for (int s = 0; s < Seeds; s++)
                {
                    RunAffix(cls, preset, null, 0f, 100 + s, hpMul, out var da, out var ka, out var ta, out var xa);
                    RunAffix(cls, preset, stat, value, 100 + s, hpMul, out var db, out var kb, out var tb, out var xb);
                    d0 += da; d1 += db; k0 += ka; k1 += kb; t0 += ta; t1 += tb; x0 += xa; x1 += xb;
                }
                sb.AppendFormat("AFFIX {0} {1} p{9} +{2:0.#} ×{3}: damage {4:+0.0;-0.0}% kills {5:+0.0;-0.0}% taken {6:+0.0;-0.0}% deaths {7}->{8}  ",
                    stat, cls, value, hpMul, (d1 / d0 - 1) * 100, (k1 / (double)Math.Max(1, k0) - 1) * 100, (t1 / Math.Max(1e-6, t0) - 1) * 100, x0, x1, preset);
            }
            UnityEngine.Debug.Log(sb.ToString());
            TestContext.WriteLine(sb.ToString());
        }

        static void RunAffix(string cls, int preset, Stat? stat, float value, int seed, int hpMul, out double damage, out int kills, out double taken, out int deaths)
        {
            var w = new SimWorld(seed, cls);
            w.Hero.Level = 30;
            w.AutoEquip = false;
            var rng = new SimRng((ulong)(99 + seed));
            int uid = 1000;
            foreach (Slot slot in Enum.GetValues(typeof(Slot)))
                foreach (var spot in Equipment.SpotsFor(slot))
                {
                    var it = ItemGen.Roll(rng, uid++, 30, Rarity.Rare, slot, 0f, cls);
                    it.ReqLevel = 1;
                    w.Hero.Gear.Equip(it, spot);
                }
            if (stat != null) w.Hero.Gear[EquipSpot.Belt].Affixes.Add(new AffixRoll { Stat = stat.Value, Value = value, Tier = 4 });
            w.SetPreset(preset);
            w.GoToFloor(SimWorld.ActLength * 2 + 2);
            HeroStats.Recompute(w.Hero);
            w.Hero.Stats.Hp = w.Hero.Stats.MaxHp;
            var scaled = new HashSet<int>();
            damage = taken = 0;
            int startKills = w.Kills, startDeaths = w.Deaths;
            for (int t = 0; t < Ticks; t++)
            {
                foreach (var e in w.Enemies)
                    if (scaled.Add(e.Id)) { e.Stats.MaxHp *= hpMul; e.Stats.Hp *= hpMul; e.Stats.Damage *= hpMul; }
                w.Tick();
                foreach (var ev in w.Events)
                    if (ev.Type == SimEventType.Hit)
                    {
                        if (ev.SourceId == w.Hero.Id) damage += ev.Value;
                        else if (ev.TargetId == w.Hero.Id) taken += ev.Value;
                    }
            }
            kills = w.Kills - startKills;
            deaths = w.Deaths - startDeaths;
        }

        /// <summary>A fresh hero of each class left alone for 20 hours (three seeds): level, kills, uniques and legendaries found.</summary>
        [Explicit, Test, Timeout(3600000)]
        public void Progress_20h()
        {
            var sb = new StringBuilder();
            foreach (int seed in new[] { 7, 8, 9 })
            foreach (var cls in SkillBook.PlayableClasses)
            {
                var w = new SimWorld(seed, cls);
                int uniques = 0, legendaries = 0;
                for (int t = 0; t < 20 * 36000; t++)
                {
                    w.Tick();
                    foreach (var ev in w.Events)
                        if (ev.Type == SimEventType.Drop && ev.Item != null)
                        {
                            if (ev.Item.Rarity == Rarity.Unique) uniques++;
                            else if (ev.Item.Rarity == Rarity.Legendary) legendaries++;
                        }
                }
                sb.AppendFormat("PROGRESS s{6} {0}: Lv{1} kills {2} uniques {3} legendaries {4} hash {5}  ", cls, w.Hero.Level, w.Kills, uniques, legendaries, w.StateHash(), seed);
            }
            UnityEngine.Debug.Log(sb.ToString());
            TestContext.WriteLine(sb.ToString());
        }

        /// <summary>
        /// 11-25 돌아갈 마을, explicit measuring tool (docs/design/1125_town.md §7-4): 20 hours per class and seed as Progress_20h, with the time spent in the town and
        /// the visits by reason, so a slower curve can be told from the stays.
        /// </summary>
        [Explicit, Test, Timeout(3600000)]
        public void Town_time_over_20h()
        {
            var sb = new StringBuilder();
            foreach (int seed in new[] { 7, 8, 9 })
            foreach (var cls in SkillBook.PlayableClasses)
            {
                var w = new SimWorld(seed, cls);
                int inTown = 0, boss = 0, death = 0;
                bool was = false;
                for (int t = 0; t < 20 * 36000; t++)
                {
                    w.Tick();
                    if (w.InTown) inTown++;
                    if (w.InTown && !was) { if (w.TownReason == TownReason.ActBoss) boss++; else death++; }
                    was = w.InTown;
                }
                sb.AppendFormat("TOWN s{0} {1}: Lv{2} visits {3} (boss {4}, death {5}) town {6:0.0}% ", seed, cls, w.Hero.Level, w.TownVisits, boss, death, 100.0 * inTown / (20 * 36000));
            }
            UnityEngine.Debug.Log(sb.ToString());
            TestContext.WriteLine(sb.ToString());
        }

        static void Run(string cls, int preset, string essence, int seed, int hpMul, out double damage, out int kills, string mythic = null, bool relic = false)
        {
            var w = new SimWorld(seed, cls);
            w.Hero.Level = 30;
            w.AutoEquip = false;
            var rng = new SimRng((ulong)(99 + seed));
            int uid = 1000;
            foreach (Slot slot in Enum.GetValues(typeof(Slot)))
                foreach (var spot in Equipment.SpotsFor(slot))
                {
                    var it = ItemGen.Roll(rng, uid++, 30, Rarity.Rare, slot, 0f, cls);
                    it.ReqLevel = 1;
                    w.Hero.Gear.Equip(it, spot);
                }
            if (essence != null) w.Hero.Gear.Spots[(int)EquipSpot.Belt].EssenceId = essence;
            if (mythic != null) w.Hero.Gear.Spots[(int)EquipSpot.Belt].MythicEssenceId = mythic;
            if (relic) w.Hero.Gear.Spots[(int)EquipSpot.Belt].Rarity = Rarity.Relic;
            if (mythic != null || relic) HeroStats.Recompute(w.Hero);
            w.SetPreset(preset);
            w.Hero.Stats.Hp = w.Hero.Stats.MaxHp;
            w.GoToFloor(SimWorld.ActLength * 2 + 2);
            var scaled = new HashSet<int>();
            damage = 0;
            int startKills = w.Kills;
            for (int t = 0; t < Ticks; t++)
            {
                if (hpMul != 1)
                    foreach (var e in w.Enemies)
                        if (scaled.Add(e.Id)) { e.Stats.MaxHp *= hpMul; e.Stats.Hp *= hpMul; }
                w.Tick();
                foreach (var ev in w.Events) if (ev.Type == SimEventType.Hit && ev.SourceId == w.Hero.Id) damage += ev.Value;
            }
            kills = w.Kills - startKills;
        }
    }
}
