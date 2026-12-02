using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>The right-edge menu, in the HUD's order (HudBar.Menu).</summary>
    public enum MenuId { Bag, Ring, Tree, Camp, Codex, Story, Journal, Settings, Help, Character }

    /// <summary>
    /// UX plan D2: menus open on a schedule (Lv 1 가방·능력치·도움말·설정, Lv 2 스킬 배치, Lv 4 스킬 트리, Lv 6 도감·알림
    /// 기록, the first story fragment 이야기, the act I boss 야영지). Screen gating only — nothing here is read by the tick or
    /// the state hash. Once open a menu stays open (a rebirth to Lv 1 never shuts it); <see cref="MenusSeen"/> holds the ones
    /// whose window has been opened, so the rest wear a NEW badge.
    /// </summary>
    public sealed partial class SimWorld
    {
        public const int MenuCount = 10;
        public readonly HashSet<MenuId> MenusOpened = new HashSet<MenuId>(), MenusSeen = new HashSet<MenuId>();

        /// <summary>The level a menu waits for (1 = from the start); 야영지 and 이야기 wait for an event instead.</summary>
        public static int MenuLevel(MenuId m) =>
            m == MenuId.Ring ? 2 : m == MenuId.Tree ? 4 : m == MenuId.Codex || m == MenuId.Journal ? 6 : 1;

        /// <summary>What the hero's progress alone opens. A hero that has been reborn once reached the level cap.</summary>
        public bool MenuOpenByProgress(MenuId m)
        {
            if (m == MenuId.Camp) return CampUnlocked;
            if (m == MenuId.Story) return Hero.Letters.Count > 0;
            int peak = Hero.Rebirths > 0 ? LevelCap : Hero.Level;
            return peak >= MenuLevel(m);
        }

        public bool MenuUnlocked(MenuId m) => MenusOpened.Contains(m) || MenuOpenByProgress(m);

        /// <summary>Opened since the player last looked: the NEW badge.</summary>
        public bool MenuIsNew(MenuId m) => MenusOpened.Contains(m) && !MenusSeen.Contains(m);

        public void MarkMenuSeen(MenuId m)
        {
            if (!MenuUnlocked(m)) return;
            MenusOpened.Add(m);
            MenusSeen.Add(m);
        }

        /// <summary>Records the menus progress has opened since the last call; returns how many (added to <paramref name="opened"/>).</summary>
        public int UpdateUnlocks(List<MenuId> opened = null)
        {
            int n = 0;
            for (int i = 0; i < MenuCount; i++)
            {
                var m = (MenuId)i;
                if (MenusOpened.Contains(m) || !MenuOpenByProgress(m)) continue;
                MenusOpened.Add(m);
                opened?.Add(m);
                n++;
            }
            return n;
        }

        /// <summary>Everything open now counts as already seen (a new hero's first menus, a save from before the schedule).</summary>
        void SeedUnlocks()
        {
            for (int i = 0; i < MenuCount; i++)
                if (MenuOpenByProgress((MenuId)i)) { MenusOpened.Add((MenuId)i); MenusSeen.Add((MenuId)i); }
        }

        /// <summary>The account's record (another character's unlocks): open and seen there stays so here.</summary>
        public void AdoptUnlocks(IEnumerable<MenuId> opened, IEnumerable<MenuId> seen)
        {
            if (opened != null) foreach (var m in opened) if ((int)m >= 0 && (int)m < MenuCount) MenusOpened.Add(m);
            if (seen != null) foreach (var m in seen) if (MenusOpened.Contains(m)) MenusSeen.Add(m);
        }

        /// <summary>
        /// D3: the camp facility whose next level the purse covers now (1 기름 저장고, 2 지도 제작자), else −1. 명품화 is
        /// left out: some piece can nearly always take one, and a dot that never goes away says nothing.
        /// </summary>
        public int CampUpgradeAffordable
        {
            get
            {
                if (!CampUnlocked) return -1;
                bool Covers((int ash, int oil) c) => Bag.AshShards >= c.ash && Bag.LanternOil >= c.oil;
                if (OilStoreLevel < MaxOilStore && Covers(OilStoreCost(OilStoreLevel))) return 1;
                if (CartographerLevel < MaxCartographer && Covers(CartographerCost(CartographerLevel))) return 2;
                return -1;
            }
        }

        /// <summary>D3: the camp's orange dot — a rebirth is ready, or a facility upgrade is affordable.</summary>
        public bool CampHasTodo => CampUnlocked && (CanRebirth || CampUpgradeAffordable >= 0);

        void WriteUnlocks(SaveData s)
        {
            foreach (var m in MenusOpened) s.MenusOpened.Add((int)m);
            foreach (var m in MenusSeen) s.MenusSeen.Add((int)m);
        }

        /// <summary>Old saves have no record: whatever their progress has reached opens, without a NEW badge.</summary>
        void ReadUnlocks(SaveData s)
        {
            if (s.MenusOpened != null) foreach (int m in s.MenusOpened) if (m >= 0 && m < MenuCount) MenusOpened.Add((MenuId)m);
            if (s.MenusSeen != null) foreach (int m in s.MenusSeen) if (m >= 0 && m < MenuCount && MenusOpened.Contains((MenuId)m)) MenusSeen.Add((MenuId)m);
            for (int i = 0; i < MenuCount; i++)
                if (!MenusOpened.Contains((MenuId)i) && MenuOpenByProgress((MenuId)i)) { MenusOpened.Add((MenuId)i); MenusSeen.Add((MenuId)i); }
        }
    }
}
