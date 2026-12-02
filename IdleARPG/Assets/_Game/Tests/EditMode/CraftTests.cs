using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>GDD §9 재굴림 and 안정도.</summary>
    public class CraftTests
    {
        static SimWorld Rich()
        {
            var w = new SimWorld(51) { HeroBrainEnabled = false, EnemyBrainEnabled = false };
            w.CampUnlocked = true;
            w.Bag.AshShards = 100000;
            var sword = new Item { Uid = 6000, BaseId = "rusted_greatsword", Rarity = Rarity.Rare, Ilvl = 20, ReqLevel = 1, Name = "test sword" };
            sword.Affixes.Add(new AffixRoll { Stat = Stat.FlatDamage, Value = 30f, Tier = 1 });
            sword.Affixes.Add(new AffixRoll { Stat = Stat.CritChancePct, Value = 3f, Tier = 1 });
            w.Hero.Gear.Equip(sword, EquipSpot.Weapon);
            HeroStats.Recompute(w.Hero);
            return w;
        }

        [Test]
        public void Reroll_spends_stability_and_ash_and_keeps_the_other_line()
        {
            var w = Rich();
            var item = w.Hero.Gear[EquipSpot.Weapon];
            int ash = w.Bag.AshShards;
            Assert.That(w.Reroll(EquipSpot.Weapon, 1), Is.True);
            Assert.That(item.StabilityLeft, Is.EqualTo(20 - SimWorld.RerollStability));
            Assert.That(w.Bag.AshShards, Is.EqualTo(ash - SimWorld.RerollCost(0).ash));
            Assert.That(item.Affixes[0].Stat, Is.EqualTo(Stat.FlatDamage), "the other line stays");
            Assert.That(item.Affixes[1].Stat, Is.Not.EqualTo(Stat.FlatDamage), "no duplicate stat");
        }

        [Test]
        public void Once_a_line_is_picked_only_that_line_rerolls()
        {
            var w = Rich();
            Assert.That(w.Reroll(EquipSpot.Weapon, 1), Is.True);
            Assert.That(w.Reroll(EquipSpot.Weapon, 0), Is.False);
            Assert.That(w.Reroll(EquipSpot.Weapon, 1), Is.True);
        }

        [Test]
        public void An_empty_budget_stops_crafting_but_the_item_stays()
        {
            var w = Rich();
            int n = 0;
            while (w.Reroll(EquipSpot.Weapon, 1)) n++;
            Assert.That(n, Is.EqualTo(20 / SimWorld.RerollStability));
            Assert.That(w.Hero.Gear[EquipSpot.Weapon], Is.Not.Null);
            Assert.That(w.Hero.Gear[EquipSpot.Weapon].StabilityLeft, Is.EqualTo(0));
        }

        [Test]
        public void Gamble_buys_an_item_of_the_chosen_slot_at_least_magic()
        {
            var w = Rich();
            foreach (var slot in new[] { Slot.Boots, Slot.Ring, Slot.Amulet, Slot.Weapon })
            {
                int ash = w.Bag.AshShards;
                var item = w.Gamble(slot);
                Assert.That(item, Is.Not.Null);
                Assert.That(item.Slot, Is.EqualTo(slot));
                Assert.That(item.Rarity, Is.GreaterThanOrEqualTo(Rarity.Magic));
                Assert.That(w.Bag.AshShards, Is.EqualTo(ash - w.GambleCost));
            }
            w.Bag.AshShards = 0;
            Assert.That(w.Gamble(Slot.Helm), Is.Null, "no shards, no gamble");
        }

        [Test]
        public void Temper_adds_a_line_for_six_stability_up_to_the_rarity_cap()
        {
            var w = Rich();
            w.Bag.LanternOil = 100;
            var item = w.Hero.Gear[EquipSpot.Weapon];
            Assert.That(w.Temper(EquipSpot.Weapon), Is.True);
            Assert.That(item.Affixes.Count, Is.EqualTo(3));
            Assert.That(item.StabilityLeft, Is.EqualTo(20 - SimWorld.TemperStability));
            Assert.That(item.Affixes.Select(a => a.Stat).Distinct().Count(), Is.EqualTo(3), "no duplicate stat");
            Assert.That(w.Temper(EquipSpot.Weapon), Is.True);
            Assert.That(w.Temper(EquipSpot.Weapon), Is.False, "rare caps at four lines");
        }

        [Test]
        public void The_altar_turns_three_of_the_most_plentiful_rune_into_the_next()
        {
            var w = Rich();
            w.Bag.RuneCounts[(int)Rune.Ash] = 5;
            w.Bag.RuneCounts[(int)Rune.Frost] = 1;
            Assert.That(w.TransmuteFrom, Is.EqualTo(Rune.Ash));
            Assert.That(w.TransmuteRune(), Is.True);
            Assert.That(w.Bag.RuneCounts[(int)Rune.Ash], Is.EqualTo(2));
            Assert.That(w.Bag.RuneCounts[(int)Rune.Frost], Is.EqualTo(2));
            Assert.That(w.TransmuteRune(), Is.False, "no rune has three left");
        }

        // ---------- P2-27 변환 제단 레시피 · 소켓 · 룬 ----------

        static Item Legendary(int uid, string baseId, int ilvl, bool locked = false, bool greater = false)
        {
            var it = new Item { Uid = uid, BaseId = baseId, Rarity = Rarity.Legendary, Ilvl = ilvl, ReqLevel = 1, Name = "test " + uid, Locked = locked };
            it.Affixes.Add(new AffixRoll { Stat = Stat.MaxHp, Value = 10f, Tier = 1, Greater = greater });
            return it;
        }

        static SimWorld AltarWorld()
        {
            var w = Rich();
            w.Bag.LanternOil = 100;
            w.Bag.Items.Add(Legendary(7001, "iron_helm", 10));
            w.Bag.Items.Add(Legendary(7002, "iron_helm", 20));
            w.Bag.Items.Add(Legendary(7003, "horned_helm", 12));
            w.Bag.Items.Add(Legendary(7004, "iron_helm", 5, locked: true)); // 잠금: never fodder
            w.Bag.Items.Add(Legendary(7005, "iron_helm", 6, greater: true)); // ★: never fodder
            w.Bag.Items.Add(Legendary(7006, "horned_helm", 30));
            return w;
        }

        [Test]
        public void Three_legendaries_of_a_slot_become_one_of_the_chosen_slot()
        {
            var w = AltarWorld();
            int ash = w.Bag.AshShards, oil = w.Bag.LanternOil, count = w.Bag.Items.Count;
            Assert.That(w.LegendaryRecipeFrom, Is.EqualTo(Slot.Helm));
            var made = w.TransmuteLegendaries(Slot.Gloves);
            Assert.That(made, Is.Not.Null);
            Assert.That(made.Slot, Is.EqualTo(Slot.Gloves));
            Assert.That(made.Rarity, Is.EqualTo(Rarity.Legendary));
            Assert.That(made.Ilvl, Is.EqualTo(20), "the highest level of the three lowest");
            Assert.That(w.Bag.Items, Does.Contain(made));
            Assert.That(w.Bag.Items.Count, Is.EqualTo(count - 2));
            var left = w.Bag.Items.Select(i => i.Uid).ToArray();
            Assert.That(left, Is.SupersetOf(new[] { 7004, 7005, 7006 }), "locked, ★ and the highest-level helm stay");
            Assert.That(left, Has.No.Member(7001).And.No.Member(7002).And.No.Member(7003));
            Assert.That(w.Bag.AshShards, Is.EqualTo(ash - SimWorld.LegendaryRecipeCost.ash));
            Assert.That(w.Bag.LanternOil, Is.EqualTo(oil - SimWorld.LegendaryRecipeCost.oil));

            Assert.That(w.LegendaryRecipeFrom, Is.Null, "one free helm left");
            ash = w.Bag.AshShards;
            Assert.That(w.TransmuteLegendaries(Slot.Boots), Is.Null);
            Assert.That(w.Bag.AshShards, Is.EqualTo(ash), "a refused recipe costs nothing");
        }

        [Test]
        public void The_legendary_recipe_is_the_same_on_the_same_seed()
        {
            Item Make() => AltarWorld().TransmuteLegendaries(Slot.Ring);
            var a = Make();
            var b = Make();
            Assert.That(b.BaseId, Is.EqualTo(a.BaseId));
            Assert.That(b.EssenceId, Is.EqualTo(a.EssenceId));
            Assert.That(b.Affixes.Select(x => (x.Stat, x.Value)), Is.EqualTo(a.Affixes.Select(x => (x.Stat, x.Value))));
        }

        [Test]
        public void A_unique_rerolls_its_numbers_within_its_range_and_keeps_its_lines()
        {
            var w = Rich();
            w.Bag.LanternOil = 1000;
            var u = ItemData.Unique("crown_of_cinders");
            var crown = new Item { Uid = 6100, BaseId = u.BaseId, Rarity = Rarity.Unique, UniqueId = u.Id, EssenceId = u.EssenceId, Ilvl = 35, ReqLevel = 1, Name = u.Name };
            foreach (var (stat, value) in u.Fixed) crown.Affixes.Add(new AffixRoll { Stat = stat, Value = ItemGen.UniqueLineValue(stat, value, 35), Tier = 5 });
            w.Hero.Gear.Equip(crown, EquipSpot.Helm);
            for (int n = 0; n < 20; n++)
            {
                int ash = w.Bag.AshShards;
                var cost = SimWorld.UniqueRerollCost(crown);
                Assert.That(w.RerollUnique(EquipSpot.Helm), Is.True);
                Assert.That(w.Bag.AshShards, Is.EqualTo(ash - cost.ash));
                for (int i = 0; i < u.Fixed.Length; i++)
                {
                    float mid = ItemGen.UniqueLineValue(u.Fixed[i].stat, u.Fixed[i].value, 35);
                    Assert.That(crown.Affixes[i].Stat, Is.EqualTo(u.Fixed[i].stat), "lines keep their stat and order");
                    Assert.That(crown.Affixes[i].Value, Is.InRange(mid * ItemGen.UniqueRollMin - 0.05f, mid * ItemGen.UniqueRollMax + 0.05f));
                }
            }
            Assert.That(crown.Rerolls, Is.EqualTo(20));
            Assert.That(SimWorld.UniqueRerollCost(crown).ash, Is.GreaterThan(SimWorld.UniqueRerollCost(new Item()).ash), "the price climbs");
            Assert.That(w.RerollUnique(EquipSpot.Weapon), Is.False, "a rare is not a unique");
        }

        [Test]
        public void The_altar_adds_sockets_up_to_the_slot_cap()
        {
            var w = Rich();
            w.Bag.LanternOil = 100;
            var sword = w.Hero.Gear[EquipSpot.Weapon];
            Assert.That(w.AddSocket(EquipSpot.Weapon), Is.True);
            Assert.That(w.AddSocket(EquipSpot.Weapon), Is.True);
            Assert.That(w.AddSocket(EquipSpot.Weapon), Is.True);
            Assert.That(sword.Sockets, Is.EqualTo(3));
            Assert.That(w.AddSocket(EquipSpot.Weapon), Is.False, "weapons stop at three");
            Assert.That(SimWorld.MaxSockets(Slot.Helm), Is.EqualTo(2));
            Assert.That(SimWorld.MaxSockets(Slot.Ring), Is.EqualTo(0));
            Assert.That(w.AddSocket(EquipSpot.Ring1), Is.False, "nothing worn there");

            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            Assert.That(SimWorld.FromSave(d).Hero.Gear[EquipSpot.Weapon].Sockets, Is.EqualTo(3), "sockets are a saved field already");
        }

        [Test]
        public void Removing_runes_puts_every_rune_back_in_the_hoard()
        {
            var w = Rich();
            var sword = w.Hero.Gear[EquipSpot.Weapon];
            sword.Sockets = 3;
            sword.RuneSlots.AddRange(new[] { (int)Rune.Ash, (int)Rune.Frost, (int)Rune.Thunder });
            Assert.That(sword.Runeword, Is.Not.Null);
            int ash = w.Bag.AshShards;
            Assert.That(w.RemoveRunes(EquipSpot.Weapon), Is.True);
            Assert.That(sword.RuneSlots, Is.Empty);
            Assert.That(sword.Sockets, Is.EqualTo(3), "the sockets stay");
            Assert.That(w.Bag.RuneCounts[(int)Rune.Ash], Is.EqualTo(1));
            Assert.That(w.Bag.RuneCounts[(int)Rune.Frost], Is.EqualTo(1));
            Assert.That(w.Bag.RuneCounts[(int)Rune.Thunder], Is.EqualTo(1));
            Assert.That(w.Bag.AshShards, Is.EqualTo(ash - SimWorld.UnsocketAsh));
            Assert.That(w.RemoveRunes(EquipSpot.Weapon), Is.False, "nothing left to take out");
        }

        [Test]
        public void A_piece_emptied_at_the_altar_is_not_auto_socketed_again()
        {
            var w = Rich();
            w.Bag.LanternOil = 100;
            var sword = w.Hero.Gear[EquipSpot.Weapon];
            sword.Sockets = 2;
            sword.RuneSlots.AddRange(new[] { (int)Rune.Ash, (int)Rune.Ash }); // 화염의 고리
            Assert.That(w.RemoveRunes(EquipSpot.Weapon), Is.True);
            Assert.That(sword.NoAutoSocket, Is.True);

            w.GainRune(Rune.Frost, w.Hero.Pos); // 잿 2 + 서리: 화염의 고리 would fit again
            Assert.That(sword.RuneSlots, Is.Empty, "the emptied piece stays empty");
            Assert.That(w.Bag.RuneCounts[(int)Rune.Ash], Is.EqualTo(2));

            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            Assert.That(SimWorld.FromSave(d).Hero.Gear[EquipSpot.Weapon].NoAutoSocket, Is.True, "the mark is saved");

            Assert.That(w.SocketRune(sword, Rune.Ash), Is.True, "by hand still works");
            Assert.That(sword.NoAutoSocket, Is.False);
            sword.RuneSlots.Clear();
            sword.NoAutoSocket = true;
            Assert.That(w.AddSocket(EquipSpot.Weapon), Is.True);
            Assert.That(sword.NoAutoSocket, Is.False, "a new socket clears the mark");
            Assert.That(new Item().NoAutoSocket, Is.False, "old saves and new drops: false");
        }

        [Test]
        public void Spots_map_to_their_slots()
        {
            Assert.That(Equipment.SlotOf(EquipSpot.Ring2), Is.EqualTo(Slot.Ring));
            Assert.That(Equipment.SlotOf(EquipSpot.Amulet), Is.EqualTo(Slot.Amulet));
            Assert.That(Equipment.SlotOf(EquipSpot.Belt), Is.EqualTo(Slot.Belt));
        }

        [Test]
        public void Crafting_state_survives_a_save()
        {
            var w = Rich();
            w.Reroll(EquipSpot.Weapon, 1);
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            var it = SimWorld.FromSave(d).Hero.Gear[EquipSpot.Weapon];
            Assert.That(it.StabilityLeft, Is.EqualTo(16));
            Assert.That(it.RerollLine, Is.EqualTo(1));
            Assert.That(it.Rerolls, Is.EqualTo(1));
        }
    }
}
