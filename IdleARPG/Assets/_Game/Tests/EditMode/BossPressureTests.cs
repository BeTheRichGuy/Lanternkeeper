using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Lanternkeeper.Sim;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// 11-25 보스 대 원거리 (docs/design/1125_boss_balance.md): 희승 "악마사냥꾼 기준으로 보스 이동속도가 너무 낮아서 보스가 전혀 안때리더라고".
    /// Each class is left alone for 20 hours (seeds 7·8·9); the first time it walks onto each act's boss floor the hero is
    /// saved, and that hero (its level, gear and skills as the run made them) fights that boss again in a fresh arena
    /// under several seeds. Reports per class and act: the boss's hits on the hero per minute, life lost per minute
    /// (% of max, the boss alone and everything in the room), time to kill, wins and deaths. Explicit: a measuring tool.
    /// </summary>
    public class BossPressureTests
    {
        public static readonly int[] RunSeeds = { 7, 8, 9 };
        public static readonly int[] ArenaSeeds = { 301, 302, 303, 304 };
        /// <summary>A fight longer than this is cut off (counted as neither win nor death).</summary>
        public const double CapSeconds = 240.0;

        public sealed class Fight
        {
            public string Cls;
            public int Act, Level, Seed;
            public bool Won, Died;
            public double Seconds;
            public int BossHits, AllHits, SlamHits;
            public double BossTakenPct, AllTakenPct;
        }

        /// <summary>
        /// The hero saved as it walked onto each act boss floor for the attempt that killed that boss (earlier attempts
        /// die and step back to grow, so the first arrival is weaker than the hero that actually beats it).
        /// </summary>
        public static List<SaveData> Snapshots(string cls, int seed, double hours)
        {
            var w = new SimWorld(seed, cls);
            var beaten = new HashSet<int>();
            var list = new List<SaveData>();
            SaveData pending = null;
            int floor = -1;
            int ticks = (int)(hours * 36000);
            for (int t = 0; t < ticks; t++)
            {
                w.Tick();
                if (w.FloorIndex != floor) { floor = w.FloorIndex; pending = w.IsActBossFloor && !beaten.Contains(floor) ? w.ToSave() : null; }
                if (pending == null) continue;
                foreach (var ev in w.Events)
                {
                    if (ev.Type != SimEventType.Death) continue;
                    var dead = w.Enemies.FirstOrDefault(e => e.Id == ev.TargetId);
                    if (dead == null || !dead.Boss || dead.Summoned) continue;
                    beaten.Add(floor);
                    list.Add(pending);
                    pending = null;
                    break;
                }
            }
            return list;
        }

        /// <summary>The saved hero against the boss of its floor, a fresh arena from <paramref name="seed"/>.</summary>
        public static Fight Arena(SaveData snap, int seed)
        {
            int seed0 = snap.Seed;
            string rng0 = snap.CombatRng;
            float hp0 = snap.HpFraction;
            snap.Seed = seed;
            snap.CombatRng = "";
            snap.HpFraction = 1f;
            var w = SimWorld.FromSave(snap);
            snap.Seed = seed0;
            snap.CombatRng = rng0;
            snap.HpFraction = hp0;

            w.Hero.Stats.Hp = w.Hero.Stats.MaxHp;
            var f = new Fight { Cls = w.Hero.ClassId, Act = w.FloorIndex / SimWorld.ActLength, Level = w.Hero.Level, Seed = seed };
            var boss = w.Enemies.FirstOrDefault(e => e.Boss && !e.Summoned);
            if (boss == null) return f;
            int floor = w.FloorIndex, deaths = w.Deaths;
            float maxHp = w.Hero.Stats.MaxHp;
            double start = -1, bossTaken = 0, allTaken = 0;
            int limit = (int)((CapSeconds + 60.0) / SimWorld.Dt);
            for (int t = 0; t < limit; t++)
            {
                w.Tick();
                if (start < 0 && boss.Aggro) start = w.Time;
                bool slam = w.Events.Any(ev => ev.Type == SimEventType.Slam && ev.SourceId == boss.Id);
                foreach (var ev in w.Events)
                {
                    if (ev.Type != SimEventType.Hit || ev.TargetId != w.Hero.Id) continue;
                    f.AllHits++;
                    allTaken += ev.Value;
                    if (ev.SourceId == boss.Id) { f.BossHits++; bossTaken += ev.Value; if (slam) f.SlamHits++; }
                }
                if (w.Deaths > deaths || w.FloorIndex != floor) { f.Died = w.Deaths > deaths; break; }
                if (!boss.Alive) { f.Won = true; break; }
                if (start >= 0 && w.Time - start > CapSeconds) break;
            }
            f.Seconds = start < 0 ? 0 : w.Time - start;
            f.BossTakenPct = bossTaken / maxHp * 100.0;
            f.AllTakenPct = allTaken / maxHp * 100.0;
            return f;
        }

        /// <summary>One line per class and act: sums over every snapshot and arena seed.</summary>
        public static string Table(IEnumerable<Fight> fights)
        {
            var sb = new StringBuilder();
            sb.AppendLine("cls act n lv | bossHits/min (of them telegraphs) bossTaken%/min allTaken%/min | ttk(won) won died cut");
            foreach (var g in fights.GroupBy(x => (x.Cls, x.Act)).OrderBy(g => g.Key.Cls).ThenBy(g => g.Key.Act))
            {
                double min = g.Sum(x => x.Seconds) / 60.0;
                var won = g.Where(x => x.Won).ToList();
                sb.AppendFormat("{0} {1} {2} Lv{3:0} | {4:0.0} {5:0.0} {6:0.0} | {7:0}s {8} {9} {10}\n",
                    g.Key.Cls, g.Key.Act + 1, g.Count(), g.Average(x => x.Level),
                    g.Sum(x => x.BossHits) / Math.Max(1e-6, min), g.Sum(x => x.BossTakenPct) / Math.Max(1e-6, min), g.Sum(x => x.AllTakenPct) / Math.Max(1e-6, min),
                    won.Count > 0 ? won.Average(x => x.Seconds) : 0, won.Count, g.Count(x => x.Died), g.Count(x => !x.Won && !x.Died), g.Sum(x => x.SlamHits) / Math.Max(1e-6, min));
            }
            return sb.ToString();
        }

        [Explicit, Test, Timeout(7200000)]
        public void Measure_boss_pressure_20h()
        {
            var fights = new List<Fight>();
            foreach (var cls in SkillBook.PlayableClasses)
                foreach (int seed in RunSeeds)
                    foreach (var snap in Snapshots(cls, seed, 20))
                        foreach (int a in ArenaSeeds)
                            fights.Add(Arena(snap, a));
            string table = Table(fights);
            UnityEngine.Debug.Log("BOSS PRESSURE\n" + table);
            TestContext.WriteLine(table);
        }
    }
}
