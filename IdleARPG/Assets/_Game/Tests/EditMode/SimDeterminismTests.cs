using Lanternkeeper.Sim;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    public class SimDeterminismTests
    {
        // 2026-11-21: 기억의 나무 (skills unlock in the tree, 변형, evolution at 숙련 10) (was 4311340449841075782 for elite
        // prefixes; earlier 1110536597557234290 for runes, 3550800341123455142, …).
        // 11-24 고유·전설 확장: the run's one legendary (t891) now rolls from the 잿불기사's own powers (폭발하는, was 산산조각 내는);
        // putting that one power back gives the old 14917481850882282425 exactly.
        // 11-24 F2 부패·공허 옵션: two more element lines in the affix pool and the class's main elements weighted ×3 change
        // the drops; without both (same code otherwise) the run gives the old 2265059884929124546 exactly.
        // 11-24 P2-24 고유·전설 확장: six more legendary powers (three of them shared) widen the 잿불기사's pool, so the run's
        // legendary rolls another power; taking out just those six entries (all new code kept) gives the old
        // 636754253364644796 exactly (11-24 F5 공명 나는 기본 배치; before it 14909465061752900787).
        // 11-24 P2-25/P2-28 옵션 풀 22 → 40 + 직업 태그, 태세 피해 ±% 제거: the eighteen new lines and the re-weighted smart
        // drops change the run's rolls; taking out just those eighteen entries and the new weights (stance change and all
        // combat wiring kept) gives the old 5168828245863530638 exactly. 태세 is 균형 in this run, so P2-28 alone changes nothing.
        // 11-25 boss vs ranged: floor bosses chase at ≥ 30% of the hero's speed and every boss lunges (0.8 s telegraph) after
        // going 8–10 s without landing a hit; with the boss data zeroed the run gives the previous hash (proved outside Unity
        // on .NET and Mono). The town and nightmare-dungeon work run only on their own triggers and leave this run alone.
        // 11-25 E3 monster AI (elites' signature skills and the half-life enrage, the hero stepping out of drawn dangers to
        // the nearest safe spot once seen): the 5-minute act I run meets an elite that charges; with SimWorld.MonsterAi off
        // the run gives the previous 12074420756810710317 exactly (MonsterAITests.Off_switch_gives_the_run_from_before_E3,
        // Explicit, passed in Unity).
        // 11-25 rune grades (docs/design/1125_sockets_runes.md §1): a socketed rune is worth its value × (1 + 0.06 × (rank − 1))
        // × the grade step (1.05 / 1.10 / 1.15); with StatOf giving the old values (all new code kept) the run gives the
        // previous 8260558763509282497 exactly (checked in the batch-mode clone, and on .NET).
        // 11-25 ilvl fix: the promised first legendary (hero Lv 3) rolls at max(area level, hero level) instead of the first
        // floors' area level 1, so its implicit and affix tiers change; with that one line off the run gives the previous
        // 11120443979125009788 exactly (checked in the batch-mode clone).
        const ulong GoldenHash = 5089702547997759255UL;
        [Test]
        public void SimRng_same_seed_same_sequence()
        {
            var a = new SimRng(1234);
            var b = new SimRng(1234);
            for (int i = 0; i < 1000; i++)
                Assert.That(a.NextUInt(), Is.EqualTo(b.NextUInt()));
        }

        /// <summary>
        /// Pinned result of a 5-minute run. A change here means the simulation's behaviour changed:
        /// fine when you changed a rule on purpose (update the number in the same commit), a bug otherwise.
        /// </summary>
        [Test]
        public void Golden_hash_seed_2026_after_3000_ticks()
        {
            var w = new SimWorld(2026);
            for (int i = 0; i < 3000; i++) w.Tick();
            // 2026-11-19: updated for the 6–12 room floor graph (was 6851948719818537710).
            Assert.That(w.StateHash(), Is.EqualTo(GoldenHash));
        }

        [Test]
        public void SimRng_range_stays_in_bounds()
        {
            var rng = new SimRng(9);
            for (int i = 0; i < 10000; i++)
            {
                int v = rng.Range(3, 8);
                Assert.That(v, Is.InRange(3, 7));
                float f = rng.NextFloat();
                Assert.That(f, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
            }
        }
    }
}
