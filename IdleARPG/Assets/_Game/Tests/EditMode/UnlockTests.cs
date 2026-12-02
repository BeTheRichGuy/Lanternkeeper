using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// UX plan D2/D3 (gap audit P1-5/P1-6): the menu unlock schedule, old saves opening what their progress reached,
    /// the record surviving save and load, NEW badges, the camp's to-do dot. Screen gating only: the sim never changes.
    /// </summary>
    public class UnlockTests
    {
        static readonly MenuId[] FromStart = { MenuId.Bag, MenuId.Character, MenuId.Help, MenuId.Settings };

        static SimWorld AtLevel(int level)
        {
            var w = new SimWorld(7);
            w.Hero.Level = level;
            return w;
        }

        [Test]
        public void A_new_slot_says_which_skill_went_in()
        {
            // Critique 15 #11: Lv 2 announced "새 스킬: 서리 낙인" while the new slot took the preset's next skill.
            var w = new SimWorld(7);
            w.Events.Clear();
            w.GrantXpForTest(w.Hero.XpToNext);
            Assert.That(w.Hero.Level, Is.EqualTo(2));
            var placed = w.Hero.Ring.Slots[1];
            Assert.That(placed, Is.Not.Null);
            bool said = false;
            foreach (var e in w.Events)
                if (e.Type == SimEventType.Unlocked && e.SkillId == $"스킬 칸 2개 · {placed.Name} 배치") said = true;
            Assert.That(said, Is.True);
        }

        [Test]
        public void A_new_hero_has_four_menus_and_none_is_new()
        {
            var w = new SimWorld(7);
            foreach (var m in FromStart) Assert.That(w.MenuUnlocked(m), Is.True, m.ToString());
            foreach (var m in new[] { MenuId.Ring, MenuId.Tree, MenuId.Codex, MenuId.Journal, MenuId.Camp, MenuId.Story })
                Assert.That(w.MenuUnlocked(m), Is.False, m.ToString());
            for (int i = 0; i < SimWorld.MenuCount; i++) Assert.That(w.MenuIsNew((MenuId)i), Is.False);
            Assert.That(w.UpdateUnlocks(), Is.EqualTo(0));
        }

        [Test]
        public void The_schedule_opens_each_menu_at_its_time_and_marks_it_new()
        {
            var w = new SimWorld(7);
            var opened = new System.Collections.Generic.List<MenuId>();

            w.Hero.Level = 2;
            w.UpdateUnlocks(opened);
            Assert.That(opened, Is.EqualTo(new[] { MenuId.Ring }));
            Assert.That(w.MenuIsNew(MenuId.Ring), Is.True);
            Assert.That(w.MenuUnlocked(MenuId.Tree), Is.False);

            opened.Clear(); w.Hero.Level = 4; w.UpdateUnlocks(opened);
            Assert.That(opened, Is.EqualTo(new[] { MenuId.Tree }));

            opened.Clear(); w.Hero.Level = 6; w.UpdateUnlocks(opened);
            Assert.That(opened, Is.EquivalentTo(new[] { MenuId.Codex, MenuId.Journal }));

            opened.Clear(); w.Hero.Letters.Add("first_spark"); w.UpdateUnlocks(opened);
            Assert.That(opened, Is.EqualTo(new[] { MenuId.Story }));

            Assert.That(w.MenuUnlocked(MenuId.Camp), Is.False, "the camp waits for the act I boss");
            opened.Clear(); w.CampUnlocked = true; w.UpdateUnlocks(opened);
            Assert.That(opened, Is.EqualTo(new[] { MenuId.Camp }));
            Assert.That(w.MenuIsNew(MenuId.Camp), Is.True);

            w.MarkMenuSeen(MenuId.Ring);
            Assert.That(w.MenuIsNew(MenuId.Ring), Is.False, "opening the window clears NEW");
            Assert.That(w.UpdateUnlocks(), Is.EqualTo(0), "each menu opens once");
        }

        [Test]
        public void Seeing_a_locked_menu_does_nothing()
        {
            var w = new SimWorld(7);
            w.MarkMenuSeen(MenuId.Tree);
            Assert.That(w.MenuUnlocked(MenuId.Tree), Is.False);
            w.Hero.Level = 4;
            w.UpdateUnlocks();
            Assert.That(w.MenuIsNew(MenuId.Tree), Is.True);
        }

        [Test]
        public void A_rebirth_never_shuts_a_menu_again()
        {
            var w = AtLevel(SimWorld.LevelCap);
            w.UpdateUnlocks();
            w.Hero.Level = 1;
            w.Hero.Rebirths = 1;
            for (int i = 0; i < SimWorld.MenuCount; i++)
                if ((MenuId)i != MenuId.Camp && (MenuId)i != MenuId.Story) Assert.That(w.MenuUnlocked((MenuId)i), Is.True, ((MenuId)i).ToString());
        }

        [Test]
        public void Old_saves_open_what_their_progress_reached_without_new_badges()
        {
            // Gap audit P1-5: a Lv 3 save has 스킬 배치 open and 스킬 트리 shut; a Lv 20 save past the boss has everything.
            var lv3 = AtLevel(3).ToSave();
            lv3.MenusOpened.Clear(); lv3.MenusSeen.Clear(); // a save from before the schedule
            var a = SimWorld.FromSave(lv3);
            Assert.That(a.MenuUnlocked(MenuId.Ring), Is.True);
            Assert.That(a.MenuIsNew(MenuId.Ring), Is.False);
            Assert.That(a.MenuUnlocked(MenuId.Tree), Is.False);

            var w20 = AtLevel(20);
            w20.CampUnlocked = true;
            w20.Hero.Letters.Add("first_spark");
            var lv20 = w20.ToSave();
            lv20.MenusOpened.Clear(); lv20.MenusSeen.Clear();
            var b = SimWorld.FromSave(lv20);
            for (int i = 0; i < SimWorld.MenuCount; i++)
            {
                Assert.That(b.MenuUnlocked((MenuId)i), Is.True, ((MenuId)i).ToString());
                Assert.That(b.MenuIsNew((MenuId)i), Is.False, ((MenuId)i).ToString());
            }
            Assert.That(b.UpdateUnlocks(), Is.EqualTo(0));
        }

        [Test]
        public void Unlocks_and_new_badges_survive_save_and_load()
        {
            var w = new SimWorld(7);
            w.Hero.Level = 4;
            w.UpdateUnlocks(); // 스킬 배치 and 스킬 트리 open, both NEW
            w.MarkMenuSeen(MenuId.Ring);
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var data), Is.True);
            var b = SimWorld.FromSave(data);
            Assert.That(b.MenuUnlocked(MenuId.Tree), Is.True);
            Assert.That(b.MenuIsNew(MenuId.Tree), Is.True, "still new: its window was never opened");
            Assert.That(b.MenuIsNew(MenuId.Ring), Is.False);

            // Back to Lv 1 on disk (a rebirth's level) - the record keeps both open.
            data.Level = 1;
            var c = SimWorld.FromSave(data);
            Assert.That(c.MenuUnlocked(MenuId.Tree), Is.True);
        }

        [Test]
        public void The_account_record_opens_menus_for_another_character()
        {
            var w = new SimWorld(7, "windhunter");
            w.AdoptUnlocks(new[] { MenuId.Ring, MenuId.Tree, MenuId.Camp }, new[] { MenuId.Ring, MenuId.Tree });
            Assert.That(w.MenuUnlocked(MenuId.Tree), Is.True);
            Assert.That(w.MenuIsNew(MenuId.Tree), Is.False);
            Assert.That(w.MenuIsNew(MenuId.Camp), Is.True);
        }

        [Test]
        public void Unlock_bookkeeping_never_touches_the_simulation()
        {
            var a = new SimWorld(2026);
            var b = new SimWorld(2026);
            for (int i = 0; i < 1500; i++)
            {
                a.Tick();
                b.Tick();
                b.UpdateUnlocks();
                for (int m = 0; m < SimWorld.MenuCount; m++) { b.MarkMenuSeen((MenuId)m); b.MenuUnlocked((MenuId)m); }
                _ = b.CampHasTodo;
            }
            Assert.That(b.StateHash(), Is.EqualTo(a.StateHash()));
        }

        [Test]
        public void The_camp_dot_wants_a_rebirth_or_an_affordable_facility()
        {
            var w = new SimWorld(7);
            w.Bag.AshShards = 10000;
            w.Bag.LanternOil = 100;
            Assert.That(w.CampHasTodo, Is.False, "nothing to do in a shut camp");
            w.CampUnlocked = true;
            Assert.That(w.CampUpgradeAffordable, Is.EqualTo(1));
            Assert.That(w.CampHasTodo, Is.True);
            w.Bag.AshShards = 0;
            w.Bag.LanternOil = 0;
            Assert.That(w.CampHasTodo, Is.False);
            w.Hero.Level = SimWorld.LevelCap;
            Assert.That(w.CampHasTodo, Is.True);
        }

        [Test]
        public void Locked_menus_say_what_opens_them()
        {
            Assert.That(GameText.MenuLocked(MenuId.Tree), Is.EqualTo("Lv 4에 열립니다 · 스킬 트리: 포인트로 스킬을 열고 강화합니다"));
            Assert.That(GameText.MenuOpensWhen(MenuId.Camp), Does.StartWith(EnemyRoster.Acts[0].Boss.Name));
            Assert.That(GameText.MenuOpensWhen(MenuId.Camp), Does.Contain("처치하면 열립니다"));
            Assert.That(GameText.MenuOpened(MenuId.Tree, "T"), Is.EqualTo("스킬 트리가 열렸습니다 (T)"));
            Assert.That(GameText.MenuOpened(MenuId.Camp, "Y"), Is.EqualTo("마을이 열렸습니다 (Y)"));
            for (int i = 0; i < SimWorld.MenuCount; i++)
            {
                Assert.That(GameText.MenuName((MenuId)i), Is.Not.Empty);
                Assert.That(GameText.MenuWhat((MenuId)i), Is.Not.Empty);
            }
            foreach (var m in new[] { MenuId.Bag, MenuId.Ring, MenuId.Tree, MenuId.Character, MenuId.Camp, MenuId.Codex, MenuId.Story, MenuId.Journal })
                Assert.That(GameText.WindowIntro(m), Does.StartWith(GameText.MenuName(m) + ":"), m.ToString());
        }
    }
}
