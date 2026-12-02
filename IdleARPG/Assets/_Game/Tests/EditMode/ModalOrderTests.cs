using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>Critique 9 (Lv 5): augment deal, reveal card and first tip queue — one modal moment at a time.</summary>
    public class ModalOrderTests
    {
        [Test]
        public void The_reveal_waits_for_the_augment_deal_then_comes()
        {
            Assert.That(ModalOrder.RevealCovered(false, true, false), Is.True, "deal waiting");
            Assert.That(ModalOrder.RevealCovered(false, false, true), Is.True, "deal playing its pick");
            Assert.That(ModalOrder.RevealCovered(true, false, false), Is.True, "a window");
            Assert.That(ModalOrder.RevealCovered(false, false, false), Is.False);
        }

        [Test]
        public void Tips_wait_for_the_augment_deal_and_the_reveal_card()
        {
            Assert.That(ModalOrder.TipsCovered(false, true, false, false), Is.True);
            Assert.That(ModalOrder.TipsCovered(false, false, true, false), Is.True);
            Assert.That(ModalOrder.TipsCovered(false, false, false, true), Is.True, "the top banner's line is up (critique 10)");
            Assert.That(ModalOrder.TipsCovered(false, false, false, false), Is.False);
        }

        [Test]
        public void The_top_banner_waits_behind_the_cards_and_the_first_screen_queues()
        {
            // critique 10 P0-1: a level-up never prints over the augment deal; P0-5: zone title, then (after a kill) the notices.
            Assert.That(ModalOrder.BannerCovered(false, true, false), Is.True, "augment deal");
            Assert.That(ModalOrder.BannerCovered(false, false, true), Is.True, "find card");
            Assert.That(ModalOrder.BannerCovered(false, false, false), Is.False);
            Assert.That(ModalOrder.StarterTipsDue(0, false), Is.False, "nothing killed yet");
            Assert.That(ModalOrder.StarterTipsDue(1, true), Is.False, "the zone title is still up");
            Assert.That(ModalOrder.StarterTipsDue(1, false), Is.True);
        }

        /// <summary>Critique 11: one dot, only for something to do now; never on a locked menu, never for "only opened".</summary>
        [Test]
        public void A_menu_dot_means_something_to_do_now()
        {
            for (int m = 0; m < Lanternkeeper.Sim.SimWorld.MenuCount; m++)
                Assert.That(HudBar.MenuDot((Lanternkeeper.Sim.MenuId)m, false, true, true, true, true, 3), Is.False, "locked " + (Lanternkeeper.Sim.MenuId)m);
            Assert.That(HudBar.MenuDot(Lanternkeeper.Sim.MenuId.Codex, true, true, false, false, false, 0), Is.False, "도감 only opened");
            Assert.That(HudBar.MenuDot(Lanternkeeper.Sim.MenuId.Journal, true, true, true, true, true, 5), Is.False, "알림 기록 has nothing to do");
            Assert.That(HudBar.MenuDot(Lanternkeeper.Sim.MenuId.Ring, true, true, false, false, false, 0), Is.True, "a new skill to place");
            Assert.That(HudBar.MenuDot(Lanternkeeper.Sim.MenuId.Tree, true, true, false, false, false, 0), Is.False, "no points left");
            Assert.That(HudBar.MenuDot(Lanternkeeper.Sim.MenuId.Tree, true, false, false, true, false, 0), Is.True);
            Assert.That(HudBar.MenuDot(Lanternkeeper.Sim.MenuId.Story, true, false, false, false, false, 1), Is.True, "a letter unread");
            Assert.That(HudBar.MenuDot(Lanternkeeper.Sim.MenuId.Story, true, true, false, false, false, 0), Is.False, "all read");
            Assert.That(HudBar.MenuDot(Lanternkeeper.Sim.MenuId.Bag, true, false, true, false, false, 0), Is.True);
        }

        [Test]
        public void A_covered_card_keeps_its_time_and_the_augment_clock_stands_still_while_hidden()
        {
            float t = 1f;
            for (int i = 0; i < 100; i++) t = ModalOrder.Advance(t, 0.1f, true);
            Assert.That(t, Is.EqualTo(1f), "10 s covered: no time spent");
            t = ModalOrder.Advance(t, 0.5f, false);
            Assert.That(t, Is.EqualTo(1.5f).Within(1e-5f));
            Assert.That(ModalOrder.HoldAugmentClock(true, false), Is.True);
            Assert.That(ModalOrder.HoldAugmentClock(true, true), Is.False, "its cards are up: the clock runs");
            Assert.That(ModalOrder.HoldAugmentClock(false, false), Is.False);
        }

        [Test]
        public void Critique11_the_find_card_shares_the_top_slot_and_a_read_card_does_not_come_back()
        {
            Assert.That(ModalOrder.RevealWaits(false, true), Is.True, "the banner's line is up: the card waits its turn");
            Assert.That(ModalOrder.RevealWaits(true, false), Is.True);
            Assert.That(ModalOrder.RevealWaits(false, false), Is.False);
            Assert.That(ModalOrder.RevealGivesWay(true, 0.2f), Is.False, "covered at once: it waits, unread");
            Assert.That(ModalOrder.RevealGivesWay(true, ModalOrder.RevealRead), Is.True, "read, then a window: gone for good");
            Assert.That(ModalOrder.RevealGivesWay(false, 3f), Is.False);
        }

        [Test]
        public void Critique11_the_estimates_measure_only_while_the_hunt_runs()
        {
            Assert.That(ModalOrder.Hunting(false, false, false, false), Is.True);
            Assert.That(ModalOrder.Hunting(true, false, false, false), Is.False, "frozen capture");
            Assert.That(ModalOrder.Hunting(false, true, false, false), Is.False, "town");
            Assert.That(ModalOrder.Hunting(false, false, true, false), Is.False, "nightmare run");
            Assert.That(ModalOrder.Hunting(false, false, false, true), Is.False, "a window");
        }
    }
}
