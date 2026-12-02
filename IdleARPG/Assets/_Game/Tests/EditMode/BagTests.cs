using System.Linq;
using Lanternkeeper.Sim;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>2026-11-21 재기획 §5.4: the gear panel equips, locks and salvages bag items by hand.</summary>
    public class BagTests
    {
        static Item Make(SimWorld w, Rarity r, Slot slot, int ilvl = 5)
        {
            // The world's own class (11-24: another class's piece can't be worn any more).
            var it = ItemGen.Roll(new SimRng((ulong)(w.NextItemUid * 977 + 13)), w.NextItemUid++, ilvl, r, slot, 0f, w.Hero.ClassId);
            it.ReqLevel = 1;
            return it;
        }

        static SimWorld World()
        {
            var w = new SimWorld(5, "ashknight") { EnemyBrainEnabled = false, AutoEquip = false };
            w.UseOpenFloor();
            return w;
        }

        [Test]
        public void Equipping_from_the_bag_swaps_with_what_was_worn()
        {
            var w = World();
            var first = Make(w, Rarity.Magic, Slot.Helm);
            var second = Make(w, Rarity.Rare, Slot.Helm);
            w.Bag.Items.Add(first);
            w.Bag.Items.Add(second);

            Assert.That(w.EquipFromBag(first.Uid), Is.True);
            Assert.That(w.Hero.Gear.Spots[(int)EquipSpot.Helm], Is.SameAs(first));
            Assert.That(w.Bag.Items, Has.No.Member(first));

            Assert.That(w.EquipFromBag(second.Uid), Is.True);
            Assert.That(w.Hero.Gear.Spots[(int)EquipSpot.Helm], Is.SameAs(second));
            Assert.That(w.Bag.Items, Has.Member(first), "the replaced helm goes back to the bag");
        }

        [Test]
        public void Items_above_the_integrated_level_stay_in_the_bag()
        {
            var w = World();
            var it = Make(w, Rarity.Rare, Slot.Boots);
            it.ReqLevel = w.Hero.IntegratedLevel + 5;
            w.Bag.Items.Add(it);
            Assert.That(w.EquipFromBag(it.Uid), Is.False);
            Assert.That(w.Bag.Items, Has.Member(it));
        }

        [Test]
        public void A_ring_goes_to_an_empty_ring_spot_first()
        {
            var w = World();
            var a = Make(w, Rarity.Rare, Slot.Ring);
            var b = Make(w, Rarity.Rare, Slot.Ring);
            w.Bag.Items.Add(a);
            w.Bag.Items.Add(b);
            w.EquipFromBag(a.Uid);
            w.EquipFromBag(b.Uid);
            Assert.That(w.Hero.Gear.Spots[(int)EquipSpot.Ring1], Is.Not.Null);
            Assert.That(w.Hero.Gear.Spots[(int)EquipSpot.Ring2], Is.Not.Null);
        }

        [Test]
        public void Salvaging_pays_ash_but_never_takes_a_locked_item()
        {
            var w = World();
            var it = Make(w, Rarity.Rare, Slot.Gloves);
            w.Bag.Items.Add(it);
            w.ToggleLock(it.Uid);
            Assert.That(it.Locked, Is.True);
            Assert.That(w.SalvageFromBag(it.Uid), Is.False);

            w.ToggleLock(it.Uid);
            int ash = w.Bag.AshShards;
            Assert.That(w.SalvageFromBag(it.Uid), Is.True);
            Assert.That(w.Bag.Items, Has.No.Member(it));
            Assert.That(w.Bag.AshShards, Is.EqualTo(ash + LootFilter.SalvageValue(it)));
        }

        [Test]
        public void Salvage_all_keeps_locked_star_and_legendary_pieces()
        {
            var w = World();
            var plain = Make(w, Rarity.Magic, Slot.Belt);
            var locked = Make(w, Rarity.Rare, Slot.Belt);
            locked.Locked = true;
            var legendary = Make(w, Rarity.Legendary, Slot.Belt);
            var star = Make(w, Rarity.Rare, Slot.Belt);
            var line = star.Affixes[0];
            line.Greater = true;
            star.Affixes[0] = line;
            w.Bag.Items.AddRange(new[] { plain, locked, legendary, star });

            Assert.That(w.SalvageAll(), Is.EqualTo(1));
            Assert.That(w.Bag.Items, Is.EquivalentTo(new[] { locked, legendary, star }));
        }

        [Test]
        public void A_full_bag_never_salvages_a_locked_item()
        {
            var w = World();
            var bag = new Bag();
            for (int i = 0; i < Bag.Capacity; i++) bag.Items.Add(Make(w, Rarity.Rare, Slot.Amulet, ilvl: 50));
            var weakest = Make(w, Rarity.Common, Slot.Amulet, ilvl: 1);
            weakest.Locked = true;
            bag.Items.Insert(0, weakest);
            var gone = bag.Add(Make(w, Rarity.Rare, Slot.Amulet, ilvl: 50));
            Assert.That(gone, Is.Not.SameAs(weakest));
            Assert.That(bag.Items, Has.Member(weakest));
        }

        [Test]
        public void Auto_equip_leaves_a_locked_worn_piece_on()
        {
            var w = World();
            var weak = Make(w, Rarity.Common, Slot.Helm, ilvl: 1);
            w.Bag.Items.Add(weak);
            w.EquipFromBag(weak.Uid);
            w.ToggleLock(weak.Uid);
            var strong = Make(w, Rarity.Legendary, Slot.Helm, ilvl: 40);
            w.TryAutoEquip(strong, out bool equipped);
            Assert.That(equipped, Is.False);
            Assert.That(w.Hero.Gear.Spots[(int)EquipSpot.Helm], Is.SameAs(weak));
        }

        [Test]
        public void Lock_survives_a_save()
        {
            var w = World();
            var it = Make(w, Rarity.Rare, Slot.Armor);
            w.Bag.Items.Add(it);
            w.ToggleLock(it.Uid);
            var back = SimWorld.FromSave(w.ToSave());
            Assert.That(back.Bag.Items.Single(x => x.Uid == it.Uid).Locked, Is.True);
        }

        [Test]
        public void Undo_salvage_puts_the_piece_back_in_its_place_and_takes_the_ash_back()
        {
            var w = World();
            var a = Make(w, Rarity.Magic, Slot.Belt);
            var b = Make(w, Rarity.Rare, Slot.Belt);
            var c = Make(w, Rarity.Rare, Slot.Boots);
            w.Bag.Items.AddRange(new[] { a, b, c });
            int ash = w.Bag.AshShards;
            Assert.That(w.SalvageFromBag(b.Uid), Is.True);
            Assert.That(w.CanUndoSalvage, Is.True);
            Assert.That(w.UndoSalvage(), Is.True);
            Assert.That(w.Bag.Items, Is.EqualTo(new[] { a, b, c }), "same place");
            Assert.That(w.Bag.AshShards, Is.EqualTo(ash));
            Assert.That(w.UndoSalvage(), Is.False, "one undo per salvage");
        }

        [Test]
        public void Undo_salvage_refuses_when_the_ash_is_spent_or_the_bag_is_full()
        {
            var w = World();
            var it = Make(w, Rarity.Rare, Slot.Belt);
            w.Bag.Items.Add(it);
            w.SalvageFromBag(it.Uid);
            w.Bag.AshShards = 0; // spent
            Assert.That(w.CanUndoSalvage, Is.False);
            Assert.That(w.UndoSalvage(), Is.False);
            Assert.That(w.Bag.Items, Has.No.Member(it));

            w.Bag.AshShards = w.LastSalvagedAsh;
            for (int i = 0; i < Bag.Capacity; i++) w.Bag.Items.Add(Make(w, Rarity.Common, Slot.Amulet));
            Assert.That(w.UndoSalvage(), Is.False, "no place for it");
            Assert.That(w.Bag.Items, Has.No.Member(it));
        }

        [Test]
        public void Bulk_salvage_counts_match_what_it_takes_per_rarity()
        {
            var w = World();
            var locked = Make(w, Rarity.Rare, Slot.Belt);
            locked.Locked = true;
            w.Bag.Items.AddRange(new[]
            {
                Make(w, Rarity.Common, Slot.Belt), Make(w, Rarity.Magic, Slot.Belt), Make(w, Rarity.Magic, Slot.Boots),
                locked, Make(w, Rarity.Legendary, Slot.Belt),
            });
            var n = w.BulkSalvageCounts();
            Assert.That(n[(int)Rarity.Common], Is.EqualTo(1));
            Assert.That(n[(int)Rarity.Magic], Is.EqualTo(2));
            Assert.That(n[(int)Rarity.Rare], Is.EqualTo(0), "locked");
            Assert.That(n[(int)Rarity.Legendary], Is.EqualTo(0));
            Assert.That(w.SalvageAll(), Is.EqualTo(n.Sum()));
        }

        [Test]
        public void Salvage_all_with_legendaries_takes_them_but_keeps_uniques_stars_and_locked()
        {
            // Critique 9 P0: a bag full of legendaries had no way out of 일괄 분해; "전설도 포함" opens one.
            var w = World();
            var plain = Make(w, Rarity.Magic, Slot.Belt);
            var legendary = Make(w, Rarity.Legendary, Slot.Belt);
            var lockedLegendary = Make(w, Rarity.Legendary, Slot.Boots);
            lockedLegendary.Locked = true;
            var starLegendary = Make(w, Rarity.Legendary, Slot.Boots);
            var line = starLegendary.Affixes[0];
            line.Greater = true;
            starLegendary.Affixes[0] = line;
            w.Bag.Items.AddRange(new[] { plain, legendary, lockedLegendary, starLegendary });

            var n = w.BulkSalvageCounts(withLegendary: true);
            Assert.That(n[(int)Rarity.Legendary], Is.EqualTo(1));
            Assert.That(n.Sum(), Is.EqualTo(2));
            Assert.That(w.BulkSalvageCounts().Sum(), Is.EqualTo(1), "the plain call still keeps legendaries");
            Assert.That(w.SalvageAll(withLegendary: true), Is.EqualTo(2));
            Assert.That(w.Bag.Items, Is.EquivalentTo(new[] { lockedLegendary, starLegendary }));
        }

        static Item Star(SimWorld w, Rarity r, Slot slot)
        {
            var it = Make(w, r, slot);
            var line = it.Affixes[0];
            line.Greater = true;
            it.Affixes[0] = line;
            return it;
        }

        [Test]
        public void Salvage_groups_take_legendary_and_ancient_only_when_chosen()
        {
            var w = World();
            var magic = Make(w, Rarity.Magic, Slot.Belt);
            var legendary = Make(w, Rarity.Legendary, Slot.Belt);
            var starRare = Star(w, Rarity.Rare, Slot.Boots);
            var starLegendary = Star(w, Rarity.Legendary, Slot.Helm);
            var unique = Make(w, Rarity.Legendary, Slot.Amulet);
            unique.Rarity = Rarity.Unique; // Roll turns a slotted unique into a legendary
            var locked = Make(w, Rarity.Legendary, Slot.Gloves);
            locked.Locked = true;
            var worn = Make(w, Rarity.Legendary, Slot.Armor);
            w.Loadouts[1] = new Loadout { Saved = true };
            w.Loadouts[1].Gear.Add(worn.Uid);
            w.Bag.Items.AddRange(new[] { magic, legendary, starRare, starLegendary, unique, locked, worn });

            Assert.That(w.BulkSalvageCounts(SalvageGroups.Default).Sum(), Is.EqualTo(1), "plain only: the magic piece");
            Assert.That(w.BulkSalvageCounts(SalvageGroups.Legendary).Sum(), Is.EqualTo(1));
            var star = w.BulkSalvageCounts(SalvageGroups.Ancient);
            Assert.That(star[(int)Rarity.Rare] + star[(int)Rarity.Legendary], Is.EqualTo(2), "a ★ line is 고대 whatever the rarity");
            var all = w.BulkSalvageCounts(SalvageGroups.All);
            Assert.That(all.Sum(), Is.EqualTo(4));
            Assert.That(all[(int)Rarity.Unique], Is.EqualTo(0), "uniques are never taken");

            w.SalvageGroupTotals(out var counts, out var shards);
            Assert.That(counts[SimWorld.GroupIndex(SalvageGroups.Ancient)], Is.EqualTo(2));
            Assert.That(counts[SimWorld.GroupIndex(SalvageGroups.Legendary)], Is.EqualTo(1), "locked and other-loadout pieces are not offered");

            int ash = w.Bag.AshShards, expect = w.BulkSalvageShards(SalvageGroups.Ancient);
            Assert.That(w.SalvageAll(SalvageGroups.Ancient), Is.EqualTo(2));
            Assert.That(w.Bag.AshShards - ash, Is.EqualTo(expect));
            Assert.That(w.Bag.Items, Is.EquivalentTo(new[] { magic, legendary, unique, locked, worn }));
            Assert.That(w.SalvageAll(SalvageGroups.All), Is.EqualTo(2), "magic and legendary");
            Assert.That(w.Bag.Items, Is.EquivalentTo(new[] { unique, locked, worn }));
        }

        [Test]
        public void An_unchosen_ancient_stays_even_when_its_rarity_is_chosen()
        {
            var w = World();
            var star = Star(w, Rarity.Rare, Slot.Boots);
            w.Bag.Items.Add(star);
            Assert.That(w.SalvageAll(SalvageGroups.Default | SalvageGroups.Legendary), Is.EqualTo(0));
            Assert.That(w.SalvageAll(SalvageGroups.Ancient), Is.EqualTo(1));
        }
    }
}
