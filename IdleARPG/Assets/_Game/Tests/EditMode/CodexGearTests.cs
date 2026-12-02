using System.Collections.Generic;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// Gap audit P2-18: the codex's 장비 tab. A unique or legendary power lights up when it drops (or is worn or bagged on load),
    /// the record survives save and load, another character's record is adopted, and none of it touches the simulation.
    /// </summary>
    public class CodexGearTests
    {
        static List<EssenceDef> LegendaryPowers()
        {
            var l = new List<EssenceDef>();
            foreach (var e in ItemData.Essences) if (!e.UniqueOnly) l.Add(e);
            return l;
        }

        static Item UniqueOf(string id, string classId)
        {
            var rng = new SimRng(11);
            for (int i = 0; i < 2000; i++)
            {
                var it = ItemGen.Roll(rng, i + 1, 20, Rarity.Unique, null, 0f, classId);
                if (it.UniqueId == id) return it;
            }
            Assert.Fail("never rolled " + id);
            return null;
        }

        [Test]
        public void The_tab_lists_every_unique_and_legendary_power()
        {
            // P2-24 2차 확장: 14 → 25 uniques, 13 → 19 legendary powers.
            Assert.That(ItemData.Uniques.Length, Is.EqualTo(25));
            Assert.That(LegendaryPowers().Count, Is.EqualTo(19));
            foreach (var u in ItemData.Uniques)
            {
                Assert.That(ItemData.Essence(u.EssenceId), Is.Not.Null, u.Id);
                Assert.That(ItemData.Essence(u.EssenceId).UniqueOnly, Is.True, u.Id);
                Assert.That(u.Flavor, Is.Not.Empty, u.Id);
                Assert.That(System.IO.File.Exists(UnityEngine.Application.dataPath + "/_Game/Art/PixelLab/icon/item_unique_" + u.Id + ".png"), Is.True, "icon " + u.Id);
                Assert.That(SimWorld.UniqueDropHint(u), Does.StartWith("통합 레벨 15"));
            }
            foreach (var e in LegendaryPowers())
                Assert.That(SimWorld.PowerDropHint(e), Does.Contain("막 보스"), e.Id);
        }

        [Test]
        public void A_drop_lights_the_codex_and_nothing_else_does()
        {
            var w = new SimWorld(5);
            Assert.That(w.SeenUniques, Is.Empty);
            Assert.That(w.SeenPowers, Is.Empty);
            var it = w.DropItem(Vec2.Zero, Rarity.Legendary);
            Assert.That(w.SeenPowers, Is.EquivalentTo(new[] { it.EssenceId }));
            Assert.That(w.SeenUniques, Is.Empty);

            var seal = UniqueOf("dead_kings_seal", "ashknight");
            Assert.That(w.SeeGear(seal), Is.True);
            Assert.That(w.SeeGear(seal), Is.False, "the second time is nothing new");
            Assert.That(w.SeenUniques, Does.Contain("dead_kings_seal"));
            Assert.That(w.SeenPowers, Does.Contain("kings_echo"));
        }

        [Test]
        public void Owned_pieces_are_back_filled_on_load_and_the_record_survives_save()
        {
            var w = new SimWorld(5);
            w.Bag.Items.Add(UniqueOf("furnace_heart", "ashknight"));
            var worn = ItemGen.Roll(new SimRng(3), 90, 20, Rarity.Legendary, null, 0f, "ashknight");
            w.Hero.Gear.Equip(worn, EquipSpot.Weapon);
            w.AdoptSeenGear(new[] { "judges_vow" }, new[] { "zeal_arc" });
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var data), Is.True);
            Assert.That(data.SeenUniques, Is.EquivalentTo(new[] { "judges_vow" }));

            var b = SimWorld.FromSave(data);
            Assert.That(b.SeenUniques, Is.EquivalentTo(new[] { "judges_vow", "furnace_heart" }), "bagged unique back-filled");
            Assert.That(b.SeenPowers, Does.Contain("zeal_arc"));
            Assert.That(b.SeenPowers, Does.Contain("furnace_trail"));
            Assert.That(b.SeenPowers, Does.Contain(worn.EssenceId), "worn legendary back-filled");

            // An old save has no lists at all.
            data.SeenUniques = null;
            data.SeenPowers = null;
            Assert.That(SimWorld.FromSave(data).SeenUniques, Is.EquivalentTo(new[] { "furnace_heart" }));
        }

        [Test]
        public void Another_characters_record_is_adopted_and_junk_ids_are_dropped()
        {
            var w = new SimWorld(5, "starseer");
            w.AdoptSeenGear(new[] { "gravekeepers_oath", "nope" }, new[] { "ember_echo", "also_nope" });
            Assert.That(w.SeenUniques, Is.EquivalentTo(new[] { "gravekeepers_oath" }));
            Assert.That(w.SeenPowers, Is.EquivalentTo(new[] { "ember_echo" }));
        }

        [Test]
        public void The_drop_hint_matches_the_drop_rules()
        {
            var rng = new SimRng(99);
            for (int i = 0; i < 20000; i++)
                Assert.That(ItemGen.RollRarity(rng, ItemData.UniqueFromLevel - 1, 0f), Is.Not.EqualTo(Rarity.Unique));
            bool unique = false, legendaryBefore = false;
            rng = new SimRng(99);
            for (int i = 0; i < 20000; i++)
            {
                if (ItemGen.RollRarity(rng, ItemData.UniqueFromLevel, 0f) == Rarity.Unique) unique = true;
                if (ItemGen.RollRarity(rng, ItemData.LegendaryFromLevel - 1, 0f) >= Rarity.Legendary) legendaryBefore = true;
            }
            Assert.That(unique, Is.True);
            Assert.That(legendaryBefore, Is.False);
            bool legendary = false;
            for (int i = 0; i < 20000 && !legendary; i++)
                legendary = ItemGen.RollRarity(rng, ItemData.LegendaryFromLevel, 0f) == Rarity.Legendary;
            Assert.That(legendary, Is.True);
        }

        [Test]
        public void Codex_bookkeeping_never_touches_the_simulation()
        {
            var a = new SimWorld(2026);
            var b = new SimWorld(2026);
            for (int i = 0; i < 1500; i++)
            {
                a.Tick();
                b.Tick();
                b.BackfillSeenGear();
                b.AdoptSeenGear(new[] { "stormstring" }, new[] { "storm_forks" });
            }
            Assert.That(b.StateHash(), Is.EqualTo(a.StateHash()));
        }
    }
}
