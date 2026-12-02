using System;
using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>11-24 P2-25: the affix pool grows from 22 to 40 lines, tagged by class; old saves read the same.</summary>
    public class AffixPoolTests
    {
        static readonly Stat[] Added =
        {
            Stat.EliteDamagePct, Stat.CloseDamagePct, Stat.FarDamagePct, Stat.ExecuteDamagePct, Stat.MarkedDamagePct, Stat.ControlDamagePct,
            Stat.ChainDamagePct, Stat.DotDamagePct, Stat.GaugePct, Stat.GrandDamagePct, Stat.BasicDamagePct,
            Stat.LifeOnKillPct, Stat.LeechPct, Stat.ThornsPct, Stat.DodgePct, Stat.LowLifeReductionPct, Stat.MaxHpPct, Stat.KillSpeedPct,
        };

        [Test]
        public void Pool_has_forty_lines_one_per_stat_each_with_words()
        {
            Assert.That(ItemData.Affixes.Length, Is.EqualTo(40));
            var stats = (Stat[])Enum.GetValues(typeof(Stat));
            Assert.That(stats.Length, Is.EqualTo(40));
            foreach (var s in stats)
            {
                Assert.That(ItemData.Affixes.Count(a => a.Stat == s), Is.EqualTo(1), s.ToString());
                var def = ItemData.Affix(s);
                Assert.That(def.Slots.Length, Is.GreaterThan(0), s.ToString());
                Assert.That(def.Label, Does.Contain("{0}"), s.ToString());
                Assert.That(GameText.Stat(s), Is.Not.Empty, s.ToString());
            }
            Assert.That(ItemData.Affixes.Select(a => a.Adjective).Distinct().Count(), Is.EqualTo(40), "magic names stay distinct");
        }

        /// <summary>A save stores a line's stat as its number: the first 22 keep theirs, the new ones come after.</summary>
        [Test]
        public void Saved_stat_numbers_keep_their_meaning()
        {
            var old = new[]
            {
                Stat.FlatDamage, Stat.DamagePct, Stat.AttackSpeedPct, Stat.MaxHp, Stat.DamageReductionPct, Stat.CritChancePct, Stat.CritDamagePct, Stat.MoveSpeedPct,
                Stat.EmberPct, Stat.FrostPct, Stat.ShockPct, Stat.ResonancePct, Stat.ChainRadiusPct, Stat.RegenPct, Stat.XpPct, Stat.MagicFindPct,
                Stat.AreaPct, Stat.ProjectileCount, Stat.RangePct, Stat.CooldownPct, Stat.RotPct, Stat.VoidPct,
            };
            for (int i = 0; i < old.Length; i++) Assert.That((int)old[i], Is.EqualTo(i), old[i].ToString());
            for (int i = 0; i < Added.Length; i++) Assert.That((int)Added[i], Is.EqualTo(22 + i), Added[i].ToString());

            // An item line as an old save wrote it (JsonUtility writes the enum as its number).
            var it = UnityEngine.JsonUtility.FromJson<Item>(
                "{\"Uid\":7,\"BaseId\":\"bone_ring\",\"Rarity\":2,\"Ilvl\":20,\"ReqLevel\":1,\"Name\":\"x\"," +
                "\"Implicit\":{\"Stat\":5,\"Value\":2.0,\"Tier\":0},\"Affixes\":[{\"Stat\":0,\"Value\":4.0,\"Tier\":3},{\"Stat\":13,\"Value\":0.5,\"Tier\":3},{\"Stat\":21,\"Value\":9.0,\"Tier\":3}]}");
            Assert.That(it.Implicit.Stat, Is.EqualTo(Stat.CritChancePct));
            Assert.That(it.Affixes.Select(a => a.Stat), Is.EqualTo(new[] { Stat.FlatDamage, Stat.RegenPct, Stat.VoidPct }));
        }

        [Test]
        public void Old_and_new_lines_survive_a_save_round_trip()
        {
            var w = new SimWorld(5);
            var ring = new Item { Uid = 900, BaseId = "bone_ring", Rarity = Rarity.Rare, Ilvl = 10, ReqLevel = 1, Name = "test" };
            ring.Implicit = new AffixRoll { Stat = Stat.CritChancePct, Value = 2f };
            ring.Affixes.Add(new AffixRoll { Stat = Stat.DamagePct, Value = 6f, Tier = 2 });
            ring.Affixes.Add(new AffixRoll { Stat = Stat.VoidPct, Value = 7f, Tier = 2 });
            ring.Affixes.Add(new AffixRoll { Stat = Stat.EliteDamagePct, Value = 11f, Tier = 2 });
            ring.Affixes.Add(new AffixRoll { Stat = Stat.KillSpeedPct, Value = 5f, Tier = 2, Greater = true });
            w.Hero.Gear.Equip(ring, EquipSpot.Ring1);
            HeroStats.Recompute(w.Hero);
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            var h = SimWorld.FromSave(d).Hero;
            var back = h.Gear[EquipSpot.Ring1];
            Assert.That(back.Affixes.Select(a => a.Stat), Is.EqualTo(new[] { Stat.DamagePct, Stat.VoidPct, Stat.EliteDamagePct, Stat.KillSpeedPct }));
            Assert.That(back.Affixes.Select(a => a.Value), Is.EqualTo(new[] { 6f, 7f, 11f, 5f }));
            Assert.That(back.Affixes[3].Greater, Is.True);
            Assert.That(h.Derived.EliteDamagePct, Is.EqualTo(0.11f).Within(1e-4f));
            Assert.That(h.Derived.KillSpeedPct, Is.EqualTo(0.05f).Within(1e-4f));
        }

        /// <summary>
        /// Smart drops: a line tagged for the class comes up (per line) about three times as often as one tagged only for
        /// other classes (weights 3 : 1).
        /// </summary>
        [Test]
        public void Drops_favour_lines_tagged_for_the_class()
        {
            foreach (var cls in SkillBook.PlayableClasses)
            {
                var rng = new SimRng(77);
                int mine = 0, others = 0;
                for (int i = 0; i < 1500; i++)
                    foreach (var a in ItemGen.Roll(rng, i, 30, Rarity.Rare, null, 0f, cls).Affixes)
                    {
                        var def = ItemData.Affix(a.Stat);
                        if (def.Classes == null) continue;
                        if (def.Fits(cls)) mine++; else others++;
                    }
                int mineLines = ItemData.Affixes.Count(d => d.Classes != null && d.Fits(cls));
                int otherLines = ItemData.Affixes.Count(d => d.Classes != null && !d.Fits(cls));
                double perMine = mine / (double)mineLines, perOther = others / (double)otherLines;
                Assert.That(perMine, Is.GreaterThan(perOther * 2), cls + ": per own line " + perMine + " vs per other line " + perOther);
                Assert.That(others, Is.GreaterThan(0), cls + ": other classes' lines stay possible, just rarer");
            }
        }

        [Test]
        public void No_class_rolls_every_line_alike()
        {
            foreach (var def in ItemData.Affixes) Assert.That(ItemGen.AffixWeight(def, null, ItemGen.ClassElements(null)), Is.EqualTo(1));
        }

        [Test]
        public void Tagged_lines_count_for_the_class_fit_filter()
        {
            Assert.That(LootFilter.FitsClass(Stat.CloseDamagePct, "ashknight"), Is.True);
            Assert.That(LootFilter.FitsClass(Stat.CloseDamagePct, "starseer"), Is.False);
            Assert.That(LootFilter.FitsClass(Stat.FarDamagePct, "windhunter"), Is.True);
            Assert.That(LootFilter.FitsClass(Stat.EliteDamagePct, "windhunter"), Is.False, "untagged lines are not a class's axis");
        }

        /// <summary>The class that shows a line best (its tag's first class, else 잿불기사).</summary>
        static string ClassFor(Stat s)
        {
            switch (s)
            {
                case Stat.ControlDamagePct: return "starseer"; // frost freezes
                case Stat.DotDamagePct: return "starseer"; // ember burns
                default:
                    var def = ItemData.Affix(s);
                    return def.Classes != null ? def.Classes[0] : "ashknight";
            }
        }

        /// <summary>
        /// No dead stats: a big amount of each new line on the belt changes the fight (the same seed passes through
        /// other states: life, positions, enemies' life). Lv30 rares in act III against packs hitting 3× as hard,
        /// 돌격 at 30% life, gauge nearly full.
        /// </summary>
        [Test]
        public void Every_new_line_changes_the_fight([ValueSource(nameof(Added))] Stat stat)
        {
            string cls = ClassFor(stat);
            int preset = stat == Stat.ControlDamagePct ? 1 : 0; // 별점술사 서리 배치
            Assert.That(Fight(cls, preset, stat), Is.Not.EqualTo(Fight(cls, preset, null)), stat + " left the run unchanged");
        }

        static ulong Fight(string cls, int preset, Stat? stat)
        {
            var w = new SimWorld(31, cls) { AutoEquip = false, Stance = Stance.Charge };
            w.Hero.Level = 30;
            var rng = new SimRng(131);
            int uid = 1000;
            foreach (Slot slot in Enum.GetValues(typeof(Slot)))
                foreach (var spot in Equipment.SpotsFor(slot))
                {
                    var it = ItemGen.Roll(rng, uid++, 30, Rarity.Rare, slot, 0f, cls);
                    it.ReqLevel = 1;
                    w.Hero.Gear.Equip(it, spot);
                }
            if (stat != null) w.Hero.Gear[EquipSpot.Belt].Affixes.Add(new AffixRoll { Stat = stat.Value, Value = 100f, Tier = 4 });
            w.SetPreset(preset);
            w.GoToFloor(SimWorld.ActLength * 2 + 2);
            HeroStats.Recompute(w.Hero);
            w.Hero.Stats.Hp = w.Hero.Stats.MaxHp * 0.3f;
            w.Hero.Gauge = SimWorld.GaugeMax - 0.5f; // the first resonance sets off a 대공명
            ulong trace = 0; // every tick's state, not just the last (life healed early can be back to full by the end)
            var scaled = new System.Collections.Generic.HashSet<int>();
            for (int t = 0; t < 1500; t++)
            {
                // Act III is easy for Lv30 rares: harder-hitting packs make the defensive lines matter.
                foreach (var e in w.Enemies)
                    if (scaled.Add(e.Id)) e.Stats.Damage *= 3f;
                w.Tick();
                trace = trace * 1099511628211UL ^ w.StateHash();
            }
            return trace;
        }
    }
}
