using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>GDD §26.6 이야기 우편함.</summary>
    public class LetterTests
    {
        [Test]
        public void A_record_opens_at_its_milestone_once()
        {
            var w = new SimWorld(95) { HeroBrainEnabled = false, EnemyBrainEnabled = false };
            w.Hero.DeepestActCleared = 0;
            int said = 0;
            for (int i = 0; i < 40; i++) { w.Tick(); said += w.Events.Count(e => e.Type == SimEventType.Letter && e.SkillId == "모래에 묻힌 왕"); }
            Assert.That(said, Is.EqualTo(1));
            Assert.That(w.UnreadLetters, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Each_rebirth_opens_its_own_monologue()
        {
            var w = new SimWorld(98) { HeroBrainEnabled = false, EnemyBrainEnabled = false };
            for (int n = 1; n <= 5; n++)
            {
                string id = n == 1 ? "rebirth" : "rebirth" + n;
                for (int i = 0; i < 25; i++) w.Tick();
                Assert.That(w.Hero.Letters.Contains(id), Is.False, id + " must wait for rebirth " + n);
                w.Hero.Rebirths = n;
                for (int i = 0; i < 25; i++) w.Tick();
                Assert.That(w.Hero.Letters.Contains(id), Is.True, id + " opens at rebirth " + n);
            }
        }

        [Test]
        public void Class_fragments_go_only_to_their_class()
        {
            var w = new SimWorld(96, "windhunter");
            var ids = w.LettersFor().Select(l => l.Id).ToList();
            Assert.That(ids, Does.Contain("frag_wind"));
            Assert.That(ids, Does.Not.Contain("frag_ash"));
        }

        [Test]
        public void The_last_tier_letter_waits_for_its_first_clear()
        {
            var w = new SimWorld(7);
            w.Tick();
            Assert.That(w.Hero.Letters.Contains("swallower"), Is.False);
            w.NightmareRecord.FirstClears.Add(Nightmare.MaxTier);
            for (int i = 0; i < 20; i++) w.Tick();
            Assert.That(w.Hero.Letters.Contains("swallower"), Is.True, "12-01: the nightmare's last tier opens its letter");
        }

        [Test]
        public void Records_survive_a_save()
        {
            var w = new SimWorld(97);
            w.Hero.Letters.Add("act1");
            w.MarkRead("act1");
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            var b = SimWorld.FromSave(d);
            Assert.That(b.Hero.Letters.Contains("act1") && b.Hero.LettersRead.Contains("act1"), Is.True);
        }
    }
}
