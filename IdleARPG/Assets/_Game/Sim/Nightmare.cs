using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// 악몽 던전 (docs/design/1125_nightmare_dungeon.md): the endgame ladder. Data and rules live here; the run itself is
    /// played by <see cref="SimWorld"/> (SimWorld.Nightmare.cs for the dungeon, SimWorld.Party.cs for the heroes).
    /// </summary>
    public static class Nightmare
    {
        public const int MinTier = 1, MaxTier = 100;
        /// <summary>§2: life and damage grow by these per tier (compounded) up to <see cref="CurveBreakTier"/>. Tier 1 is ×1.</summary>
        public const double HpPerTier = 1.12, DmgPerTier = 1.06;
        /// <summary>
        /// 11-25 엔드게임 §5 (docs/design/1125_endgame_gear.md §7.2 표): past tier 25 the steps flatten to these. Measured with
        /// ★ ×3.5 and tank threat ×5: a four-hero party in top gear (신화·유물, ★ on 78% of lines, +10) clears tier 100 in 12 of
        /// 12 runs; ★ on 21% of the lines stops around 85–90, three without a tank around 95–100; act VI gear stops at 25.
        /// </summary>
        public const int CurveBreakTier = 25;
        public static double HpPerTierLate = 1.095, DmgPerTierLate = 1.04;
        /// <summary>
        /// Alone, the life step past tier 25 is this much steeper (1.095 × 1.06 ≈ ×1.16 a tier): the best single hero (서약기사
        /// in top gear) stops around 65–70 instead of clearing 75 (§7.2) — the ladder is meant for four.
        /// </summary>
        public static double SoloLateHpPerTier = 1.06;
        /// <summary>Tuning knobs on top of the act VI floors the dungeon is built from (the measured ladder, design §7).</summary>
        public static float BaseHp = 1.2f, BaseDmg = 0.8f;
        /// <summary>Three nightmare floors, then the boss floor.</summary>
        public const int Floors = 3;
        public static int RoomsPerFloor = 7;
        /// <summary>The act VI floors played (its last zone), and its boss floor.</summary>
        public static int FloorIndexOf(int floor) => floor >= Floors ? BossFloorIndex : SimWorld.ActLength * 5 + 9 + floor;
        public static int BossFloorIndex => SimWorld.ActLength * 5 + SimWorld.ActBossFloorInAct;
        /// <summary>Tier 1 is as strong as this floor (act VI's first, where a 통합 100 hero in act VI gear hunts).</summary>
        public static int RefFloor = SimWorld.ActLength * 5;
        /// <summary>§2: 12 minutes alone, 15 with company; each fall costs 30 s; a fallen hero stands again after 15 s.</summary>
        public const double SoloSeconds = 720, PartySeconds = 900, DeathPenalty = 30, ReviveSeconds = 15;
        /// <summary>The gauge fills at this share of the first floor's worth times three (D3 대균열: the guardian needs ~all).</summary>
        public static float RequiredShare = 0.8f;
        /// <summary>§2: the elite ratio doubles (the act's 30% per room, once more).</summary>
        public const float ExtraEliteChance = 0.3f;
        /// <summary>Kill points: a common 1, an elite 4, a floor boss 10. Summons count nothing.</summary>
        public const float CommonPoints = 1f, ElitePoints = 4f, FloorBossPoints = 10f;
        public static float LootMagicFindPerTier = 0.02f;

        public static double HpMul(int tier, int partySize = 4) => BaseHp * Math.Pow(HpPerTier, Math.Max(0, Math.Min(tier, CurveBreakTier) - 1))
            * Math.Pow(HpPerTierLate * (partySize == 1 ? SoloLateHpPerTier : 1.0), Math.Max(0, tier - CurveBreakTier));
        public static double DmgMul(int tier) => BaseDmg * Math.Pow(DmgPerTier, Math.Max(0, Math.Min(tier, CurveBreakTier) - 1))
            * Math.Pow(DmgPerTierLate, Math.Max(0, tier - CurveBreakTier));
        public static double LimitFor(int partySize) => partySize > 1 ? PartySeconds : SoloSeconds;

        /// <summary>§2 다음 단계: in time opens the next tier; half the time left +3, a quarter +2.</summary>
        public static int TierStep(double secondsLeft, double limit) => secondsLeft >= limit * 0.5 ? 3 : secondsLeft >= limit * 0.25 ? 2 : 1;

        /// <summary>Wick XP for each hero of a cleared run: a fifth of a wick level at tier 1, a little more each tier.</summary>
        public static int RewardXp(int tier) => (int)Math.Min(int.MaxValue / 4, XpCurve.ToNext(SimWorld.IntegratedCap - 1) * (0.2 + 0.02 * (tier - 1)));

        /// <summary>§2: every tenth tier gives one unique the first time it is cleared.</summary>
        public static bool FirstClearTier(int tier) => tier % 10 == 0;

        // ---------- 11-25 클리어 상자: 유물·신화 (docs/design/1125_endgame_gear.md §2–3) ----------

        /// <summary>Chest gear rolls at this item level (act VI's top).</summary>
        public const int ChestIlvl = 100;
        static readonly int[] CurveTiers = { 1, 10, 25, 50, 75, 100 };
        static readonly float[] RelicCurve = { 0.01f, 0.039f, 0.088f, 0.169f, 0.244f, 0.30f };
        static readonly float[] MythicCurve = { 0.001f, 0.005f, 0.012f, 0.025f, 0.038f, 0.05f };

        static float Curve(float[] at, int tier)
        {
            tier = Math.Max(MinTier, Math.Min(MaxTier, tier));
            for (int i = 1; i < CurveTiers.Length; i++)
                if (tier <= CurveTiers[i])
                {
                    float f = (tier - CurveTiers[i - 1]) / (float)(CurveTiers[i] - CurveTiers[i - 1]);
                    return at[i - 1] + (at[i] - at[i - 1]) * f;
                }
            return at[at.Length - 1];
        }

        /// <summary>§2: the chance of a relic / a mythic in one party member's roll of a cleared tier's chest (1% → 30%, 0.1% → 5%).</summary>
        public static float RelicChance(int tier) => Curve(RelicCurve, tier);
        public static float MythicChance(int tier) => Curve(MythicCurve, tier);

        /// <summary>
        /// §3: the ★ chance of each line of nightmare gear — 4% at tier 1 to 25% at 100 for rare, legendary and unique, ×1.5
        /// on a relic, ×2 on a mythic's other lines (one of its lines is ★ for sure).
        /// </summary>
        public static float StarChance(int tier, Rarity r)
        {
            tier = Math.Max(MinTier, Math.Min(MaxTier, tier));
            float c = 0.04f + 0.21f * (tier - 1) / 99f;
            return r == Rarity.Mythic ? c * 2f : r == Rarity.Relic ? c * 1.5f : c;
        }

        /// <summary>§2 천장 (the account's): a relic for sure on the 30th clear without one, a mythic on the 80th (tier 25 and up only).</summary>
        public const int RelicPity = 30, MythicPity = 80, MythicPityFromTier = 25;

        /// <summary>§2: the first clear of a nemesis tier brings a relic (25, 50) or a mythic (75, 100) for sure; else Common (none).</summary>
        public static Rarity NemesisGear(int tier) => tier == 25 || tier == 50 ? Rarity.Relic : tier == 75 || tier == 100 ? Rarity.Mythic : Rarity.Common;

        /// <summary>
        /// §2 클리어 상자, the whole rule (SimWorld.FinishRun calls it; a test can too): each of <paramref name="members"/>
        /// rolls a relic and a mythic at the tier's chances (for <paramref name="classId"/>: it all goes into the leader's bag);
        /// a nemesis tier's first clear (not in <paramref name="rec"/>) adds its sure piece; the account's pity adds a relic
        /// on the 30th clear without one and a mythic on the 80th (tier 25 and up) without one. Every piece is ilvl 100,
        /// nightmare-made (★ ×3.5), ★ at the tier's line chances. Fills <paramref name="r"/>'s chest and pity counters.
        /// </summary>
        public static void RollChest(SimRng rng, ref int nextUid, int tier, int members, NightmareRecord rec, string classId, NightmareResult r)
        {
            int uid = nextUid;
            Item Make(Rarity rar) => rar == Rarity.Mythic
                ? ItemGen.RollMythic(rng, uid++, ChestIlvl, classId, null, StarChance(tier, Rarity.Mythic))
                : ItemGen.Roll(rng, uid++, ChestIlvl, Rarity.Relic, null, StarChance(tier, Rarity.Relic), classId, nightmare: true);
            float relic = RelicChance(tier), mythic = MythicChance(tier);
            for (int i = 0; i < members; i++)
            {
                if (rng.NextFloat() < relic) r.Chest.Add(Make(Rarity.Relic));
                if (rng.NextFloat() < mythic) r.Chest.Add(Make(Rarity.Mythic));
            }
            var sure = NemesisGear(tier);
            if (sure != Rarity.Common && !rec.GearFirstClears.Contains(tier))
            {
                r.GearFirstClear = true;
                r.Chest.Add(Make(sure));
            }
            bool gotRelic = r.Chest.Exists(it => it.Rarity == Rarity.Relic), gotMythic = r.Chest.Exists(it => it.Rarity == Rarity.Mythic);
            bool counts = tier >= MythicPityFromTier;
            if (!gotRelic && rec.RelicDry + 1 >= RelicPity) { r.Chest.Add(Make(Rarity.Relic)); gotRelic = true; }
            if (!gotMythic && counts && rec.MythicDry + 1 >= MythicPity) { r.Chest.Add(Make(Rarity.Mythic)); gotMythic = true; }
            r.RelicDry = gotRelic ? 0 : rec.RelicDry + 1;
            r.MythicDry = gotMythic ? 0 : counts ? rec.MythicDry + 1 : rec.MythicDry;
            nextUid = uid;
        }

        /// <summary>Who qualifies: 통합 레벨 100 (Level + 잔불).</summary>
        public static bool Qualifies(SaveData s) => s != null && Math.Min(SimWorld.IntegratedCap, Math.Max(1, s.Level) + Math.Max(0, Math.Min(SimWorld.EmberCap, s.EmberLevel))) >= SimWorld.IntegratedCap;

        // ---------- 징조 (omens, §2) ----------

        public static readonly OmenDef[] Omens =
        {
            new OmenDef(OmenId.Haste, "가속", "적의 이동·공격 속도 +25%", "물러서며 쏘는 거리를 줄입니다", false, true),
            new OmenDef(OmenId.Juggernaut, "저거너트", "정예 생명력 +60%", "집중 사격에 시간이 더 걸립니다", false, true),
            new OmenDef(OmenId.Waller, "벽 세우기", "정예가 영웅 앞에 벽을 세웁니다", "자동 이동 경로를 끊습니다", true, true),
            new OmenDef(OmenId.Vortex, "소용돌이", "정예가 영웅을 끌어당깁니다", "후열의 거리를 무너뜨립니다", true, true),
            new OmenDef(OmenId.Teleporter, "순간이동", "정예가 노리는 영웅의 뒤로 순간이동합니다", "탱커 뒤의 안전지대를 없앱니다", false, true),
            new OmenDef(OmenId.Summoner, "소환사", "정예가 10초마다 하수인 둘을 부릅니다", "처치 순서를 흔듭니다", false, true),
            new OmenDef(OmenId.BurningGround, "불타는 땅", "적이 죽은 자리가 잠시 뒤 불타오릅니다", "시체 위에 서서 싸우지 못하게 합니다", false, true),
            new OmenDef(OmenId.Reflect, "반사", "정예를 공격하면 일정 확률로 피해 일부를 되돌려받습니다", "무작정 쏟아붓기를 벌합니다", false, true),
            new OmenDef(OmenId.Vampiric, "흡혈", "적이 가한 피해만큼 생명력을 회복합니다", "느린 처치를 벌합니다", false, true),
            new OmenDef(OmenId.Bonded, "결속", "정예 둘 이상이 살아 있으면 서로 보호막을 채워 줍니다", "하나씩 처치하도록 강요합니다", false, true),
        };

        /// <summary>Pairs that never come together (D3: 소용돌이 + 넉백, 가속 + 저거너트).</summary>
        static readonly (OmenId a, OmenId b)[] Exclusive =
        {
            (OmenId.Haste, OmenId.Juggernaut), (OmenId.Vortex, OmenId.Teleporter), (OmenId.Reflect, OmenId.Bonded), (OmenId.Waller, OmenId.Vortex),
        };

        public static OmenDef Omen(OmenId id) => Array.Find(Omens, o => o.Id == id);

        /// <summary>§2: one omen from tier 5, two from 20, three from 50.</summary>
        public static int OmenCount(int tier) => tier >= 50 ? 3 : tier >= 20 ? 2 : tier >= 5 ? 1 : 0;

        public static bool Excluded(OmenId a, OmenId b)
        {
            foreach (var (x, y) in Exclusive) if ((x == a && y == b) || (x == b && y == a)) return true;
            return false;
        }

        /// <summary>
        /// The omens of a run, shown before the door. Deterministic per seed; no excluded pair, at most one that locks the
        /// hero's own movement (감옥·빙결 계열 — here 벽 세우기 and 소용돌이). Only implemented omens are dealt.
        /// </summary>
        public static OmenId[] RollOmens(int tier, int seed)
        {
            int n = OmenCount(tier);
            var pool = new List<OmenDef>();
            foreach (var o in Omens) if (o.Implemented) pool.Add(o);
            var rng = new SimRng(unchecked((ulong)seed * 0xD1B54A32D192ED03UL + (ulong)tier * 131UL + 7UL));
            for (int i = pool.Count - 1; i > 0; i--) { int j = rng.Range(0, i + 1); var t = pool[i]; pool[i] = pool[j]; pool[j] = t; }
            var picked = new List<OmenId>();
            bool lockdown = false;
            foreach (var o in pool)
            {
                if (picked.Count >= n) break;
                if (o.Lockdown && lockdown) continue;
                bool clash = false;
                foreach (var p in picked) if (Excluded(p, o.Id)) { clash = true; break; }
                if (clash) continue;
                picked.Add(o.Id);
                lockdown |= o.Lockdown;
            }
            return picked.ToArray();
        }

        // ---------- 네메시스 (E3; GDD §26, raid spec §5.6) ----------

        /// <summary>
        /// Tiers 25, 50 and 75 end on a nemesis (a memory burnt at rebirth, given shape in the abyss), tier 100 on the one
        /// who swallowed the lantern. They borrow an act boss's body (View: tint and scale, no new art), keep an act kit and
        /// add a technique of their own (SimWorld.MonsterAI.NemesisThink). Life and damage are relative to the act VI boss
        /// they replace (95 / 10). No 'tide' kit: its prayer (5% life every 14 s) walled a fight this long (measured). "첫 이름" and "고향의 종소리" wait for later tiers.
        /// </summary>
        public static readonly EnemyDef[] Nemeses =
        {
            new EnemyDef { Id = "nemesis_mother", Name = "어머니의 얼굴", Lore = "환생할 때 태운 기억. 얼굴은 남았는데 목소리가 없다.", MaxHp = 100, Damage = 10, MoveSpeed = 1.0f, Xp = 16,
                Kit = "spores", SlamName = "그리움의 포자", SpecialName = "엄마 품의 아이들", ChaseHeroPct = 0f, GapEvery = 10f, GapName = "다가오는 얼굴" },
            new EnemyDef { Id = "nemesis_promise", Name = "지키지 못한 약속", Lore = "돌아오겠다던 말. 기다린 쪽이 먼저 재가 되었다.", MaxHp = 110, Damage = 11, MoveSpeed = 0.9f, Xp = 16,
                Kit = "pour", SlamName = "약속의 망치", SpecialName = "버려진 맹세", ChaseHeroPct = 0f, GapEvery = 10f, GapName = "늦은 걸음" },
            new EnemyDef { Id = "nemesis_song", Name = "마지막 별의 노래", Lore = "별이 지던 밤 누군가 부르던 노래. 끝 소절을 아무도 모른다.", MaxHp = 120, Damage = 11, MoveSpeed = 1.0f, Xp = 16,
                Kit = "slam", SlamName = "끊긴 박자", SpecialName = "합창단이여, 일어나라", ChaseHeroPct = 0f, GapEvery = 10f, GapName = "도약하는 선율" },
            new EnemyDef { Id = "nemesis_swallower", Name = "등불을 삼킨 자", Lore = "조각나기 전의 온전한 첫 등불지기. 불씨를 스스로 삼켜 꺼진 별이 되려 했다.", MaxHp = 140, Damage = 12, MoveSpeed = 1.0f, Xp = 20,
                Kit = "stars", SlamName = "꺼진 별 낙하", SpecialName = "재의 후광", ChaseHeroPct = 0f, GapEvery = 10f, GapName = "불씨의 강하" },
        };

        /// <summary>The nemesis met at the end of this tier, or null (the act VI boss).</summary>
        public static EnemyDef NemesisFor(int tier) =>
            tier == 25 ? Nemeses[0] : tier == 50 ? Nemeses[1] : tier == 75 ? Nemeses[2] : tier == 100 ? Nemeses[3] : null;

        // ---------- 역할 (§3) ----------

        /// <summary>§3: the role comes with the class.</summary>
        public static PartyRole RoleOf(string classId) =>
            classId == "oathknight" ? PartyRole.Tank : classId == "ashknight" ? PartyRole.Bruiser : classId == "starseer" ? PartyRole.Support : PartyRole.Ranged;

        /// <summary>§3 위협 계수: tank ×5 (11-26, was ×3: docs/design/1125_class_balance.md), bruiser ×1.5, the back line ×1.</summary>
        public static float ThreatMul(PartyRole r) => r == PartyRole.Tank ? 5f : r == PartyRole.Bruiser ? 1.5f : 1f;

        public static string RoleName(PartyRole r) => r == PartyRole.Tank ? "탱커" : r == PartyRole.Bruiser ? "브루저" : r == PartyRole.Support ? "딜러·버퍼" : "딜러";

        public static string ClassName(string classId) =>
            classId == "oathknight" ? "서약기사" : classId == "ashknight" ? "잿불기사" : classId == "starseer" ? "별점술사" : classId == "windhunter" ? "바람사냥꾼" : classId;
    }

    public enum PartyRole { Tank, Bruiser, Ranged, Support }

    public enum OmenId { Haste, Juggernaut, Waller, Vortex, Teleporter, Summoner, BurningGround, Reflect, Vampiric, Bonded }

    public sealed class OmenDef
    {
        public readonly OmenId Id;
        public readonly string Name, Text, Aims;
        /// <summary>Locks the hero's own movement (at most one per run).</summary>
        public readonly bool Lockdown;
        /// <summary>False: designed but not built yet (E3), never dealt.</summary>
        public readonly bool Implemented;

        public OmenDef(OmenId id, string name, string text, string aims, bool lockdown, bool implemented)
        {
            Id = id; Name = name; Text = text; Aims = aims; Lockdown = lockdown; Implemented = implemented;
        }
    }

    public enum NightmareState { Running, Cleared, Failed }

    /// <summary>One hero of the party: its own world (gear, ring, tree, glyphs, stance, lantern) sharing the dungeon's floor.</summary>
    public sealed class PartyMember
    {
        public SimWorld World;
        public Hero Hero => World.Hero;
        public PartyRole Role;
        public int Slot;
        /// <summary>Down until then (−1: standing).</summary>
        public double DownedUntil = -1;
        public int Deaths;
        /// <summary>A buff skill held back for a better moment since then (−1: not holding).</summary>
        public double HoldSince = -1;
        /// <summary>반사 omen: the next sting may land then.</summary>
        public double ReflectReadyAt;
        public bool Down => !Hero.Alive;
    }

    /// <summary>A dungeon in progress. Read by the View; only the Sim writes it.</summary>
    public sealed class NightmareRun
    {
        public int Tier, Seed;
        public OmenId[] Omens = new OmenId[0];
        public readonly List<PartyMember> Members = new List<PartyMember>();
        public double LimitSeconds, Penalty;
        public int Deaths;
        /// <summary>0..2 the nightmare floors, 3 the boss floor.</summary>
        public int FloorNumber;
        public float Points, Required;
        public bool GateOpen;
        public double GateAt;
        public NightmareState State;
        public double EndedAt;
        public NightmareResult Result;
        /// <summary>What fell in the dungeon (the leader's), handed over only on a clear.</summary>
        public readonly List<Item> Loot = new List<Item>();
        /// <summary>The account's record when the door was opened (next tier, first clears).</summary>
        public NightmareRecord RecordAtStart = new NightmareRecord();
        internal SimRng Rng;
        /// <summary>The enemy the back line is told to shoot (§3 집중 사격), and the one the tank holds.</summary>
        public Enemy Focus, TankTarget;

        public SimWorld World => Members[0].World;
        public float HpMul => (float)Nightmare.HpMul(Tier, Members.Count);
        public float DmgMul => (float)Nightmare.DmgMul(Tier);
        public bool Has(OmenId o) => Array.IndexOf(Omens, o) >= 0;
        public double Elapsed => World.Time;
        public double TimeLeft => Math.Max(0.0, LimitSeconds - (State == NightmareState.Running ? Elapsed : EndedAt) - Penalty);
        public float Progress => Required <= 0f ? 0f : Math.Min(1f, Points / Required);
        public bool OnBossFloor => FloorNumber >= Nightmare.Floors;
        public string PartyText
        {
            get
            {
                var parts = new List<string>();
                foreach (var m in Members) parts.Add(m.Hero.ClassId);
                return string.Join(",", parts);
            }
        }
    }

    /// <summary>What a finished run gives. Applied to the real heroes with <see cref="SimWorld.ApplyNightmareResult"/>.</summary>
    public sealed class NightmareResult
    {
        public bool Cleared;
        /// <summary>Failed because everyone was down at once (전멸), not the clock.</summary>
        public bool Wiped;
        public int Tier, Deaths, NextTier;
        public double Seconds, SecondsLeft;
        public int XpEach;
        public string Party;
        public readonly List<Item> Loot = new List<Item>();
        /// <summary>The first-clear unique of a tenth tier, or null.</summary>
        public Item FirstClear;
        public int RunNumber;
        /// <summary>11-25 클리어 상자: the relics and mythics each party member's roll gave (into the leader's bag), the
        /// nemesis first clear's sure piece and the pity's, and the account's pity counters after this run.</summary>
        public readonly List<Item> Chest = new List<Item>();
        public int RelicDry, MythicDry;
        /// <summary>This clear was the nemesis tier's first (its sure relic or mythic is in <see cref="Chest"/>).</summary>
        public bool GearFirstClear;
    }

    /// <summary>One line of the local leaderboard.</summary>
    [Serializable]
    public sealed class NightmareRunLog
    {
        public int Tier, Tenths, Deaths;
        public bool Cleared;
        public string Party = "";
    }

    /// <summary>
    /// The account's nightmare progress (§1 해금, §2 기록): saved in each character's save and in an account file; the two
    /// merge by taking the better of each. Old saves have none and read the defaults (locked, tier 1).
    /// </summary>
    [Serializable]
    public sealed class NightmareRecord
    {
        public const int LogLength = 20;
        public bool Unlocked;
        /// <summary>Highest tier cleared (0: none) and highest tier the door offers.</summary>
        public int BestTier;
        public int MaxTier = 1;
        public int RunCount;
        /// <summary>Tenth tiers whose first-clear unique was given.</summary>
        public List<int> FirstClears = new List<int>();
        /// <summary>11-25: nemesis tiers whose sure relic / mythic was given, and the clears since the last relic and since the
        /// last mythic (tier 25 and up) — the account's 천장. Old saves: none and 0.</summary>
        public List<int> GearFirstClears = new List<int>();
        public int RelicDry, MythicDry;
        /// <summary>Fastest clear per tier, as parallel lists (tier, tenths of a second).</summary>
        public List<int> BestTiers = new List<int>(), BestTenths = new List<int>();
        /// <summary>The latest runs, newest first.</summary>
        public List<NightmareRunLog> Runs = new List<NightmareRunLog>();

        public int BestTenthsFor(int tier)
        {
            int i = BestTiers.IndexOf(tier);
            return i >= 0 && i < BestTenths.Count ? BestTenths[i] : -1;
        }

        public NightmareRecord Clone()
        {
            var r = new NightmareRecord { Unlocked = Unlocked, BestTier = BestTier, MaxTier = Math.Max(1, MaxTier), RunCount = RunCount, RelicDry = RelicDry, MythicDry = MythicDry };
            r.FirstClears.AddRange(FirstClears);
            r.GearFirstClears.AddRange(GearFirstClears);
            r.BestTiers.AddRange(BestTiers);
            r.BestTenths.AddRange(BestTenths);
            foreach (var l in Runs) r.Runs.Add(new NightmareRunLog { Tier = l.Tier, Tenths = l.Tenths, Deaths = l.Deaths, Cleared = l.Cleared, Party = l.Party });
            return r;
        }

        /// <summary>The better of two records (another character's save, the account file): nothing earned is ever lost.</summary>
        public static NightmareRecord Merge(NightmareRecord a, NightmareRecord b)
        {
            if (a == null) return b?.Clone() ?? new NightmareRecord();
            if (b == null) return a.Clone();
            var basis = a.RunCount >= b.RunCount ? a : b; // the newer log
            var o = ReferenceEquals(basis, a) ? b : a;
            var r = basis.Clone();
            r.Unlocked |= o.Unlocked;
            r.BestTier = Math.Max(r.BestTier, o.BestTier);
            r.MaxTier = Math.Max(r.MaxTier, o.MaxTier);
            foreach (int t in o.FirstClears) if (!r.FirstClears.Contains(t)) r.FirstClears.Add(t);
            foreach (int t in o.GearFirstClears) if (!r.GearFirstClears.Contains(t)) r.GearFirstClears.Add(t);
            for (int i = 0; i < o.BestTiers.Count && i < o.BestTenths.Count; i++) r.NoteTime(o.BestTiers[i], o.BestTenths[i]);
            return r;
        }

        public void NoteTime(int tier, int tenths)
        {
            int i = BestTiers.IndexOf(tier);
            if (i < 0) { BestTiers.Add(tier); BestTenths.Add(tenths); }
            else if (i < BestTenths.Count && tenths < BestTenths[i]) BestTenths[i] = tenths;
        }

        /// <summary>Writes a finished run in: the log, the best tier and time, the next tier, the first clear.</summary>
        public void Note(NightmareResult r)
        {
            RunCount = Math.Max(RunCount, r.RunNumber);
            Runs.Insert(0, new NightmareRunLog { Tier = r.Tier, Cleared = r.Cleared, Deaths = r.Deaths, Tenths = (int)Math.Round(r.Seconds * 10.0), Party = r.Party ?? "" });
            if (Runs.Count > LogLength) Runs.RemoveRange(LogLength, Runs.Count - LogLength);
            if (!r.Cleared) return;
            BestTier = Math.Max(BestTier, r.Tier);
            MaxTier = Math.Max(MaxTier, Math.Min(Nightmare.MaxTier, r.NextTier));
            NoteTime(r.Tier, (int)Math.Round(r.Seconds * 10.0));
            if (r.FirstClear != null && !FirstClears.Contains(r.Tier)) FirstClears.Add(r.Tier);
            if (r.GearFirstClear && !GearFirstClears.Contains(r.Tier)) GearFirstClears.Add(r.Tier);
            RelicDry = r.RelicDry;
            MythicDry = r.MythicDry;
        }
    }
}
