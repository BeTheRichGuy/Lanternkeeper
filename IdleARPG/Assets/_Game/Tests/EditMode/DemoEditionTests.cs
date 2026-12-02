using System;
using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// 데모판 (Edition, LK_DEMO): one character, Lv 60 and no further, the nightmare door shut; a demo save loads in the full
    /// game with everything. The demo rules are switched on in code here (and put back), so these run in either build.
    /// </summary>
    /// <summary>
    /// Every test runs under the full game's rules, also in a <c>LK_DEMO</c> build (the rebirth, ember and nightmare tests
    /// describe the full game); <see cref="DemoEditionTests"/> turns the demo on where it means it.
    /// </summary>
    [SetUpFixture]
    public class EditionFixture
    {
        public static bool InitialDemo;
        [OneTimeSetUp] public void FullRules() { InitialDemo = Edition.Demo; Edition.Demo = false; }
        [OneTimeTearDown] public void PutBack() => Edition.Demo = InitialDemo;
    }

    public class DemoEditionTests
    {
        bool _was;

        [SetUp] public void SetUp() => _was = Edition.Demo;
        [TearDown] public void TearDown() => Edition.Demo = _was;

        [Test]
        public void The_rules_follow_the_define()
        {
            Assert.That(EditionFixture.InitialDemo, Is.EqualTo(Edition.DemoBuild), "the game starts with the build's rules");
        }

        /// <summary>A hero one step under the cap with a bag, worn gear, the town and codex entries (run in the demo).</summary>
        static SimWorld Played()
        {
            var w = new SimWorld(77);
            for (int i = 0; i < 1800; i++) w.Tick(); // kills, drops, worn gear, codex entries
            w.CampUnlocked = true;
            w.EnterTown(TownReason.Return, w.FloorIndex);
            w.Hero.Level = SimWorld.LevelCap - 1;
            w.Hero.Xp = 0;
            return w;
        }

        [Test]
        public void The_demo_stops_at_Lv60_with_no_ember_rebirth_or_wick()
        {
            Edition.Demo = true;
            var w = Played();
            for (int i = 0; i < 20; i++) w.GrantXpForTest(100_000_000);
            Assert.That(w.Hero.Level, Is.EqualTo(SimWorld.LevelCap));
            Assert.That(w.Hero.Xp, Is.LessThan(w.Hero.XpToNext), "the bar is held, no XP piles past it");
            Assert.That(w.Hero.OverflowXp, Is.Zero);
            Assert.That(w.PendingEmber, Is.Zero);
            Assert.That(w.Hero.WickLevel, Is.Zero);
            Assert.That(w.CanRebirth, Is.False);
            Assert.That(w.Rebirth(), Is.False);
            Assert.That(w.NextGoal(), Is.EqualTo(Edition.EndTitle));
        }

        [Test]
        public void Offline_time_in_the_demo_stops_at_the_cap_too()
        {
            foreach (bool demo in new[] { false, true })
            {
                Edition.Demo = demo;
                var w = Played();
                w.Hero.Level = SimWorld.LevelCap;
                w.Hero.Xp = w.Hero.XpToNext - 1;
                Assert.That(w.XpPerMinute, Is.GreaterThan(0f), "the run measured an XP rate");
                w.ApplyOffline(8 * 3600);
                Assert.That(w.Hero.Level, Is.EqualTo(SimWorld.LevelCap));
                if (demo) Assert.That(w.Hero.OverflowXp, Is.Zero, "demo: nothing past the cap");
                else Assert.That(w.Hero.OverflowXp, Is.GreaterThan(0L), "full game: the same time piles up grey ember");
            }
        }

        [Test]
        public void The_nightmare_door_is_shut_in_the_demo()
        {
            Edition.Demo = false;
            var w = new SimWorld(3);
            w.NightmareRecord.Unlocked = true;
            Assert.That(w.NightmareUnlocked, Is.True);
            Edition.Demo = true;
            Assert.That(w.NightmareUnlocked, Is.False);
        }

        [Test]
        public void One_character_the_first_class_is_free_to_choose()
        {
            var classes = SkillBook.PlayableClasses;
            Func<string, bool> none = _ => false, oath = c => c == "oathknight";
            Edition.Demo = true;
            Assert.That(classes.Any(c => Edition.ClassLocked(c, classes, none)), Is.False, "nothing yet: any class");
            Assert.That(Edition.ClassLocked("oathknight", classes, oath), Is.False, "the one character stays open");
            Assert.That(classes.Where(c => c != "oathknight").All(c => Edition.ClassLocked(c, classes, oath)), Is.True);
            Edition.Demo = false;
            Assert.That(classes.Any(c => Edition.ClassLocked(c, classes, oath)), Is.False, "the full game shuts nothing");
        }

        [Test]
        public void A_demo_save_loads_in_the_full_game_with_all_its_progress()
        {
            Edition.Demo = true;
            var w = Played();
            w.GrantXpForTest(100_000_000);
            w.GrantXpForTest(100_000_000);
            Assert.That(w.Hero.Level, Is.EqualTo(SimWorld.LevelCap));
            var demoSave = w.ToSave();
            Assert.That(demoSave.DemoOrigin, Is.True);
            Assert.That(demoSave.Bag.Count + demoSave.Equipped.Count, Is.GreaterThan(0), "the run picked up items");
            string file = SaveSystem.Encode(demoSave); // the very file the demo writes

            Edition.Demo = false; // bought: the full build reads the same folder
            Assert.That(SaveSystem.TryDecode(file, out var d), Is.True);
            var full = SimWorld.FromSave(d);
            Assert.That(full.Hero.Level, Is.EqualTo(SimWorld.LevelCap));
            Assert.That(full.Bag.Items.Select(i => i.Uid), Is.EqualTo(w.Bag.Items.Select(i => i.Uid)));
            Assert.That(full.Hero.Gear.Spots.Select(i => i?.Uid ?? 0), Is.EqualTo(w.Hero.Gear.Spots.Select(i => i?.Uid ?? 0)));
            Assert.That(full.Kills, Is.EqualTo(w.Kills));
            Assert.That(full.FloorIndex, Is.EqualTo(w.FloorIndex));
            Assert.That(full.CampUnlocked && full.TownVisits == w.TownVisits && full.TownVisits > 0, Is.True, "the town comes along");
            Assert.That(full.SeenUniques, Is.EquivalentTo(w.SeenUniques));
            Assert.That(full.SeenPowers, Is.EquivalentTo(w.SeenPowers));
            Assert.That(full.Hero.KillsById, Is.EquivalentTo(w.Hero.KillsById), "the codex's kill counts");
            Assert.That(full.DemoOrigin, Is.True);
            Assert.That(full.ToSave().DemoOrigin, Is.True, "the mark stays in the full game's saves");

            // And the full game's rules take over at once: XP past 60 is ember, rebirth opens.
            Assert.That(full.CanRebirth, Is.True);
            for (int i = 0; i < 20; i++) full.GrantXpForTest(100_000_000);
            Assert.That(full.PendingEmber, Is.GreaterThan(0));
        }

        [Test]
        public void A_full_game_save_is_not_marked_as_demo()
        {
            Edition.Demo = false;
            Assert.That(new SimWorld(4).ToSave().DemoOrigin, Is.False);
        }
    }
}
