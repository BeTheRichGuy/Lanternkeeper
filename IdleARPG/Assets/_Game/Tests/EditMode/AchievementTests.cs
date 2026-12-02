using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>GDD §12.5 도전 과제 and lantern colours.</summary>
    public class AchievementTests
    {
        [Test]
        public void A_goal_met_is_awarded_once_and_announced()
        {
            var w = new SimWorld(91) { HeroBrainEnabled = false, EnemyBrainEnabled = false };
            w.Hero.DeepestActCleared = 0; // 석관 군주 down
            bool said = false;
            for (int i = 0; i < 20; i++) { w.Tick(); said |= w.Events.Any(e => e.Type == SimEventType.Achievement && e.SkillId == "모래 왕의 안식"); }
            Assert.That(said, Is.True);
            Assert.That(w.Hero.Achieved.Contains("act1"), Is.True);
            int n = 0;
            for (int i = 0; i < 20; i++) { w.Tick(); n += w.Events.Count(e => e.Type == SimEventType.Achievement && e.SkillId == "모래 왕의 안식"); }
            Assert.That(n, Is.Zero);
        }

        [Test]
        public void There_are_forty_goals_with_unique_ids_korean_text_and_valid_lantern_colours()
        {
            Assert.That(SimWorld.Achievements.Length, Is.EqualTo(40));
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var a in SimWorld.Achievements)
            {
                Assert.That(ids.Add(a.Id), Is.True, "duplicate " + a.Id);
                Assert.That(string.IsNullOrWhiteSpace(a.Name) || string.IsNullOrWhiteSpace(a.Text), Is.False, a.Id);
                Assert.That(a.Lantern, Is.InRange(0, SimWorld.LanternColors.Length - 1), a.Id);
                Assert.That(a.Text.Length, Is.LessThanOrEqualTo(16), a.Id + " does not fit its card");
            }
            for (int c = 1; c < SimWorld.LanternColors.Length; c++)
                Assert.That(SimWorld.Achievements.Count(a => a.Lantern == c), Is.GreaterThanOrEqualTo(1), "lantern colour " + c + " has a goal that unlocks it");
        }

        static SimWorld Fresh(string cls = "ashknight") => new SimWorld(94, cls) { HeroBrainEnabled = false, EnemyBrainEnabled = false };

        /// <summary>Each of the 18 goals of P2-31 is false on a new hero and true once the state it reads is reached.</summary>
        [Test]
        public void The_eighteen_new_goals_are_reachable_from_state_the_sim_tracks()
        {
            var setups = new System.Collections.Generic.Dictionary<string, System.Action<SimWorld>>
            {
                ["loop_1"] = w => w.GoToFloor(SimWorld.ActLength * 6),
                ["lv60"] = w => w.Hero.Level = SimWorld.LevelCap,
                ["class_ashknight"] = w => w.Hero.DeepestActCleared = 2,
                ["unique_1"] = w => w.SeenUniques.Add(ItemData.Uniques[0].Id),
                ["unique_10"] = w => { for (int i = 0; i < 10; i++) w.SeenUniques.Add(ItemData.Uniques[i].Id); },
                ["unique_all"] = w => { foreach (var u in ItemData.Uniques) w.SeenUniques.Add(u.Id); },
                ["power_5"] = w => { int n = 0; foreach (var e in ItemData.Essences) if (!e.UniqueOnly && n++ < 5) w.SeenPowers.Add(e.Id); },
                ["res_4"] = w => { for (int r = (int)Resonance.Shatter; r <= (int)Resonance.Plague + 1; r++) w.Hero.ResonanceCounts[r] = 1; },
                ["mastery_trio"] = w => { for (int r = (int)Resonance.Shatter; r < (int)Resonance.Shatter + 3; r++) w.Hero.ResonanceCounts[r] = 10000; },
                ["rebirth_3"] = w => w.Hero.Rebirths = 3,
                ["ember_40"] = w => w.Hero.EmberLevel = SimWorld.EmberCap,
                ["bronze_40"] = w => { for (int i = 0; i < 40; i++) w.Hero.KillsById["e" + i] = 100; },
                ["silver_5"] = w => { for (int i = 0; i < 5; i++) w.Hero.KillsById["e" + i] = 1000; },
                ["oil_1"] = w => w.OilStoreLevel = 1,
                ["oil_4"] = w => w.OilStoreLevel = SimWorld.MaxOilStore,
            };
            foreach (var cls in new[] { "oathknight", "windhunter", "starseer" })
                setups["class_" + cls] = w => w.Hero.DeepestActCleared = 2;
            int tested = 0;
            foreach (var kv in setups)
            {
                var a = SimWorld.Achievements.First(x => x.Id == kv.Key);
                string cls = kv.Key.StartsWith("class_") ? kv.Key.Substring(6) : "ashknight";
                var w = Fresh(cls);
                Assert.That(a.Done(w), Is.False, kv.Key + " is not met by a new hero");
                kv.Value(w);
                Assert.That(a.Done(w), Is.True, kv.Key + " is met once its state is reached");
                tested++;
            }
            Assert.That(tested, Is.EqualTo(18));
            // a class road needs that class
            Assert.That(SimWorld.Achievements.First(x => x.Id == "class_starseer").Done(Fresh("ashknight")), Is.False);
        }

        [Test]
        public void New_goals_are_awarded_by_the_tick()
        {
            var a = Fresh();
            var b = Fresh();
            b.Hero.Rebirths = 3;
            b.OilStoreLevel = 1;
            for (int i = 0; i < 20; i++) { a.Tick(); b.Tick(); }
            Assert.That(b.Hero.Achieved.Contains("rebirth_3") && b.Hero.Achieved.Contains("oil_1"), Is.True);
            Assert.That(a.Hero.Achieved.Contains("rebirth_3"), Is.False);
        }

        [Test]
        public void Lantern_colours_cycle_through_the_unlocked_ones_only()
        {
            var w = new SimWorld(92);
            w.CycleLantern();
            Assert.That(w.Hero.LanternColor, Is.EqualTo(0), "nothing unlocked yet");
            w.Hero.Achieved.Add("act1"); // 성스러운 금 (2)
            w.CycleLantern();
            Assert.That(w.Hero.LanternColor, Is.EqualTo(2));
            w.CycleLantern();
            Assert.That(w.Hero.LanternColor, Is.EqualTo(0));
        }

        [Test]
        public void Goals_and_lantern_survive_a_save()
        {
            var w = new SimWorld(93);
            w.Hero.Achieved.Add("chain_5");
            w.Hero.LanternColor = 1;
            w.Hero.GrandCount = 42;
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            var b = SimWorld.FromSave(d);
            Assert.That(b.Hero.Achieved.Contains("chain_5"), Is.True);
            Assert.That(b.Hero.LanternColor, Is.EqualTo(1));
            Assert.That(b.Hero.GrandCount, Is.EqualTo(42));
        }
    }
}
