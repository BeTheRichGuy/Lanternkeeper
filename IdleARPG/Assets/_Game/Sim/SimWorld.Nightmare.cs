using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// 악몽 던전 모드 (docs/design/1125_nightmare_dungeon.md §1–2, E2). A dungeon is played in a world of its own built from
    /// the saves (<see cref="StartNightmare"/>), never in the idle world: the idle hunt simply is not ticked meanwhile and
    /// comes back exactly as it was; only <see cref="ApplyNightmareResult"/> hands the rewards over.
    /// Rules: three nightmare floors of act VI's last zone (its monsters, twice the elites, tier scaling, omens), a kill
    /// gauge that opens the boss floor at 100%, a timer (12 min alone, 15 with company) that loses 30 s per fall, fallen
    /// heroes standing again after 15 s, and the end when all are down or the time is out.
    /// </summary>
    public sealed partial class SimWorld
    {
        /// <summary>The run this world is the dungeon of (null in the idle world).</summary>
        public NightmareRun Dungeon => _run;
        public bool InNightmare => _run != null;

        /// <summary>The account's nightmare progress as this character carries it (merged with the account file by the View).</summary>
        public NightmareRecord NightmareRecord = new NightmareRecord();

        /// <summary>§1: the door opens for the account once any character reaches 통합 100.</summary>
        public bool NightmareUnlocked => !Edition.Demo && (NightmareRecord.Unlocked || Hero.IntegratedLevel >= IntegratedCap); // shut in the demo (Edition)

        void WriteNightmare(SaveData s)
        {
            s.Nightmare = NightmareRecord.Clone();
            s.Nightmare.Unlocked |= Hero.IntegratedLevel >= IntegratedCap;
        }

        void ReadNightmare(SaveData s)
        {
            NightmareRecord = s.Nightmare != null ? s.Nightmare.Clone() : new NightmareRecord();
            if (Hero.IntegratedLevel >= IntegratedCap) NightmareRecord.Unlocked = true;
        }

        // ---------- the door ----------

        /// <summary>
        /// Builds the dungeon: the leader from <paramref name="leader"/> (the character being played) and up to three more of
        /// other classes from <paramref name="others"/> (one per class, 통합 100 only; the rest are left out). Each hero is
        /// a world loaded from its own save, so it fights with everything it owns. Returns the run; tick
        /// <see cref="NightmareRun.World"/> to play it. Null when the leader does not qualify.
        /// </summary>
        public static NightmareRun StartNightmare(SaveData leader, IList<SaveData> others, int tier, int seed, NightmareRecord record = null)
        {
            if (!Nightmare.Qualifies(leader)) return null;
            tier = Math.Max(Nightmare.MinTier, Math.Min(Nightmare.MaxTier, tier));
            var run = new NightmareRun
            {
                Tier = tier, Seed = seed,
                Omens = Nightmare.RollOmens(tier, seed),
                Rng = new SimRng(unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + (ulong)tier)),
                RecordAtStart = record?.Clone() ?? new NightmareRecord(),
            };
            var L = FromSave(leader);
            L.JoinRun(run, 0, L);
            var classes = new HashSet<string> { L.Hero.ClassId };
            if (others != null)
                foreach (var s in others)
                {
                    if (run.Members.Count >= 4) break;
                    if (!Nightmare.Qualifies(s)) continue;
                    var cls = string.IsNullOrEmpty(s.ClassId) ? "ashknight" : s.ClassId;
                    if (!classes.Add(cls)) continue; // one per class (GDD §7.1)
                    var m = FromSave(s);
                    m.JoinRun(run, run.Members.Count, L);
                }
            run.LimitSeconds = Nightmare.LimitFor(run.Members.Count);
            L.EnterNightmareFloor(0);
            return run;
        }

        /// <summary>Makes this freshly loaded world a hero of <paramref name="run"/> (slot 0 is the dungeon world itself).</summary>
        void JoinRun(NightmareRun run, int slot, SimWorld dungeon)
        {
            _run = run;
            run.Members.Add(new PartyMember { World = this, Slot = slot, Role = Nightmare.RoleOf(Hero.ClassId) });
            // No idle switches in a dungeon: every room, no floor lock or loop, the lantern as the player set it.
            FloorLock = CodexFirst = TopLoop = false;
            Order = ExpeditionOrder.ClearAll;
            Hero.AugOffer = null;
            Hero.Alive = true;
            Hero.Stats.Hp = Hero.Stats.MaxHp;
            Events.Clear();
            _eventsAtTickEnd = 0;
            if (slot == 0) return;
            // Ids apart from the dungeon's: heroes, and whatever this world spawns (splits, summons), never collide.
            Hero.Id = slot * 1000000;
            _nextId = Hero.Id + 1;
            _enemies = dungeon._enemies;
            SyncToDungeon(dungeon);
        }

        /// <summary>A follower world takes the dungeon's floor (and its number, so act and boss rules read the same).</summary>
        void SyncToDungeon(SimWorld d)
        {
            Floor = d.Floor;
            FloorIndex = d.FloorIndex;
            TickCount = d.TickCount;
            _spawnLater.Clear();
            ClearTelegraphs();
            ResetSkillState();
            ResetEvents();
            _path.Clear();
            _exploreRoom = null;
            _engagedId = -1;
            _kiting = false;
            _resting = false;
        }

        // ---------- floors ----------

        /// <summary>A nightmare floor: the dungeon's own layout (its seed), every rest and event room a fight instead.</summary>
        Floor NightmareFloor(int index)
        {
            bool boss = index == Nightmare.BossFloorIndex;
            var f = FloorGenerator.Generate(unchecked(_run.Seed * 7919 + index * 104729 + 17), boss ? 2 : Nightmare.RoomsPerFloor);
            foreach (var r in f.Rooms)
                if (r.Kind == RoomKind.Rest || r.Kind == RoomKind.Event) r.Kind = RoomKind.Combat;
            return f;
        }

        /// <summary>The View: which act's tiles to dress the floor in (§2 "막 I~VI 타일 중 하나를 뒤섞은 어두운 판본").</summary>
        public int NightmareTileAct => _run == null ? ActLoop : (int)((uint)unchecked(_run.Seed * 31 + FloorIndex * 7) % 6u);

        void EnterNightmareFloor(int number)
        {
            GoToFloor(Nightmare.FloorIndexOf(number));
            OnNightmareFloorEntered();
        }

        readonly HashSet<int> _nmSeen = new HashSet<int>(), _nmCounted = new HashSet<int>();

        /// <summary>A new floor (gate, stairs or the first): followers join it, the elites double, the gauge is set.</summary>
        void OnNightmareFloorEntered()
        {
            _run.FloorNumber = FloorIndex >= Nightmare.BossFloorIndex ? Nightmare.Floors
                : Math.Max(0, FloorIndex - Nightmare.FloorIndexOf(0));
            _run.GateOpen = false;
            _run.Focus = _run.TankTarget = null;
            _threat.Clear();
            _nmSeen.Clear();
            _nmCounted.Clear();
            _omen.Clear();
            _walls.Clear(); // the old floor took its walls with it
            var start = Hero.Pos;
            for (int i = 1; i < _run.Members.Count; i++)
            {
                var w = _run.Members[i].World;
                w.SyncToDungeon(this);
                var p = start + new Vec2((i % 2 == 0 ? -0.7f : 0.7f), i >= 2 ? 0.7f : -0.7f);
                w.Hero.Pos = w.Hero.PrevPos = Floor.IsWalkable(p) ? p : start;
            }
            if (!_run.OnBossFloor)
            {
                // §2 정예 비율 2배: every fighting room rolls for a second elite.
                var ranksFor = ActNow;
                foreach (var room in Floor.Rooms)
                {
                    if (room.Kind != RoomKind.Combat || !_rng.Chance(Nightmare.ExtraEliteChance)) continue;
                    var (hpMul, dmgMul) = FloorScaling();
                    var elite = Spawn(ranksFor.Elite, room, hpMul * 3f, dmgMul * 1.3f);
                    elite.Elite = true;
                    RollAffixes(elite);
                }
                if (_run.FloorNumber == 0)
                {
                    float points = 0f;
                    foreach (var e in _enemies) points += PointsFor(e);
                    _run.Required = (float)Math.Ceiling(points * Nightmare.RequiredShare * Nightmare.Floors);
                }
            }
            else if (MonsterAi) MakeNemesis(); // E3: tiers 25/50/75/100 (SimWorld.MonsterAI)
            ScanNewEnemies();
        }

        static float PointsFor(Enemy e) =>
            e.Summoned || e.Copy ? 0f : e.Boss ? Nightmare.FloorBossPoints : e.Elite ? Nightmare.ElitePoints : Nightmare.CommonPoints;

        /// <summary>Every enemy the first time it is seen: tier life and damage (splits are cut from a scaled parent), omens.</summary>
        void ScanNewEnemies()
        {
            // The floors play act VI's last zone (its mix of monsters) but at the strength of the reference floor, so the
            // tier alone sets the difficulty: what the floor's own growth and zone wall added is taken back out.
            var (gHp, gDmg) = FloorScaling();
            var (rHp, rDmg) = GrowthAt(Nightmare.RefFloor);
            float hp = _run.HpMul * rHp / gHp, dmg = _run.DmgMul * rDmg / gDmg;
            foreach (var e in _enemies)
            {
                if (!_nmSeen.Add(e.Id)) continue;
                if (!e.Copy)
                {
                    float k = hp * (_run.Has(OmenId.Juggernaut) && e.Elite && !e.Boss ? 1.6f : 1f);
                    e.Stats.MaxHp *= k;
                    e.Stats.Hp *= k;
                    e.AffixShield *= k;
                    e.Stats.Damage *= dmg;
                }
                if (_run.Has(OmenId.Haste)) { e.Stats.MoveSpeed *= 1.25f; e.Stats.AttackSpeed *= 1.25f; }
            }
        }

        // ---------- the tick ----------

        void TickNightmare()
        {
            var run = _run;
            if (run.State != NightmareState.Running || run.Members[0].World != this) return;
            var ms = run.Members;
            TickCount++;
            for (int i = 1; i < ms.Count; i++) { ms[i].World.TickCount = TickCount; ms[i].World.CarryEvents(); }
            foreach (var m in ms)
            {
                m.Hero.PrevPos = m.Hero.Pos;
                var w = m.World;
                if (w._spawnLater.Count > 0) { _enemies.AddRange(w._spawnLater); w._spawnLater.Clear(); }
            }
            foreach (var e in _enemies) e.PrevPos = e.Pos;
            ScanNewEnemies();
            foreach (var m in ms) if (!m.Down) m.World.TickIgnite();

            if (PartyFalls()) { MergePartyEvents(); return; }
            var anchor = Anchor();
            UpdateFocus(anchor);
            if (HeroBrainEnabled)
                foreach (var m in ms)
                {
                    var w = m.World;
                    if (m.Down || w.Time < w.Hero.StunnedUntil) continue;
                    if (ms.Count == 1) w.HeroThink(); // §3: alone, the hero plays as it always does
                    else if (m == anchor) w.AnchorThink(m);
                    else w.MemberThink(m, anchor);
                }
            if (EnemyBrainEnabled)
                for (int i = 0, n = _enemies.Count; i < n; i++)
                {
                    var e = _enemies[i];
                    if (!e.Alive) continue;
                    var tw = EnemyWorld(e);
                    int before = tw._telegraphs.Count;
                    tw.EnemyThink(e);
                    var bw = BossWorld(e, tw);
                    int bBefore = bw._telegraphs.Count;
                    bw.BossThink(e);
                    ShareTelegraphs(tw, before);
                    if (bw != tw) ShareTelegraphs(bw, bBefore);
                }
            TickOmens();
            foreach (var m in ms) m.World.TickTelegraphs(); // each world lands the shared dangers on its own hero
            if (PartyFalls()) { MergePartyEvents(); return; }
            foreach (var m in ms)
            {
                if (m.Down) continue;
                var w = m.World;
                w.TickSkills();
                w.ProcessChain();
                w.TryGrandResonance();
            }
            ReadPartyEvents();
            if (PartyFalls()) { MergePartyEvents(); return; }
            foreach (var m in ms) if (!m.Down) m.World.Regen();
            CountKills();
            foreach (var m in ms)
            {
                if (m.Down || m.World == this) continue;
                var room = Floor.RoomAt(m.Hero.Pos);
                if (room != null) room.Visited = true;
            }
            var floorBefore = Floor;
            UpdateRooms();
            if (Floor != floorBefore) OnNightmareFloorEntered();
            if (_run.State == NightmareState.Running) CheckRunEnd();
            MergePartyEvents();
        }

        /// <summary>A danger drawn in one world is drawn in all (each lands it on its own hero).</summary>
        void ShareTelegraphs(SimWorld from, int before)
        {
            for (int k = before; k < from._telegraphs.Count; k++)
                foreach (var m in _run.Members)
                    if (m.World != from) m.World._telegraphs.Add(from._telegraphs[k]);
        }

        /// <summary>Followers' events go into the dungeon's list for the View (the shared dangers' landing only once).</summary>
        void MergePartyEvents()
        {
            for (int i = 1; i < _run.Members.Count; i++)
            {
                var w = _run.Members[i].World;
                foreach (var ev in w.Events)
                    if (ev.Type != SimEventType.Slam) Events.Add(ev);
                w._eventsAtTickEnd = w.Events.Count;
            }
        }

        /// <summary>A follower's list at the start of a tick: what was raised since its last tick (a hand-applied hit) stays.</summary>
        void CarryEvents()
        {
            if (Events.Count > _eventsAtTickEnd) Events.RemoveRange(0, _eventsAtTickEnd);
            else Events.Clear();
            _eventsAtTickEnd = 0;
        }

        /// <summary>
        /// A hero at 0 life falls (불사 still saves once a minute); a fallen one stands again after 15 s at the anchor. Each
        /// fall costs 30 s. True when the run just ended (everyone down).
        /// </summary>
        bool PartyFalls()
        {
            var ms = _run.Members;
            foreach (var m in ms)
            {
                var h = m.Hero;
                var w = m.World;
                if (h.Alive && h.Stats.Hp <= 0f)
                {
                    if (Talents.Has(h, Talents.Defense, 2) && Time >= h.CheatDeathReady)
                    {
                        h.CheatDeathReady = Time + 60.0;
                        h.Stats.Hp = h.Stats.MaxHp * 0.3f;
                        w.Events.Add(new SimEvent { Type = SimEventType.Rested, TargetId = -1, Pos = h.Pos });
                        continue;
                    }
                    h.Alive = false;
                    h.Stats.Hp = 0f;
                    m.DownedUntil = Time + Nightmare.ReviveSeconds;
                    m.Deaths++;
                    _run.Deaths++;
                    _run.Penalty += Nightmare.DeathPenalty;
                    w._whirl = null;
                    w._path.Clear();
                    Events.Add(new SimEvent { Type = SimEventType.HeroDowned, TargetId = h.Id, Pos = h.Pos, Value = m.Slot });
                }
            }
            bool anyUp = false;
            foreach (var m in ms) if (!m.Down) { anyUp = true; break; }
            if (!anyUp) { FinishRun(false); _run.Result.Wiped = true; return true; }
            var anchor = Anchor();
            foreach (var m in ms)
            {
                if (!m.Down || Time < m.DownedUntil) continue;
                var h = m.Hero;
                h.Alive = true;
                h.Stats.Hp = h.Stats.MaxHp * 0.5f;
                var p = anchor.Hero.Pos + new Vec2(m.Slot % 2 == 0 ? -0.6f : 0.6f, 0.4f);
                h.Pos = h.PrevPos = Floor.IsWalkable(p) ? p : anchor.Hero.Pos;
                m.DownedUntil = -1;
                Events.Add(new SimEvent { Type = SimEventType.HeroRevived, TargetId = h.Id, Pos = h.Pos, Value = m.Slot });
            }
            return false;
        }

        void CountKills()
        {
            foreach (var e in _enemies)
            {
                if (e.Alive || !_nmCounted.Add(e.Id)) continue;
                if (!_run.OnBossFloor) _run.Points += PointsFor(e);
                // 불타는 땅: where an elite (and one common in three) died flares up a moment later.
                if (_run.Has(OmenId.BurningGround) && !e.Summoned && (e.Elite || e.Boss || e.Id % 3 == 0))
                    AddPartyTelegraph(e, e.Pos, e.Elite || e.Boss ? 1.6f : 1.1f, e.Stats.Damage * 1.2f, 1.2, "nm_burning_ground");
            }
        }

        void AddPartyTelegraph(Enemy source, Vec2 at, float radius, float damage, double delay, string fx)
        {
            int before = _telegraphs.Count;
            AddTelegraph(source, at, radius, damage, delay, fx);
            ShareTelegraphs(this, before);
        }

        void CheckRunEnd()
        {
            var run = _run;
            if (run.OnBossFloor)
            {
                foreach (var e in _enemies) if (e.Boss && !e.Alive && !e.Summoned) { FinishRun(true); return; }
            }
            else if (!run.GateOpen && run.Required > 0f && run.Points >= run.Required)
            {
                // §2: the gauge is full — the boss door opens (a breath, then the boss floor).
                run.GateOpen = true;
                run.GateAt = Time + 2.0;
                Events.Add(new SimEvent { Type = SimEventType.NightmareGate, Pos = Hero.Pos });
            }
            else if (run.GateOpen && Time >= run.GateAt) EnterNightmareFloor(Nightmare.Floors);
            if (run.State == NightmareState.Running && run.LimitSeconds - Time - run.Penalty <= 0.0) FinishRun(false);
        }

        // ---------- 징조 at work ----------

        sealed class OmenState
        {
            public double NextSummon, NextTeleport, NextVortex, VortexAt = -1, NextWall;
            public int VortexSlot = -1;
        }
        readonly Dictionary<int, OmenState> _omen = new Dictionary<int, OmenState>();

        void TickOmens()
        {
            var run = _run;
            if (MonsterAi) TickWalls(); // E3: walls stand a while (벽 세우기, the nemesis of tier 50)
            if (run.Omens.Length == 0) return;
            bool summoner = run.Has(OmenId.Summoner), teleporter = run.Has(OmenId.Teleporter), vortex = run.Has(OmenId.Vortex), bonded = run.Has(OmenId.Bonded);
            bool waller = MonsterAi && run.Has(OmenId.Waller);
            int bondedAlive = 0;
            if (bonded) foreach (var e in _enemies) if (e.Alive && e.Elite && !e.Copy) bondedAlive++;
            for (int i = 0, n = _enemies.Count; i < n; i++)
            {
                var e = _enemies[i];
                if (!e.Alive || !e.Elite || e.Copy || !e.Aggro) continue;
                if (!_omen.TryGetValue(e.Id, out var st))
                {
                    _omen[e.Id] = st = new OmenState
                    {
                        NextSummon = Time + 3.0 + run.Rng.NextFloat() * 3.0, NextTeleport = Time + 4.0 + run.Rng.NextFloat() * 3.0,
                        NextVortex = Time + 5.0 + run.Rng.NextFloat() * 3.0,
                    };
                }
                var tw = EnemyWorld(e);
                var target = tw.Hero;
                if (Time < e.StunUntil) continue;
                if (summoner && Time >= st.NextSummon)
                {
                    st.NextSummon = Time + 10.0;
                    int mine = 0;
                    foreach (var o in _enemies) if (o.Alive && o.Summoned && o.HomeRoom == e.HomeRoom) mine++;
                    if (mine < 8)
                    {
                        var (hpMul, dmgMul) = FloorScaling();
                        var def = ActNow.Ranks[Math.Min(1, ActNow.Ranks.Length - 1)];
                        for (int k = 0; k < 2; k++)
                        {
                            var p = e.Pos + new Vec2(k == 0 ? 0.8f : -0.8f, 0.4f);
                            var s = SpawnEnemy(def, Floor.IsWalkable(p) ? p : e.Pos, hpMul * PackHp, dmgMul * PackDmg, true);
                            s.Aggro = true;
                            s.Summoned = true;
                            s.HomeRoom = e.HomeRoom;
                        }
                        Events.Add(new SimEvent { Type = SimEventType.BossCast, SourceId = e.Id, Pos = e.Pos, SkillId = "nm_summon", Text = "소환사" });
                    }
                }
                if (teleporter && Time >= st.NextTeleport && Vec2.Dist(e.Pos, target.Pos) > 3f)
                {
                    st.NextTeleport = Time + 7.0;
                    var f = target.Facing.LengthSq > 1e-4f ? target.Facing.Normalized : new Vec2(1f, 0f);
                    var p = target.Pos - f * 1.2f;
                    if (Floor.IsWalkable(p))
                    {
                        Events.Add(new SimEvent { Type = SimEventType.Leap, SourceId = e.Id, From = e.Pos, Pos = p, SkillId = "nm_teleport" });
                        e.Pos = e.PrevPos = p;
                    }
                }
                if (vortex)
                {
                    if (st.VortexAt < 0 && Time >= st.NextVortex && Vec2.Dist(e.Pos, target.Pos) <= 7f && Vec2.Dist(e.Pos, target.Pos) > 2f)
                    {
                        // A pull is drawn first (0.8 s, §4 중간 공격): a hero that steps out of it is not dragged.
                        st.NextVortex = Time + 9.0;
                        st.VortexAt = Time + 0.8;
                        st.VortexSlot = _run.Members.FindIndex(m => m.World == tw);
                        Events.Add(new SimEvent { Type = SimEventType.Telegraph, SourceId = e.Id, Pos = target.Pos, Value = 1.2f, Depth = 8, SkillId = "nm_vortex" });
                    }
                    else if (st.VortexAt >= 0 && Time >= st.VortexAt)
                    {
                        st.VortexAt = -1;
                        var m = st.VortexSlot >= 0 && st.VortexSlot < _run.Members.Count ? _run.Members[st.VortexSlot] : null;
                        if (m != null && !m.Down && Vec2.Dist(m.Hero.Pos, e.Pos) <= 8f)
                        {
                            var dir = m.Hero.Pos - e.Pos;
                            var p = e.Pos + (dir.LengthSq > 1e-4f ? dir.Normalized : new Vec2(1f, 0f)) * 1.0f;
                            if (Floor.IsWalkable(p) && Pathfinder.ClearLine(Floor, e.Pos, p))
                            {
                                Events.Add(new SimEvent { Type = SimEventType.Pull, SourceId = e.Id, TargetId = m.Hero.Id, From = m.Hero.Pos, Pos = p, SkillId = "nm_vortex" });
                                m.Hero.Pos = m.Hero.PrevPos = p;
                                m.World._path.Clear();
                            }
                        }
                    }
                }
                if (waller)
                {
                    // 벽 세우기: a short wall rises across the hero's way to the elite (4 s), cutting the walk and the shot.
                    if (st.NextWall == 0) st.NextWall = Time + 4.0 + Hash01(e.Id, 47) * 3.0;
                    float d = Vec2.Dist(e.Pos, target.Pos);
                    if (Time >= st.NextWall && d >= 2.5f && d <= 7f && Pathfinder.ClearLine(Floor, e.Pos, target.Pos))
                    {
                        st.NextWall = Time + 9.0;
                        RaiseWall(target.Pos, e.Pos);
                        Events.Add(new SimEvent { Type = SimEventType.BossCast, SourceId = e.Id, Pos = e.Pos, SkillId = "nm_waller", Text = "벽 세우기" });
                    }
                }
                if (bonded && bondedAlive >= 2)
                {
                    // 결속: while another elite lives, the barrier keeps filling (8% of life a second, up to 30%).
                    e.AffixShield = Math.Min(e.Stats.MaxHp * 0.3f, e.AffixShield + e.Stats.MaxHp * 0.08f * Dt);
                }
            }
        }

        // ---------- the end ----------

        void FinishRun(bool cleared)
        {
            var run = _run;
            if (run.State != NightmareState.Running) return;
            run.State = cleared ? NightmareState.Cleared : NightmareState.Failed;
            run.EndedAt = Time;
            var r = new NightmareResult
            {
                Cleared = cleared, Tier = run.Tier, Deaths = run.Deaths, Seconds = Time + run.Penalty, Party = run.PartyText,
                RunNumber = run.RecordAtStart.RunCount + 1,
            };
            r.SecondsLeft = Math.Max(0.0, run.LimitSeconds - r.Seconds);
            r.NextTier = cleared ? Math.Min(Nightmare.MaxTier, run.Tier + Nightmare.TierStep(r.SecondsLeft, run.LimitSeconds)) : run.Tier;
            if (cleared)
            {
                r.XpEach = Nightmare.RewardXp(run.Tier);
                r.Loot.AddRange(run.Loot);
                if (Nightmare.FirstClearTier(run.Tier) && !run.RecordAtStart.FirstClears.Contains(run.Tier))
                    r.FirstClear = ItemGen.Roll(_lootRng, NextItemUid++, Math.Min(100, AreaLevel + run.Tier / 10), Rarity.Unique, null,
                        Nightmare.StarChance(run.Tier, Rarity.Unique), Hero.ClassId, nightmare: true);
                RollChest(run, r);
            }
            else { r.RelicDry = run.RecordAtStart.RelicDry; r.MythicDry = run.RecordAtStart.MythicDry; }
            run.Result = r;
            Events.Add(new SimEvent { Type = SimEventType.NightmareEnded, Pos = Hero.Pos, Value = cleared ? 1f : 0f, Depth = run.Tier });
        }

        /// <summary>
        /// 11-25 클리어 상자 (docs/design/1125_endgame_gear.md §2): each party member rolls a relic and a mythic at the tier's
        /// chances (for the leader's class: it all goes into the leader's bag); then a nemesis tier's first clear adds its
        /// sure piece, and the account's pity adds one when the run would be the 30th without a relic or the 80th (tier 25
        /// and up) without a mythic. Every piece is ilvl 100, nightmare-made (★ ×2.5), ★ at the tier's line chances.
        /// </summary>
        void RollChest(NightmareRun run, NightmareResult r)
        {
            int uid = NextItemUid;
            Nightmare.RollChest(_lootRng, ref uid, run.Tier, run.Members.Count, run.RecordAtStart, Hero.ClassId, r);
            NextItemUid = uid;
            // The chest opens where the boss fell: each piece shows as a drop (beam, sound, reveal card) before the result.
            for (int i = 0; i < r.Chest.Count; i++)
                Events.Add(new SimEvent { Type = SimEventType.Drop, Pos = Hero.Pos + new Vec2(0.7f * (i % 3 - 1), 0.6f * (i / 3) - 0.3f), Item = r.Chest[i], Value = (int)r.Chest[i].Rarity });
        }

        /// <summary>
        /// A dungeon drop: the leader rolls it (its class, its magic find plus the tier's) and keeps it for the end; a
        /// follower's kill hands its drop to the leader. Returns true when the drop was taken here.
        /// </summary>
        bool NightmareDrop(Vec2 pos, Rarity minRarity, Slot? slot, float extraMagicFind, out Item item)
        {
            item = null;
            if (_run == null) return false;
            var lead = _run.World;
            if (lead != this) { item = lead.DropItem(pos, minRarity, slot, extraMagicFind); return true; }
            return false;
        }

        float NightmareMagicFind => _run == null ? 0f : _run.Tier * Nightmare.LootMagicFindPerTier;

        /// <summary>
        /// Hands a finished run to a real hero (the idle world, or a world loaded from another character's save): the wick
        /// XP of a clear, and for the <paramref name="leader"/> the loot and the first-clear unique (new uids, into the bag);
        /// the record is written either way. The idle state is otherwise untouched.
        /// </summary>
        public void ApplyNightmareResult(NightmareResult r, bool leader)
        {
            if (r == null) return;
            NightmareRecord.Note(r);
            NightmareRecord.Unlocked = true;
            if (!r.Cleared) return;
            if (r.XpEach > 0) GainXp(r.XpEach);
            if (!leader) return;
            var items = new List<Item>(r.Loot);
            if (r.FirstClear != null) items.Add(r.FirstClear);
            items.AddRange(r.Chest); // 유물·신화: never junk (IsJunk keeps legendary and up)
            foreach (var it in items)
            {
                it.Uid = NextItemUid++;
                SeeGear(it);
                NoteMythicTrophy(it);
                if (IsJunk(it) && it != r.FirstClear) Bag.AshShards += LootFilter.SalvageValue(it); // the player's 자동 분해 applies
                else Bag.Add(it);
            }
        }
    }
}
