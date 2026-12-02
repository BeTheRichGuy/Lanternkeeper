using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// GDD §12.5 적 도감 메달: kills of each enemy kind earn bronze, silver and gold (100 / 1,000 / 10,000). Every medal
    /// is +1% damage against that kind, for good. The codex shows the count, the medal and who it once was (§26.6).
    /// </summary>
    public sealed partial class SimWorld
    {
        public static readonly int[] MedalKills = { 100, 1000, 10000 };

        public static int MedalOf(int kills) => kills >= MedalKills[2] ? 3 : kills >= MedalKills[1] ? 2 : kills >= MedalKills[0] ? 1 : 0;

        public static string MedalName(int tier) => tier == 3 ? "금" : tier == 2 ? "은" : tier == 1 ? "동" : "—";

        public int KillsOf(string id) => Hero.KillsById.TryGetValue(id, out int n) ? n : 0;

        float MedalDamageMul(Enemy e) => 1f + 0.01f * MedalOf(KillsOf(e.Def.Id));

        /// <summary>
        /// 방치 스위치 "도감 먼저" (GDD §5.2, 지도 제작자 Lv3): the floor repeats until every kind it fields has bronze.
        /// </summary>
        public bool CodexFirst;

        /// <summary>True when every enemy kind this floor fields has at least a bronze medal.</summary>
        public bool FloorCodexDone()
        {
            foreach (int r in ActNow.PatternFor(Zone, FloorInZone))
                if (MedalOf(KillsOf(ActNow.Ranks[r].Id)) == 0) return false;
            return true;
        }

        // ---------- 장비 도감 (P2-18) ----------
        // Bookkeeping for the codex's 장비 tab only: nothing here is read by the tick, the rng or the state hash. The sets belong
        // to the account (the view keeps a file next to the save, as for the menu unlocks).

        /// <summary>Ids of the uniques (<see cref="UniqueDef.Id"/>) and powers (<see cref="EssenceDef.Id"/>) that have dropped.</summary>
        public readonly HashSet<string> SeenUniques = new HashSet<string>(), SeenPowers = new HashSet<string>();
        /// <summary>11-25: ids of the mythics (<see cref="MythicDef.Id"/>) found.</summary>
        public readonly HashSet<string> SeenMythics = new HashSet<string>();

        /// <summary>Notes what a drop, a worn piece or a bagged piece shows; true when something in the codex lit up.</summary>
        public bool SeeGear(Item it)
        {
            if (it == null || it.Rarity < Rarity.Legendary) return false;
            bool added = false;
            string essence = it.EssenceId;
            if (it.Rarity == Rarity.Mythic)
            {
                if (ItemData.Mythic(it.MythicId) != null) added |= SeenMythics.Add(it.MythicId);
                return added; // its unique stays unseen until the unique itself drops
            }
            if (it.Rarity == Rarity.Unique)
            {
                var u = ItemData.Unique(it.UniqueId);
                if (u == null) foreach (var x in ItemData.Uniques) if (x.Name == it.Name) u = x; // an old save's unique
                if (u != null) { added |= SeenUniques.Add(u.Id); essence = u.EssenceId; }
            }
            if (!string.IsNullOrEmpty(essence) && ItemData.Essence(essence) != null) added |= SeenPowers.Add(essence);
            return added;
        }

        /// <summary>Everything worn or bagged counts as seen (a save from before the tab, a piece found by another character).</summary>
        public void BackfillSeenGear()
        {
            foreach (var it in Hero.Gear.Spots) SeeGear(it);
            foreach (var it in Bag.Items) SeeGear(it);
        }

        /// <summary>The account's record (another character's finds): seen there stays seen here.</summary>
        public void AdoptSeenGear(IEnumerable<string> uniques, IEnumerable<string> powers)
        {
            if (uniques != null) foreach (var id in uniques) if (ItemData.Unique(id) != null) SeenUniques.Add(id);
            if (powers != null) foreach (var id in powers) if (ItemData.Essence(id) != null) SeenPowers.Add(id);
        }

        public void AdoptSeenMythics(IEnumerable<string> mythics)
        {
            if (mythics != null) foreach (var id in mythics) if (ItemData.Mythic(id) != null) SeenMythics.Add(id);
        }

        void WriteSeenGear(SaveData s)
        {
            s.SeenUniques.AddRange(SeenUniques);
            s.SeenPowers.AddRange(SeenPowers);
            s.SeenMythics.AddRange(SeenMythics);
        }

        void ReadSeenGear(SaveData s)
        {
            AdoptSeenGear(s.SeenUniques, s.SeenPowers);
            AdoptSeenMythics(s.SeenMythics);
            BackfillSeenGear();
        }

        /// <summary>
        /// 떨어지는 곳 for a not-yet-seen unique, from the drop rules (<see cref="ItemGen.RollRarity"/>): any kill or chest once
        /// the 통합 레벨 reaches <see cref="ItemData.UniqueFromLevel"/>, at about a tenth of a percent a drop; only the hero
        /// class its base belongs to ever rolls it.
        /// </summary>
        public static string UniqueDropHint(UniqueDef u) =>
            $"통합 레벨 {ItemData.UniqueFromLevel}부터 · 드물게 나옴"; // critique 13: eight cards said the same long line; the footer of the 장비 tab says where from

        /// <summary>
        /// 떨어지는 곳 for a legendary power: legendaries fall from <see cref="ItemData.LegendaryFromLevel"/> and every act boss
        /// leaves one; the power is drawn from the hero's own class's list.
        /// </summary>
        public static string PowerDropHint(EssenceDef e) =>
            $"통합 레벨 {ItemData.LegendaryFromLevel}부터 · 전설 장비 · 막 보스 처치 시 1개 확정";

        /// <summary>떨어지는 곳 for a mythic: only the 악몽 던전 clear chest, or the altar from 신화 조각.</summary>
        public static string MythicDropHint(MythicDef m) =>
            $"악몽 던전 클리어 상자만 · 단계가 높을수록 잘 나옴 · 변환 제단에서 신화 조각 {MythicCraftShards}개로 제작";

        /// <summary>The class a unique drops for (공용: every class).</summary>
        public static string UniqueClassLabel(UniqueDef u)
        {
            string c = u.ClassId ?? ItemData.Base(u.BaseId)?.ClassId;
            return c == null ? "공용" : SkillBook.ClassName(c);
        }

        /// <summary>The classes whose legendaries can roll a power (공용: every class).</summary>
        public static string PowerClassLabel(EssenceDef e) =>
            e.Classes == null ? "공용" : string.Join("·", Array.ConvertAll(e.Classes, SkillBook.ClassName));

        void CountKill(Enemy e)
        {
            string id = e.Def.Id;
            int before = KillsOf(id);
            Hero.KillsById[id] = before + 1;
            int tier = MedalOf(before + 1);
            if (tier > MedalOf(before))
                Events.Add(new SimEvent { Type = SimEventType.Medal, Pos = e.Pos, SkillId = e.Def.Name, Value = tier });
        }
    }
}
