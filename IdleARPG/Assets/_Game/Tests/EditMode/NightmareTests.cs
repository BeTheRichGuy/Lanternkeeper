using System;
using System.Collections.Generic;
using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// 악몽 던전 · 파티 (docs/design/1125_nightmare_dungeon.md E1–E2): the door, the party built from saves, the threat
    /// table, falls and revives, the gauge, the timer, the rewards, the record in the save, and that the idle world is
    /// never touched. The ladder itself is measured in <see cref="Measure_ladder"/> (Explicit).
    /// </summary>
    public class NightmareTests
    {
        static readonly string[] Classes = { "ashknight", "oathknight", "windhunter", "starseer" };

        /// <summary>A 통합 100 hero in act VI gear: the F1 후반 미리보기 hero (Lv60 + ember 40, legendaries a little above act VI).</summary>
        static SaveData Hundred(string cls, int seed)
        {
            var w = new SimWorld(seed, cls);
            w.ApplyLatePreview();
            return w.ToSave();
        }

        static List<SaveData> Others(string leader, int seed, string without = null)
        {
            var list = new List<SaveData>();
            foreach (var c in Classes) if (c != leader && c != without) list.Add(Hundred(c, seed));
            return list;
        }

        static void Play(NightmareRun run, int maxTicks = 20000)
        {
            for (int i = 0; i < maxTicks && run.State == NightmareState.Running; i++) run.World.Tick();
        }

        // ---------- door and party ----------

        [Test]
        public void Door_opens_at_integrated_100()
        {
            var w = new SimWorld(5, "windhunter");
            w.Hero.Level = SimWorld.LevelCap;
            w.Hero.EmberLevel = SimWorld.EmberCap - 1;
            Assert.That(w.NightmareUnlocked, Is.False);
            Assert.That(Nightmare.Qualifies(w.ToSave()), Is.False);
            w.Hero.EmberLevel = SimWorld.EmberCap;
            Assert.That(w.NightmareUnlocked, Is.True);
            Assert.That(w.ToSave().Nightmare.Unlocked, Is.True, "the save carries the account's open door");
        }

        [Test]
        public void Leader_below_100_cannot_enter()
        {
            var s = new SimWorld(5, "ashknight").ToSave();
            Assert.That(SimWorld.StartNightmare(s, null, 1, 1), Is.Null);
        }

        [Test]
        public void Only_100_heroes_join_one_per_class()
        {
            var weak = new SimWorld(8, "starseer");
            weak.Hero.Level = SimWorld.LevelCap;
            weak.Hero.EmberLevel = SimWorld.EmberCap - 1; // 통합 99
            var others = new List<SaveData> { weak.ToSave(), Hundred("ashknight", 9), Hundred("oathknight", 10), Hundred("windhunter", 11) };
            var run = SimWorld.StartNightmare(Hundred("ashknight", 7), others, 1, 3);
            Assert.That(run.Members.Count, Is.EqualTo(3), "leader + oathknight + windhunter: the 99 and the second ashknight stay home");
            Assert.That(run.PartyText, Is.EqualTo("ashknight,oathknight,windhunter"));
            Assert.That(run.LimitSeconds, Is.EqualTo(Nightmare.PartySeconds));
            Assert.That(run.Members[1].Role, Is.EqualTo(PartyRole.Tank));
            var ids = new HashSet<int>();
            foreach (var m in run.Members) Assert.That(ids.Add(m.Hero.Id), Is.True, "hero ids never collide");
            foreach (var m in run.Members) Assert.That(m.World.Floor, Is.SameAs(run.World.Floor), "one floor for all");
            Assert.That(SimWorld.StartNightmare(Hundred("windhunter", 1), null, 1, 1).LimitSeconds, Is.EqualTo(Nightmare.SoloSeconds));
        }

        [Test]
        public void Each_hero_keeps_its_own_build()
        {
            var tank = Hundred("oathknight", 21);
            tank.Stance = (int)Stance.Careful;
            var run = SimWorld.StartNightmare(Hundred("windhunter", 20), new List<SaveData> { tank }, 1, 4);
            var m = run.Members[1].World;
            var alone = SimWorld.FromSave(tank);
            Assert.That(m.Stance, Is.EqualTo(Stance.Careful));
            Assert.That(m.Hero.Stats.MaxHp, Is.EqualTo(alone.Hero.Stats.MaxHp));
            Assert.That(m.Hero.Stats.Damage, Is.EqualTo(alone.Hero.Stats.Damage));
            for (int i = 0; i < 4; i++) Assert.That(m.Hero.Ring.Slots[i]?.Id, Is.EqualTo(alone.Hero.Ring.Slots[i]?.Id));
            for (int i = 0; i < m.Hero.Gear.Spots.Length; i++) Assert.That(m.Hero.Gear.Spots[i]?.Uid, Is.EqualTo(alone.Hero.Gear.Spots[i]?.Uid));
        }

        // ---------- omens ----------

        [Test]
        public void Omens_follow_the_tier_rules()
        {
            for (int tier = 1; tier <= 100; tier += 3)
                for (int seed = 0; seed < 40; seed++)
                {
                    var o = Nightmare.RollOmens(tier, seed);
                    Assert.That(o.Length, Is.EqualTo(Nightmare.OmenCount(tier)), "tier " + tier);
                    int lockdown = 0;
                    for (int i = 0; i < o.Length; i++)
                    {
                        var def = Nightmare.Omen(o[i]);
                        Assert.That(def.Implemented, Is.True);
                        if (def.Lockdown) lockdown++;
                        for (int j = i + 1; j < o.Length; j++)
                        {
                            Assert.That(o[i], Is.Not.EqualTo(o[j]));
                            Assert.That(Nightmare.Excluded(o[i], o[j]), Is.False, o[i] + " + " + o[j]);
                        }
                    }
                    Assert.That(lockdown, Is.LessThanOrEqualTo(1));
                    Assert.That(Nightmare.RollOmens(tier, seed), Is.EqualTo(o), "deterministic");
                }
            Assert.That(Nightmare.OmenCount(4), Is.EqualTo(0));
            Assert.That(Nightmare.OmenCount(5), Is.EqualTo(1));
            Assert.That(Nightmare.OmenCount(20), Is.EqualTo(2));
            Assert.That(Nightmare.OmenCount(50), Is.EqualTo(3));
        }

        // ---------- the idle world and determinism ----------

        [Test]
        public void A_dungeon_never_touches_the_idle_world()
        {
            var idle = new SimWorld(31, "ashknight");
            idle.ApplyLatePreview();
            for (int i = 0; i < 100; i++) idle.Tick();
            var twin = SimWorld.FromSave(idle.ToSave());
            var twin2 = SimWorld.FromSave(idle.ToSave());
            ulong before = idle.StateHash();
            var run = SimWorld.StartNightmare(idle.ToSave(), Others("ashknight", 32), 3, 9);
            for (int i = 0; i < 600; i++) run.World.Tick();
            Assert.That(idle.StateHash(), Is.EqualTo(before), "the idle hunt is paused, not changed");
            Assert.That(run.World, Is.Not.SameAs(idle));
            // And it goes on exactly as a world that never saw the door.
            for (int i = 0; i < 300; i++) { twin.Tick(); twin2.Tick(); }
            Assert.That(twin.StateHash(), Is.EqualTo(twin2.StateHash()));
        }

        [Test]
        public void Party_run_is_deterministic()
        {
            ulong Run()
            {
                var run = SimWorld.StartNightmare(Hundred("starseer", 40), Others("starseer", 41), 12, 77);
                for (int i = 0; i < 1500; i++) run.World.Tick();
                ulong h = run.World.StateHash();
                foreach (var m in run.Members) h = h * 31 + (ulong)BitConverter.SingleToInt32Bits(m.Hero.Pos.X) + (ulong)BitConverter.SingleToInt32Bits(m.Hero.Stats.Hp);
                return h;
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        [Test]
        public void A_follower_world_never_ticks_by_itself()
        {
            var run = SimWorld.StartNightmare(Hundred("ashknight", 50), Others("ashknight", 51), 1, 5);
            var f = run.Members[1].World;
            var pos = f.Hero.Pos;
            int t = f.TickCount;
            f.Tick();
            Assert.That(f.TickCount, Is.EqualTo(t));
            Assert.That(f.Hero.Pos, Is.EqualTo(pos));
            run.World.Tick();
            Assert.That(f.TickCount, Is.EqualTo(run.World.TickCount), "followers keep the dungeon's clock");
        }

        // ---------- party AI ----------

        [Test]
        public void The_tank_takes_most_of_the_blows()
        {
            // 11-25 class balance (docs/design/1125_class_balance.md §5): one run's share swings 0.2–1.0 from seed to seed
            // (before the change 33 of 48 seeds were over half), so the blows are pooled over six runs. The bow and the staff
            // now gain life from ember levels and stay standing, so they take more chip blows than when they dropped: over 48
            // runs the tank's share went 0.53 → 0.43, still about twice the next hero's (0.21).
            var byRole = new Dictionary<PartyRole, float>();
            for (int s = 0; s < 6; s++)
            {
                var run = SimWorld.StartNightmare(Hundred("windhunter", 60 + 2 * s), Others("windhunter", 61 + 2 * s), 8, 12 + s);
                for (int i = 0; i < 2400 && run.State == NightmareState.Running; i++)
                {
                    run.World.Tick();
                    foreach (var ev in run.World.Events)
                        if (ev.Type == SimEventType.Hit && ev.SourceId != 0)
                        {
                            // 11-25 E3: the boss's techniques and the shades it calls hunt the back line on purpose (a barrage
                            // at the farthest hero, minions behind it); the claim here is the pack's blows.
                            var src = run.World.Enemies.FirstOrDefault(x => x.Id == ev.SourceId);
                            if (src == null || src.Boss || src.Hollow) continue;
                            foreach (var m in run.Members)
                                if (ev.TargetId == m.Hero.Id) { byRole.TryGetValue(m.Role, out var v); byRole[m.Role] = v + ev.Value; }
                        }
                }
            }
            float total = byRole.Values.Sum();
            byRole.TryGetValue(PartyRole.Tank, out var tankTaken);
            Assert.That(total, Is.GreaterThan(0f));
            Assert.That(tankTaken / total, Is.GreaterThan(0.4f), "threat ×5 and 도발 keep the pack on the tank");
            foreach (var kv in byRole)
                if (kv.Key != PartyRole.Tank)
                    Assert.That(tankTaken, Is.GreaterThan(kv.Value * 1.5f), $"the tank takes far more than the {kv.Key}");
        }

        [Test]
        public void Enemies_switch_to_the_top_threat_but_not_at_once()
        {
            // Two without a tank (the tank's presence would add threat of its own).
            var run = SimWorld.StartNightmare(Hundred("windhunter", 70), new List<SaveData> { Hundred("starseer", 71) }, 1, 13);
            var w = run.World;
            w.HeroBrainEnabled = false;
            for (int i = 0; i < 5; i++) w.Tick();
            var e = w.SpawnEnemy(EnemyRoster.Acts[5].Ranks[0], w.Hero.Pos + new Vec2(1.5f, 0f), 5000f, 0.01f);
            e.Aggro = true;
            w.Tick();
            int first = w.ThreatTargetOf(e);
            Assert.That(first, Is.GreaterThanOrEqualTo(0));
            // Another hero piles on damage: the enemy turns to it only once the 2 s switch wait is over.
            int other = first == 0 ? 1 : 0;
            var hitter = run.Members[other].World;
            hitter.ApplyHit(e, 1f, Element.None); // a little threat now (an event in the hitter's world this tick)
            int turnedAt = -1;
            for (int i = 0; i < 40; i++)
            {
                hitter.ApplyHit(e, e.Stats.MaxHp * 0.01f, Element.None);
                w.Tick();
                if (w.ThreatTargetOf(e) == other) { turnedAt = i; break; }
            }
            Assert.That(turnedAt, Is.GreaterThanOrEqualTo(0), "the top threat wins in the end");
            Assert.That(turnedAt + 1, Is.GreaterThanOrEqualTo(10), "but not before the switch wait (2 s) is over");
        }

        // ---------- falls, gauge, clock ----------

        [Test]
        public void A_fallen_hero_stands_again_after_15_s_and_costs_30_s()
        {
            var run = SimWorld.StartNightmare(Hundred("ashknight", 80), Others("ashknight", 81), 1, 14);
            var w = run.World;
            w.Tick();
            var m = run.Members[2];
            m.Hero.CheatDeathReady = 1e9; // 불사 would stand it straight back up
            m.Hero.Stats.Hp = 0f;
            w.Tick();
            Assert.That(m.Down, Is.True);
            Assert.That(run.Penalty, Is.EqualTo(Nightmare.DeathPenalty));
            Assert.That(run.Deaths, Is.EqualTo(1));
            Assert.That(run.State, Is.EqualTo(NightmareState.Running), "the others fight on");
            for (int i = 0; i < 160 && m.Down; i++) w.Tick();
            Assert.That(m.Down, Is.False);
            Assert.That(m.Hero.Stats.Hp, Is.GreaterThan(0f));
        }

        [Test]
        public void Everyone_down_ends_the_run()
        {
            var run = SimWorld.StartNightmare(Hundred("starseer", 90), null, 1, 15);
            run.World.Tick();
            run.World.Hero.CheatDeathReady = 1e9;
            run.World.Hero.Stats.Hp = 0f;
            run.World.Tick();
            Assert.That(run.State, Is.EqualTo(NightmareState.Failed));
            Assert.That(run.Result.Wiped, Is.True);
            Assert.That(run.Result.Loot, Is.Empty, "a failed run pays nothing");
        }

        [Test]
        public void The_clock_running_out_fails_the_run()
        {
            var run = SimWorld.StartNightmare(Hundred("oathknight", 91), null, 1, 16);
            run.LimitSeconds = 3.0;
            Play(run, 200);
            Assert.That(run.State, Is.EqualTo(NightmareState.Failed));
            Assert.That(run.Result.Wiped, Is.False);
            Assert.That(run.Result.XpEach, Is.EqualTo(0));
        }

        [Test]
        public void A_full_gauge_opens_the_boss_floor()
        {
            var run = SimWorld.StartNightmare(Hundred("windhunter", 92), null, 1, 17);
            var w = run.World;
            Assert.That(run.Required, Is.GreaterThan(0f));
            Assert.That(w.FloorIndex, Is.EqualTo(Nightmare.FloorIndexOf(0)));
            run.Points = run.Required;
            for (int i = 0; i < 40 && !run.OnBossFloor; i++) w.Tick();
            Assert.That(run.OnBossFloor, Is.True);
            Assert.That(w.FloorIndex, Is.EqualTo(Nightmare.BossFloorIndex));
            Assert.That(w.Enemies, Has.Some.Matches<Enemy>(e => e.Boss && e.Alive));
        }

        [Test]
        public void Tier_1_alone_is_cleared_and_pays_out()
        {
            var lead = Hundred("windhunter", 93);
            var run = SimWorld.StartNightmare(lead, null, 1, 18);
            Play(run);
            Assert.That(run.State, Is.EqualTo(NightmareState.Cleared), "tier 1 is for one 통합 100 hero in act VI gear");
            var r = run.Result;
            Assert.That(r.NextTier, Is.InRange(2, 4));
            Assert.That(r.XpEach, Is.EqualTo(Nightmare.RewardXp(1)));
            Assert.That(r.Loot.Count, Is.GreaterThan(0), "the act boss's shower at least");

            // Handed to the real hero: wick XP, the loot (new uids), the record.
            var real = SimWorld.FromSave(lead);
            long wickXp = real.Hero.WickXp; int wick = real.Hero.WickLevel;
            int uid0 = real.NextItemUid, ash0 = real.Bag.AshShards, bag0 = real.Bag.Items.Count;
            real.ApplyNightmareResult(r, true);
            Assert.That(real.Hero.WickLevel > wick || real.Hero.WickXp > wickXp, Is.True);
            Assert.That(real.NextItemUid, Is.EqualTo(uid0 + r.Loot.Count));
            Assert.That(real.Bag.Items.Count > bag0 || real.Bag.AshShards > ash0, Is.True);
            Assert.That(real.NightmareRecord.BestTier, Is.EqualTo(1));
            Assert.That(real.NightmareRecord.MaxTier, Is.EqualTo(r.NextTier));
            Assert.That(real.NightmareRecord.Runs[0].Cleared, Is.True);
        }

        [Test]
        public void A_tenth_tier_gives_its_unique_once()
        {
            var lead = Hundred("windhunter", 94);
            var party = Others("windhunter", 95);
            var run = SimWorld.StartNightmare(lead, party, 10, 19);
            run.Points = run.Required;
            Play(run);
            Assert.That(run.State, Is.EqualTo(NightmareState.Cleared), "four clear tier 10 with ease");
            Assert.That(run.Result.FirstClear, Is.Not.Null);
            var rec = new NightmareRecord();
            rec.Note(run.Result);
            var again = SimWorld.StartNightmare(lead, party, 10, 19, rec);
            again.Points = again.Required;
            Play(again);
            if (again.State == NightmareState.Cleared) Assert.That(again.Result.FirstClear, Is.Null, "only the first clear");
        }

        // ---------- the record in the save ----------

        [Test]
        public void Record_round_trips_through_a_save()
        {
            var w = new SimWorld(100, "oathknight");
            w.NightmareRecord.Unlocked = true;
            w.NightmareRecord.BestTier = 12;
            w.NightmareRecord.MaxTier = 15;
            w.NightmareRecord.RunCount = 7;
            w.NightmareRecord.FirstClears.Add(10);
            w.NightmareRecord.NoteTime(12, 4321);
            w.NightmareRecord.Runs.Add(new NightmareRunLog { Tier = 12, Cleared = true, Tenths = 4321, Deaths = 2, Party = "oathknight,starseer" });
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var data), Is.True);
            var b = SimWorld.FromSave(data);
            var r = b.NightmareRecord;
            Assert.That(r.Unlocked, Is.True);
            Assert.That(r.BestTier, Is.EqualTo(12));
            Assert.That(r.MaxTier, Is.EqualTo(15));
            Assert.That(r.RunCount, Is.EqualTo(7));
            Assert.That(r.FirstClears, Is.EqualTo(new[] { 10 }));
            Assert.That(r.BestTenthsFor(12), Is.EqualTo(4321));
            Assert.That(r.Runs.Count, Is.EqualTo(1));
            Assert.That(r.Runs[0].Party, Is.EqualTo("oathknight,starseer"));
        }

        [Test]
        public void Old_save_without_a_record_loads_shut_at_tier_1()
        {
            var d = UnityEngine.JsonUtility.FromJson<SaveData>("{\"Seed\":3,\"Level\":4}");
            var w = SimWorld.FromSave(d);
            Assert.That(w.NightmareRecord, Is.Not.Null);
            Assert.That(w.NightmareRecord.Unlocked, Is.False);
            Assert.That(w.NightmareRecord.MaxTier, Is.EqualTo(1));
            Assert.That(w.NightmareUnlocked, Is.False);
        }

        [Test]
        public void Records_merge_to_the_better_of_each()
        {
            var a = new NightmareRecord { Unlocked = true, BestTier = 5, MaxTier = 8, RunCount = 3 };
            a.NoteTime(5, 3000);
            a.FirstClears.Add(10);
            var b = new NightmareRecord { BestTier = 9, MaxTier = 11, RunCount = 6 };
            b.NoteTime(5, 2500);
            b.NoteTime(9, 5000);
            var m = NightmareRecord.Merge(a, b);
            Assert.That(m.Unlocked, Is.True);
            Assert.That(m.BestTier, Is.EqualTo(9));
            Assert.That(m.MaxTier, Is.EqualTo(11));
            Assert.That(m.RunCount, Is.EqualTo(6));
            Assert.That(m.BestTenthsFor(5), Is.EqualTo(2500));
            Assert.That(m.BestTenthsFor(9), Is.EqualTo(5000));
            Assert.That(m.FirstClears, Does.Contain(10));
        }

        // ---------- measurement (design §6 검증) ----------

        static (int clears, int deaths, int wipes, double secs) Ladder(string leader, int tier, int seeds, bool party, string without = null)
        {
            int clears = 0, deaths = 0, wipes = 0;
            double secs = 0;
            for (int s = 0; s < seeds; s++)
            {
                var run = SimWorld.StartNightmare(Hundred(leader, 100 + s), party ? Others(leader, 200 + s, without) : null, tier, 1000 + s * 17);
                Play(run);
                if (run.State == NightmareState.Cleared) { clears++; secs += run.Result.Seconds; }
                if (run.Result != null && run.Result.Wiped) wipes++;
                deaths += run.Deaths;
            }
            return (clears, deaths, wipes, clears > 0 ? secs / clears : 0);
        }

        /// <summary>
        /// The design's targets (§6): tier 1 alone ≥ 90% for every class at 통합 100 in act VI gear, tier 10 alone ≤ 50%,
        /// four together clear tier 25, and without the tank the party falls far more there. Prints the table (design §7).
        /// </summary>
        [Explicit, Test, Timeout(3600000)]
        public void Measure_ladder()
        {
            const int Seeds = 20;
            var sb = new System.Text.StringBuilder("\n| 측정 | 결과 |\n|---|---|\n");
            foreach (var c in Classes)
            {
                var t1 = Ladder(c, 1, Seeds, false);
                var t10 = Ladder(c, 10, Seeds, false);
                sb.Append($"| {c} 혼자 단계 1 | {t1.clears}/{Seeds} 클리어, 평균 {t1.secs:0}s, 사망 {t1.deaths} |\n");
                sb.Append($"| {c} 혼자 단계 10 | {t10.clears}/{Seeds} 클리어, 사망 {t10.deaths} |\n");
                Assert.That(t1.clears, Is.GreaterThanOrEqualTo(Seeds * 9 / 10), c + " tier 1 alone");
                Assert.That(t10.clears, Is.LessThanOrEqualTo(Seeds / 2), c + " tier 10 alone");
            }
            const int PartySeeds = 16;
            var full = Ladder("ashknight", 25, PartySeeds, true);
            var noTank = Ladder("ashknight", 25, PartySeeds, true, "oathknight");
            var noDps = Ladder("ashknight", 25, PartySeeds, true, "windhunter");
            sb.Append($"| 4인 단계 25 | {full.clears}/{PartySeeds} 클리어, 사망 {full.deaths}, 전멸 {full.wipes} |\n");
            sb.Append($"| 탱커 없이 3인 단계 25 | {noTank.clears}/{PartySeeds} 클리어, 사망 {noTank.deaths}, 전멸 {noTank.wipes} |\n");
            sb.Append($"| 바람사냥꾼 없이 3인 단계 25 | {noDps.clears}/{PartySeeds} 클리어, 사망 {noDps.deaths}, 전멸 {noDps.wipes} |\n");
            UnityEngine.Debug.Log(sb.ToString());
            TestContext.WriteLine(sb.ToString());
            Assert.That(full.clears, Is.GreaterThan(0), "four together clear tier 25");
            Assert.That(noTank.deaths, Is.GreaterThan(full.deaths), "without the tank the party falls more");
            Assert.That(noTank.clears, Is.LessThan(full.clears));
        }
    }
}
