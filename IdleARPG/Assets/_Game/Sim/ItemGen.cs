using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>Rolls rarity and items (GDD §8.1–8.2, §11.4). Deterministic given the SimRng.</summary>
    public static class ItemGen
    {
        /// <summary>GDD §11.4 weights before magic find. Unique only from Lv15.</summary>
        public static Rarity RollRarity(SimRng rng, int heroLevel, float magicFindPct)
        {
            float mf = 1f + Math.Max(0f, magicFindPct) / 100f;
            // GDD §8.1 first appearance: rare and legendary from Lv3 (so the Lv3 legendary guarantee is the first one), unique from Lv15.
            float common = 60f, magic = 28f;
            float rare = heroLevel >= 3 ? 10f * mf : 0f;
            // 재기획 §8 드롭 경제 (11-21): legendaries were about 15 an hour (bags full of orange, one drop meant nothing);
            // a quarter of the old weight gives about 3–4, act bosses still guarantee one.
            float legendary = heroLevel >= 3 ? LegendaryWeight * mf : 0f;
            float unique = heroLevel >= 15 ? UniqueWeight * mf : 0f;
            float roll = rng.NextFloat() * (common + magic + rare + legendary + unique);
            if ((roll -= unique) < 0f) return Rarity.Unique;
            if ((roll -= legendary) < 0f) return Rarity.Legendary;
            if ((roll -= rare) < 0f) return Rarity.Rare;
            if ((roll -= magic) < 0f) return Rarity.Magic;
            return Rarity.Common;
        }

        public static int AffixCount(SimRng rng, Rarity r)
        {
            switch (r)
            {
                case Rarity.Magic: return rng.Range(1, 3);
                case Rarity.Rare: return rng.Range(3, 5);
                case Rarity.Legendary: return 3;
                case Rarity.Relic: return RelicLines;
                default: return 0;
            }
        }

        public static Item Roll(SimRng rng, int uid, int ilvl, Rarity rarity) => Roll(rng, uid, ilvl, rarity, null, 0f);

        /// <summary>★ lines: ×1.5 in the campaign, ×3.5 on gear from the 악몽 던전 (1125_endgame_gear.md §3 "극명한 차이", §7.2).</summary>
        public const float GreaterMul = 1.5f;
        /// <summary>A tuning knob (measured in §5 with the ladder), not a constant: the nightmare ★ step.</summary>
        public static float NightmareGreaterMul = 3.5f;
        /// <summary>유물: five random lines (a legendary has three).</summary>
        public const int RelicLines = 5;
        /// <summary>신화: its fixed lines at this share above what the unique rolls at the same item level.</summary>
        public const float MythicLineMul = 1.2f;

        /// <summary>
        /// Chance of a ★ line on rare and better: none before area level 20, then 0.5% a line rising 0.1% a level, up to 5%.
        /// (2→12% made about seven ★ pieces an hour in a 20 h sim — too common to be the chase.)
        /// </summary>
        public static float GreaterChance(int areaLevel) => areaLevel < GreaterFrom ? 0f : Math.Min(0.05f, 0.005f + (areaLevel - GreaterFrom) * 0.001f);

        /// <summary>★ from act II (area Lv10, was 20 ≈ 9 hours in): the early hours get a chase beyond rarity colours.</summary>
        public const int GreaterFrom = 10;
        // 11-24 (희승 "디아블로에서 먹었을때는 되게 기분 좋았는데"): uniques measured 1.8 an hour over 12 h × 4 classes;
        // half the weight gives about one an hour, the rarity the research puts a unique at (1124_legendary_drop_feel.md).
        public const float LegendaryWeight = 0.4f, UniqueWeight = 0.1f;

        /// <summary>
        /// <paramref name="slot"/>: only bases of that slot (도박, GDD §9); a unique then becomes a legendary, a mythic a relic.
        /// <paramref name="nightmare"/>: the piece comes from the 악몽 던전 (its ★ lines ×3.5, <see cref="Item.FromNightmare"/>).
        /// </summary>
        public static Item Roll(SimRng rng, int uid, int ilvl, Rarity rarity, Slot? slot, float greaterChance, string classId = null, bool nightmare = false)
        {
            ilvl = Math.Max(1, Math.Min(100, ilvl));
            float mul = nightmare ? NightmareGreaterMul : GreaterMul;
            if (rarity == Rarity.Mythic && slot == null && Array.Exists(ItemData.Mythics, m => m.Fits(classId)))
                return RollMythic(rng, uid, ilvl, classId, null, greaterChance, nightmare);
            if (rarity == Rarity.Mythic) rarity = Rarity.Relic;
            if (rarity == Rarity.Unique && slot == null && HasUniqueFor(classId))
            {
                var u = RollUnique(rng, uid, ilvl, classId);
                u.FromNightmare = nightmare;
                return Greaten(rng, u, greaterChance, mul);
            }
            if (rarity == Rarity.Unique) rarity = Rarity.Legendary;

            BaseDef b;
            if (slot == null)
            {
                var mine = Array.FindAll(ItemData.Bases, x => x.Fits(classId)); // 희승 11-22: 내 직업 것만
                b = mine[rng.Range(0, mine.Length)];
            }
            else
            {
                var of = Array.FindAll(ItemData.Bases, x => x.Slot == slot.Value && x.Fits(classId));
                b = of[rng.Range(0, of.Length)];
            }
            var item = new Item
            {
                Uid = uid,
                BaseId = b.Id,
                Rarity = rarity,
                Ilvl = ilvl,
                ReqLevel = Math.Max(1, ilvl - 5),
                Implicit = new AffixRoll { Stat = b.ImplicitStat, Value = Round(b.ImplicitValue * (1f + (ilvl - 1) / 20f)), Tier = 0 },
                FromNightmare = nightmare,
            };

            var pool = new List<AffixDef>();
            foreach (var a in ItemData.Affixes) if (Array.IndexOf(a.Slots, b.Slot) >= 0) pool.Add(a);
            int count = Math.Min(AffixCount(rng, rarity), pool.Count);
            int maxT = ItemData.MaxTier(ilvl);
            var mainElems = ClassElements(classId);
            int Weight(AffixDef a) => AffixWeight(a, classId, mainElems);
            for (int i = 0; i < count; i++)
            {
                // 11-24 F2 / P2-25 스마트 드롭: the class's main element lines and its own tagged lines weigh more. With
                // no class every weight is 1 and this is the old uniform pick (same index, same rng use).
                int total = 0;
                foreach (var a in pool) total += Weight(a);
                int r = rng.Range(0, total), k = 0;
                while ((r -= Weight(pool[k])) >= 0) k++;
                var def = pool[k];
                pool.Remove(def);
                int tier = rng.Range(Math.Max(1, maxT - 2), maxT + 1);
                float v = rng.Range(def.Min, def.Max) * ItemData.TierScale[tier - 1];
                item.Affixes.Add(new AffixRoll { Stat = def.Stat, Value = WholeIfCount(def.Stat, Round(v), tier), Tier = tier });
            }

            // GDD §8.7: weapons and body armour roll up to three sockets, helms up to two.
            if (b.Slot == Slot.Weapon || b.Slot == Slot.Armor || b.Slot == Slot.Helm)
            {
                float roll = rng.NextFloat();
                item.Sockets = roll < 0.55f ? 0 : roll < 0.85f || b.Slot == Slot.Helm ? 2 : 3;
            }

            switch (rarity)
            {
                case Rarity.Legendary:
                case Rarity.Relic: // 유물: a legendary power too, worked ×1.5 in combat (Hero.EssMul)
                    // 11-24: only powers of the hero's class (a 별점술사 never rolls a 휠윈드 power), never a unique's own.
                    var powers = Array.FindAll(ItemData.Essences, x => !x.UniqueOnly && x.Fits(classId));
                    var ess = powers[rng.Range(0, powers.Length)];
                    item.EssenceId = ess.Id;
                    item.Name = ess.Adjective + " " + b.Name;
                    break;
                case Rarity.Rare:
                    item.Name = ItemData.RareName(rng, b.Slot);
                    break;
                case Rarity.Magic:
                    item.Name = ItemData.Affix(item.Affixes[0].Stat).Adjective + " " + b.Name;
                    break;
                default:
                    item.Name = b.Name;
                    break;
            }
            return rarity >= Rarity.Rare ? Greaten(rng, item, greaterChance, mul) : item;
        }

        /// <summary>★ 대옵션: each line of a rare-or-better item may roll greater (×<paramref name="mul"/>; a count gets +1).</summary>
        static Item Greaten(SimRng rng, Item item, float chance, float mul, int skip = -1)
        {
            if (chance <= 0f) return item;
            for (int i = 0; i < item.Affixes.Count; i++)
            {
                if (i == skip || rng.NextFloat() >= chance) continue;
                MakeGreater(item, i, mul);
            }
            return item;
        }

        static void MakeGreater(Item item, int i, float mul)
        {
            var a = item.Affixes[i];
            a.Greater = true;
            a.Value = Round(a.Value * (a.Stat == Stat.ProjectileCount ? 1f : mul) + (a.Stat == Stat.ProjectileCount ? 1f : 0f));
            item.Affixes[i] = a;
        }

        /// <summary>
        /// 신화 (docs/design/1125_endgame_gear.md §1): <paramref name="def"/> (or one that fits the class) at the item level, its
        /// unique's power and its own 신화 효과, five fixed lines at <see cref="MythicLineMul"/> of the unique's, one of them ★
        /// for sure and the others ★ at <paramref name="greaterChance"/>.
        /// </summary>
        public static Item RollMythic(SimRng rng, int uid, int ilvl, string classId, MythicDef def, float greaterChance, bool nightmare = true)
        {
            ilvl = Math.Max(1, Math.Min(100, ilvl));
            if (def == null)
            {
                var mine = Array.FindAll(ItemData.Mythics, m => m.Fits(classId));
                def = mine[rng.Range(0, mine.Length)];
            }
            var b = ItemData.Base(def.BaseId);
            int tier = ItemData.MaxTier(ilvl);
            var item = new Item
            {
                Uid = uid,
                BaseId = b.Id,
                Rarity = Rarity.Mythic,
                Ilvl = ilvl,
                ReqLevel = Math.Max(1, ilvl - 5),
                Name = def.Name,
                MythicId = def.Id,
                EssenceId = def.EssenceId,
                MythicEssenceId = def.MythicEssenceId,
                FromNightmare = nightmare,
                Implicit = new AffixRoll { Stat = b.ImplicitStat, Value = Round(b.ImplicitValue * (1f + (ilvl - 1) / 20f)), Tier = 0 },
            };
            foreach (var (stat, value) in def.Fixed)
                item.Affixes.Add(new AffixRoll { Stat = stat, Value = MythicLineValue(stat, value, ilvl), Tier = tier });
            float mul = nightmare ? NightmareGreaterMul : GreaterMul;
            int sure = rng.Range(0, item.Affixes.Count);
            MakeGreater(item, sure, mul);
            return Greaten(rng, item, greaterChance, mul, sure);
        }

        /// <summary>A mythic's fixed line at an item level (a count stays as written).</summary>
        public static float MythicLineValue(Stat stat, float value, int ilvl) =>
            stat == Stat.ProjectileCount ? value : Round(UniqueLineValue(stat, value, ilvl) * MythicLineMul);

        /// <summary>GDD §9 재굴림: a new affix for one line, from the slot's pool minus the stats the other lines have.</summary>
        /// <summary>Affix stats the item's slot offers that it does not have yet (재련 needs at least one).</summary>
        public static int FreeAffixes(Item item)
        {
            var slot = ItemData.Base(item.BaseId).Slot;
            int n = 0;
            foreach (var a in ItemData.Affixes)
            {
                if (Array.IndexOf(a.Slots, slot) < 0) continue;
                bool taken = false;
                foreach (var r in item.Affixes) if (r.Stat == a.Stat) taken = true;
                if (!taken) n++;
            }
            return n;
        }

        public static AffixRoll RerollAffix(SimRng rng, Item item, int line)
        {
            var slot = ItemData.Base(item.BaseId).Slot;
            var pool = new List<AffixDef>();
            foreach (var a in ItemData.Affixes)
            {
                if (Array.IndexOf(a.Slots, slot) < 0) continue;
                bool taken = false;
                for (int i = 0; i < item.Affixes.Count; i++) if (i != line && item.Affixes[i].Stat == a.Stat) taken = true;
                if (!taken) pool.Add(a);
            }
            var def = pool[rng.Range(0, pool.Count)];
            int maxT = ItemData.MaxTier(item.Ilvl);
            int tier = rng.Range(Math.Max(1, maxT - 2), maxT + 1);
            return new AffixRoll { Stat = def.Stat, Value = WholeIfCount(def.Stat, Round(rng.Range(def.Min, def.Max) * ItemData.TierScale[tier - 1]), tier), Tier = tier };
        }

        /// <summary>
        /// 스마트 드롭 weights (F2, re-weighted for the 40-line pool in P2-25): the class's main element lines 6, lines
        /// tagged for the class 3, untagged lines 2, lines tagged only for other classes 1 (still possible, rarely).
        /// (Tagged 4 crowded the 잿불기사's eight tagged lines over the plain damage ones: −4 levels in 20 h.)
        /// </summary>
        public const int ClassElementWeight = 6, ClassTagWeight = 3, SharedWeight = 2, OtherClassWeight = 1;

        /// <summary>A line's drop weight for <paramref name="classId"/> (1 for every line when there is no class).</summary>
        public static int AffixWeight(AffixDef a, string classId, Element[] mainElems)
        {
            if (classId == null) return 1;
            if (Array.IndexOf(mainElems, ElementOf(a.Stat)) >= 0) return ClassElementWeight;
            if (a.Classes == null) return SharedWeight;
            return a.Fits(classId) ? ClassTagWeight : OtherClassWeight;
        }

        /// <summary>
        /// 11-24 F2: a class's main elements — the two its skill list uses most (ties go to the earlier element), e.g.
        /// 잿불기사 잿불·서리, 서약기사 전격·서리, 바람사냥꾼 전격·공허, 별점술사 잿불·서리. None for no class.
        /// </summary>
        public static Element[] ClassElements(string classId)
        {
            if (classId == null) return Array.Empty<Element>();
            var n = new int[6];
            foreach (var s in SkillBook.For(classId)) n[(int)s.Elem]++;
            n[(int)Element.None] = 0;
            var top = new List<Element>(2);
            for (int pick = 0; pick < 2; pick++)
            {
                int best = 0;
                for (int e = 1; e < n.Length; e++) if (n[e] > n[best]) best = e;
                if (best == 0) break;
                top.Add((Element)best);
                n[best] = 0;
            }
            return top.ToArray();
        }

        /// <summary>The element an element-damage stat raises, or None.</summary>
        public static Element ElementOf(Stat s)
        {
            switch (s)
            {
                case Stat.EmberPct: return Element.Ember;
                case Stat.FrostPct: return Element.Frost;
                case Stat.ShockPct: return Element.Shock;
                case Stat.RotPct: return Element.Rot;
                case Stat.VoidPct: return Element.Void;
                default: return Element.None;
            }
        }

        static bool HasUniqueFor(string classId) => Array.Exists(ItemData.Uniques, u => u.Fits(classId));

        static Item RollUnique(SimRng rng, int uid, int ilvl, string classId)
        {
            var mine = Array.FindAll(ItemData.Uniques, x => x.Fits(classId));
            var u = mine[rng.Range(0, mine.Length)];
            var b = ItemData.Base(u.BaseId);
            int tier = ItemData.MaxTier(ilvl);
            var item = new Item
            {
                Uid = uid,
                BaseId = b.Id,
                Rarity = Rarity.Unique,
                Ilvl = ilvl,
                ReqLevel = Math.Max(1, ilvl - 5),
                Name = u.Name,
                UniqueId = u.Id,
                EssenceId = u.EssenceId,
                Implicit = new AffixRoll { Stat = b.ImplicitStat, Value = Round(b.ImplicitValue * (1f + (ilvl - 1) / 20f)), Tier = 0 },
            };
            foreach (var (stat, value) in u.Fixed)
                item.Affixes.Add(new AffixRoll { Stat = stat, Value = UniqueLineValue(stat, value, ilvl), Tier = tier });
            return item;
        }

        /// <summary>A unique's fixed line at an item level (what a drop rolls; a count stays as written).</summary>
        public static float UniqueLineValue(Stat stat, float value, int ilvl) =>
            stat == Stat.ProjectileCount ? value : Round(value * (1f + (ilvl - 15) / 40f));

        /// <summary>P2-27 고유 수치 재굴림: a fixed line rolls again between these shares of its value at the item's level.</summary>
        public const float UniqueRollMin = 0.8f, UniqueRollMax = 1.2f;

        /// <summary>
        /// Every line of <paramref name="item"/> that its unique fixes rolls again within
        /// [<see cref="UniqueRollMin"/>, <see cref="UniqueRollMax"/>] of <see cref="UniqueLineValue"/> (a ★ line keeps ×1.5).
        /// Counts (투사체·분신) stay whole and unchanged; a line the unique no longer has is left alone (old saves).
        /// </summary>
        public static void RerollUnique(SimRng rng, Item item, UniqueDef u)
        {
            for (int i = 0; i < item.Affixes.Count; i++)
            {
                var a = item.Affixes[i];
                if (a.Stat == Stat.ProjectileCount) continue;
                int k = Array.FindIndex(u.Fixed, f => f.stat == a.Stat);
                if (k < 0) continue;
                a.Value = Round(UniqueLineValue(a.Stat, u.Fixed[k].value, item.Ilvl) * rng.Range(UniqueRollMin, UniqueRollMax) * (a.Greater ? item.GreaterMul : 1f));
                item.Affixes[i] = a;
            }
        }

        /// <summary>
        /// 11-24: a unique from an older save has no <see cref="Item.UniqueId"/> (found by its name) and may carry the power
        /// its unique had then (four weapons shared 재를 먹는): it takes the unique's id and its own power now. True when it changed.
        /// </summary>
        public static bool AdoptUnique(Item it)
        {
            if (it == null || it.Rarity != Rarity.Unique) return false;
            var u = ItemData.Unique(it.UniqueId);
            if (u == null) foreach (var x in ItemData.Uniques) if (x.Name == it.Name) u = x;
            if (u == null || (it.UniqueId == u.Id && it.EssenceId == u.EssenceId)) return false;
            it.UniqueId = u.Id;
            it.EssenceId = u.EssenceId;
            return true;
        }

        static float Round(float v) => (float)Math.Round(v, 1);

        /// <summary>
        /// 11-25 강화 replaces 명품화 (1125_endgame_gear.md §4): an old save's 명품화 step (+8% each) becomes the 강화 level
        /// whose total is nearest (ties go to the lower), and 명품화 is cleared. True when it changed.
        /// </summary>
        public static bool AdoptEnhance(Item it)
        {
            if (it == null || it.Masterwork <= 0) return false;
            int want = 8 * it.Masterwork, best = 0;
            for (int lv = 1; lv <= SimWorld.MaxEnhance; lv++)
                if (Math.Abs(SimWorld.EnhancePct(lv) - want) < Math.Abs(SimWorld.EnhancePct(best) - want)) best = lv;
            it.Enhance = Math.Max(it.Enhance, best);
            it.Masterwork = 0;
            return true;
        }

        /// <summary>
        /// 희승 11-23 "다른 직업들도 제대로 구현해줄래": a save from before class bases (11-22) has a starseer in a greatsword
        /// and plate, a bag of axes. On load such an item takes the same slot's base of the hero's own class - its rarity,
        /// affixes, sockets and runes stay; its implicit is the new base's at the item's level; a magic or plain item's
        /// name follows the base. Uniques keep their own identity. True when it changed.
        /// </summary>
        public static bool AdoptForClass(Item it, string classId)
        {
            var b = it == null ? null : ItemData.Base(it.BaseId);
            if (b == null || b.Fits(classId) || it.Rarity == Rarity.Unique || it.Rarity == Rarity.Mythic) return false;
            var mine = Array.FindAll(ItemData.Bases, x => x.Slot == b.Slot && x.ClassId == classId);
            if (mine.Length == 0) return false;
            var nb = mine[(it.Uid & int.MaxValue) % mine.Length];
            it.Implicit = new AffixRoll { Stat = nb.ImplicitStat, Value = Round(nb.ImplicitValue * (1f + (it.Ilvl - 1) / 20f)), Tier = 0 };
            if (!string.IsNullOrEmpty(it.Name) && it.Name.EndsWith(b.Name)) it.Name = it.Name.Substring(0, it.Name.Length - b.Name.Length) + nb.Name;
            it.BaseId = nb.Id;
            return true;
        }

        /// <summary>투사체·분신 is a count: one copy per line (two from tier 7), never a fraction the floor would eat.</summary>
        static float WholeIfCount(Stat s, float v, int tier) => s == Stat.ProjectileCount ? (tier >= 7 ? 2f : 1f) : v;
    }
}
