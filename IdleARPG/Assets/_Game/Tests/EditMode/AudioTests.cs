using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;
using UnityEngine;

namespace Lanternkeeper.Tests
{
    /// <summary>GDD §18: sound follows Sim events and stays silent (never throws) for clips not made yet.</summary>
    public class AudioTests
    {
        [Test]
        public void Every_event_of_a_busy_fight_goes_through_the_sound_map()
        {
            var host = new GameObject("audio test");
            try
            {
                var w = new SimWorld(61);
                var audio = new AudioView(host.transform, w);
                for (int i = 0; i < 600; i++)
                {
                    w.Tick();
                    Assert.DoesNotThrow(() => audio.OnTick(w.Events));
                }
                audio.SetAct(1);
                audio.SetAct(0);
            }
            finally { Object.DestroyImmediate(host); }
        }

        /// <summary>12-02: the free-library effects are in, each with the variants the pipeline wrote.</summary>
        [TestCase("hit_physical", 3), TestCase("hit_ember", 3), TestCase("hit_frost", 3), TestCase("hit_shock", 3),
         TestCase("hit_rot", 3), TestCase("swing", 3), TestCase("bow_shot", 2), TestCase("shield_block", 3),
         TestCase("enemy_death_flesh", 3), TestCase("equip", 3), TestCase("boss_appear", 1), TestCase("town_bell", 1),
         TestCase("revive", 1), TestCase("nightmare_gate", 1), TestCase("res_plague", 1), TestCase("ignite", 1)]
        public void The_new_effects_load_with_their_variants(string id, int variants)
        {
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/sfx/" + id), id);
            for (int n = 2; n <= variants; n++) Assert.IsNotNull(Resources.Load<AudioClip>($"Audio/sfx/{id}_{n}"), $"{id}_{n}");
            Assert.IsNull(Resources.Load<AudioClip>($"Audio/sfx/{id}_{variants + 1}"), "one variant too many");
        }

        /// <summary>CC BY 4.0 needs the author named where players can see it (Resources/Audio/CREDITS.md).</summary>
        [Test]
        public void The_credits_name_every_sound_library()
        {
            var credits = string.Join("\n", System.Linq.Enumerable.Select(Credits.Lines("v"), l => l.text ?? ""));
            foreach (var who in new[] { "JC Sounds", "leohpaz", "Kenney", "artisticdude", "CC BY 4.0" })
                Assert.That(credits, Does.Contain(who), who);
        }

        [Test]
        public void Crowds_of_one_sound_are_capped_and_quieter()
        {
            Assert.AreEqual(4, AudioView.MaxCopies("hit_ember"));
            Assert.AreEqual(4, AudioView.MaxCopies("enemy_death_bone"));
            Assert.AreEqual(2, AudioView.MaxCopies("ui_click"));
            Assert.AreEqual(3, AudioView.MaxCopies("level_up"));
            Assert.AreEqual(1f, AudioView.CrowdGain(0));
            Assert.Less(AudioView.CrowdGain(3), AudioView.CrowdGain(1));
            Assert.AreEqual(0.5f, AudioView.CrowdGain(3), 1e-5f);
        }
    }
}
