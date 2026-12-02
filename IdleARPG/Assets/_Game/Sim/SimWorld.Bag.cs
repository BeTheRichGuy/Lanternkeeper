namespace Lanternkeeper.Sim
{
    /// <summary>
    /// 2026-11-21 재기획 §5.4: the gear panel works the bag by hand — equip, lock, salvage one, salvage all.
    /// Called between ticks from the GUI; nothing here emits events (the panel redraws from state).
    /// </summary>
    public sealed partial class SimWorld
    {
        public Item FindInBag(int uid) => Bag.Items.Find(i => i.Uid == uid);

        /// <summary>The item wherever it is: bag or worn (null if neither).</summary>
        public Item FindItem(int uid)
        {
            var it = FindInBag(uid);
            if (it != null) return it;
            foreach (var worn in Hero.Gear.Spots) if (worn != null && worn.Uid == uid) return worn;
            return null;
        }

        /// <summary>Where a bag item would go: an empty spot of its kind first, else the one it improves most.</summary>
        public EquipSpot SpotFor(Item item) => HeroStats.Compare(Hero, item).Spot;

        /// <summary>Wears a bag item (GDD §8.2: 통합 레벨 must reach it). The replaced piece takes its place in the bag.</summary>
        public bool EquipFromBag(int uid)
        {
            int idx = Bag.Items.FindIndex(i => i.Uid == uid);
            if (idx < 0) return false;
            var item = Bag.Items[idx];
            if (item.ReqLevel > Hero.IntegratedLevel || !HeroStats.FitsClass(item, Hero.ClassId)) return false;
            var old = Hero.Gear.Equip(item, SpotFor(item));
            AutoEquipDeclined.Remove(uid); // worn by hand: no longer set aside
            Bag.Items.RemoveAt(idx);
            if (old != null) Bag.Items.Insert(idx, old);
            HeroStats.Recompute(Hero);
            SocketRunes();
            return true;
        }

        /// <summary>
        /// True while the last auto-equip can be taken back (UX plan A6): its piece is still worn where it went, and the old
        /// one is in the bag — or was salvaged on the spot and the ash it gave is still there to buy it back.
        /// </summary>
        public bool CanUndoAutoEquip
        {
            get
            {
                var s = LastAutoSwap;
                if (s == null || Hero.Gear.Spots[(int)s.Spot] != s.New) return false;
                if (s.Old != null && Bag.Items.Contains(s.Old)) return true; // the two trade places
                if (Bag.Items.Count >= Bag.Capacity) return false;           // the new piece needs a place
                return s.Old == null || (s.AshPaid > 0 && Bag.AshShards >= s.AshPaid);
            }
        }

        /// <summary>
        /// 직전 교체 되돌리기: the old piece goes back on, the new one into the bag, and auto-equip leaves that piece alone
        /// from then on (it would otherwise come straight back at the next level).
        /// </summary>
        public bool UndoAutoEquip()
        {
            if (!CanUndoAutoEquip) return false;
            var s = LastAutoSwap;
            int idx = s.Old != null ? Bag.Items.IndexOf(s.Old) : -1;
            if (idx >= 0) Bag.Items[idx] = s.New;
            else
            {
                if (s.Old != null) Bag.AshShards -= s.AshPaid;
                Bag.Items.Add(s.New);
            }
            Hero.Gear.Equip(s.Old, s.Spot);
            AutoEquipDeclined.Add(s.New.Uid);
            LastAutoSwap = null;
            HeroStats.Recompute(Hero);
            SocketRunes();
            return true;
        }

        /// <summary>D9: how many of the swaps made while away can still go back (the new piece still worn, the old one in the bag).</summary>
        public int UndoableOfflineSwaps(OfflineReport r)
        {
            int n = 0, room = Bag.Capacity - Bag.Items.Count;
            foreach (var s in r.Swaps)
            {
                if (Hero.Gear.Spots[(int)s.Spot] != s.New) continue;
                if (s.Old != null ? Bag.Items.Contains(s.Old) : room-- > 0) n++;
            }
            return n;
        }

        /// <summary>
        /// D9 자동 장착 되돌리기 on return: each spot gets back what it wore before the time away, if that piece is still in
        /// the bag (a salvaged one is gone — its spot keeps the new piece); the new pieces go to the bag and auto-equip leaves
        /// them alone from then on, as with the single undo. Returns how many went back.
        /// </summary>
        public int UndoOfflineSwaps(OfflineReport r)
        {
            int n = 0;
            foreach (var s in r.Swaps)
            {
                if (Hero.Gear.Spots[(int)s.Spot] != s.New) continue;
                int idx = s.Old != null ? Bag.Items.IndexOf(s.Old) : -1;
                if (idx >= 0) Bag.Items[idx] = s.New;
                else if (s.Old == null && Bag.Items.Count < Bag.Capacity) Bag.Items.Add(s.New);
                else continue;
                Hero.Gear.Equip(s.Old, s.Spot);
                AutoEquipDeclined.Add(s.New.Uid);
                n++;
            }
            if (n == 0) return 0;
            if (LastAutoSwap != null && Hero.Gear.Spots[(int)LastAutoSwap.Spot] != LastAutoSwap.New) LastAutoSwap = null;
            HeroStats.Recompute(Hero);
            SocketRunes();
            return n;
        }

        /// <summary>잠금 on or off, for a bag item or a worn one.</summary>
        public void ToggleLock(int uid)
        {
            var it = FindItem(uid);
            if (it != null) it.Locked = !it.Locked;
        }

        /// <summary>Breaks one bag item into ash shards. A locked item refuses.</summary>
        public bool SalvageFromBag(int uid)
        {
            int idx = Bag.Items.FindIndex(i => i.Uid == uid);
            if (idx < 0 || Bag.Items[idx].Locked) return false;
            var it = Bag.Items[idx];
            Bag.Items.RemoveAt(idx);
            int ash = LootFilter.SalvageValue(it);
            Bag.PaySalvage(it); // ash, and 신화 조각 for a relic or a mythic
            LastSalvaged = it; // kept for Z (UX plan A7): the piece, its place and what it paid
            LastSalvagedAsh = ash;
            _lastSalvagedIndex = idx;
            return true;
        }

        /// <summary>The piece the last hand salvage broke (null once undone or after a bulk salvage). Not saved, not hashed.</summary>
        public Item LastSalvaged { get; private set; }
        public int LastSalvagedAsh { get; private set; }
        int _lastSalvagedIndex;

        /// <summary>Z can put it back only while the ash it gave is still there and the bag has a place.</summary>
        public bool CanUndoSalvage =>
            LastSalvaged != null && Bag.Items.Count < Bag.Capacity && Bag.AshShards >= LastSalvagedAsh
            && Bag.MythicShards >= LootFilter.ShardValue(LastSalvaged);

        /// <summary>분해 되돌리기: the piece returns to its old place and the ash it paid is taken back.</summary>
        public bool UndoSalvage()
        {
            if (!CanUndoSalvage) return false;
            Bag.AshShards -= LastSalvagedAsh;
            Bag.MythicShards -= LootFilter.ShardValue(LastSalvaged);
            Bag.Items.Insert(System.Math.Min(_lastSalvagedIndex, Bag.Items.Count), LastSalvaged);
            LastSalvaged = null;
            return true;
        }

        /// <summary>
        /// What 일괄 분해 takes: not locked, and below legendary with no ★ line — or any piece this class can never wear
        /// (11-24: an older save's bag held a dozen of another class's uniques).
        /// </summary>
        /// <param name="withLegendary">The confirm box's "전설도 포함" (critique 9 P0: a full bag of legendaries had no way
        /// out): legendaries go too. Uniques, ★ pieces and locked ones still stay.</param>
        public bool BulkSalvageable(Item it, bool withLegendary = false) =>
            BulkSalvageable(it, withLegendary ? SalvageGroups.WithLegendary : SalvageGroups.Default);

        /// <summary>
        /// 일괄 분해 by chosen groups: not locked, not worn by another loadout, and either its group is chosen or this class can
        /// never wear it. Uniques have no group (never taken for their rarity).
        /// </summary>
        public bool BulkSalvageable(Item it, SalvageGroups groups) => !it.Locked && !InOtherLoadout(it)
            && ((SalvageGroupOf(it) & groups) != 0 || !HeroStats.FitsClass(it, Hero.ClassId));

        /// <summary>The one group a bag item belongs to: a ★ line makes it 고대 whatever its rarity; a unique, relic or mythic is none
        /// (one at a time by hand only: they are the chase, and a relic or mythic pays 신화 조각).</summary>
        public static SalvageGroups SalvageGroupOf(Item it)
        {
            if (it.Rarity >= Rarity.Unique) return SalvageGroups.None;
            if (it.GreaterCount > 0) return SalvageGroups.Ancient;
            switch (it.Rarity)
            {
                case Rarity.Common: return SalvageGroups.Common;
                case Rarity.Magic: return SalvageGroups.Magic;
                case Rarity.Rare: return SalvageGroups.Rare;
                default: return SalvageGroups.Legendary;
            }
        }

        /// <summary>How many of each rarity (index = <see cref="Rarity"/>) 일괄 분해 would take; read-only, for its confirm box.</summary>
        public int[] BulkSalvageCounts(bool withLegendary = false) =>
            BulkSalvageCounts(withLegendary ? SalvageGroups.WithLegendary : SalvageGroups.Default);

        public int[] BulkSalvageCounts(SalvageGroups groups)
        {
            var n = new int[(int)Rarity.Mythic + 1];
            foreach (var it in Bag.Items) if (BulkSalvageable(it, groups)) n[(int)it.Rarity]++;
            return n;
        }

        /// <summary>For each group bit (index = log2 of the flag: common 0 … ancient 4): how many pieces and how many ash shards
        /// sit in it, locked and other-loadout pieces left out. Independent of what is chosen, so a box can show every row.</summary>
        public void SalvageGroupTotals(out int[] counts, out int[] shards)
        {
            counts = new int[SalvageGroupCount];
            shards = new int[SalvageGroupCount];
            foreach (var it in Bag.Items)
            {
                if (it.Locked || InOtherLoadout(it)) continue;
                int g = GroupIndex(SalvageGroupOf(it));
                if (g < 0) continue;
                counts[g]++;
                shards[g] += LootFilter.SalvageValue(it);
            }
        }

        public const int SalvageGroupCount = 5;

        public static int GroupIndex(SalvageGroups g)
        {
            for (int i = 0; i < SalvageGroupCount; i++) if (g == (SalvageGroups)(1 << i)) return i;
            return -1;
        }

        /// <summary>Ash shards 일괄 분해 of these groups would give, for the box's total.</summary>
        public int BulkSalvageShards(SalvageGroups groups)
        {
            int n = 0;
            foreach (var it in Bag.Items) if (BulkSalvageable(it, groups)) n += LootFilter.SalvageValue(it);
            return n;
        }

        /// <summary>일괄 분해: everything below legendary (or below unique, <paramref name="withLegendary"/>) without a ★ line
        /// and not locked. Returns how many went.</summary>
        public int SalvageAll(bool withLegendary = false) =>
            SalvageAll(withLegendary ? SalvageGroups.WithLegendary : SalvageGroups.Default);

        public int SalvageAll(SalvageGroups groups)
        {
            int n = 0;
            for (int i = Bag.Items.Count - 1; i >= 0; i--)
            {
                var it = Bag.Items[i];
                if (!BulkSalvageable(it, groups)) continue;
                Bag.Items.RemoveAt(i);
                Bag.PaySalvage(it);
                n++;
            }
            return n;
        }
    }

    /// <summary>일괄 분해 groups the player ticks (희승 11-25: choose to salvage 전설 and 고대 too). 고대 = a piece with a ★ line.</summary>
    [System.Flags]
    public enum SalvageGroups
    {
        None = 0, Common = 1, Magic = 2, Rare = 4, Legendary = 8, Ancient = 16,
        /// <summary>일반 · 마법 · 희귀: what the box ticks at first.</summary>
        Default = Common | Magic | Rare,
        WithLegendary = Default | Legendary,
        All = WithLegendary | Ancient,
    }
}
