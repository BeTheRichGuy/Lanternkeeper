using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>환생 증강 카드 (희승 11-22).</summary>
    public class AugmentTests
    {
        /// <summary>A hero at the level the first card comes (critique 10: 통합 레벨 3, not 0 s).</summary>
        static SimWorld Fresh(string cls = "windhunter", int level = Augments.FirstSlotLevel)
        {
            var w = new SimWorld(5, cls) { AutoPickAugments = false };
            w.Hero.Level = level;
            w.RefreshRing();
            w.Tick();
            return w;
        }

        [Test]
        public void The_first_card_comes_at_Lv3_not_at_the_start()
        {
            foreach (var cls in SkillBook.PlayableClasses)
            {
                var w = new SimWorld(5, cls) { AutoPickAugments = false };
                w.Tick();
                Assert.That(w.Hero.AugOffer, Is.Null, cls + ": a Lv 1 hero with one skill is dealt nothing");
                w.Hero.Level = 2; w.Tick();
                Assert.That(w.Hero.AugOffer, Is.Null, cls + " Lv 2");
                w.Hero.Level = Augments.FirstSlotLevel; w.Tick();
                Assert.That(w.Hero.AugOffer, Is.Not.Null, cls + " Lv 3");
            }
            Assert.That(Augments.SlotsAt(1, 1), Is.EqualTo(0));
            Assert.That(Augments.SlotsAt(1, 12), Is.EqualTo(1), "after a rebirth the ember levels open the first slot at once");
        }

        [Test]
        public void A_deal_holds_only_cards_for_skills_the_hero_has()
        {
            foreach (var cls in SkillBook.PlayableClasses)
            {
                var w = Fresh(cls);
                var known = SkillBook.Available(cls, w.Hero.IntegratedLevel);
                for (int d = 0; d < 60; d++)
                    foreach (var id in Augments.Deal(w.Hero, 5, d))
                    {
                        var a = Augments.Get(id);
                        if (a.SkillId != null) Assert.That(known.Any(s => s.Id == a.SkillId), Is.True, cls + ": " + a.Name + " for a skill not learned yet");
                        if (a.Kind == AugKind.Element) Assert.That(known.Any(s => s.Elem == a.Elem), Is.True, cls + ": " + a.Name + " for an element no skill has");
                    }
            }
        }

        [Test]
        public void The_card_says_the_real_number_of_skills_it_swaps()
        {
            // critique 10 P0-3: "지금 스킬 4개가 바뀝니다" to a hero with one. The preview must match what the pick does.
            foreach (var cls in SkillBook.PlayableClasses)
                foreach (int level in new[] { Augments.FirstSlotLevel, 8, 20 })
                    foreach (var a in Augments.For(cls).Where(x => x.Branch >= 0))
                    {
                        var w = Fresh(cls, level);
                        int said = w.SkillsChangedBy(a);
                        var before = w.Hero.Ring.Slots.Where(s => s != null).Select(s => s.BaseId).ToList();
                        w.Hero.AugOffer = new[] { a.Id };
                        w.ChooseAugment(0);
                        int did = w.Hero.Ring.Slots.Where(s => s != null).Count(s => !before.Contains(s.BaseId));
                        Assert.That(said, Is.EqualTo(did), cls + " Lv" + level + " " + a.Name);
                    }
        }

        [Test]
        public void A_new_life_deals_three_cards_and_one_slot()
        {
            var w = Fresh();
            Assert.That(w.Hero.AugOffer, Is.Not.Null);
            Assert.That(w.Hero.AugOffer.Length, Is.EqualTo(3));
            Assert.That(w.Hero.AugOffer.Distinct().Count(), Is.EqualTo(3));
            Assert.That(w.ChooseAugment(1), Is.True);
            Assert.That(w.Hero.Augments.Count, Is.EqualTo(1));
            for (int i = 0; i < 20; i++) w.Tick();
            Assert.That(w.Hero.AugOffer, Is.Null, "the second slot opens at Lv20");
            Assert.That(Augments.SlotsAt(3, 3), Is.EqualTo(1));
            Assert.That(Augments.SlotsAt(20, 20), Is.EqualTo(2));
            Assert.That(Augments.SlotsAt(40, 40), Is.EqualTo(3));
        }

        [Test]
        public void The_second_card_comes_from_another_branch()
        {
            var w = Fresh();
            var a = Augments.Get(w.Hero.AugOffer[0]);
            var b = Augments.Get(w.Hero.AugOffer[1]);
            Assert.That(b.Branch, Is.Not.EqualTo(a.Branch));
        }

        [Test]
        public void A_slot_is_re_dealt_once_only()
        {
            var w = Fresh();
            var first = w.Hero.AugOffer;
            Assert.That(w.RerollAugments(), Is.True);
            Assert.That(w.Hero.AugOffer, Is.Not.EqualTo(first));
            Assert.That(w.RerollAugments(), Is.False);
        }

        [Test]
        public void Nobody_choosing_picks_one_after_thirty_seconds_after_a_rebirth()
        {
            var w = new SimWorld(5, "starseer");
            w.Hero.Rebirths = 1;
            w.Hero.EmberLevel = 5; // a rebirth's ember opens the first slot at once
            for (int i = 0; i < 310; i++) w.Tick();
            Assert.That(w.Hero.Augments.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_first_life_card_waits_for_the_player()
        {
            // UX plan B7: a first life's three cards are never picked for the player.
            var w = new SimWorld(5, "starseer");
            w.Hero.Level = Augments.FirstSlotLevel;
            for (int i = 0; i < 310; i++) w.Tick();
            Assert.That(w.Hero.Augments.Count, Is.EqualTo(0));
            Assert.That(w.Hero.AugOffer, Is.Not.Null);
        }

        [Test]
        public void An_element_card_raises_that_element()
        {
            var w = Fresh("starseer");
            var card = Augments.For("starseer").First(x => x.Kind == AugKind.Element);
            w.Hero.AugOffer = new[] { card.Id };
            w.ChooseAugment(0);
            Assert.That(w.Hero.AugElem[(int)card.Elem], Is.EqualTo(card.Value).Within(1e-4f));
        }

        [Test]
        public void Rebirth_clears_the_cards_and_deals_again()
        {
            var w = Fresh();
            w.ChooseAugment(0);
            w.Hero.Level = SimWorld.LevelCap;
            Assert.That(w.Rebirth(), Is.True);
            Assert.That(w.Hero.Augments.Count, Is.EqualTo(0));
            w.Hero.EmberLevel = 5; // what the life's XP past the cap becomes (none here: the level was set by hand)
            w.Tick();
            Assert.That(w.Hero.AugOffer, Is.Not.Null);
        }

        [Test]
        public void Cards_and_the_branch_sets_survive_a_save()
        {
            var w = Fresh();
            w.ChooseAugment(2);
            w.SaveBranchSet();
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            var b = SimWorld.FromSave(d);
            Assert.That(b.Hero.Augments, Is.EqualTo(w.Hero.Augments));
            Assert.That(b.HasBranchSet(w.BranchInUse()), Is.True);
        }

        [Test]
        public void Every_class_has_cards_for_each_branch()
        {
            foreach (var cls in SkillBook.PlayableClasses)
                for (int br = 0; br < 3; br++)
                    Assert.That(Augments.For(cls).Any(a => a.Branch == br), Is.True, cls + " branch " + br);
        }
    }
}
