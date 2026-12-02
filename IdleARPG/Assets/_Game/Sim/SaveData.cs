using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// Everything needed to resume a delve (GDD §19 Save/). Plain public fields so JsonUtility can write it;
    /// missing fields in an older file keep these defaults, and <see cref="Version"/> drives migrations.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public int Seed;
        public long SavedAtUnix;

        public string ClassId = "ashknight";
        public int Level = 1, Xp;
        /// <summary>GDD §11.5 (old saves: 0 / 0 / 0 / −1).</summary>
        public int EmberLevel, Rebirths, DeepestActCleared = -1;
        public long OverflowXp;
        /// <summary>심지 레벨 and its XP (old saves: 0).</summary>
        public int WickLevel;
        public long WickXp;
        public float HpFraction = 1f;
        public int FloorIndex, Deaths, Kills, NextItemUid = 1, AshShards, LanternOil;
        /// <summary>11-25 신화 조각 (from salvaging relics and mythics; the altar makes a mythic of them). Old saves: 0.</summary>
        public int MythicShards;
        public bool FirstLegendaryGiven;
        /// <summary>GDD §8.1: the act II boss's promised first unique has come (old saves: false — one more unique at the next act boss from act II on).</summary>
        public bool FirstUniqueGiven;
        public int Filter = (int)FilterPreset.Normal;
        /// <summary>자동 분해: drops of this rarity or lower go to ash as they fall (−1 off); see <see cref="SimWorld.AutoSalvage"/>.</summary>
        public int AutoSalvage = (int)Rarity.Common;
        /// <summary>환생 증강 카드: chosen cards, the waiting deal (or null), its re-deal spent, deals this life, branch skill sets.</summary>
        public List<string> Augments = new List<string>();
        public List<string> AugOffer;
        public bool AugRerolled;
        public int AugDeals;
        public List<string> BranchSets = new List<string>();
        public bool AugSwitchSets = true;
        /// <summary>직접 filter rules, three ints each: condition, value, action.</summary>
        public List<int> CustomRules = new List<int>();
        /// <summary>True once a save has written <see cref="CustomRules"/> (an empty list then means "no rules").</summary>
        public bool CustomRulesSet;
        public bool AutoEquip = true;
        /// <summary>Uids of bag pieces whose auto-equip the player undid (UX plan A6); old saves: none.</summary>
        public List<int> AutoEquipDeclined = new List<int>();

        public List<EquippedEntry> Equipped = new List<EquippedEntry>();
        public List<Item> Bag = new List<Item>();
        public List<int> RecentDropUids = new List<int>();

        public string LootRng = "", CombatRng = "";

        /// <summary>Rolling efficiency for offline progress (GDD §13).</summary>
        public float KillsPerMinute, XpPerMinute, DropsPerMinute;

        // Skill system (docs/specs/2026-11-19-skill-rune-synergy-design.md): ring preset, gauge, uses, evolutions, mastery.
        public int Preset;
        public int TalentFocus = -1;
        public List<int> RuneCounts = new List<int>();
        public List<string> RunewordsFound = new List<string>();
        /// <summary>적 도감: parallel lists (JsonUtility has no dictionaries).</summary>
        public List<string> KillIds = new List<string>();
        public List<int> KillCounts = new List<int>();
        public List<string> Achieved = new List<string>();
        public List<string> Letters = new List<string>(), LettersRead = new List<string>();
        public int GrandCount, MaxChainDepth, IgniteCount, LanternColor;
        public bool UseCustomRing;
        /// <summary>Skill set the save was made with; below <see cref="SimWorld.SkillSetVersion"/> the hero starts again on its
        /// class's signature build (휠윈드 · 속사 · 축복의 망치 · 원소, 11-21).</summary>
        public int SkillSet;
        public List<string> CustomSkills = new List<string>();
        public List<int> CustomSigils = new List<int>();
        public int Order;
        public bool FloorLock;
        public bool CodexFirst, TopLoop;
        /// <summary>자동 점화 option (old saves: off).</summary>
        public bool AutoIgnite;
        public int Stance;
        public bool CampUnlocked;
        public int OilStoreLevel, CartographerLevel;
        public float Gauge;
        public List<string> SkillUseIds = new List<string>();
        public List<int> SkillUseCounts = new List<int>();
        public List<string> Evolved = new List<string>();
        /// <summary>기억의 나무 (11-21). Old saves read 0: their evolutions become legacy and the tree grows by 자동 분배.</summary>
        public int TreeVersion;
        public List<string> TreeNodes = new List<string>();
        public bool TreeAuto = true;
        public List<string> LegacyEvolved = new List<string>();
        public List<int> ResonanceCounts = new List<int>();
        /// <summary>UX plan D2: menus opened (<see cref="MenuId"/>) and the ones whose window was looked at (old saves: empty,
        /// so their progress opens everything it has reached, without a NEW badge).</summary>
        public List<int> MenusOpened = new List<int>(), MenusSeen = new List<int>();
        /// <summary>P2-18 장비 도감: ids of the uniques and legendary powers that have dropped (old saves: empty, then filled from what is worn and bagged).</summary>
        public List<string> SeenUniques = new List<string>(), SeenPowers = new List<string>();
        /// <summary>11-25: ids of the mythics found (old saves: empty).</summary>
        public List<string> SeenMythics = new List<string>();
        /// <summary>P2-32 로드아웃 3개 and the one in use (old saves: none, so loadout 1 is the setup they load with).</summary>
        public List<Loadout> Loadouts = new List<Loadout>();
        public int LoadoutIndex;
        /// <summary>P2-33 이정표 달력: time hunted, marks reached, kills at the last mark (old saves: 0 / 0 / −1, so the
        /// calendar starts at their load).</summary>
        public double HuntSeconds;
        public int Milestones;
        public int MilestoneKills = -1;
        /// <summary>11-25 악몽 던전 (Nightmare.cs): the account's door, best tier, next tier, first clears and run log as this
        /// character carries them (the View merges it with account_nightmare.txt). Old saves: the defaults (shut, tier 1).</summary>
        public NightmareRecord Nightmare = new NightmareRecord();
        /// <summary>11-25 돌아갈 마을 (SimWorld.Town): visits, lines heard, the peddler's shelves (slot×4 + premium 2 + sold 1),
        /// the day's board as parallel lists, the trophy hall. Old saves: none of it — TownSaved false backfills the hall.</summary>
        public bool TownSaved;
        public int TownVisits, TownLinesCount;
        public List<string> TownLinesHeard = new List<string>();
        public int PeddlerRestocks, PeddlerBosses, PeddlerSeen;
        public List<int> PeddlerStock = new List<int>();
        public int BoardDay, BoardSeenDay;
        public bool BoardClaimed;
        public List<int> BoardKinds = new List<int>(), BoardElems = new List<int>(), BoardTargets = new List<int>(), BoardPoints = new List<int>(), BoardProgress = new List<int>();
        public List<TrophyEntry> Trophies = new List<TrophyEntry>();
        public int TrophiesSeen;
        /// <summary>11-25 데모판 (Edition): true once a demo build has written this save, and kept by the full game (for
        /// analytics only; no rule reads it). Old saves: false.</summary>
        public bool DemoOrigin;
    }

    [Serializable]
    public sealed class EquippedEntry
    {
        public int Spot;
        public Item Item;
    }
}
