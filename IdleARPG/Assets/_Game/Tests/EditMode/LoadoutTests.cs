using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>P2-32 로드아웃 3개 (GDD §7.3): placement, glyphs, tree and gear switch at once and survive a save.</summary>
    public class LoadoutTests
    {
        static Item Make(SimWorld w, Slot slot)
        {
            var it = ItemGen.Roll(new SimRng((ulong)(w.NextItemUid * 977 + 13)), w.NextItemUid++, 5, Rarity.Rare, slot, 0f, w.Hero.ClassId);
            it.ReqLevel = 1;
            return it;
        }

        static SimWorld World()
        {
            var w = new SimWorld(5, "ashknight") { EnemyBrainEnabled = false, AutoEquip = false };
            w.UseOpenFloor();
            w.Hero.Level = 20; // glyphs open, four slots
            w.RefreshRing();
            return w;
        }

        static string Setup(SimWorld w)
        {
            var h = w.Hero;
            return h.Preset + "|" + h.UseCustomRing + "|" + string.Join(",", h.Ring.Slots.Select(s => s?.Id)) + "|"
                + string.Join(",", h.CustomSigils) + "|" + h.TreeAuto + "|" + string.Join(",", h.TreeOrder) + "|"
                + string.Join(",", h.Gear.Spots.Select(i => i?.Uid ?? 0));
        }

        /// <summary>Loadout 1 wears helm A on its recommended set; loadout 2 wears helm B, another set with a glyph, and a
        /// hand tree with nothing taken.</summary>
        static (SimWorld w, Item helmA, Item helmB, string one, string two) TwoLoadouts()
        {
            var w = World();
            var helmA = Make(w, Slot.Helm);
            var helmB = Make(w, Slot.Helm);
            w.Bag.Items.Add(helmA);
            w.Bag.Items.Add(helmB);
            Assert.That(w.EquipFromBag(helmA.Uid), Is.True);
            string one = Setup(w);

            Assert.That(w.SwitchLoadout(1), Is.True);
            Assert.That(Setup(w), Is.EqualTo(one), "a number never used starts as a copy");
            w.SetPreset(w.Hero.Preset + 1);
            w.SetCustomSigil(0, Sigil.Wide);
            w.SetTreeAuto(false);
            w.ResetTree();
            Assert.That(w.EquipFromBag(helmB.Uid), Is.True);
            string two = Setup(w);
            Assert.That(two, Is.Not.EqualTo(one));
            return (w, helmA, helmB, one, two);
        }

        [Test]
        public void Switching_swaps_placement_glyphs_tree_and_gear_at_once()
        {
            var (w, helmA, helmB, one, two) = TwoLoadouts();
            Assert.That(w.SwitchLoadout(0), Is.True);
            Assert.That(Setup(w), Is.EqualTo(one));
            Assert.That(w.Bag.Items, Has.Member(helmB), "the helm taken off goes back to the bag");
            Assert.That(w.SwitchLoadout(1), Is.True);
            Assert.That(Setup(w), Is.EqualTo(two));
            Assert.That(w.Bag.Items, Has.Member(helmA));
            Assert.That(w.SwitchLoadout(1), Is.False, "the number in use");
        }

        [Test]
        public void Stats_follow_the_switched_gear()
        {
            var (w, _, _, _, _) = TwoLoadouts();
            float hp2 = w.Hero.Stats.MaxHp, dps2 = HeroStats.Dps(w.Hero);
            w.SwitchLoadout(0);
            w.SwitchLoadout(1);
            Assert.That(w.Hero.Stats.MaxHp, Is.EqualTo(hp2).Within(1e-3f));
            Assert.That(HeroStats.Dps(w.Hero), Is.EqualTo(dps2).Within(1e-3f));
        }

        [Test]
        public void Rings_trade_spots()
        {
            var w = World();
            var a = Make(w, Slot.Ring);
            var b = Make(w, Slot.Ring);
            w.Hero.Gear.Spots[(int)EquipSpot.Ring1] = a;
            w.Hero.Gear.Spots[(int)EquipSpot.Ring2] = b;
            w.SwitchLoadout(1);
            w.Hero.Gear.Spots[(int)EquipSpot.Ring1] = b;
            w.Hero.Gear.Spots[(int)EquipSpot.Ring2] = a;
            w.SwitchLoadout(0);
            Assert.That(w.Hero.Gear.Spots[(int)EquipSpot.Ring1], Is.SameAs(a));
            Assert.That(w.Hero.Gear.Spots[(int)EquipSpot.Ring2], Is.SameAs(b));
        }

        [Test]
        public void A_piece_that_is_gone_leaves_its_spot_as_it_is()
        {
            var (w, helmA, helmB, _, _) = TwoLoadouts();
            int bag = w.Bag.Items.Count;
            Assert.That(w.SalvageFromBag(helmA.Uid), Is.True); // loadout 1's helm
            Assert.That(w.SwitchLoadout(0), Is.True);
            Assert.That(w.Hero.Gear.Spots[(int)EquipSpot.Helm], Is.SameAs(helmB));
            Assert.That(w.Bag.Items.Count, Is.EqualTo(bag - 1));
            Assert.That(w.Hero.UseCustomRing, Is.False, "the rest of loadout 1 still comes back");
        }

        [Test]
        public void Bulk_salvage_leaves_another_loadouts_gear_in_the_bag()
        {
            var (w, helmA, _, _, _) = TwoLoadouts(); // loadout 2 in use, loadout 1's helm (a rare) in the bag
            var spare = Make(w, Slot.Helm);
            w.Bag.Items.Add(spare);
            Assert.That(w.InOtherLoadout(helmA), Is.True);
            w.SalvageAll();
            Assert.That(w.Bag.Items, Has.Member(helmA));
            Assert.That(w.Bag.Items, Has.No.Member(spare), "a piece no loadout wears still goes");
        }

        [Test]
        public void Not_while_a_boss_fights()
        {
            var w = World();
            var boss = w.SpawnEnemy(new EnemyDef { Id = "b", MaxHp = 1000f, MoveSpeed = 0f }, w.Hero.Pos + new Vec2(3f, 0f));
            boss.Boss = true;
            boss.Aggro = true;
            Assert.That(w.BossFighting, Is.True);
            Assert.That(w.SwitchLoadout(1), Is.False);
            Assert.That(w.LoadoutIndex, Is.EqualTo(0));
            boss.Alive = false;
            Assert.That(w.SwitchLoadout(1), Is.True);
        }

        [Test]
        public void Save_round_trips_every_loadout_and_the_one_in_use()
        {
            var (w, _, _, one, two) = TwoLoadouts();
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var data), Is.True);
            var b = SimWorld.FromSave(data);
            b.EnemyBrainEnabled = false;
            Assert.That(b.LoadoutIndex, Is.EqualTo(1));
            Assert.That(Setup(b), Is.EqualTo(two));
            Assert.That(b.SwitchLoadout(0), Is.True);
            Assert.That(Setup(b), Is.EqualTo(one));
            Assert.That(b.SwitchLoadout(1), Is.True);
            Assert.That(Setup(b), Is.EqualTo(two));
        }

        [Test]
        public void An_old_save_loads_its_setup_as_loadout_one()
        {
            var w = World();
            string now = Setup(w);
            var data = w.ToSave();
            data.Loadouts.Clear(); // as written before P2-32
            data.LoadoutIndex = 0;
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(data), out var decoded), Is.True);
            var b = SimWorld.FromSave(decoded);
            Assert.That(b.LoadoutIndex, Is.EqualTo(0));
            Assert.That(Setup(b), Is.EqualTo(now));
            Assert.That(b.Loadouts[1].Saved || b.Loadouts[2].Saved, Is.False);
            Assert.That(b.SwitchLoadout(1), Is.True);
            Assert.That(Setup(b), Is.EqualTo(now), "an empty number copies the setup in use");
        }
    }
}
