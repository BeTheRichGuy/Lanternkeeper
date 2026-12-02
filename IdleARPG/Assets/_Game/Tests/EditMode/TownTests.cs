using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>11-25 돌아갈 마을 (docs/design/1125_town.md).</summary>
    public class TownTests
    {
        static SimWorld Opened(int seed = 61)
        {
            var w = new SimWorld(seed) { HeroBrainEnabled = false, EnemyBrainEnabled = false };
            w.CampUnlocked = true;
            return w;
        }

        static void KillBoss(SimWorld w)
        {
            var boss = w.Enemies.First(e => e.Boss && e.Alive);
            w.ApplyHit(boss, 1e9f, Element.None);
            w.Tick(); // the log reads the kill's events on the next tick
        }

        [Test]
        public void The_town_stays_shut_until_the_first_act_boss()
        {
            var w = new SimWorld(60);
            Assert.That(w.RequestTown(), Is.False);
            w.GoToFloor(5);
            w.Hero.Stats.Hp = 0f;
            w.Tick();
            Assert.That(w.InTown, Is.False, "before the town a death restarts the zone as before");
            Assert.That(w.FloorIndex, Is.EqualTo(4));
        }

        [Test]
        public void A_requested_visit_ends_by_itself_and_goes_back_to_the_floor_left()
        {
            var w = Opened();
            w.GoToFloor(5);
            Assert.That(w.RequestTown(), Is.True);
            Assert.That(w.InTown, Is.True);
            Assert.That(w.TownReason, Is.EqualTo(TownReason.Request));
            Assert.That(w.FloorIndex, Is.EqualTo(5), "the floor the portal leads back to");
            Assert.That(w.Floor.Width, Is.EqualTo(TownMap.Size));
            Assert.That(w.Enemies.Count, Is.EqualTo(0));
            Assert.That(w.Hero.Stats.Hp, Is.EqualTo(w.Hero.Stats.MaxHp));
            int ticks = 0;
            while (w.InTown && ticks < 400) { w.Tick(); ticks++; }
            Assert.That(w.InTown, Is.False);
            Assert.That(ticks, Is.InRange(SimWorld.FirstTownStayTicks, SimWorld.FirstTownStayTicks + 60), "the first stay: about sixteen seconds and the walk to the portal");
            // Critique 15 #12: later arrivals keep the short stay.
            Assert.That(w.RequestTown(), Is.True);
            ticks = 0;
            while (w.InTown && ticks < 400) { w.Tick(); ticks++; }
            Assert.That(ticks, Is.InRange(SimWorld.TownStayTicks, SimWorld.TownStayTicks + 60), "about eight seconds after the first visit");
            Assert.That(w.FloorIndex, Is.EqualTo(5));
            Assert.That(w.Enemies.Count, Is.GreaterThan(0));
        }

        [Test]
        public void Holding_keeps_the_hero_in_town()
        {
            var w = Opened();
            w.RequestTown();
            for (int i = 0; i < 400; i++) { w.HoldTown(); w.Tick(); }
            Assert.That(w.InTown, Is.True);
            w.LeaveTown();
            Assert.That(w.InTown, Is.False);
        }

        [Test]
        public void A_death_wakes_the_hero_in_town_and_leads_back_to_the_checkpoint()
        {
            var w = Opened();
            w.GoToFloor(6);
            w.Hero.Stats.Hp = 0f;
            w.Tick();
            Assert.That(w.InTown, Is.True);
            Assert.That(w.TownReason, Is.EqualTo(TownReason.Death));
            Assert.That(w.Deaths, Is.EqualTo(1));
            Assert.That(w.FloorIndex, Is.EqualTo(4), "the zone's first floor");
            Assert.That(w.Events.Any(e => e.Type == SimEventType.HeroDied), Is.True);
        }

        [Test]
        public void An_act_boss_on_the_way_down_sends_the_hero_home_before_the_next_act()
        {
            var w = Opened();
            w.GoToFloor(SimWorld.ActBossFloorInAct);
            foreach (var room in w.Floor.Rooms) room.Visited = true;
            foreach (var e in w.Enemies.ToList()) w.ApplyHit(e, 1e9f, Element.None);
            for (int i = 0; i < SimWorld.DescendDelayTicks + 5 && !w.InTown; i++) w.Tick();
            Assert.That(w.InTown, Is.True);
            Assert.That(w.TownReason, Is.EqualTo(TownReason.ActBoss));
            Assert.That(w.FloorIndex, Is.EqualTo(SimWorld.ActLength), "the next act's first floor");
            Assert.That(w.LastTownReport.BossName, Is.EqualTo(EnemyRoster.ForAct(0).Boss.Name));
            Assert.That(w.Trophies.Any(t => t.Kind == (int)TrophyKind.ActBoss), Is.True, "the first kill goes in the hall");
        }

        [Test]
        public void The_floor_lock_keeps_farming_the_act_boss_without_going_home()
        {
            var w = Opened();
            w.FloorLock = true;
            w.GoToFloor(SimWorld.ActBossFloorInAct);
            foreach (var room in w.Floor.Rooms) room.Visited = true;
            foreach (var e in w.Enemies.ToList()) w.ApplyHit(e, 1e9f, Element.None);
            for (int i = 0; i < SimWorld.DescendDelayTicks + 5; i++) w.Tick();
            Assert.That(w.InTown, Is.False);
            Assert.That(w.FloorIndex, Is.EqualTo(SimWorld.ActBossFloorInAct));
        }

        [Test]
        public void The_return_card_counts_the_trip()
        {
            var w = Opened();
            w.GoToFloor(2);
            w.Tick();
            int k0 = w.Kills;
            foreach (var e in w.Enemies.Where(x => !x.Boss).Take(5).ToList()) w.ApplyHit(e, 1e9f, Element.None);
            w.Tick();
            w.RequestTown();
            Assert.That(w.LastTownReport.Kills, Is.EqualTo(w.Kills - k0).And.GreaterThan(0));
            Assert.That(w.LastTownReport.Reason, Is.EqualTo(TownReason.Request));
        }

        [Test]
        public void Each_keeper_says_one_new_line_a_visit_and_every_fifth_brings_a_gift()
        {
            var w = Opened();
            w.RequestTown();
            Assert.That(w.HasNewLine(TownSpot.Blacksmith), Is.True);
            Assert.That(w.TownDot(TownSpot.Blacksmith), Is.EqualTo(1), "white: a new line");
            string first = w.HearLine(TownSpot.Blacksmith, out _);
            Assert.That(first, Is.Not.Empty);
            Assert.That(w.HasNewLine(TownSpot.Blacksmith), Is.False, "one a visit");
            Assert.That(w.HearLine(TownSpot.Blacksmith, out _), Is.EqualTo(first), "the same line again until the next visit");
            Assert.That(w.HasNewLine(TownSpot.Board), Is.False, "the board has no keeper");
            int ash0 = w.Bag.AshShards;
            string gift = null;
            foreach (var s in new[] { TownSpot.OilStore, TownSpot.Cartographer, TownSpot.Fire, TownSpot.Altar })
                w.HearLine(s, out gift);
            Assert.That(w.TownLinesCount, Is.EqualTo(5));
            Assert.That(gift, Is.Not.Null);
            Assert.That(w.Bag.AshShards, Is.GreaterThan(ash0));
            w.LeaveTown();
            w.RequestTown();
            Assert.That(w.HasNewLine(TownSpot.Blacksmith), Is.True, "a new visit, a new line");
        }

        [Test]
        public void The_peddler_restocks_every_three_bosses_and_a_shelf_sells_once()
        {
            var w = Opened();
            w.RequestTown();
            w.LeaveTown();
            Assert.That(w.PeddlerRestocks, Is.EqualTo(1), "the first stock comes with the town");
            var first = w.PeddlerStock.Select(o => o.Slot).ToArray();
            Assert.That(first.Distinct().Count(), Is.EqualTo(SimWorld.PeddlerShelves));
            Assert.That(w.PeddlerStock.Count(o => o.Premium), Is.EqualTo(1));
            for (int i = 0; i < SimWorld.PeddlerEvery; i++)
            {
                w.GoToFloor(1 + i);
                KillBoss(w);
            }
            Assert.That(w.PeddlerRestocks, Is.EqualTo(2));
            Assert.That(w.PeddlerBossesLeft, Is.EqualTo(SimWorld.PeddlerEvery));

            w.Bag.AshShards = 100000;
            var shelf = w.PeddlerStock[3];
            int cost = w.PeddlerCost(3);
            Assert.That(cost, Is.GreaterThan(w.GambleCost), "the premium shelf costs more");
            var item = w.BuyStock(3);
            Assert.That(item, Is.Not.Null);
            Assert.That(item.Slot, Is.EqualTo(shelf.Slot));
            Assert.That(item.Rarity, Is.GreaterThanOrEqualTo(Rarity.Rare));
            Assert.That(w.Bag.AshShards, Is.EqualTo(100000 - cost));
            Assert.That(w.BuyStock(3), Is.Null, "sold");
        }

        [Test]
        public void The_board_follows_the_date_and_pays_once_at_a_hundred_points()
        {
            var w = Opened();
            w.SetToday(20261125);
            Assert.That(w.BoardDay, Is.EqualTo(20261125));
            Assert.That(w.BoardTasks.Sum(t => t.Points), Is.EqualTo(140));
            Assert.That(w.BoardTasks.Select(t => t.Kind).Distinct().Count(), Is.EqualTo(5));
            var again = Opened();
            again.SetToday(20261125);
            Assert.That(again.BoardTasks.Select(t => t.Kind), Is.EqualTo(w.BoardTasks.Select(t => t.Kind)), "same day, same board");
            Assert.That(w.ClaimBoard(out _, out _), Is.Null, "not before a hundred points");
            foreach (var t in w.BoardTasks.OrderByDescending(t => t.Points).Take(3)) t.Progress = t.Target; // 40 + 30 + 30
            Assert.That(w.BoardReady, Is.True);
            int oil = w.Bag.LanternOil;
            var chest = w.ClaimBoard(out int ash, out int gotOil);
            Assert.That(chest, Is.Not.Null);
            Assert.That(chest.Rarity, Is.GreaterThanOrEqualTo(Rarity.Legendary));
            Assert.That(ash, Is.GreaterThan(0));
            Assert.That(w.Bag.LanternOil, Is.EqualTo(oil + gotOil));
            Assert.That(w.ClaimBoard(out _, out _), Is.Null, "once a board");
            w.SetToday(20261126);
            Assert.That(w.BoardClaimed, Is.False, "a new day, a new board — nothing carried, nothing lost");
            Assert.That(w.BoardTasks.All(t => t.Progress == 0), Is.True);
        }

        [Test]
        public void The_board_counts_kills_from_the_hunt()
        {
            var w = Opened();
            w.SetToday(20261127);
            w.GoToFloor(2);
            w.Tick();
            foreach (var e in w.Enemies.Where(x => !x.Boss).Take(4).ToList()) w.ApplyHit(e, 1e9f, Element.None);
            w.Tick();
            var kills = w.BoardTasks.FirstOrDefault(t => t.Kind == BoardKind.Kills);
            if (kills != null) Assert.That(kills.Progress, Is.GreaterThanOrEqualTo(4));
            KillBoss(w);
            var bosses = w.BoardTasks.FirstOrDefault(t => t.Kind == BoardKind.Bosses);
            if (bosses != null) Assert.That(bosses.Progress, Is.EqualTo(1));
            Assert.That(kills != null || bosses != null, Is.True, "the day has a kill or a boss job (seed and date picked so)");
        }

        [Test]
        public void Town_state_survives_a_save()
        {
            var a = Opened();
            a.SetToday(20261125);
            a.BoardTasks[0].Progress = 1;
            a.RequestTown();
            a.HearLine(TownSpot.Fire, out _);
            a.LeaveTown();
            a.GoToFloor(SimWorld.ActBossFloorInAct);
            foreach (var room in a.Floor.Rooms) room.Visited = true;
            foreach (var e in a.Enemies.ToList()) a.ApplyHit(e, 1e9f, Element.None);
            a.Tick();
            a.PeddlerStock[1].Sold = true;
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(a.ToSave()), out var data), Is.True);
            var b = SimWorld.FromSave(data);
            Assert.That(b.TownVisits, Is.EqualTo(a.TownVisits));
            Assert.That(b.TownLinesHeard, Is.EquivalentTo(a.TownLinesHeard));
            Assert.That(b.TownLinesCount, Is.EqualTo(1));
            Assert.That(b.BoardDay, Is.EqualTo(20261125));
            Assert.That(b.BoardTasks.Select(t => (t.Kind, t.Target, t.Points, t.Progress)), Is.EqualTo(a.BoardTasks.Select(t => (t.Kind, t.Target, t.Points, t.Progress))));
            Assert.That(b.PeddlerRestocks, Is.EqualTo(a.PeddlerRestocks));
            Assert.That(b.PeddlerStock, Is.EqualTo(a.PeddlerStock));
            Assert.That(b.Trophies.Select(t => t.Id), Is.EqualTo(a.Trophies.Select(t => t.Id)));
            Assert.That(b.TrophiesSeen, Is.EqualTo(a.TrophiesSeen));
            Assert.That(b.InTown, Is.False, "a load always starts on the floor");
        }

        [Test]
        public void A_save_made_in_town_loads_onto_the_floor_the_portal_leads_to()
        {
            var a = Opened();
            a.GoToFloor(7);
            a.RequestTown();
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(a.ToSave()), out var data), Is.True);
            var b = SimWorld.FromSave(data);
            Assert.That(b.FloorIndex, Is.EqualTo(7));
            Assert.That(b.Floor.Width, Is.Not.EqualTo(TownMap.Size));
        }

        [Test]
        public void An_old_save_loads_with_its_finds_already_in_the_hall()
        {
            var d = UnityEngine.JsonUtility.FromJson<SaveData>("{\"Seed\":3,\"Level\":20,\"CampUnlocked\":true,\"DeepestActCleared\":1,\"FloorIndex\":27}");
            var w = SimWorld.FromSave(d);
            Assert.That(w.TrophyCount(TrophyKind.ActBoss), Is.EqualTo(2));
            Assert.That(w.TrophiesSeen, Is.EqualTo(w.Trophies.Count), "old news wears no NEW");
            Assert.That(w.TownVisits, Is.EqualTo(0));
            Assert.That(w.BoardDay, Is.EqualTo(0));
            Assert.That(w.PeddlerRestocks, Is.EqualTo(1), "the town's first stock");
        }

        [Test]
        public void The_nightmare_door_calls_once_it_is_open_and_never_walked_through()
        {
            var w = Opened();
            w.RequestTown();
            Assert.That(w.TownDot(TownSpot.NightGate), Is.EqualTo(0), "shut before 통합 100");
            Assert.That(w.HasNewLine(TownSpot.NightGate), Is.False, "the door has no keeper");
            w.NightmareRecord.Unlocked = true;
            Assert.That(w.TownDot(TownSpot.NightGate), Is.EqualTo(2));
            w.NightmareRecord.RunCount = 1;
            Assert.That(w.TownDot(TownSpot.NightGate), Is.EqualTo(0), "once walked through it no longer calls");
        }

        [Test]
        public void The_golden_run_never_reaches_the_town()
        {
            var w = new SimWorld(2026);
            for (int i = 0; i < 3000; i++) w.Tick();
            Assert.That(w.TownVisits, Is.EqualTo(0));
            Assert.That(w.CampUnlocked, Is.False);
        }
    }
}
