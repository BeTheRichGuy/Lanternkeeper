using System;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// GDD §14 야영지 (M2 Task 5): opens the first time an act boss falls. Costs are ash shards + lantern oil (no gold
    /// yet). No timers; the only chance is the blacksmith's 강화 (never a loss: no break, no step down).
    /// </summary>
    public sealed partial class SimWorld
    {
        public const int MaxEnhance = 10, MaxOilStore = 4, MaxCartographer = 3;

        public bool CampUnlocked;
        /// <summary>등불 기름 저장고: each level adds 3 h to the offline cap (12 h → 24 h).</summary>
        public int OilStoreLevel;
        /// <summary>지도 제작자: 1 unlocks expedition orders, 2 the floor lock switch, 3 "도감 먼저".</summary>
        public int CartographerLevel;

        public double OfflineCapSeconds => (12 + 3 * OilStoreLevel) * 3600.0;

        public static (int ash, int oil) OilStoreCost(int level) => (50 * (level + 1), 5 * (level + 1));
        public static (int ash, int oil) CartographerCost(int level) => (40 * (level + 1), 4 * (level + 1));

        bool Pay((int ash, int oil) cost)
        {
            if (!CampUnlocked || Bag.AshShards < cost.ash || Bag.LanternOil < cost.oil) return false;
            Bag.AshShards -= cost.ash;
            Bag.LanternOil -= cost.oil;
            return true;
        }

        // ---------- 11-25 대장간 강화 +1..+10 (docs/design/1125_endgame_gear.md §4, replaces 명품화) ----------

        /// <summary>Success chance in permille of the step to +1 … +10 (index = the level now).</summary>
        static readonly int[] EnhanceChances = { 1000, 1000, 900, 800, 650, 500, 400, 300, 200, 120 };
        static readonly int[] EnhanceAsh = { 30, 40, 60, 90, 140, 210, 320, 480, 720, 1100 };
        static readonly int[] EnhanceOil = { 0, 0, 0, 0, 2, 3, 5, 8, 12, 18 };

        /// <summary>Every stat of an item at 강화 +<paramref name="level"/> grows by this many percent: 4 a step, +8 more at +5 and +12 more at +10 (+60 in all).</summary>
        public static int EnhancePct(int level)
        {
            level = Math.Max(0, Math.Min(MaxEnhance, level));
            return 4 * level + (level >= 5 ? 8 : 0) + (level >= 10 ? 12 : 0);
        }

        /// <summary>The chance (permille) of the step from <paramref name="current"/> to the next level; 0 at the top.</summary>
        public static int EnhanceChance(int current) => current < 0 || current >= MaxEnhance ? 0 : EnhanceChances[current];

        /// <summary>A failed try fills 장인의 기운 by half the step's chance; at 1000 the next try cannot fail.</summary>
        public static int EnhanceMeterGain(int current) => EnhanceChance(current) / 2;
        public const int EnhanceMeterFull = 1000;

        /// <summary>A 유물 costs ×1.5 a try, a 신화 ×2 (rounded up).</summary>
        public static float EnhanceCostMul(Rarity r) => r == Rarity.Mythic ? 2f : r == Rarity.Relic ? 1.5f : 1f;

        /// <summary>What one try on <paramref name="item"/> costs (its next step, its rarity).</summary>
        public static (int ash, int oil) EnhanceCost(Item item)
        {
            int lv = Math.Max(0, Math.Min(MaxEnhance - 1, item.Enhance));
            float m = EnhanceCostMul(item.Rarity);
            return ((int)Math.Ceiling(EnhanceAsh[lv] * m), (int)Math.Ceiling(EnhanceOil[lv] * m));
        }

        public static bool CanEnhance(Item item) => item != null && item.Enhance < MaxEnhance;

        /// <summary>The next try succeeds for sure (a sure step, or 장인의 기운 full).</summary>
        public static bool EnhanceSure(Item item) => EnhanceChance(item.Enhance) >= 1000 || item.EnhanceMeter >= EnhanceMeterFull;

        /// <summary>What a run of tries did (the View shows it: tries, fails, spent, from → to).</summary>
        public struct EnhanceResult
        {
            public int Tries, Successes, Ash, Oil, From, To;
            /// <summary>Stopped because the purse could not pay the next try.</summary>
            public bool Short;
        }

        /// <summary>[강화]: one try on the worn piece in <paramref name="spot"/>.</summary>
        public EnhanceResult Enhance(EquipSpot spot) => EnhanceRun(spot, 1, -1);

        /// <summary>[목표까지 자동 +N]: tries until the piece reaches +<paramref name="target"/> or the purse runs dry.</summary>
        public EnhanceResult EnhanceTo(EquipSpot spot, int target) => EnhanceRun(spot, int.MaxValue, Math.Min(MaxEnhance, target));

        /// <summary>[확정까지]: tries until the next level is reached (장인의 기운 caps the tries) or the purse runs dry.</summary>
        public EnhanceResult EnhanceNext(EquipSpot spot)
        {
            var item = Hero.Gear[spot];
            return EnhanceRun(spot, int.MaxValue, item == null ? 0 : item.Enhance + 1);
        }

        /// <summary>
        /// The one loop: each try pays its step's cost and rolls the loot rng (a sure step rolls nothing). Success: one level
        /// up, the meter back to 0. Failure: nothing is lost, the meter fills (<see cref="EnhanceMeterGain"/>). Stops after
        /// <paramref name="maxTries"/>, at <paramref name="target"/> (−1: none) or when the purse is short.
        /// </summary>
        EnhanceResult EnhanceRun(EquipSpot spot, int maxTries, int target)
        {
            var item = Hero.Gear[spot];
            var r = new EnhanceResult { From = item?.Enhance ?? 0, To = item?.Enhance ?? 0 };
            if (item == null) return r;
            while (r.Tries < maxTries && CanEnhance(item) && (target < 0 || item.Enhance < target))
            {
                var cost = EnhanceCost(item);
                if (!Pay(cost)) { r.Short = true; break; }
                r.Tries++;
                r.Ash += cost.ash;
                r.Oil += cost.oil;
                bool ok = EnhanceSure(item) || _lootRng.Range(0, 1000) < EnhanceChance(item.Enhance);
                if (ok)
                {
                    item.Enhance++;
                    item.EnhanceMeter = 0;
                    r.Successes++;
                }
                else item.EnhanceMeter = Math.Min(EnhanceMeterFull, item.EnhanceMeter + EnhanceMeterGain(item.Enhance));
            }
            r.To = item.Enhance;
            if (r.Successes > 0)
            {
                HeroStats.Recompute(Hero);
                Events.Add(new SimEvent { Type = SimEventType.Equip, TargetId = item.Uid, Pos = Hero.Pos, Item = item });
            }
            return r;
        }

        /// <summary>
        /// The worst case of one step from <paramref name="current"/>: tries until 장인의 기운 is full, plus the sure one
        /// (+10 at 12%: 16 fails fill 6% × 16 = 96%, the 17th fills it, the 18th cannot fail).
        /// </summary>
        public static int EnhanceMaxTries(int current)
        {
            int c = EnhanceChance(current);
            if (c <= 0) return 0;
            if (c >= 1000) return 1;
            int gain = c / 2, fails = (EnhanceMeterFull + gain - 1) / gain;
            return fails + 1;
        }

        // ---------- GDD §9 재굴림 (crafting at the camp's anvil) ----------

        public const int RerollStability = 4;
        public static (int ash, int oil) RerollCost(int rerolls) => (10 * (rerolls + 1), 0);

        /// <summary>True when line <paramref name="line"/> of this item may be rerolled now (budget and line rule).</summary>
        public static bool CanReroll(Item item, int line) =>
            item != null && line >= 0 && line < item.Affixes.Count && item.StabilityLeft >= RerollStability
            && (item.RerollLine < 0 || item.RerollLine == line);

        /// <summary>
        /// 재굴림: line <paramref name="line"/> of the item in <paramref name="spot"/> rolls a new affix. Costs 4 stability
        /// and ash shards that climb with every reroll; once a line is picked, only that line can be rerolled.
        /// </summary>
        public bool Reroll(EquipSpot spot, int line)
        {
            var item = Hero.Gear[spot];
            if (!CanReroll(item, line) || !Pay(RerollCost(item.Rerolls))) return false;
            item.Stability = item.StabilityLeft - RerollStability;
            item.Rerolls++;
            item.RerollLine = line;
            item.Affixes[line] = ItemGen.RerollAffix(_lootRng, item, line);
            if (item.Rarity == Rarity.Magic && line == 0) // magic names come from the first line's adjective
                item.Name = ItemData.Affix(item.Affixes[0].Stat).Adjective + " " + ItemData.Base(item.BaseId).Name;
            HeroStats.Recompute(Hero);
            Events.Add(new SimEvent { Type = SimEventType.Equip, TargetId = item.Uid, Pos = Hero.Pos, Item = item });
            return true;
        }

        // ---------- GDD §9 재련 (Temper) ----------

        public const int TemperStability = 6;
        public static int MaxAffixes(Rarity r) => r == Rarity.Magic ? 2 : r == Rarity.Rare || r == Rarity.Legendary ? 4 : r == Rarity.Relic ? ItemGen.RelicLines : 0;
        public static (int ash, int oil) TemperCost(Item item) => (30 * (item.Affixes.Count + 1), 1);

        public static bool CanTemper(Item item) =>
            item != null && item.Affixes.Count < MaxAffixes(item.Rarity) && item.StabilityLeft >= TemperStability
            && ItemGen.FreeAffixes(item) > 0;

        /// <summary>재련: one more affix line on the item (from the slot's pool, no duplicate stat), for 6 stability.</summary>
        public bool Temper(EquipSpot spot)
        {
            var item = Hero.Gear[spot];
            if (!CanTemper(item) || !Pay(TemperCost(item))) return false;
            item.Stability = item.StabilityLeft - TemperStability;
            item.Affixes.Add(default);
            item.Affixes[item.Affixes.Count - 1] = ItemGen.RerollAffix(_lootRng, item, item.Affixes.Count - 1);
            HeroStats.Recompute(Hero);
            Events.Add(new SimEvent { Type = SimEventType.Equip, TargetId = item.Uid, Pos = Hero.Pos, Item = item });
            return true;
        }

        // ---------- GDD §9 변환 제단: 룬 승급 3 → 1 ----------

        public const int TransmuteAsh = 20;

        /// <summary>The rune the altar would take three of (the most plentiful with three or more, not the last rune), or None.</summary>
        public Rune TransmuteFrom
        {
            get
            {
                Rune best = Rune.None;
                int bestN = 2;
                for (int i = 1; i < Runes.Count - 1; i++)
                    if (Bag.RuneCounts[i] > bestN) { bestN = Bag.RuneCounts[i]; best = (Rune)i; }
                return best;
            }
        }

        /// <summary>룬 승급: three of the most plentiful rune become one of the next rune.</summary>
        public bool TransmuteRune()
        {
            var from = TransmuteFrom;
            if (from == Rune.None || !Pay((TransmuteAsh, 0))) return false;
            Bag.RuneCounts[(int)from] -= 3;
            Bag.RuneCounts[(int)from + 1]++;
            Events.Add(new SimEvent { Type = SimEventType.RuneDrop, Pos = Hero.Pos, Value = (int)from + 1 });
            SocketRunes(); // a runeword may now be complete
            return true;
        }

        // ---------- 11-24 P2-27 변환 제단 레시피 + 소켓·룬 (GDD §8.7 보석공의 일을 제단이 맡는다) ----------

        public static readonly (int ash, int oil) LegendaryRecipeCost = (50, 2);

        /// <summary>A bag piece the altar may take for 전설 3 → 1: a legendary, not locked, no ★ line (★ is the chase).</summary>
        public static bool IsAltarFodder(Item it) => it != null && it.Rarity == Rarity.Legendary && !it.Locked && it.GreaterCount == 0;

        /// <summary>The slot with the most altar fodder in the bag (three or more; ties go to the earlier slot), or null.</summary>
        public Slot? LegendaryRecipeFrom
        {
            get
            {
                var n = new int[(int)Slot.Amulet + 1];
                foreach (var it in Bag.Items) if (IsAltarFodder(it) && !InOtherLoadout(it)) n[(int)it.Slot]++;
                Slot? best = null;
                int bestN = 2;
                for (int s = 0; s < n.Length; s++)
                    if (n[s] > bestN) { bestN = n[s]; best = (Slot)s; }
                return best;
            }
        }

        /// <summary>
        /// 전설 3 → 1: the three lowest-level legendaries of <see cref="LegendaryRecipeFrom"/> leave the bag and one
        /// legendary of <paramref name="to"/> comes in, at the highest level of the three. No chance of failure; the new
        /// piece rolls from the loot rng like any drop (no ★). Null when there is no fodder or the purse is short.
        /// </summary>
        public Item TransmuteLegendaries(Slot to)
        {
            var from = LegendaryRecipeFrom;
            if (from == null || !Pay(LegendaryRecipeCost)) return null;
            var fodder = Bag.Items.FindAll(it => IsAltarFodder(it) && !InOtherLoadout(it) && it.Slot == from.Value);
            fodder.Sort((a, b) => a.Ilvl != b.Ilvl ? a.Ilvl.CompareTo(b.Ilvl) : a.Uid.CompareTo(b.Uid));
            int ilvl = 1;
            for (int i = 0; i < 3; i++)
            {
                ilvl = Math.Max(ilvl, fodder[i].Ilvl);
                Bag.Items.Remove(fodder[i]);
            }
            var item = ItemGen.Roll(_lootRng, NextItemUid++, ilvl, Rarity.Legendary, to, 0f, Hero.ClassId);
            SeeGear(item);
            Bag.Items.Add(item); // three went out, so the bag has room
            return item;
        }

        public static (int ash, int oil) UniqueRerollCost(Item item) => (40 * (item.Rerolls + 1), 2);

        public static bool CanRerollUnique(Item item) => item != null && item.Rarity == Rarity.Unique && ItemData.Unique(item.UniqueId) != null;

        /// <summary>고유 수치 재굴림: every fixed line of the worn unique rolls again within its range (ItemGen.RerollUnique).</summary>
        public bool RerollUnique(EquipSpot spot)
        {
            var item = Hero.Gear[spot];
            if (!CanRerollUnique(item) || !Pay(UniqueRerollCost(item))) return false;
            ItemGen.RerollUnique(_lootRng, item, ItemData.Unique(item.UniqueId));
            item.Rerolls++;
            HeroStats.Recompute(Hero);
            Events.Add(new SimEvent { Type = SimEventType.Equip, TargetId = item.Uid, Pos = Hero.Pos, Item = item });
            return true;
        }

        /// <summary>Most sockets a slot can have — the drop rule in ItemGen.Roll: weapon and body armour 3, helm 2, the rest 0.</summary>
        public static int MaxSockets(Slot s) => s == Slot.Weapon || s == Slot.Armor ? 3 : s == Slot.Helm ? 2 : 0;
        public static (int ash, int oil) SocketCost(Item item) => (40 * (item.Sockets + 1), 2);
        public static bool CanAddSocket(Item item) => item != null && item.Sockets < MaxSockets(item.Slot);

        /// <summary>소켓 추가: one more socket on the worn piece (up to its slot's cap); a runeword may then fill it.</summary>
        public bool AddSocket(EquipSpot spot)
        {
            var item = Hero.Gear[spot];
            if (!CanAddSocket(item) || !Pay(SocketCost(item))) return false;
            item.Sockets++;
            item.NoAutoSocket = false; // a new socket: the piece takes runewords again
            Events.Add(new SimEvent { Type = SimEventType.Equip, TargetId = item.Uid, Pos = Hero.Pos, Item = item });
            SocketRunes();
            return true;
        }

        public const int UnsocketAsh = 15;

        /// <summary>룬 빼기: every rune in the worn piece goes back to the rune hoard (GDD §8.7: removed runes are kept).</summary>
        public bool RemoveRunes(EquipSpot spot)
        {
            var item = Hero.Gear[spot];
            if (item?.RuneSlots == null || item.RuneSlots.Count == 0 || !Pay((UnsocketAsh, 0))) return false;
            foreach (int r in item.RuneSlots) Bag.RuneCounts[r]++;
            item.RuneSlots.Clear();
            item.NoAutoSocket = true; // emptied on purpose: auto-socketing must not fill it straight back
            HeroStats.Recompute(Hero);
            Events.Add(new SimEvent { Type = SimEventType.Equip, TargetId = item.Uid, Pos = Hero.Pos, Item = item });
            return true;
        }

        // ---------- 11-25 신화 조각 제작 (변환 제단, docs/design/1125_endgame_gear.md §2) ----------

        /// <summary>A mythic of the player's choice costs this many 신화 조각 and this much ash.</summary>
        public const int MythicCraftShards = 30, MythicCraftAsh = 300;

        /// <summary>The mythics this class can make at the altar (its own two and the four shared).</summary>
        public MythicDef[] CraftableMythics => Array.FindAll(ItemData.Mythics, m => m.Fits(Hero.ClassId));

        public bool CanCraftMythic(MythicDef def) =>
            def != null && def.Fits(Hero.ClassId) && CampUnlocked && Bag.MythicShards >= MythicCraftShards && Bag.AshShards >= MythicCraftAsh;

        /// <summary>
        /// 신화 제작: <paramref name="id"/> made from 신화 조각, as if it fell from the clear chest of the account's best tier
        /// (its ★ chances; item level 100). Into the bag. Null when it cannot be made.
        /// </summary>
        public Item CraftMythic(string id)
        {
            var def = ItemData.Mythic(id);
            if (!CanCraftMythic(def) || !Pay((MythicCraftAsh, 0))) return null;
            Bag.MythicShards -= MythicCraftShards;
            int tier = Math.Max(1, NightmareRecord.BestTier);
            var item = ItemGen.RollMythic(_lootRng, NextItemUid++, Nightmare.ChestIlvl, Hero.ClassId, def, Nightmare.StarChance(tier, Rarity.Mythic));
            SeeGear(item);
            NoteMythicTrophy(item);
            Bag.Add(item);
            return item;
        }

        // ---------- GDD §9 도박 (수상한 상인) ----------

        /// <summary>Ash shards for one gamble: grows with the area level so it stays a real choice.</summary>
        public int GambleCost => 30 + 3 * AreaLevel;

        /// <summary>
        /// 도박: pick the slot, pay ash shards, get an unidentified item of that slot at the area's item level — at least
        /// magic, with +150% magic find. It goes through the usual auto-equip and filter.
        /// </summary>
        public Item Gamble(Slot slot)
        {
            if (!Pay((GambleCost, 0))) return null;
            return DropItem(Hero.Pos, Rarity.Magic, slot, 150f);
        }

        public bool UpgradeOilStore()
        {
            if (OilStoreLevel >= MaxOilStore || !Pay(OilStoreCost(OilStoreLevel))) return false;
            OilStoreLevel++;
            return true;
        }

        public bool UpgradeCartographer()
        {
            if (CartographerLevel >= MaxCartographer || !Pay(CartographerCost(CartographerLevel))) return false;
            CartographerLevel++;
            return true;
        }

        void UnlockCampIfActBoss(Enemy e)
        {
            if (CampUnlocked || !e.Boss || !IsActBossFloor) return;
            CampUnlocked = true;
            Events.Add(new SimEvent { Type = SimEventType.CampUnlocked, Pos = e.Pos });
        }
    }
}
