using System;
using System.Collections.Generic;
using System.Text;
using Lanternkeeper.Sim;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>P2-33 이정표 달력 (재기획 §7.4) and the return summary's D9 notes (docs/design/1124_milestones.md).</summary>
    public class MilestoneTests
    {
        /// <summary>A world whose saved hunting time sits just before a mark.</summary>
        static SimWorld HuntedFor(double seconds, int marks, int seed = 71)
        {
            var s = new SimWorld(seed).ToSave();
            s.HuntSeconds = seconds;
            s.Milestones = marks;
            s.MilestoneKills = 0;
            return SimWorld.FromSave(s);
        }

        static List<SimEvent> TickCollect(SimWorld w, int ticks)
        {
            var seen = new List<SimEvent>();
            for (int i = 0; i < ticks; i++) { w.Tick(); seen.AddRange(w.Events); }
            return seen;
        }

        [Test]
        public void Schedule_is_every_30_minutes_with_a_big_one_every_3_hours()
        {
            Assert.That(SimWorld.MilestoneAt(1), Is.EqualTo(1800.0));
            Assert.That(SimWorld.MilestoneAt(6), Is.EqualTo(3 * 3600.0));
            for (int n = 1; n <= 40; n++) Assert.That(SimWorld.IsBigMilestone(n), Is.EqualTo(n % 6 == 0), "mark " + n);
            Assert.That(SimWorld.IsBigMilestone(0), Is.False);
            Assert.That(SimWorld.MilestoneAsh(1), Is.EqualTo(10));
            Assert.That(SimWorld.MilestoneAsh(35), Is.EqualTo(40));
        }

        [Test]
        public void No_mark_inside_the_golden_run()
        {
            var w = new SimWorld(2026);
            var seen = TickCollect(w, 3000);
            Assert.That(w.Milestones, Is.Zero);
            Assert.That(seen.Exists(e => e.Type == SimEventType.Milestone), Is.False);
            Assert.That(w.NextMilestoneIn, Is.EqualTo(1500.0).Within(0.01));
        }

        [Test]
        public void A_small_mark_gives_ash_once()
        {
            var w = HuntedFor(1795.0, 0);
            int ash0 = w.Bag.AshShards;
            var seen = TickCollect(w, 100); // 10 s
            var marks = seen.FindAll(e => e.Type == SimEventType.Milestone);
            Assert.That(marks.Count, Is.EqualTo(1));
            Assert.That((int)marks[0].Value, Is.EqualTo(1));
            Assert.That(marks[0].Depth, Is.Zero, "small");
            Assert.That(w.Milestones, Is.EqualTo(1));
            Assert.That(w.Bag.AshShards - ash0, Is.GreaterThanOrEqualTo(SimWorld.MilestoneAsh(w.AreaLevel)), "the mark's ash (salvage may add more)");
            Assert.That(marks[0].SkillId, Does.Contain("잿 파편 +" + SimWorld.MilestoneAsh(w.AreaLevel)));
            Assert.That(w.NextMilestoneIn, Is.GreaterThan(1780.0));
        }

        [Test]
        public void The_sixth_mark_drops_a_legendary_and_oil()
        {
            var w = HuntedFor(6 * 1800.0 - 5.0, 5);
            int oil0 = w.Bag.LanternOil;
            Assert.That(w.NextMilestoneBig, Is.True);
            var seen = TickCollect(w, 100);
            var mark = seen.Find(e => e.Type == SimEventType.Milestone);
            Assert.That(mark.Depth, Is.EqualTo(1), "big");
            Assert.That(w.Milestones, Is.EqualTo(6));
            Assert.That(w.Bag.LanternOil - oil0, Is.GreaterThanOrEqualTo(SimWorld.BigMilestoneOil));
            int at = seen.IndexOf(mark);
            Assert.That(seen.FindIndex(at, e => e.Type == SimEventType.Drop && e.Item != null && e.Item.Rarity >= Rarity.Legendary), Is.GreaterThan(at),
                "the legendary drops right after the mark");
        }

        [Test]
        public void Calendar_survives_a_save_and_old_saves_start_it_at_load()
        {
            var w = HuntedFor(1795.0, 0);
            TickCollect(w, 200);
            var b = SimWorld.FromSave(w.ToSave());
            Assert.That(b.Milestones, Is.EqualTo(1));
            Assert.That(b.HuntSeconds, Is.EqualTo(w.HuntSeconds).Within(1e-6));
            Assert.That(b.NextMilestoneIn, Is.EqualTo(w.NextMilestoneIn).Within(1e-6));

            // A save from before the calendar (the fields missing): starts at zero, counting kills from the load.
            var old = UnityEngine.JsonUtility.FromJson<SaveData>("{\"Seed\":3,\"Level\":12,\"Kills\":5000}");
            var o = SimWorld.FromSave(old);
            Assert.That(o.Milestones, Is.Zero);
            Assert.That(o.HuntSeconds, Is.Zero);
            var s = o.ToSave();
            Assert.That(s.MilestoneKills, Is.EqualTo(5000));
        }

        [Test]
        public void Offline_reports_swaps_and_what_opened_and_undo_puts_the_old_pieces_back()
        {
            var save = new SimWorld(64).ToSave();
            save.KillsPerMinute = 40f;
            save.XpPerMinute = 400f;
            save.DropsPerMinute = 0.15f; // ~22 drops: the bag keeps room for the pieces that come off
            save.AutoSalvage = -1;       // and nothing taken off turns to ash
            var w = SimWorld.FromSave(save);
            var before = (Item[])w.Hero.Gear.Spots.Clone();
            var r = w.ApplyOffline(3 * 3600);
            Assert.That(r.LevelAfter, Is.GreaterThan(r.LevelBefore));
            Assert.That(r.Opened, Does.Contain("스킬 칸 " + SkillBook.SlotsAt(2) + "개"), "Lv1 → past 2 opens the second slot");
            Assert.That(r.Swaps.Count, Is.GreaterThan(0), "a fresh hero changes gear in three hours");
            foreach (var s in r.Swaps)
            {
                Assert.That(before[(int)s.Spot], Is.SameAs(s.Old));
                Assert.That(w.Hero.Gear.Spots[(int)s.Spot], Is.SameAs(s.New));
            }
            int can = w.UndoableOfflineSwaps(r);
            Assert.That(can, Is.GreaterThan(0));
            Assert.That(w.UndoOfflineSwaps(r), Is.EqualTo(can));
            int back = 0;
            foreach (var s in r.Swaps)
                if (w.Hero.Gear.Spots[(int)s.Spot] == s.Old)
                {
                    back++;
                    Assert.That(w.Bag.Items.Contains(s.New), Is.True, "the new piece waits in the bag");
                    Assert.That(w.AutoEquipDeclined.Contains(s.New.Uid), Is.True, "auto-equip leaves it alone");
                }
            Assert.That(back, Is.EqualTo(can));
            Assert.That(w.UndoableOfflineSwaps(r), Is.Zero, "nothing left to undo");
            Assert.That(w.UndoOfflineSwaps(r), Is.Zero);
        }

        // ---------- the long run: P2-33's done-when (a small moment every 20–40 minutes) ----------

        /// <summary>
        /// A moment the notices show that marks progress or a real find: level 10/20/…, a legendary or better, a codex
        /// first or medal, a goal, an unlock, a skill copy or evolution, a letter, a runeword, an augment deal, an act boss,
        /// a new act, the camp, a rebirth, 심지, a mark. Not counted: the +1% auto-equip swaps, ★ on a rare, other levels.
        /// </summary>
        static bool IsMoment(SimWorld w, SimEvent ev)
        {
            switch (ev.Type)
            {
                case SimEventType.LevelUp: return (int)ev.Value % 10 == 0;
                case SimEventType.Drop: return ev.Item != null && ev.Item.Rarity >= Rarity.Legendary;
                case SimEventType.SkillLevelUp: return (int)ev.Value % SkillBook.CopyEvery == 0;
                case SimEventType.Medal: case SimEventType.Achievement: case SimEventType.Unlocked: case SimEventType.Evolved:
                case SimEventType.Letter: case SimEventType.Runeword: case SimEventType.AugmentOffered: case SimEventType.CampUnlocked:
                case SimEventType.Rebirth: case SimEventType.WickLevelUp: case SimEventType.Milestone:
                    return true;
                case SimEventType.Death when w.IsActBossFloor:
                    foreach (var e in w.Enemies) if (e.Id == ev.TargetId) return e.Boss && !e.Summoned;
                    return false;
                default: return false;
            }
        }

        /// <summary>Longest stretch (seconds) with no moment over <paramref name="hours"/> of hunting.</summary>
        static double LongestQuiet(string cls, int seed, double hours, out int moments, out double at)
        {
            var w = new SimWorld(seed, cls);
            double last = 0, worst = 0;
            at = 0;
            moments = 0;
            int codex = 0, act = 0;
            int ticks = (int)(hours * 36000);
            for (int t = 0; t < ticks; t++)
            {
                w.Tick();
                bool hit = w.Hero.KillsById.Count > codex || w.ActLoop != act;
                codex = w.Hero.KillsById.Count;
                act = w.ActLoop;
                if (!hit) foreach (var ev in w.Events) if (IsMoment(w, ev)) { hit = true; break; }
                if (!hit) continue;
                moments++;
                if (w.Time - last > worst) { worst = w.Time - last; at = last; }
                last = w.Time;
            }
            if (w.Time - last > worst) { worst = w.Time - last; at = last; }
            return worst;
        }

        /// <summary>
        /// 20 hours per class: no stretch longer than 40 minutes without a moment. 11-24 before the calendar (CoreCLR
        /// copy of the same sim, seeds 7–9): 27 stretches over 40 min in 12 runs, up to 94 min (서약기사 31% of the time);
        /// after: 30 min at most in all 12. Slow (minutes), so Explicit.
        /// </summary>
        [Explicit, Test, Timeout(3600000)]
        public void Long_run_never_goes_40_minutes_without_a_moment()
        {
            var sb = new StringBuilder();
            double worstAll = 0;
            foreach (var cls in SkillBook.PlayableClasses)
            {
                double q = LongestQuiet(cls, 7, 20.0, out int n, out double at);
                worstAll = Math.Max(worstAll, q);
                sb.AppendFormat("MOMENTS {0}: {1} in 20h, longest quiet {2:0.0} min from {3:0.00} h   ", cls, n, q / 60.0, at / 3600.0);
            }
            UnityEngine.Debug.Log(sb.ToString());
            TestContext.WriteLine(sb.ToString());
            Assert.That(worstAll, Is.LessThanOrEqualTo(40 * 60.0), sb.ToString());
        }

        /// <summary>The fast form of the same check: two hours of one class, with the calendar's first four marks in it.</summary>
        [Test, Timeout(600000)]
        public void Two_hours_never_go_40_minutes_without_a_moment()
        {
            double q = LongestQuiet("oathknight", 8, 2.0, out int n, out _);
            Assert.That(q, Is.LessThanOrEqualTo(40 * 60.0), n + " moments");
        }
    }
}
