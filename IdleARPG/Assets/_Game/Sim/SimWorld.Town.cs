using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    public enum TownReason { None, ActBoss, Death, Request, Return }

    /// <summary>The town's places: the six old camp stations in CampPanel's tab order, then the board, the trophy hall and
    /// the nightmare door (11-25: 악몽 던전's way in, SimWorld.Nightmare).</summary>
    public enum TownSpot { Blacksmith, OilStore, Cartographer, Fire, Altar, Peddler, Board, Trophy, NightGate }

    public enum TrophyKind { Unique, StarLegend, ActBoss, GoldMedal, Mythic } // 11-25: Mythic appended (saved as ints)

    public enum BoardKind { Kills, Bosses, Elites, Element, Ash, Floors, Events }

    /// <summary>One of the day's five jobs on the board (P1-2): counted by the hunt, never by the clock.</summary>
    public sealed class BoardTask
    {
        public BoardKind Kind;
        public Element Elem;
        public int Target, Points, Progress;
        public bool Done => Progress >= Target;
    }

    /// <summary>One shelf of the peddler (P1-1): an unidentified piece of this slot; the premium shelf is rare or better.</summary>
    public struct PeddlerOffer
    {
        public Slot Slot;
        public bool Premium, Sold;
    }

    /// <summary>A trophy on the hall's shelves (P1-3). Plain fields: it is saved as it is.</summary>
    [Serializable]
    public sealed class TrophyEntry
    {
        public int Kind;
        public string Id = "", Name = "", BaseId = "", UniqueId = "";
        public int Rarity;
    }

    /// <summary>What one trip down brought back (P0-1, the return card): from leaving the town to coming back.</summary>
    public sealed class TownReport
    {
        public TownReason Reason;
        public int Kills, LevelFrom, LevelTo, Milestones, Floors, Salvaged, SalvageAsh;
        public double Seconds;
        public string BossName;
        public readonly List<Item> Finds = new List<Item>();
    }

    /// <summary>
    /// The town (docs/design/1125_town.md): one fixed diorama behind a portal. A 16×16 sand floor, open in front, with the
    /// six stations, the board and the trophy hall round a plaza. Cells, not pixels: the view draws the pictures on them.
    /// </summary>
    public static class TownMap
    {
        public const int Size = 16;
        public static readonly Vec2 Portal = new Vec2(13.1f, 13.1f);
        public static readonly Vec2 Plaza = new Vec2(9.0f, 9.0f);
        /// <summary>Where each <see cref="TownSpot"/> stands (the picture's foot).</summary>
        public static readonly Vec2[] Spots =
        {
            new Vec2(2.6f, 6.2f),   // 대장장이: left back wall
            new Vec2(2.6f, 10.4f),  // 기름 저장고
            new Vec2(10.4f, 2.6f),  // 지도 제작자: right back wall
            new Vec2(7.4f, 7.4f),   // 모닥불: the plaza's heart
            new Vec2(6.2f, 2.6f),   // 변환 제단
            new Vec2(12.6f, 5.0f),  // 수상한 행상인: the tent on the right
            new Vec2(4.4f, 13.4f),  // 게시판: the stele on the left
            new Vec2(2.6f, 2.6f),   // 전시관: the back corner
            new Vec2(13.6f, 1.7f),  // 악몽의 문: the far end of the right cliff, away from the warm plaza
        };

        /// <summary>Where the hero stops to look at a place: a step out from it toward the plaza.</summary>
        public static Vec2 Front(TownSpot s)
        {
            var p = Spots[(int)s];
            if (s == TownSpot.Fire) return new Vec2(p.X + 1.3f, p.Y + 1.3f);
            var d = Plaza - p;
            float len = (float)Math.Sqrt(d.X * d.X + d.Y * d.Y);
            return len < 1e-3f ? p : new Vec2(p.X + d.X / len * 1.7f, p.Y + d.Y / len * 1.7f);
        }

        /// <summary>The town's floor: every cell from 1 to 14 walkable (the back rows stay rock, so the view draws cliffs there).</summary>
        public static Floor Build()
        {
            var f = new Floor(Size, Size);
            var all = new GridRect(1, 1, Size - 2, Size - 2);
            f.Carve(all);
            f.Rooms.Add(new Room { Id = 0, Kind = RoomKind.Start, Rect = all, Visited = true, Cleared = true });
            return f;
        }
    }

    public sealed partial class SimWorld
    {
        // ---------- 오가기 (§4) ----------

        /// <summary>The town opens with the old camp: the first act boss.</summary>
        public bool TownUnlocked => CampUnlocked;
        public bool InTown { get; private set; }
        public TownReason TownReason { get; private set; }
        /// <summary>Arrivals in the town (saved): one new line per place per visit.</summary>
        public int TownVisits { get; private set; }
        /// <summary>The trip that ended with the last arrival (the return card).</summary>
        public TownReport LastTownReport { get; private set; }
        /// <summary>
        /// 8 s of nothing in the town and the hero walks back down (§4: the idle hunt must not stall). Any input holds it
        /// (<see cref="HoldTown"/>). The 20 h runs measure what the stays cost.
        /// </summary>
        public const int TownStayTicks = 80;
        /// <summary>Critique 15 #12: the first arrival stays twice as long — its return card has the most to read.</summary>
        public const int FirstTownStayTicks = 160;
        /// <summary>The stay of this arrival: <see cref="FirstTownStayTicks"/> on the first, <see cref="TownStayTicks"/> after.</summary>
        public int StayTicks => TownVisits <= 1 ? FirstTownStayTicks : TownStayTicks;
        public const float TownWalk = 0.6f;
        public bool TownLeaving { get; private set; }
        public double TownStayLeft => InTown && !TownLeaving ? Math.Max(0, StayTicks - _townIdle) * (double)Dt : 0.0;

        int _townIdle;
        readonly List<Vec2> _townTour = new List<Vec2>();

        /// <summary>Player request (HUD button / Y): through the portal now. False while locked or already there.</summary>
        public bool RequestTown()
        {
            if (!TownUnlocked || InTown) return false;
            EnterTown(TownReason.Request, FloorIndex);
            return true;
        }

        /// <summary>
        /// Into the town; <paramref name="returnFloor"/> is where the portal leads back (the floor left, the checkpoint after a
        /// death, the next floor after an act boss). FloorIndex already names it while the town is up, so a save made in the
        /// town loads straight onto it.
        /// </summary>
        public bool EnterTown(TownReason reason, int returnFloor)
        {
            if (!TownUnlocked) return false;
            if (!_expStarted) StartExpedition();
            var r = new TownReport
            {
                Reason = reason, Kills = Kills - _expKills0, LevelFrom = _expLevel0, LevelTo = Hero.Level,
                Milestones = Milestones - _expMilestones0, Floors = _expFloors, Seconds = Time - _expTime0,
                BossName = reason == TownReason.ActBoss ? ActNow.Boss?.Name : null,
            };
            r.Finds.AddRange(_expFinds);

            FloorIndex = Math.Max(0, returnFloor);
            Floor = TownMap.Build();
            _enemies.Clear();
            _spawnLater.Clear();
            ClearTelegraphs();
            ResetSkillState();
            ResetEvents();
            _path.Clear();
            _exploreRoom = null;
            _descendAtTick = -1;
            Hero.Pos = Hero.PrevPos = TownMap.Portal;
            Hero.Facing = (TownMap.Plaza - TownMap.Portal).Normalized;
            Hero.Alive = true;
            Hero.Stats.Hp = Hero.Stats.MaxHp;

            InTown = true;
            TownReason = reason;
            TownVisits++;
            _townIdle = 0;
            TownLeaving = false;
            TownMaintenance(r);
            EnsureStock();
            LastTownReport = r;
            PlanTour();
            return true;
        }

        /// <summary>Through the portal again, back to <see cref="FloorIndex"/> (GoToFloor leaves the town state).</summary>
        public void LeaveTown()
        {
            if (!InTown) return;
            GoToFloor(FloorIndex);
            StartExpedition();
        }

        /// <summary>The player is doing something here (a window, the mouse): the stay starts over, even on the way out.</summary>
        public void HoldTown()
        {
            if (!InTown) return;
            _townIdle = 0;
            if (TownLeaving) { TownLeaving = false; _townTour.Clear(); _townTour.Add(TownMap.Plaza); }
        }

        /// <summary>A place was clicked: the hero walks over to it.</summary>
        public void TownWalkTo(TownSpot s)
        {
            if (!InTown) return;
            HoldTown();
            _townTour.Clear();
            _townTour.Add(TownMap.Front(s));
        }

        /// <summary>The idle stroll: the plaza, then up to two places with something on them (gold first), then the plaza.</summary>
        void PlanTour()
        {
            _townTour.Clear();
            _townTour.Add(TownMap.Plaza);
            int added = 0;
            for (int want = 2; want >= 1 && added < 2; want--)
                for (int i = 0; i <= (int)TownSpot.NightGate && added < 2; i++)
                    if (TownDot((TownSpot)i) == want) { _townTour.Add(TownMap.Front((TownSpot)i)); added++; }
            if (added > 0) _townTour.Add(TownMap.Plaza);
        }

        void TickTownBody()
        {
            TrackEfficiency();
            if (TownLeaving)
            {
                MoveHeroToward(TownMap.Portal, TownWalk);
                if (Vec2.Dist(Hero.Pos, TownMap.Portal) < 0.25f) LeaveTown();
                return;
            }
            if (++_townIdle >= StayTicks) { TownLeaving = true; return; }
            if (_townTour.Count == 0) return;
            MoveHeroToward(_townTour[0], TownWalk);
            if (Vec2.Dist(Hero.Pos, _townTour[0]) < 0.2f) _townTour.RemoveAt(0);
        }

        /// <summary>§4 자동 정비: once per arrival, the hunt's own rules — junk in the bag to ash, then the best worn.</summary>
        void TownMaintenance(TownReport r)
        {
            int ash0 = Bag.AshShards;
            for (int i = Bag.Items.Count - 1; i >= 0; i--)
            {
                var it = Bag.Items[i];
                if (!IsJunk(it) || InOtherLoadout(it)) continue;
                Bag.AshShards += LootFilter.SalvageValue(it);
                Bag.Items.RemoveAt(i);
                r.Salvaged++;
            }
            r.SalvageAsh = Bag.AshShards - ash0;
            ReequipFromBag();
        }

        // ---------- the trip's record (P0-1) and the counters behind the board, the peddler and the hall ----------

        bool _expStarted;
        int _expKills0, _expLevel0, _expMilestones0, _expFloors;
        double _expTime0;
        readonly List<Item> _expFinds = new List<Item>();
        int _logKills = -1, _logAsh = -1;

        void StartExpedition()
        {
            _expStarted = true;
            _expKills0 = Kills;
            _expLevel0 = Hero.Level;
            _expMilestones0 = Milestones;
            _expFloors = 0;
            _expTime0 = Time;
            _expFinds.Clear();
        }

        /// <summary>
        /// Every tick, after the hunt: reads this tick's events into the trip record, the board, the peddler's boss count
        /// and the trophy hall. Reads only — no random draw, nothing the hunt itself looks at (the golden run is untouched).
        /// </summary>
        void TickTownLog()
        {
            if (!_expStarted) StartExpedition();
            int dKills = _logKills < 0 ? 0 : Math.Max(0, Kills - _logKills);
            int dAsh = _logAsh < 0 ? 0 : Math.Max(0, Bag.AshShards - _logAsh);
            _logKills = Kills;
            _logAsh = Bag.AshShards;
            if (InTown) return;
            bool board = BoardDay != 0 && !BoardClaimed && CampUnlocked;
            if (board) { Board(BoardKind.Kills, dKills); Board(BoardKind.Ash, dAsh); }
            if (Events.Count == 0) return;
            foreach (var ev in Events)
            {
                switch (ev.Type)
                {
                    case SimEventType.Death:
                    {
                        if (ev.TargetId == Hero.Id) break;
                        Enemy e = null;
                        foreach (var x in _enemies) if (x.Id == ev.TargetId) { e = x; break; }
                        if (e == null || e.Summoned) break;
                        if (e.Boss)
                        {
                            if (CampUnlocked && ++PeddlerBosses >= PeddlerEvery) Restock();
                            if (board) Board(BoardKind.Bosses, 1);
                            if (IsActBossFloor) AddTrophy(TrophyKind.ActBoss, "act" + ActLoop, e.Def.Name, "", "", -1);
                        }
                        if (board && (e.Elite || e.Champion)) Board(BoardKind.Elites, 1);
                        if (board && ev.KillElem != Element.None) BoardElement(ev.KillElem);
                        break;
                    }
                    case SimEventType.FloorCleared:
                        _expFloors++;
                        if (board) Board(BoardKind.Floors, 1);
                        break;
                    case SimEventType.EventResolved:
                        if (board) Board(BoardKind.Events, 1);
                        break;
                    case SimEventType.Medal:
                        if (ev.Value >= 3) AddTrophy(TrophyKind.GoldMedal, ev.SkillId ?? "", ev.SkillId ?? "", "", "", -1);
                        break;
                    case SimEventType.Drop:
                    {
                        var it = ev.Item;
                        if (it == null || it.Rarity < Rarity.Legendary) break;
                        if (_expFinds.Count < 8) _expFinds.Add(it);
                        if (it.Rarity == Rarity.Unique && !string.IsNullOrEmpty(it.UniqueId))
                            AddTrophy(TrophyKind.Unique, it.UniqueId, it.Name, it.BaseId, it.UniqueId, (int)it.Rarity);
                        else if (it.Rarity == Rarity.Legendary && it.GreaterCount > 0)
                            AddTrophy(TrophyKind.StarLegend, it.Slot.ToString(), it.Name, it.BaseId, "", (int)it.Rarity);
                        break;
                    }
                }
            }
        }

        // ---------- 방문 한 번에 한마디 (P0-2) ----------

        public readonly HashSet<string> TownLinesHeard = new HashSet<string>();
        /// <summary>New lines heard in all (saved): every fifth brings a small handful of materials.</summary>
        public int TownLinesCount { get; private set; }
        readonly int[] _lineVisit = { -1, -1, -1, -1, -1, -1, -1, -1, -1 };
        readonly string[] _lastLine = new string[9];

        TownLine NextLine(TownSpot s)
        {
            TownLine best = null;
            foreach (var l in TownText.Lines)
                if (l.Speaker == s && !TownLinesHeard.Contains(l.Id) && (best == null || l.Priority > best.Priority) && l.When(this))
                    best = l;
            return best;
        }

        /// <summary>The place's keeper has something new to say on this visit (the white dot).</summary>
        public bool HasNewLine(TownSpot s) =>
            InTown && TownText.Speakers[(int)s].Length > 0 && _lineVisit[(int)s] != TownVisits && NextLine(s) != null;

        /// <summary>
        /// The keeper speaks (the place was opened): a new line if this visit still has one — it is kept as heard — else the
        /// last one again. <paramref name="gift"/> names the handful of ash or oil every fifth new line brings.
        /// </summary>
        public string HearLine(TownSpot s, out string gift)
        {
            gift = null;
            int i = (int)s;
            if (TownText.Speakers[i].Length == 0) return null;
            var l = InTown && _lineVisit[i] != TownVisits ? NextLine(s) : null;
            if (l != null)
            {
                TownLinesHeard.Add(l.Id);
                _lineVisit[i] = TownVisits;
                _lastLine[i] = l.Text;
                if (++TownLinesCount % 5 == 0)
                {
                    if (TownLinesCount % 10 == 0) { Bag.LanternOil += 1; gift = "등불 기름 +1"; }
                    else { int ash = MilestoneAsh(AreaLevel); Bag.AshShards += ash; gift = $"잿 파편 +{ash}"; }
                }
                return l.Text;
            }
            if (_lastLine[i] != null) return _lastLine[i];
            foreach (var x in TownText.Lines) if (x.Speaker == s && TownLinesHeard.Contains(x.Id)) _lastLine[i] = x.Text;
            if (_lastLine[i] == null) foreach (var x in TownText.Lines) if (x.Speaker == s) { _lastLine[i] = x.Text; break; }
            return _lastLine[i];
        }

        // ---------- 행상인 입고 (P1-1): new shelves every three bosses, never by the clock ----------

        public const int PeddlerEvery = 3, PeddlerShelves = 4;
        public readonly PeddlerOffer[] PeddlerStock = new PeddlerOffer[PeddlerShelves];
        public int PeddlerRestocks { get; private set; }
        /// <summary>Bosses (floor bosses too) since the last new stock.</summary>
        public int PeddlerBosses { get; private set; }
        int _peddlerSeen;

        public int PeddlerBossesLeft => Math.Max(0, PeddlerEvery - PeddlerBosses);

        /// <summary>New shelves: four different slots, the last one rare or better. A stream of its own (seed, stock number).</summary>
        void Restock()
        {
            PeddlerBosses = 0;
            PeddlerRestocks++;
            FillStock();
        }

        void FillStock()
        {
            var rng = new SimRng(unchecked((ulong)_seed * 2654435761UL + (ulong)PeddlerRestocks * 40503UL + 11UL));
            var slots = new List<Slot>();
            for (int s = 0; s <= (int)Slot.Amulet; s++) slots.Add((Slot)s);
            for (int i = 0; i < PeddlerShelves; i++)
            {
                int k = rng.Range(0, slots.Count);
                PeddlerStock[i] = new PeddlerOffer { Slot = slots[k], Premium = i == PeddlerShelves - 1 };
                slots.RemoveAt(k);
            }
        }

        /// <summary>The first stock comes when the town opens (a save from before the town gets it on load).</summary>
        void EnsureStock()
        {
            if (PeddlerRestocks == 0 && CampUnlocked) { PeddlerRestocks = 1; FillStock(); }
        }

        public int PeddlerCost(int shelf) => PeddlerStock[shelf].Premium ? GambleCost * 5 / 2 : GambleCost;

        /// <summary>Buys a shelf: an unidentified piece of its slot (magic or better, the premium one rare or better).</summary>
        public Item BuyStock(int shelf)
        {
            EnsureStock();
            if (shelf < 0 || shelf >= PeddlerShelves || PeddlerStock[shelf].Sold || !Pay((PeddlerCost(shelf), 0))) return null;
            PeddlerStock[shelf].Sold = true;
            return DropItem(Hero.Pos, PeddlerStock[shelf].Premium ? Rarity.Rare : Rarity.Magic, PeddlerStock[shelf].Slot, 150f);
        }

        public void MarkPeddlerSeen() => _peddlerSeen = PeddlerRestocks;
        /// <summary>New shelves the player has not looked at yet (and something still on them).</summary>
        public bool PeddlerNew
        {
            get
            {
                if (_peddlerSeen == PeddlerRestocks) return false;
                foreach (var o in PeddlerStock) if (!o.Sold) return true;
                return false;
            }
        }

        // ---------- 오늘의 게시판 (P1-2): by the real date, any jobs to 100 points, a chest; no streaks, nothing lost ----------

        public const int BoardGoal = 100;
        static readonly int[] BoardPointsByRank = { 20, 20, 30, 30, 40 };
        public readonly BoardTask[] BoardTasks = new BoardTask[5];
        /// <summary>yyyymmdd of the board on the wall; 0 = none yet (head-less runs never set a day).</summary>
        public int BoardDay { get; private set; }
        public bool BoardClaimed { get; private set; }
        int _boardSeenDay;

        public int BoardPoints
        {
            get
            {
                int p = 0;
                foreach (var t in BoardTasks) if (t != null && t.Done) p += t.Points;
                return p;
            }
        }

        public bool BoardReady => BoardDay != 0 && !BoardClaimed && BoardPoints >= BoardGoal;

        /// <summary>
        /// The view tells the Sim the local date (yyyymmdd). A new date puts up a new board; yesterday's simply comes down —
        /// no streak, no carry-over, nothing to lose.
        /// </summary>
        public void SetToday(int day)
        {
            if (day <= 0 || day == BoardDay || !CampUnlocked) return;
            BoardDay = day;
            BoardClaimed = false;
            var rng = new SimRng(unchecked((ulong)day * 0x9E3779B97F4A7C15UL + (ulong)_seed * 31UL + 5UL));
            var kinds = new List<BoardKind> { BoardKind.Kills, BoardKind.Bosses, BoardKind.Elites, BoardKind.Ash, BoardKind.Floors, BoardKind.Events };
            var elem = RingElement();
            if (elem != Element.None) kinds.Add(BoardKind.Element);
            var points = new List<int>(BoardPointsByRank);
            for (int i = 0; i < BoardTasks.Length; i++)
            {
                int k = rng.Range(0, kinds.Count), p = rng.Range(0, points.Count);
                var kind = kinds[k];
                int pts = points[p];
                kinds.RemoveAt(k);
                points.RemoveAt(p);
                BoardTasks[i] = new BoardTask { Kind = kind, Elem = elem, Points = pts, Target = BoardTarget(kind, pts) };
            }
            Array.Sort(BoardTasks, (a, b) => a.Points != b.Points ? a.Points.CompareTo(b.Points) : a.Kind.CompareTo(b.Kind));
        }

        /// <summary>About ten to twenty minutes of hunting for a 20-point job; 30 and 40 ask 1.5× and 2× that.</summary>
        int BoardTarget(BoardKind k, int points)
        {
            int b;
            switch (k)
            {
                case BoardKind.Kills: b = 500; break;
                case BoardKind.Bosses: b = 3; break;
                case BoardKind.Elites: b = 8; break;
                case BoardKind.Element: b = 250; break;
                case BoardKind.Ash: b = MilestoneAsh(AreaLevel) * 4; break;
                case BoardKind.Floors: b = 3; break;
                default: b = 2; break;
            }
            return Math.Max(1, (int)Math.Round(b * points / 20.0));
        }

        /// <summary>The element most of the ring's skills carry (the board only asks for one the hero can deal).</summary>
        Element RingElement()
        {
            var n = new int[6];
            foreach (var s in Hero.Ring.Slots) if (s != null && s.Elem != Element.None) n[(int)s.Elem]++;
            int best = 0;
            for (int i = 1; i < n.Length; i++) if (n[i] > n[best]) best = i;
            return n[best] > 0 ? (Element)best : Element.None;
        }

        void Board(BoardKind k, int add)
        {
            if (add <= 0) return;
            foreach (var t in BoardTasks)
                if (t != null && t.Kind == k && t.Progress < t.Target) t.Progress = Math.Min(t.Target, t.Progress + add);
        }

        void BoardElement(Element e)
        {
            foreach (var t in BoardTasks)
                if (t != null && t.Kind == BoardKind.Element && t.Elem == e && t.Progress < t.Target) t.Progress++;
        }

        /// <summary>The day's chest: a legendary, a few days' ash and two oil. Once a board.</summary>
        public Item ClaimBoard(out int ash, out int oil)
        {
            ash = oil = 0;
            if (!BoardReady) return null;
            BoardClaimed = true;
            ash = MilestoneAsh(AreaLevel) * 4;
            oil = 2;
            Bag.AshShards += ash;
            Bag.LanternOil += oil;
            return DropItem(Hero.Pos, Rarity.Legendary);
        }

        public void MarkBoardSeen() => _boardSeenDay = BoardDay;

        // ---------- 전시관 (P1-3) ----------

        public readonly List<TrophyEntry> Trophies = new List<TrophyEntry>();
        public int TrophiesSeen { get; private set; }

        void AddTrophy(TrophyKind kind, string id, string name, string baseId, string uniqueId, int rarity)
        {
            foreach (var t in Trophies) if (t.Kind == (int)kind && t.Id == id) return;
            Trophies.Add(new TrophyEntry { Kind = (int)kind, Id = id ?? "", Name = name ?? "", BaseId = baseId ?? "", UniqueId = uniqueId ?? "", Rarity = rarity });
        }

        public int TrophyCount(TrophyKind kind)
        {
            int n = 0;
            foreach (var t in Trophies) if (t.Kind == (int)kind) n++;
            return n;
        }

        public void MarkTrophiesSeen() => TrophiesSeen = Trophies.Count;

        /// <summary>A save from before the hall: what it already holds goes on the shelves (seen, so no NEW for old news).</summary>
        void BackfillTrophies()
        {
            for (int a = 0; a <= Hero.DeepestActCleared && a < EnemyRoster.Acts.Length; a++)
                AddTrophy(TrophyKind.ActBoss, "act" + a, EnemyRoster.ForAct(a).Boss?.Name ?? "막 보스", "", "", -1);
            foreach (var id in SeenUniques)
            {
                var u = ItemData.Unique(id);
                if (u != null) AddTrophy(TrophyKind.Unique, id, u.Name, u.BaseId, id, (int)Rarity.Unique);
            }
            TrophiesSeen = Trophies.Count;
        }

        // ---------- 상태 점 (§3: one dot per place, gold = something to do, white = a new line) ----------

        /// <summary>0 none, 1 white (a new line), 2 gold (something to do or collect). Gold wins: one dot only.</summary>
        public int TownDot(TownSpot s)
        {
            if (!TownUnlocked) return 0;
            bool Covers((int ash, int oil) c) => Bag.AshShards >= c.ash && Bag.LanternOil >= c.oil;
            bool gold;
            switch (s)
            {
                case TownSpot.OilStore: gold = OilStoreLevel < MaxOilStore && Covers(OilStoreCost(OilStoreLevel)); break;
                case TownSpot.Cartographer: gold = CartographerLevel < MaxCartographer && Covers(CartographerCost(CartographerLevel)); break;
                case TownSpot.Fire: gold = CanRebirth; break;
                case TownSpot.Altar:
                    gold = (TransmuteFrom != Rune.None && Bag.AshShards >= TransmuteAsh) || (LegendaryRecipeFrom != null && Covers(LegendaryRecipeCost));
                    break;
                case TownSpot.Peddler: gold = PeddlerNew; break;
                case TownSpot.Board: gold = BoardDay != 0 && (BoardReady || _boardSeenDay != BoardDay); break;
                case TownSpot.Trophy: gold = Trophies.Count > TrophiesSeen; break;
                // The door calls only once: open and never yet walked through.
                case TownSpot.NightGate: gold = NightmareUnlocked && NightmareRecord.RunCount == 0; break;
                default: gold = false; break;
            }
            return gold ? 2 : HasNewLine(s) ? 1 : 0;
        }

        /// <summary>The HUD's town button wears one dot for the whole town (§3 research rule: one summary, no clocks).</summary>
        public bool TownHasNews
        {
            get
            {
                if (!TownUnlocked) return false;
                for (int i = 0; i <= (int)TownSpot.NightGate; i++)
                    if (i != (int)TownSpot.Board && TownDot((TownSpot)i) == 2) return true; // a new day alone does not call
                return BoardReady;
            }
        }

        // ---------- save ----------

        void WriteTown(SaveData s)
        {
            s.TownVisits = TownVisits;
            s.TownLinesHeard.AddRange(TownLinesHeard);
            s.TownLinesCount = TownLinesCount;
            s.PeddlerRestocks = PeddlerRestocks;
            s.PeddlerBosses = PeddlerBosses;
            s.PeddlerSeen = _peddlerSeen;
            foreach (var o in PeddlerStock) s.PeddlerStock.Add((int)o.Slot * 4 + (o.Premium ? 2 : 0) + (o.Sold ? 1 : 0));
            s.BoardDay = BoardDay;
            s.BoardClaimed = BoardClaimed;
            s.BoardSeenDay = _boardSeenDay;
            foreach (var t in BoardTasks)
                if (t != null) { s.BoardKinds.Add((int)t.Kind); s.BoardElems.Add((int)t.Elem); s.BoardTargets.Add(t.Target); s.BoardPoints.Add(t.Points); s.BoardProgress.Add(t.Progress); }
            s.Trophies.AddRange(Trophies);
            s.TrophiesSeen = TrophiesSeen;
            s.TownSaved = true;
        }

        void ReadTown(SaveData s)
        {
            TownVisits = Math.Max(0, s.TownVisits);
            if (s.TownLinesHeard != null) foreach (var id in s.TownLinesHeard) TownLinesHeard.Add(id);
            TownLinesCount = Math.Max(0, s.TownLinesCount);
            PeddlerRestocks = Math.Max(0, s.PeddlerRestocks);
            PeddlerBosses = Math.Max(0, Math.Min(PeddlerEvery - 1, s.PeddlerBosses));
            _peddlerSeen = s.PeddlerSeen;
            if (s.PeddlerStock != null && s.PeddlerStock.Count == PeddlerShelves)
                for (int i = 0; i < PeddlerShelves; i++)
                {
                    int v = s.PeddlerStock[i];
                    PeddlerStock[i] = new PeddlerOffer { Slot = (Slot)Math.Max(0, Math.Min((int)Slot.Amulet, v / 4)), Premium = (v & 2) != 0, Sold = (v & 1) != 0 };
                }
            else if (PeddlerRestocks > 0) FillStock();
            EnsureStock();
            if (s.BoardDay > 0 && s.BoardKinds != null && s.BoardKinds.Count == BoardTasks.Length && s.BoardTargets?.Count == BoardTasks.Length
                && s.BoardPoints?.Count == BoardTasks.Length && s.BoardProgress?.Count == BoardTasks.Length && s.BoardElems?.Count == BoardTasks.Length)
            {
                BoardDay = s.BoardDay;
                BoardClaimed = s.BoardClaimed;
                _boardSeenDay = s.BoardSeenDay;
                for (int i = 0; i < BoardTasks.Length; i++)
                    BoardTasks[i] = new BoardTask
                    {
                        Kind = (BoardKind)Math.Max(0, Math.Min((int)BoardKind.Events, s.BoardKinds[i])), Elem = (Element)Math.Max(0, Math.Min((int)Element.Void, s.BoardElems[i])),
                        Target = Math.Max(1, s.BoardTargets[i]), Points = Math.Max(0, s.BoardPoints[i]), Progress = Math.Max(0, s.BoardProgress[i]),
                    };
            }
            if (s.Trophies != null) foreach (var t in s.Trophies) if (t != null) Trophies.Add(t);
            TrophiesSeen = Math.Max(0, Math.Min(Trophies.Count, s.TrophiesSeen));
            if (!s.TownSaved) BackfillTrophies();
        }
    }
}
