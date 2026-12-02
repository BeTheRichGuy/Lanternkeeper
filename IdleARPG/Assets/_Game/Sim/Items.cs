using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// GDD §8.1. 11-25 endgame gear (docs/design/1125_endgame_gear.md §1): 유물 (a legendary's upper tier) and 신화 (a
    /// unique's upper tier) are appended so saved numbers keep their meaning; both fall only from 악몽 던전 clear chests.
    /// </summary>
    public enum Rarity { Common, Magic, Rare, Legendary, Unique, Relic, Mythic }

    /// <summary>GDD §8.3 (M1: 9 equip spots, rings share one slot type).</summary>
    public enum Slot { Weapon, Helm, Armor, Gloves, Boots, Belt, Ring, Amulet }

    public enum Stat
    {
        FlatDamage, DamagePct, AttackSpeedPct, MaxHp, DamageReductionPct, CritChancePct, CritDamagePct, MoveSpeedPct,
        EmberPct, FrostPct, ShockPct, ResonancePct, ChainRadiusPct, RegenPct, XpPct, MagicFindPct,
        // 희승: effects should multiply and spread as the hero grows — area, extra projectiles, reach.
        AreaPct, ProjectileCount, RangePct,
        CooldownPct,
        // 11-24 F2: the other two elements. Appended so saved stat ids (ints in AffixRoll) keep their meaning.
        RotPct, VoidPct,
        // 11-24 P2-25: the pool grows from 22 to 40. Appended only: a save stores each line's stat as this number.
        EliteDamagePct, CloseDamagePct, FarDamagePct, ExecuteDamagePct, MarkedDamagePct, ControlDamagePct,
        ChainDamagePct, DotDamagePct, GaugePct, GrandDamagePct, BasicDamagePct,
        LifeOnKillPct, LeechPct, ThornsPct, DodgePct, LowLifeReductionPct, MaxHpPct, KillSpeedPct,
    }

    [Serializable]
    public struct AffixRoll
    {
        public Stat Stat;
        public float Value;
        public int Tier; // 1..8 (GDD §8.2 T1~T8)
        /// <summary>★ 대옵션 (D4 Greater Affix): rolled at 1.5× the value; only on rare and better, more likely deeper.</summary>
        public bool Greater;
    }

    /// <summary>
    /// One item instance. Public fields only so the save layer can serialise it with JsonUtility.
    /// </summary>
    [Serializable]
    public sealed class Item
    {
        public int Uid;
        public string BaseId;
        public Rarity Rarity;
        public int Ilvl;
        public int ReqLevel;
        public string Name;
        public AffixRoll Implicit;
        public List<AffixRoll> Affixes = new List<AffixRoll>();
        /// <summary>Legendary power (GDD §8.5) or unique effect id; empty if none.</summary>
        public string EssenceId = "";
        /// <summary>Which <see cref="ItemData.Uniques"/> entry this is ("" for every other item; old saves: filled on load).</summary>
        public string UniqueId = "";
        /// <summary>Old saves only (명품화 0..12, +8% a step): moved to the nearest <see cref="Enhance"/> level on load.</summary>
        public int Masterwork;
        /// <summary>
        /// 11-25 대장간 강화 +0..+10 (docs/design/1125_endgame_gear.md §4, replaces 명품화): every stat of the item grows by
        /// <see cref="SimWorld.EnhancePct"/>. <see cref="EnhanceMeter"/> is 장인의 기운 in permille (1000 = the next try succeeds).
        /// </summary>
        public int Enhance, EnhanceMeter;
        /// <summary>신화: which <see cref="ItemData.Mythics"/> entry and its own 신화 효과 (both "" for every other item).</summary>
        public string MythicId = "", MythicEssenceId = "";
        /// <summary>Fell in (or came from) the 악몽 던전: its ★ lines are ×3.5, not ×1.5 (§3). Old saves: false.</summary>
        public bool FromNightmare;
        /// <summary>GDD §8.7 sockets (0–3) and the runes in them, in order (Rune values).</summary>
        public int Sockets;
        public List<int> RuneSlots = new List<int>();
        public RunewordDef Runeword => Runes.Match(RuneSlots);
        /// <summary>
        /// P2-27: the altar took its runes out, so idle auto-socketing leaves it empty. Cleared when the player puts a rune
        /// in by hand or adds a socket. Old saves: false.
        /// </summary>
        public bool NoAutoSocket;
        /// <summary>
        /// GDD §9 안정도: a visible crafting budget (magic 10, rare 20, legendary 30). Rerolls spend it; at 0 crafting
        /// stops, the item is never destroyed. −1 = not set yet (items from before crafting): the rarity's full budget.
        /// </summary>
        public int Stability = -1;
        /// <summary>The affix line this item rerolls (GDD §9: once picked, always the same line). −1 = none yet.</summary>
        public int RerollLine = -1;
        public int Rerolls;
        /// <summary>잠금 (gear panel): never salvaged, by hand, by 일괄 분해 or by a full bag. Old saves: unlocked.</summary>
        public bool Locked;

        public static int StabilityBudget(Rarity r) => r == Rarity.Magic ? 10 : r == Rarity.Rare ? 20 : r == Rarity.Legendary || r == Rarity.Relic ? 30 : 0;

        /// <summary>What a ★ line is worth against a plain one: ×1.5, or ×3.5 for gear from the 악몽 던전.</summary>
        public float GreaterMul => FromNightmare ? ItemGen.NightmareGreaterMul : ItemGen.GreaterMul;
        public int StabilityLeft => Stability < 0 ? StabilityBudget(Rarity) : Stability;

        public Slot Slot => ItemData.Base(BaseId).Slot;

        /// <summary>How many ★ lines the item has (drop signal, compare).</summary>
        public int GreaterCount { get { int n = 0; foreach (var a in Affixes) if (a.Greater) n++; return n; } }

        public float Sum(Stat s)
        {
            float v = Implicit.Stat == s ? Implicit.Value : 0f;
            foreach (var a in Affixes) if (a.Stat == s) v += a.Value;
            v *= 1f + SimWorld.EnhancePct(Enhance) / 100f;
            if (RuneSlots != null)
                foreach (int r in RuneSlots)
                {
                    var (stat, value) = Runes.StatOf((Rune)r);
                    if (stat == s) v += value;
                }
            return v;
        }
    }

    public sealed class BaseDef
    {
        public string Id, Name, Icon;
        public Slot Slot;
        public Stat ImplicitStat;
        public float ImplicitValue;
        /// <summary>The class it drops for (bows for 바람사냥꾼, staves for 별점술사, …); null = every class.</summary>
        public string ClassId;

        public bool Fits(string classId) => ClassId == null || classId == null || ClassId == classId;
    }

    public sealed class AffixDef
    {
        public Stat Stat;
        public float Min, Max;
        public Slot[] Slots;
        /// <summary>Adjective used to name magic items, e.g. "날카로운 녹슨 대검".</summary>
        public string Adjective;
        public string Label;
        public bool Percent;
        /// <summary>11-24 P2-25: the classes the line is meant for (smart drops favour them); null = every class.</summary>
        public string[] Classes;

        public bool Fits(string classId) => Classes == null || classId == null || Array.IndexOf(Classes, classId) >= 0;
    }

    public sealed class EssenceDef
    {
        public string Id, Adjective, Text;
        /// <summary>Classes whose legendaries may roll it (null: every class) — a 별점술사 never finds a 휠윈드 power.</summary>
        public string[] Classes;
        /// <summary>A unique's own power: never rolled on a legendary.</summary>
        public bool UniqueOnly;
        /// <summary>A 신화 효과 (also <see cref="UniqueOnly"/>: never rolled, only a mythic carries it).</summary>
        public bool Mythic;

        public bool Fits(string classId) => Classes == null || classId == null || Array.IndexOf(Classes, classId) >= 0;
    }

    public sealed class UniqueDef
    {
        public string Id, Name, BaseId, EssenceId;
        /// <summary>One line of lore under the name (D2-style), at most 40 characters.</summary>
        public string Flavor;
        /// <summary>The class it drops for when its base is shared (a belt); null: the base's class (or every class).</summary>
        public string ClassId;
        public (Stat stat, float value)[] Fixed;

        public bool Fits(string classId)
        {
            var b = ItemData.Base(BaseId);
            return ClassId != null ? classId == null || ClassId == classId : b.Fits(classId);
        }
    }

    /// <summary>
    /// 신화 (docs/design/1125_endgame_gear.md §1): a unique woken up — its base, its 고유 효과 and its four lines, one more
    /// line (<see cref="Extra"/>) and a 신화 효과 of its own (<see cref="MythicEssenceId"/>).
    /// </summary>
    public sealed class MythicDef
    {
        public string Id, Name, UniqueId, MythicEssenceId, Flavor;
        public (Stat stat, float value) Extra;

        public UniqueDef Unique => ItemData.Unique(UniqueId);
        public string BaseId => Unique.BaseId;
        public string EssenceId => Unique.EssenceId;
        public bool Fits(string classId) => Unique.Fits(classId);

        /// <summary>The unique's four lines and the extra one.</summary>
        public (Stat stat, float value)[] Fixed
        {
            get
            {
                var u = Unique.Fixed;
                var all = new (Stat, float)[u.Length + 1];
                Array.Copy(u, all, u.Length);
                all[u.Length] = Extra;
                return all;
            }
        }
    }
}
