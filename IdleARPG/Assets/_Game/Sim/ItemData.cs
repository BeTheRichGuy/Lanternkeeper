using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// Item tables (GDD §8.3–8.6): class bases with one implicit, the affixes, legendary powers by class, and 25 uniques
    /// with powers of their own. All balance numbers for items live here.
    /// </summary>
    public static class ItemData
    {
        /// <summary>The 통합 레벨 from which uniques / legendaries fall (ItemGen.RollRarity); the 장비 codex's 떨어지는 곳 reads them.</summary>
        public const int UniqueFromLevel = 15, LegendaryFromLevel = 3;

        static readonly Slot[] Offense ={ Slot.Weapon, Slot.Gloves, Slot.Ring, Slot.Amulet };
        static readonly Slot[] Defense = { Slot.Helm, Slot.Armor, Slot.Belt, Slot.Boots };

        // 11-24 P2-25 class tags (declared before Affixes: static fields initialise in order).
        static readonly string[] Melee = { "ashknight", "oathknight" }, Ranged = { "windhunter", "starseer" },
            AshWind = { "ashknight", "windhunter" }, OathStar = { "oathknight", "starseer" };

        /// <summary>
        /// 희승 11-22: "활 계열 아이템 새로 만들어서 고치자. 마법사나 성기사도 전용 아이템들, 전용 방어구들 싹 다" — weapon, helm,
        /// armour, gloves and boots belong to one class (<see cref="BaseDef.ClassId"/>) and drop only for it; belts, rings
        /// and amulets are shared. <see cref="BaseDef.Icon"/> is the slot's shared picture; the view shows the base's own
        /// `icon/item_&lt;id&gt;` once it is drawn.
        /// </summary>
        public static readonly BaseDef[] Bases =
        {
            new BaseDef { Id = "rusted_greatsword", Name = "녹슨 대검", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.FlatDamage, ImplicitValue = 3f, ClassId = "ashknight" },
            new BaseDef { Id = "ember_longsword", Name = "잿불 장검", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.EmberPct, ImplicitValue = 6f, ClassId = "ashknight" },
            new BaseDef { Id = "gravedigger_axe", Name = "묘지기 도끼", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.CritDamagePct, ImplicitValue = 10f, ClassId = "ashknight" },
            new BaseDef { Id = "executioner_axe", Name = "처형인 대도끼", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.CritDamagePct, ImplicitValue = 12f, ClassId = "ashknight" },
            new BaseDef { Id = "iron_helm", Name = "철 투구", Slot = Slot.Helm, Icon = "icon/item_helm", ImplicitStat = Stat.MaxHp, ImplicitValue = 10f, ClassId = "ashknight" },
            new BaseDef { Id = "horned_helm", Name = "뿔 투구", Slot = Slot.Helm, Icon = "icon/item_helm", ImplicitStat = Stat.CritChancePct, ImplicitValue = 1.5f, ClassId = "ashknight" },
            new BaseDef { Id = "chain_mail", Name = "사슬 갑옷", Slot = Slot.Armor, Icon = "icon/item_armor", ImplicitStat = Stat.DamageReductionPct, ImplicitValue = 3f, ClassId = "ashknight" },
            new BaseDef { Id = "scorched_plate", Name = "그을린 판금", Slot = Slot.Armor, Icon = "icon/item_armor", ImplicitStat = Stat.MaxHp, ImplicitValue = 20f, ClassId = "ashknight" },
            new BaseDef { Id = "iron_gauntlets", Name = "쇠 건틀릿", Slot = Slot.Gloves, Icon = "icon/item_gloves", ImplicitStat = Stat.FlatDamage, ImplicitValue = 2f, ClassId = "ashknight" },
            new BaseDef { Id = "spiked_gauntlets", Name = "가시 건틀릿", Slot = Slot.Gloves, Icon = "icon/item_gloves", ImplicitStat = Stat.CritChancePct, ImplicitValue = 1.5f, ClassId = "ashknight" },
            new BaseDef { Id = "ironshod_boots", Name = "철갑 장화", Slot = Slot.Boots, Icon = "icon/item_boots", ImplicitStat = Stat.DamageReductionPct, ImplicitValue = 2f, ClassId = "ashknight" },
            new BaseDef { Id = "war_greaves", Name = "전투 경갑", Slot = Slot.Boots, Icon = "icon/item_boots", ImplicitStat = Stat.MoveSpeedPct, ImplicitValue = 5f, ClassId = "ashknight" },
            new BaseDef { Id = "pilgrim_mace", Name = "순례자 철퇴", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.FlatDamage, ImplicitValue = 3f, ClassId = "oathknight" },
            new BaseDef { Id = "judgment_hammer", Name = "심판의 망치", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.CritDamagePct, ImplicitValue = 10f, ClassId = "oathknight" },
            new BaseDef { Id = "oath_scepter", Name = "서약의 홀", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.ResonancePct, ImplicitValue = 8f, ClassId = "oathknight" },
            new BaseDef { Id = "winged_helm", Name = "날개 투구", Slot = Slot.Helm, Icon = "icon/item_helm", ImplicitStat = Stat.MaxHp, ImplicitValue = 10f, ClassId = "oathknight" },
            new BaseDef { Id = "oath_great_helm", Name = "서약 대투구", Slot = Slot.Helm, Icon = "icon/item_helm", ImplicitStat = Stat.DamageReductionPct, ImplicitValue = 2f, ClassId = "oathknight" },
            new BaseDef { Id = "sanctified_plate", Name = "성유 판금", Slot = Slot.Armor, Icon = "icon/item_armor", ImplicitStat = Stat.DamageReductionPct, ImplicitValue = 3f, ClassId = "oathknight" },
            new BaseDef { Id = "pilgrim_chainmail", Name = "순례자 사슬 갑옷", Slot = Slot.Armor, Icon = "icon/item_armor", ImplicitStat = Stat.MaxHp, ImplicitValue = 18f, ClassId = "oathknight" },
            new BaseDef { Id = "vow_gauntlets", Name = "서약 건틀릿", Slot = Slot.Gloves, Icon = "icon/item_gloves", ImplicitStat = Stat.FlatDamage, ImplicitValue = 2f, ClassId = "oathknight" },
            new BaseDef { Id = "pilgrim_greaves", Name = "순례자 경갑", Slot = Slot.Boots, Icon = "icon/item_boots", ImplicitStat = Stat.MoveSpeedPct, ImplicitValue = 5f, ClassId = "oathknight" },
            // Plan F3 (11-24): 9 → 12 bases for 서약기사 and 별점술사 like the other two classes, each with its own icon.
            new BaseDef { Id = "censer_flail", Name = "향로 도리깨", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.AreaPct, ImplicitValue = 6f, ClassId = "oathknight" },
            new BaseDef { Id = "penitent_gauntlets", Name = "참회자 건틀릿", Slot = Slot.Gloves, Icon = "icon/item_gloves", ImplicitStat = Stat.CritChancePct, ImplicitValue = 1.5f, ClassId = "oathknight" },
            new BaseDef { Id = "sanctified_sabatons", Name = "성유 철갑화", Slot = Slot.Boots, Icon = "icon/item_boots", ImplicitStat = Stat.DamageReductionPct, ImplicitValue = 2f, ClassId = "oathknight" },
            new BaseDef { Id = "hunter_shortbow", Name = "사냥꾼 단궁", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.AttackSpeedPct, ImplicitValue = 4f, ClassId = "windhunter" },
            new BaseDef { Id = "bone_longbow", Name = "뼈 장궁", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.CritDamagePct, ImplicitValue = 10f, ClassId = "windhunter" },
            new BaseDef { Id = "storm_recurve", Name = "폭풍 복합궁", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.ShockPct, ImplicitValue = 6f, ClassId = "windhunter" },
            new BaseDef { Id = "plague_crossbow", Name = "역병 석궁", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.FlatDamage, ImplicitValue = 3f, ClassId = "windhunter" },
            new BaseDef { Id = "mourning_hood", Name = "상복 두건", Slot = Slot.Helm, Icon = "icon/item_helm", ImplicitStat = Stat.XpPct, ImplicitValue = 4f, ClassId = "windhunter" },
            new BaseDef { Id = "hunter_hood", Name = "사냥꾼 두건", Slot = Slot.Helm, Icon = "icon/item_helm", ImplicitStat = Stat.CritChancePct, ImplicitValue = 1.5f, ClassId = "windhunter" },
            new BaseDef { Id = "hide_armor", Name = "짐승 가죽 갑옷", Slot = Slot.Armor, Icon = "icon/item_armor", ImplicitStat = Stat.DamageReductionPct, ImplicitValue = 3f, ClassId = "windhunter" },
            new BaseDef { Id = "wind_cloak_armor", Name = "바람 외투", Slot = Slot.Armor, Icon = "icon/item_armor", ImplicitStat = Stat.MaxHp, ImplicitValue = 16f, ClassId = "windhunter" },
            new BaseDef { Id = "leather_gloves", Name = "가죽 장갑", Slot = Slot.Gloves, Icon = "icon/item_gloves", ImplicitStat = Stat.AttackSpeedPct, ImplicitValue = 3f, ClassId = "windhunter" },
            new BaseDef { Id = "archer_bracers", Name = "궁수 팔찌", Slot = Slot.Gloves, Icon = "icon/item_gloves", ImplicitStat = Stat.RangePct, ImplicitValue = 6f, ClassId = "windhunter" },
            new BaseDef { Id = "grave_boots", Name = "무덤 장화", Slot = Slot.Boots, Icon = "icon/item_boots", ImplicitStat = Stat.MoveSpeedPct, ImplicitValue = 6f, ClassId = "windhunter" },
            new BaseDef { Id = "wind_striders", Name = "바람 장화", Slot = Slot.Boots, Icon = "icon/item_boots", ImplicitStat = Stat.MoveSpeedPct, ImplicitValue = 8f, ClassId = "windhunter" },
            new BaseDef { Id = "star_staff", Name = "별 지팡이", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.AreaPct, ImplicitValue = 6f, ClassId = "starseer" },
            new BaseDef { Id = "void_orb", Name = "공허의 구슬", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.ResonancePct, ImplicitValue = 8f, ClassId = "starseer" },
            new BaseDef { Id = "comet_wand", Name = "혜성 마법봉", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.EmberPct, ImplicitValue = 6f, ClassId = "starseer" },
            new BaseDef { Id = "star_circlet", Name = "별 머리관", Slot = Slot.Helm, Icon = "icon/item_helm", ImplicitStat = Stat.CooldownPct, ImplicitValue = 3f, ClassId = "starseer" },
            new BaseDef { Id = "seer_cowl", Name = "점술사 고깔", Slot = Slot.Helm, Icon = "icon/item_helm", ImplicitStat = Stat.XpPct, ImplicitValue = 4f, ClassId = "starseer" },
            new BaseDef { Id = "star_robe", Name = "별 로브", Slot = Slot.Armor, Icon = "icon/item_armor", ImplicitStat = Stat.MaxHp, ImplicitValue = 16f, ClassId = "starseer" },
            new BaseDef { Id = "void_vestment", Name = "공허 예복", Slot = Slot.Armor, Icon = "icon/item_armor", ImplicitStat = Stat.DamageReductionPct, ImplicitValue = 3f, ClassId = "starseer" },
            new BaseDef { Id = "silk_gloves", Name = "비단 장갑", Slot = Slot.Gloves, Icon = "icon/item_gloves", ImplicitStat = Stat.CritChancePct, ImplicitValue = 1.5f, ClassId = "starseer" },
            new BaseDef { Id = "star_sandals", Name = "별 샌들", Slot = Slot.Boots, Icon = "icon/item_boots", ImplicitStat = Stat.MoveSpeedPct, ImplicitValue = 6f, ClassId = "starseer" },
            new BaseDef { Id = "constellation_tome", Name = "별자리 서책", Slot = Slot.Weapon, Icon = "icon/item_sword", ImplicitStat = Stat.CritDamagePct, ImplicitValue = 10f, ClassId = "starseer" },
            new BaseDef { Id = "astrolabe_gloves", Name = "천문 장갑", Slot = Slot.Gloves, Icon = "icon/item_gloves", ImplicitStat = Stat.RangePct, ImplicitValue = 6f, ClassId = "starseer" },
            new BaseDef { Id = "void_slippers", Name = "공허 덧신", Slot = Slot.Boots, Icon = "icon/item_boots", ImplicitStat = Stat.MoveSpeedPct, ImplicitValue = 8f, ClassId = "starseer" },
            new BaseDef { Id = "leather_belt", Name = "가죽 허리띠", Slot = Slot.Belt, Icon = "icon/item_belt", ImplicitStat = Stat.MaxHp, ImplicitValue = 12f, ClassId = null },
            new BaseDef { Id = "ash_sash", Name = "재 허리띠", Slot = Slot.Belt, Icon = "icon/item_belt", ImplicitStat = Stat.RegenPct, ImplicitValue = 0.3f, ClassId = null },
            new BaseDef { Id = "bone_ring", Name = "뼈 반지", Slot = Slot.Ring, Icon = "icon/item_ring", ImplicitStat = Stat.CritChancePct, ImplicitValue = 2f, ClassId = null },
            new BaseDef { Id = "brass_ring", Name = "놋 반지", Slot = Slot.Ring, Icon = "icon/item_ring", ImplicitStat = Stat.DamagePct, ImplicitValue = 4f, ClassId = null },
            new BaseDef { Id = "lantern_pendant", Name = "등불 목걸이", Slot = Slot.Amulet, Icon = "icon/item_amulet", ImplicitStat = Stat.ResonancePct, ImplicitValue = 8f, ClassId = null },
            new BaseDef { Id = "rosary", Name = "묵주", Slot = Slot.Amulet, Icon = "icon/item_amulet", ImplicitStat = Stat.MagicFindPct, ImplicitValue = 6f, ClassId = null },
        };

        public static readonly AffixDef[] Affixes =
        {
            new AffixDef { Stat = Stat.FlatDamage,         Min = 2f,   Max = 4f,   Slots = Offense, Adjective = "날카로운", Label = "공격력 +{0}" },
            new AffixDef { Stat = Stat.DamagePct,          Min = 4f,   Max = 8f,   Slots = Offense, Adjective = "잔혹한",   Label = "피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.AttackSpeedPct,     Min = 3f,   Max = 5f,   Slots = new[] { Slot.Weapon, Slot.Gloves, Slot.Ring }, Adjective = "재빠른", Label = "공격 속도 +{0}%", Percent = true, Classes = Melee },
            new AffixDef { Stat = Stat.MaxHp,              Min = 8f,   Max = 15f,  Slots = new[] { Slot.Helm, Slot.Armor, Slot.Belt, Slot.Boots, Slot.Ring, Slot.Amulet }, Adjective = "강인한", Label = "최대 생명력 +{0}" },
            new AffixDef { Stat = Stat.DamageReductionPct, Min = 2f,   Max = 4f,   Slots = new[] { Slot.Helm, Slot.Armor, Slot.Belt }, Adjective = "단단한", Label = "받는 피해 −{0}%", Percent = true },
            new AffixDef { Stat = Stat.CritChancePct,      Min = 1.5f, Max = 3f,   Slots = new[] { Slot.Weapon, Slot.Gloves, Slot.Ring, Slot.Amulet, Slot.Helm }, Adjective = "예리한", Label = "치명타 확률 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.CritDamagePct,      Min = 8f,   Max = 15f,  Slots = new[] { Slot.Weapon, Slot.Ring, Slot.Amulet }, Adjective = "치명적인", Label = "치명타 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.MoveSpeedPct,       Min = 5f,   Max = 10f,  Slots = new[] { Slot.Boots, Slot.Amulet }, Adjective = "날랜", Label = "이동 속도 +{0}%", Percent = true, Classes = Melee },
            new AffixDef { Stat = Stat.AreaPct,            Min = 4f,   Max = 8f,   Slots = new[] { Slot.Weapon, Slot.Helm, Slot.Amulet }, Adjective = "퍼지는", Label = "스킬 범위 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.RangePct,           Min = 5f,   Max = 10f,  Slots = new[] { Slot.Weapon, Slot.Gloves, Slot.Helm }, Adjective = "멀리 닿는", Label = "사거리 +{0}%", Percent = true, Classes = Ranged },
            new AffixDef { Stat = Stat.ProjectileCount,    Min = 0.6f, Max = 1f,   Slots = new[] { Slot.Weapon, Slot.Amulet }, Adjective = "갈라지는", Label = "투사체 및 분신 +{0}", Percent = false, Classes = Ranged },
            new AffixDef { Stat = Stat.CooldownPct,        Min = 3f,   Max = 6f,   Slots = new[] { Slot.Helm, Slot.Amulet, Slot.Ring }, Adjective = "서두르는", Label = "재사용 대기시간 −{0}%", Percent = true },
            new AffixDef { Stat = Stat.EmberPct,           Min = 6f,   Max = 10f,  Slots = new[] { Slot.Weapon, Slot.Amulet, Slot.Gloves, Slot.Helm }, Adjective = "타오르는", Label = "화염 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.FrostPct,           Min = 6f,   Max = 10f,  Slots = new[] { Slot.Weapon, Slot.Amulet, Slot.Gloves, Slot.Helm }, Adjective = "서리 낀", Label = "냉기 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.ShockPct,           Min = 6f,   Max = 10f,  Slots = new[] { Slot.Weapon, Slot.Amulet, Slot.Gloves, Slot.Helm }, Adjective = "번개 서린", Label = "번개 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.RotPct,             Min = 6f,   Max = 10f,  Slots = new[] { Slot.Weapon, Slot.Amulet, Slot.Gloves, Slot.Helm }, Adjective = "썩어 가는", Label = "독 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.VoidPct,            Min = 6f,   Max = 10f,  Slots = new[] { Slot.Weapon, Slot.Amulet, Slot.Gloves, Slot.Helm }, Adjective = "공허에 물든", Label = "암흑 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.ResonancePct,       Min = 8f,   Max = 14f,  Slots = new[] { Slot.Amulet, Slot.Ring, Slot.Weapon }, Adjective = "공명하는", Label = "공명 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.ChainRadiusPct,     Min = 5f,   Max = 10f,  Slots = new[] { Slot.Armor, Slot.Amulet, Slot.Belt }, Adjective = "번지는", Label = "연쇄 범위 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.RegenPct,           Min = 0.3f, Max = 0.6f, Slots = new[] { Slot.Armor, Slot.Belt, Slot.Ring }, Adjective = "되살아나는", Label = "초당 생명력 회복 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.XpPct,              Min = 3f,   Max = 6f,   Slots = new[] { Slot.Helm, Slot.Amulet }, Adjective = "깨우친", Label = "경험치 획득량 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.MagicFindPct,       Min = 5f,   Max = 10f,  Slots = new[] { Slot.Boots, Slot.Ring, Slot.Amulet, Slot.Helm }, Adjective = "운 좋은", Label = "마법 아이템 발견 +{0}%", Percent = true },
            // 11-24 P2-25: eighteen more, each read by the combat code (no stat that does nothing). Ranges sized so a max
            // roll measures near the strongest old line (docs/design/1124_affix_pool.md).
            new AffixDef { Stat = Stat.EliteDamagePct,      Min = 10f,  Max = 20f, Slots = new[] { Slot.Weapon, Slot.Ring, Slot.Amulet }, Adjective = "거물 잡는", Label = "정예·보스에게 주는 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.CloseDamagePct,      Min = 4f,   Max = 8f,   Slots = new[] { Slot.Weapon, Slot.Gloves, Slot.Ring }, Adjective = "육박하는", Label = "가까운 적에게 주는 피해 +{0}%", Percent = true, Classes = Melee },
            new AffixDef { Stat = Stat.FarDamagePct,        Min = 5f,   Max = 10f,  Slots = new[] { Slot.Weapon, Slot.Gloves, Slot.Ring }, Adjective = "저격하는", Label = "먼 적에게 주는 피해 +{0}%", Percent = true, Classes = Ranged },
            new AffixDef { Stat = Stat.ExecuteDamagePct,    Min = 10f,  Max = 18f,  Slots = new[] { Slot.Weapon, Slot.Gloves, Slot.Amulet }, Adjective = "처형하는", Label = "쇠약한 적에게 주는 피해 +{0}%", Percent = true, Classes = AshWind },
            new AffixDef { Stat = Stat.MarkedDamagePct,     Min = 4f,   Max = 8f,   Slots = new[] { Slot.Weapon, Slot.Helm, Slot.Amulet }, Adjective = "낙인찍는", Label = "각인된 적에게 주는 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.ControlDamagePct,    Min = 10f,  Max = 18f,  Slots = new[] { Slot.Gloves, Slot.Ring, Slot.Helm }, Adjective = "짓누르는", Label = "기절·빙결된 적에게 주는 피해 +{0}%", Percent = true, Classes = OathStar },
            new AffixDef { Stat = Stat.ChainDamagePct,      Min = 8f,   Max = 15f,  Slots = new[] { Slot.Armor, Slot.Belt, Slot.Amulet }, Adjective = "연쇄하는", Label = "사망 연쇄 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.DotDamagePct,        Min = 10f,  Max = 18f,  Slots = new[] { Slot.Gloves, Slot.Helm, Slot.Amulet }, Adjective = "좀먹는", Label = "지속 피해 +{0}%", Percent = true, Classes = Ranged },
            new AffixDef { Stat = Stat.GaugePct,            Min = 10f,  Max = 20f, Slots = new[] { Slot.Helm, Slot.Ring, Slot.Amulet }, Adjective = "울리는", Label = "공명 게이지 충전 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.GrandDamagePct,      Min = 20f,  Max = 40f, Slots = new[] { Slot.Armor, Slot.Belt, Slot.Amulet }, Adjective = "장엄한", Label = "대공명 피해 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.BasicDamagePct,      Min = 12f,  Max = 24f, Slots = new[] { Slot.Weapon, Slot.Gloves }, Adjective = "단련된", Label = "기본 공격 피해 +{0}%", Percent = true, Classes = Ranged },
            new AffixDef { Stat = Stat.LifeOnKillPct,       Min = 0.5f, Max = 1f, Slots = new[] { Slot.Belt, Slot.Ring, Slot.Boots }, Adjective = "피에 굶주린", Label = "처치 시 생명력 회복 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.LeechPct,            Min = 0.2f, Max = 0.4f, Slots = new[] { Slot.Weapon, Slot.Gloves, Slot.Ring }, Adjective = "피를 마시는", Label = "준 피해의 {0}% 생명력 흡수", Percent = true, Classes = Melee },
            new AffixDef { Stat = Stat.ThornsPct,           Min = 10f,  Max = 20f,  Slots = new[] { Slot.Armor, Slot.Helm, Slot.Belt }, Adjective = "가시 돋친", Label = "맞을 때 반격 피해 +{0}%", Percent = true, Classes = Melee },
            new AffixDef { Stat = Stat.DodgePct,            Min = 1f,   Max = 2f,   Slots = new[] { Slot.Boots, Slot.Armor, Slot.Gloves }, Adjective = "흐릿한", Label = "회피 확률 +{0}%", Percent = true, Classes = Ranged },
            new AffixDef { Stat = Stat.LowLifeReductionPct, Min = 3f,   Max = 6f,   Slots = new[] { Slot.Armor, Slot.Belt, Slot.Boots }, Adjective = "버티는", Label = "생명력 절반 이하일 때 받는 피해 −{0}%", Percent = true, Classes = Melee },
            new AffixDef { Stat = Stat.MaxHpPct,            Min = 1.5f, Max = 3f,   Slots = new[] { Slot.Armor, Slot.Belt, Slot.Helm }, Adjective = "건장한", Label = "최대 생명력 +{0}%", Percent = true },
            new AffixDef { Stat = Stat.KillSpeedPct,        Min = 4f,   Max = 8f,   Slots = new[] { Slot.Gloves, Slot.Boots, Slot.Ring }, Adjective = "광란의", Label = "처치 후 2초간 공격 속도 +{0}%", Percent = true, Classes = AshWind },
        };

        static readonly string[] Ash = { "ashknight" }, Oath = { "oathknight" }, Wind = { "windhunter" }, Star = { "starseer" };

        /// <summary>
        /// Legendary powers (GDD §8.5) and, last, each unique's own power. 희승 11-24 ("디아블로에서 먹었을 때는 기분 좋았는데,
        /// 이건 양산형 RPG 아이템 같아"): a power changes how one of the class's skills plays and shows on screen; a legendary
        /// rolls only powers of the hero's class (<see cref="EssenceDef.Classes"/>), a unique's power is its own.
        /// The first five ids are also the evolution conditions' essences (SkillData) — keep them.
        /// </summary>
        public static readonly EssenceDef[] Essences =
        {
            new EssenceDef { Id = "ember_echo",    Adjective = "메아리치는",    Text = "잿불 베기를 쓰면 같은 적을 한 번 더 벱니다", Classes = Ash },
            new EssenceDef { Id = "shatter_chain", Adjective = "산산조각 내는", Text = "파쇄가 터진 자리에서 화염 폭발이 한 번 더 일어납니다", Classes = new[] { "ashknight", "starseer" } },
            new EssenceDef { Id = "long_chain",    Adjective = "끝없는",        Text = "각인된 적이 죽을 때 번지는 폭발이 최대 2번 더 이어집니다" },
            new EssenceDef { Id = "ash_feast",     Adjective = "재를 먹는",     Text = "각인된 적을 처치할 때마다 최대 생명력의 2%를 회복합니다" },
            new EssenceDef { Id = "wide_whirl",    Adjective = "휘몰아치는",    Text = "휠윈드의 회전 범위가 40% 넓어집니다", Classes = Ash },
            // 직업 전설 효과 (11-24)
            new EssenceDef { Id = "whirl_finale",  Adjective = "폭발하는",      Text = "휠윈드가 끝날 때 불꽃이 터져 3칸 안의 적에게 공격력의 200% 화염 피해를 줍니다", Classes = Ash },
            new EssenceDef { Id = "brand_burst",   Adjective = "서리 튀는",     Text = "서리 낙인이 적중하면 서리 파편이 튀어 1.8칸 안의 적에게 공격력의 50% 냉기 피해를 줍니다", Classes = Ash },
            new EssenceDef { Id = "zeal_arc",      Adjective = "광신의",        Text = "열성의 연타가 끝나면 번개가 주변 적 넷에게 튑니다 (각 공격력의 80%)", Classes = Oath },
            new EssenceDef { Id = "bash_ricochet", Adjective = "튕겨 나는",     Text = "방패 강타의 방패가 근처 적 셋에게 더 튕깁니다 (각 공격력의 80%)", Classes = Oath },
            new EssenceDef { Id = "volley_pierce", Adjective = "꿰뚫는",        Text = "속사의 화살이 맞은 적을 꿰뚫고 뒤의 적 둘도 똑같이 맞힙니다", Classes = Wind },
            new EssenceDef { Id = "rain_rot",      Adjective = "썩어 내리는",   Text = "화살비가 떨어진 자리에 2초간 독 웅덩이가 남아 초당 공격력의 50% 독 피해를 줍니다", Classes = Wind },
            new EssenceDef { Id = "meteor_scorch", Adjective = "운석 같은",     Text = "운석이 떨어진 자리가 3초간 불타 초당 공격력의 60% 화염 피해를 줍니다", Classes = Star },
            new EssenceDef { Id = "ice_splinter",  Adjective = "쪼개지는",      Text = "얼음 화살이 적을 맞히면 얼음 조각 셋이 근처 적에게 튑니다 (각 공격력의 60% 냉기 피해)", Classes = Star },
            // 2차 확장 (P2-24): one more per class (잿불기사 already had four) and three shared ones on the chain,
            // the resonance and the basic attack.
            new EssenceDef { Id = "aura_smite",    Adjective = "벼락 내리는",   Text = "성화 오라가 켜져 있는 동안 1초마다 오라 안의 적 하나에게 벼락이 떨어집니다 (1.2칸, 공격력의 100% 번개 피해)", Classes = Oath },
            new EssenceDef { Id = "tempest_eye",   Adjective = "폭풍 부르는",   Text = "폭풍의 눈이 켜져 있는 동안 0.5초마다 6칸 안의 적 하나에게 번개가 떨어집니다 (1.3칸, 공격력의 100% 번개 피해)", Classes = Wind },
            new EssenceDef { Id = "nova_wave",     Adjective = "물결치는",      Text = "초신성이 터지고 0.5초 뒤 바깥으로 한 번 더 퍼집니다 (범위 1.5배, 초신성 위력의 60%)", Classes = Star },
            new EssenceDef { Id = "chain_shards",  Adjective = "파편 튀는",     Text = "사망 연쇄가 터질 때마다 파편 둘이 가까운 적 둘에게 날아가 1칸 안에 공격력의 100% 피해를 주고 맞은 적에게 같은 표식을 새깁니다" },
            new EssenceDef { Id = "res_echo",      Adjective = "울려 퍼지는",   Text = "공명을 6번 일으킬 때마다(2초에 한 번) 크게 울려 3.5칸 안의 적에게 해당 공명 원소로 공격력의 150% 피해를 줍니다" },
            new EssenceDef { Id = "cast_echo",     Adjective = "되새기는",      Text = "스킬을 5번 쓸 때마다 해당 스킬의 원소가 대상 자리에서 터져 2.5칸 안의 적에게 공격력의 200% 피해를 줍니다" },
            // 고유 효과 (unique-only)
            new EssenceDef { Id = "wick_flame",      UniqueOnly = true, Text = "사망 연쇄가 터진 자리마다 2초간 등불 불길이 남아 초당 공격력의 100% 피해를 줍니다" },
            new EssenceDef { Id = "kings_echo",      UniqueOnly = true, Text = "대공명이 1초 뒤 한 번 더 울리고(같은 위력), 대공명 게이지가 25% 빨리 찹니다" },
            new EssenceDef { Id = "grave_burst",     UniqueOnly = true, Classes = Ash, Text = "잿불 베기와 용광 일격이 적중할 때마다 무덤 불꽃이 터져 2칸 안의 적에게 공격력의 100% 화염 피해를 줍니다 (적을 쓰러뜨리면 200%)" },
            new EssenceDef { Id = "furnace_trail",   UniqueOnly = true, Classes = Ash, Text = "휠윈드가 지나간 자리에 3초간 불길이 남아 초당 공격력의 40% 화염 피해를 줍니다" },
            new EssenceDef { Id = "cinder_crown",    UniqueOnly = true, Classes = Ash, Text = "작열한 스킬을 쓸 때마다 주변 적 셋 위로 화염 운석이 떨어집니다 (각 공격력의 180%)" },
            new EssenceDef { Id = "judges_verdict",  UniqueOnly = true, Classes = Oath, Text = "심판이 적을 칠 때마다 주변 적 넷에게 번개가 내리치고(각 공격력의 160%, 반경 1.5칸), 심판이 1초 빨리 돌아옵니다" },
            new EssenceDef { Id = "pilgrim_hammers", UniqueOnly = true, Classes = Oath, Text = "축복의 망치가 두 번 더 휘몰아칩니다 (각 공격력의 50%)" },
            new EssenceDef { Id = "silent_bastion",  UniqueOnly = true, Classes = Oath, Text = "피해를 10번 받을 때마다 침묵을 깨고 3칸 안의 적을 공격력의 250% 번개 피해로 내려치며 생명력 5%를 회복합니다" },
            new EssenceDef { Id = "storm_forks",     UniqueOnly = true, Classes = Wind, Text = "갈래 화살이 3갈래 대신 5갈래로 갈라집니다" },
            new EssenceDef { Id = "gale_ward",       UniqueOnly = true, Classes = Wind, Text = "1.5초마다 2칸 안의 적을 회오리로 1칸 밀쳐 내며 공격력의 120% 번개 피해를 줍니다" },
            new EssenceDef { Id = "hawk_mark",       UniqueOnly = true, Classes = Wind, Text = "4초마다 가장 단단한 적에게 매의 표식을 새깁니다. 받는 피해 +25%, 처치 시 주변 적에게 화살 5발을 쏩니다 (각 공격력의 60%)" },
            new EssenceDef { Id = "star_fall",       UniqueOnly = true, Classes = Star, Text = "배치한 스킬을 3번 쓸 때마다 대상 위로 별이 떨어져 2.2칸 안의 적에게 공격력의 300% 화염 피해를 줍니다" },
            new EssenceDef { Id = "orbit_stars",     UniqueOnly = true, Classes = Star, Text = "별 셋이 곁을 돌며 1초마다 7칸 안의 적 셋에게 별빛을 쏩니다 (맞은 자리 1.2칸에 공격력의 100%)" },
            new EssenceDef { Id = "time_eater",      UniqueOnly = true, Classes = Star, Text = "적을 처치하면(8초에 한 번) 4칸 안의 시간이 2초간 멈추고, 멈춘 동안 받은 피해가 1.5배로 한꺼번에 들어갑니다" },
            // 고유 2차 확장 (P2-24)
            new EssenceDef { Id = "resonance_motes", UniqueOnly = true, Text = "공명이 일어날 때마다 그 원소의 불티 셋이 근처 적에게 튀어 공격력의 80% 피해를 주고 표식을 남깁니다" },
            new EssenceDef { Id = "last_prayer",     UniqueOnly = true, Text = "궁극기를 쓰면 8초 동안 배치한 스킬이 모두 한 번 더 메아리칩니다 (위력 50%)" },
            new EssenceDef { Id = "soul_harvest",    UniqueOnly = true, Text = "적을 셋 처치할 때마다 영혼이 빠져나와 가까운 적 셋에게 날아가 터집니다 (각 1.5칸, 공격력의 120% 암흑 피해)" },
            new EssenceDef { Id = "fault_rend",      UniqueOnly = true, Classes = Ash, Text = "잿불 베기가 땅을 갈라 앞으로 균열 셋이 차례로 터집니다 (각 1.2칸, 공격력의 70% 화염 피해)" },
            new EssenceDef { Id = "void_vortex",     UniqueOnly = true, Classes = Ash, Text = "휠윈드가 도는 동안 1초마다 3칸 안의 적을 끌어당겨 공격력의 120% 암흑 피해를 줍니다. 남은 암흑 표식은 휠윈드가 터뜨립니다" },
            new EssenceDef { Id = "frost_censer",    UniqueOnly = true, Classes = Oath, Text = "스킬을 쓸 때마다(1초에 한 번) 대상 자리에 서리 연기가 2초 남아 초당 공격력의 50% 냉기 피해를 주고 냉기 표식을 새깁니다" },
            new EssenceDef { Id = "overload_bells",  UniqueOnly = true, Classes = Oath, Text = "과부하 공명이 일어날 때마다(1초에 한 번) 심판의 종이 울려 2.5칸 안의 적에게 공격력의 90% 번개 피해를 줍니다" },
            new EssenceDef { Id = "plague_harvest",  UniqueOnly = true, Classes = Wind, Text = "갈래 화살에 맞은 적이 3초간 중독되며, 중독된 채 죽으면 터져 2칸 안에 공격력의 120% 독 피해를 주고 중독을 옮깁니다" },
            new EssenceDef { Id = "thunder_bracers", UniqueOnly = true, Classes = Wind, Text = "활 쏘기 2번마다 번개 화살이 나가 주변 적 넷에게 튑니다 (각 공격력의 120% 번개 피해)" },
            new EssenceDef { Id = "void_heart",      UniqueOnly = true, Classes = Star, Text = "스킬이 겨눈 적에게 암흑 표식을 새깁니다. 화염으로 터뜨리면 블랙홀이 열려 적을 끌어당긴 뒤 공격력의 200% 암흑 피해로 닫힙니다" },
            new EssenceDef { Id = "meteor_shower",   UniqueOnly = true, Classes = Star, Text = "운석이 떨어질 때마다 작은 운석 셋이 근처 적에게 더 떨어집니다 (각 1.5칸, 공격력의 150% 화염 피해)" },
            // 11-25 신화 효과 (docs/design/1125_endgame_gear.md §1): one per mythic, on top of the unique's own power (SimWorld.Mythic).
            new EssenceDef { Id = "my_first_flame",   UniqueOnly = true, Mythic = true, Text = "각인된 적이 죽거나 사망 연쇄가 터질 때마다(0.15초에 한 번) 첫 등불의 불꽃이 가까운 적 셋에게 날아가 공격력의 200% 피해를 주고 화염 각인을 새깁니다" },
            new EssenceDef { Id = "my_kings_decree",  UniqueOnly = true, Mythic = true, Text = "대공명이 울리면 8초 동안 주는 피해가 40% 늘어납니다" },
            new EssenceDef { Id = "my_ember_tide",    UniqueOnly = true, Mythic = true, Text = "공명을 일으킬 때마다 불씨가 하나 쌓여(최대 15) 하나마다 주는 피해가 2% 늘어납니다. 5초 동안 공명이 없으면 모두 꺼집니다" },
            new EssenceDef { Id = "my_soul_feast",    UniqueOnly = true, Mythic = true, Text = "적을 쓰러뜨리면 4초 동안 주는 피해가 15% 늘어납니다. 악몽 던전에서는 파티원 모두가 함께 받습니다" },
            new EssenceDef { Id = "my_grave_legion",  UniqueOnly = true, Mythic = true, Classes = Ash, Text = "적을 쓰러뜨릴 때마다(0.3초에 한 번) 가까운 적 셋 위로 무덤 불꽃이 차례로 터집니다 (각 2칸, 공격력의 150% 화염 피해)" },
            new EssenceDef { Id = "my_forge_core",    UniqueOnly = true, Mythic = true, Classes = Ash, Text = "휠윈드가 도는 동안 받는 피해가 20% 줄고, 0.5초마다 2.5칸 안의 적에게 공격력의 80% 화염 피해를 줍니다" },
            new EssenceDef { Id = "my_last_judgment", UniqueOnly = true, Mythic = true, Classes = Oath, Text = "심판에 맞은 적에게 4초 동안 심판의 낙인이 새겨져 받는 피해가 20% 늘어납니다" },
            new EssenceDef { Id = "my_bell_bastion",  UniqueOnly = true, Mythic = true, Classes = Oath, Text = "받는 피해가 15% 줄고, 피해를 받을 때마다(1초에 한 번) 2.5칸 안의 적에게 공격력의 150% 번개 피해를 줍니다. 악몽 던전에서는 파티원이 받는 피해도 10% 줄입니다" },
            new EssenceDef { Id = "my_storm_quiver",  UniqueOnly = true, Mythic = true, Classes = Wind, Text = "활을 쏘거나 스킬을 쓸 때마다(0.5초에 한 번) 폭풍 화살이 나가 적 다섯에게 차례로 튑니다 (각 공격력의 120%)" },
            new EssenceDef { Id = "my_thunder_king",  UniqueOnly = true, Mythic = true, Classes = Wind, Text = "번개 화살이 활 쏘기 2번마다가 아니라 매번 나가고, 위력이 50% 늘어납니다" },
            new EssenceDef { Id = "my_star_storm",    UniqueOnly = true, Mythic = true, Classes = Star, Text = "별이 배치한 스킬 3번이 아니라 2번마다 떨어지고, 떨어질 때 작은 별 넷이 근처 적에게 더 떨어집니다 (각 1.5칸, 공격력의 120% 화염 피해)" },
            new EssenceDef { Id = "my_constellation", UniqueOnly = true, Mythic = true, Classes = Star, Text = "곁을 도는 별이 셋에서 다섯이 되고, 별빛의 위력이 2배가 됩니다" },
        };

        /// <summary>
        /// 11-25 신화 12종 (docs/design/1125_endgame_gear.md §1): a unique woken up — two per class and four shared. Only the
        /// 악몽 던전 clear chest drops them (or the altar makes one from 신화 조각). Icons: the unique's, recoloured
        /// (`icon/item_mythic_&lt;id&gt;`, falling back to the unique's).
        /// </summary>
        public static readonly MythicDef[] Mythics =
        {
            new MythicDef { Id = "first_lantern", Name = "꺼지지 않는 첫 등불", UniqueId = "unquenched_wick", MythicEssenceId = "my_first_flame",
                Flavor = "모든 심지가 이 불에서 옮겨 붙었다.", Extra = (Stat.DamagePct, 12f) },
            new MythicDef { Id = "kings_decree", Name = "죽은 왕의 칙령", UniqueId = "dead_kings_seal", MythicEssenceId = "my_kings_decree",
                Flavor = "왕이 죽은 뒤에야 칙령은 끝까지 읽혔다.", Extra = (Stat.CritChancePct, 4f) },
            new MythicDef { Id = "ember_tide", Name = "영원히 돌아오는 불씨", UniqueId = "returning_ember", MythicEssenceId = "my_ember_tide",
                Flavor = "꺼진 줄 알았던 불씨가 밀물처럼 돌아온다.", Extra = (Stat.CritDamagePct, 25f) },
            new MythicDef { Id = "soul_chain", Name = "영혼을 삼킨 사슬띠", UniqueId = "soulreaper_belt", MythicEssenceId = "my_soul_feast",
                Flavor = "사슬 고리마다 이름 하나가 갇혀 있다.", Extra = (Stat.DamagePct, 10f) },
            // 잿불기사
            new MythicDef { Id = "grave_legion", Name = "묘지기의 마지막 맹세", UniqueId = "gravekeepers_oath", MythicEssenceId = "my_grave_legion",
                Flavor = "마지막 무덤은 묘지기 자신의 것이었다.", Extra = (Stat.EliteDamagePct, 15f) },
            new MythicDef { Id = "forge_core", Name = "꺼지지 않는 대용광로", UniqueId = "furnace_heart", MythicEssenceId = "my_forge_core",
                Flavor = "조합의 모든 불이 이 심장 하나로 모였다.", Extra = (Stat.MaxHpPct, 6f) },
            // 서약기사
            new MythicDef { Id = "last_judgment", Name = "최후 심판자의 맹세", UniqueId = "judges_vow", MythicEssenceId = "my_last_judgment",
                Flavor = "마지막 판결에는 항소가 없다.", Extra = (Stat.EliteDamagePct, 15f) },
            new MythicDef { Id = "bell_bastion", Name = "종지기의 성채", UniqueId = "bellwarden_plate", MythicEssenceId = "my_bell_bastion",
                Flavor = "종이 울리는 동안 성벽은 무너지지 않는다.", Extra = (Stat.MaxHpPct, 6f) },
            // 바람사냥꾼
            new MythicDef { Id = "storm_quiver", Name = "폭풍왕의 시위", UniqueId = "stormstring", MythicEssenceId = "my_storm_quiver",
                Flavor = "폭풍이 이 활을 빌려 쏜다.", Extra = (Stat.CritDamagePct, 25f) },
            new MythicDef { Id = "thunder_king", Name = "천둥왕의 팔찌", UniqueId = "thundercall_bracers", MythicEssenceId = "my_thunder_king",
                Flavor = "팔을 들면 먹구름이 먼저 무릎을 꿇는다.", Extra = (Stat.DamagePct, 10f) },
            // 별점술사
            new MythicDef { Id = "first_star", Name = "떨어진 첫 별의 지팡이", UniqueId = "fallen_star_staff", MythicEssenceId = "my_star_storm",
                Flavor = "처음 떨어진 별은 아직 식지 않았다.", Extra = (Stat.CooldownPct, 5f) },
            new MythicDef { Id = "star_mantle", Name = "별자리 왕의 법의", UniqueId = "constellation_robe", MythicEssenceId = "my_constellation",
                Flavor = "꿰맨 별들이 이제 스스로 길을 찾는다.", Extra = (Stat.MaxHpPct, 6f) },
        };

        public static MythicDef Mythic(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var m in Mythics) if (m.Id == id) return m;
            return null;
        }

        /// <summary>
        /// GDD §8.6: uniques appear from Lv15. Five shared pieces and five per class (P2-24; the first 11-24 pass had two
        /// shared jewels and three per class, and before it two per class — one
        /// shared amulet and a weapon — made every unique one of two items). Icons: `icon/item_unique_&lt;id&gt;`.
        /// </summary>
        public static readonly UniqueDef[] Uniques =
        {
            new UniqueDef { Id = "unquenched_wick", Name = "꺼지지 않는 심지", BaseId = "lantern_pendant", EssenceId = "wick_flame",
                Flavor = "첫 등불지기가 끝까지 놓지 않은 불씨.",
                Fixed = new[] { (Stat.MaxHp, 40f), (Stat.RegenPct, 1f), (Stat.ResonancePct, 25f), (Stat.ChainRadiusPct, 20f) } },
            new UniqueDef { Id = "dead_kings_seal", Name = "죽은 왕의 인장", BaseId = "bone_ring", EssenceId = "kings_echo",
                Flavor = "왕은 모래에 묻혔으나 명령은 아직 살아 있다.",
                Fixed = new[] { (Stat.CritDamagePct, 30f), (Stat.ResonancePct, 20f), (Stat.CooldownPct, 6f), (Stat.MagicFindPct, 15f) } },
            // 잿불기사
            new UniqueDef { Id = "gravekeepers_oath", Name = "묘지기의 맹세", BaseId = "gravedigger_axe", EssenceId = "grave_burst",
                Flavor = "묻은 이의 수만큼 날이 무거워진다.",
                Fixed = new[] { (Stat.FlatDamage, 14f), (Stat.CritDamagePct, 50f), (Stat.EmberPct, 20f), (Stat.AttackSpeedPct, 8f) } },
            new UniqueDef { Id = "furnace_heart", Name = "식지 않는 용광로", BaseId = "scorched_plate", EssenceId = "furnace_trail",
                Flavor = "조합장의 심장은 식는 법을 잊었다.",
                Fixed = new[] { (Stat.MaxHp, 60f), (Stat.DamageReductionPct, 6f), (Stat.EmberPct, 25f), (Stat.RegenPct, 0.8f) } },
            new UniqueDef { Id = "crown_of_cinders", Name = "재의 왕관", BaseId = "horned_helm", EssenceId = "cinder_crown",
                Flavor = "불타는 왕국의 왕은 재를 쓰고 웃었다.",
                Fixed = new[] { (Stat.EmberPct, 20f), (Stat.CritChancePct, 4f), (Stat.CooldownPct, 8f), (Stat.MaxHp, 30f) } },
            // 서약기사 (11-22: every class needs a weapon unique of its own — the 20 h sim lost 4–8 h without one)
            new UniqueDef { Id = "judges_vow", Name = "심판자의 맹세", BaseId = "judgment_hammer", EssenceId = "judges_verdict",
                Flavor = "판결은 한 번, 번개는 세 번.",
                Fixed = new[] { (Stat.FlatDamage, 13f), (Stat.ShockPct, 25f), (Stat.CritChancePct, 6f), (Stat.AreaPct, 10f) } },
            new UniqueDef { Id = "pilgrims_grasp", Name = "순례자의 손아귀", BaseId = "vow_gauntlets", EssenceId = "pilgrim_hammers",
                Flavor = "길 위에서 닳은 손은 망치를 놓지 않는다.",
                Fixed = new[] { (Stat.AttackSpeedPct, 10f), (Stat.ShockPct, 18f), (Stat.FlatDamage, 6f), (Stat.MaxHp, 30f) } },
            new UniqueDef { Id = "silent_vow", Name = "침묵의 서약", BaseId = "oath_great_helm", EssenceId = "silent_bastion",
                Flavor = "맹세한 날부터 그는 한마디도 하지 않았다.",
                Fixed = new[] { (Stat.MaxHp, 50f), (Stat.DamageReductionPct, 6f), (Stat.FrostPct, 18f), (Stat.RegenPct, 0.6f) } },
            // 바람사냥꾼
            new UniqueDef { Id = "stormstring", Name = "폭풍의 시위", BaseId = "storm_recurve", EssenceId = "storm_forks",
                Flavor = "시위를 당기면 하늘이 먼저 운다.",
                Fixed = new[] { (Stat.FlatDamage, 11f), (Stat.ShockPct, 22f), (Stat.AttackSpeedPct, 8f), (Stat.ProjectileCount, 1f) } },
            new UniqueDef { Id = "galewalkers", Name = "바람을 걷는 자", BaseId = "wind_striders", EssenceId = "gale_ward",
                Flavor = "발자국 대신 바람만 남는다.",
                Fixed = new[] { (Stat.MoveSpeedPct, 15f), (Stat.MaxHp, 35f), (Stat.DamageReductionPct, 4f), (Stat.AttackSpeedPct, 6f) } },
            new UniqueDef { Id = "hawkeye_hood", Name = "매의 눈", BaseId = "hunter_hood", EssenceId = "hawk_mark",
                Flavor = "한번 눈에 든 사냥감은 놓치지 않는다.",
                Fixed = new[] { (Stat.CritChancePct, 6f), (Stat.CritDamagePct, 30f), (Stat.RangePct, 15f), (Stat.XpPct, 6f) } },
            // 별점술사
            new UniqueDef { Id = "fallen_star_staff", Name = "떨어진 별의 지팡이", BaseId = "star_staff", EssenceId = "star_fall",
                Flavor = "하늘에서 떨어진 것은 다시 떨어지고 싶어 한다.",
                Fixed = new[] { (Stat.FlatDamage, 12f), (Stat.EmberPct, 18f), (Stat.AreaPct, 15f), (Stat.CritDamagePct, 25f) } },
            new UniqueDef { Id = "constellation_robe", Name = "별자리 법의", BaseId = "star_robe", EssenceId = "orbit_stars",
                Flavor = "꿰맨 별들이 아직 제자리를 기억한다.",
                Fixed = new[] { (Stat.MaxHp, 45f), (Stat.DamageReductionPct, 5f), (Stat.FrostPct, 20f), (Stat.ResonancePct, 15f) } },
            new UniqueDef { Id = "timeeater_sash", Name = "시간을 삼킨 허리띠", BaseId = "ash_sash", EssenceId = "time_eater", ClassId = "starseer",
                Flavor = "조여 맬수록 세상이 느려진다.",
                Fixed = new[] { (Stat.CooldownPct, 10f), (Stat.MaxHp, 35f), (Stat.RegenPct, 0.8f), (Stat.XpPct, 8f) } },
            // 2차 확장 (P2-24): three more shared and two more per class, five per class plus five shared.
            new UniqueDef { Id = "returning_ember", Name = "돌아오는 불씨", BaseId = "brass_ring", EssenceId = "resonance_motes",
                Flavor = "던져도 묻어도 불씨는 손가락으로 돌아온다.",
                Fixed = new[] { (Stat.DamagePct, 12f), (Stat.ResonancePct, 22f), (Stat.CritChancePct, 4f), (Stat.AttackSpeedPct, 5f) } },
            new UniqueDef { Id = "last_rosary", Name = "마지막 기도의 묵주", BaseId = "rosary", EssenceId = "last_prayer",
                Flavor = "마지막 기도는 언제나 가장 짧았다.",
                Fixed = new[] { (Stat.CooldownPct, 8f), (Stat.MaxHp, 35f), (Stat.XpPct, 6f), (Stat.MagicFindPct, 12f) } },
            new UniqueDef { Id = "soulreaper_belt", Name = "영혼 거두는 허리띠", BaseId = "leather_belt", EssenceId = "soul_harvest",
                Flavor = "버클 안쪽에서 누군가 아직 숨 쉰다.",
                Fixed = new[] { (Stat.MaxHp, 45f), (Stat.RegenPct, 0.6f), (Stat.VoidPct, 15f), (Stat.ChainRadiusPct, 15f) } },
            // 잿불기사
            new UniqueDef { Id = "faultline_fists", Name = "단층의 주먹", BaseId = "spiked_gauntlets", EssenceId = "fault_rend",
                Flavor = "내려칠 때마다 대지가 먼저 갈라진다.",
                Fixed = new[] { (Stat.FlatDamage, 7f), (Stat.EmberPct, 22f), (Stat.AttackSpeedPct, 7f), (Stat.CritChancePct, 4f) } },
            new UniqueDef { Id = "voidwalker_greaves", Name = "공허를 딛는 철갑화", BaseId = "ironshod_boots", EssenceId = "void_vortex",
                Flavor = "발밑의 어둠이 불길을 삼키려 든다.",
                Fixed = new[] { (Stat.MoveSpeedPct, 12f), (Stat.VoidPct, 20f), (Stat.MaxHp, 40f), (Stat.DamageReductionPct, 4f) } },
            // 서약기사
            new UniqueDef { Id = "rime_censer", Name = "서리 향로", BaseId = "censer_flail", EssenceId = "frost_censer",
                Flavor = "향 대신 서리가 피어오르는 낡은 향로.",
                Fixed = new[] { (Stat.FlatDamage, 12f), (Stat.FrostPct, 24f), (Stat.AreaPct, 12f), (Stat.ResonancePct, 15f) } },
            new UniqueDef { Id = "bellwarden_plate", Name = "종지기의 판금", BaseId = "sanctified_plate", EssenceId = "overload_bells",
                Flavor = "종이 울리면 죄지은 자부터 쓰러진다.",
                Fixed = new[] { (Stat.MaxHp, 55f), (Stat.DamageReductionPct, 7f), (Stat.ShockPct, 18f), (Stat.RegenPct, 0.5f) } },
            // 바람사냥꾼
            new UniqueDef { Id = "plaguebearer", Name = "역병을 나르는 자", BaseId = "plague_crossbow", EssenceId = "plague_harvest",
                Flavor = "화살촉마다 마을 하나가 묻혀 있다.",
                Fixed = new[] { (Stat.FlatDamage, 10f), (Stat.RotPct, 25f), (Stat.AttackSpeedPct, 6f), (Stat.CritDamagePct, 30f) } },
            new UniqueDef { Id = "thundercall_bracers", Name = "천둥을 부르는 팔찌", BaseId = "archer_bracers", EssenceId = "thunder_bracers",
                Flavor = "시위가 울릴 때마다 먹구름이 다가온다.",
                Fixed = new[] { (Stat.AttackSpeedPct, 12f), (Stat.ShockPct, 18f), (Stat.RangePct, 10f), (Stat.CritChancePct, 3f) } },
            // 별점술사
            new UniqueDef { Id = "eye_of_the_void", Name = "공허의 눈", BaseId = "void_orb", EssenceId = "void_heart",
                Flavor = "들여다보면 저쪽에서도 들여다본다.",
                Fixed = new[] { (Stat.FlatDamage, 11f), (Stat.VoidPct, 25f), (Stat.ResonancePct, 18f), (Stat.CooldownPct, 5f) } },
            new UniqueDef { Id = "comet_circlet", Name = "혜성의 관", BaseId = "star_circlet", EssenceId = "meteor_shower",
                Flavor = "별이 떨어진 밤마다 관이 조금씩 무거워졌다.",
                Fixed = new[] { (Stat.EmberPct, 22f), (Stat.CooldownPct, 7f), (Stat.AreaPct, 10f), (Stat.MaxHp, 30f) } },
        };

        public static UniqueDef Unique(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var u in Uniques) if (u.Id == id) return u;
            return null;
        }

        static readonly string[] RareFirst = { "잿빛", "핏빛", "무덤", "등불", "부서진", "잠든", "울부짖는", "식은", "꺼진", "타다 남은" };
        static readonly Dictionary<Slot, string[]> RareSecond = new Dictionary<Slot, string[]>
        {
            { Slot.Weapon, new[] { "송곳니", "심판", "흉터", "애가" } },
            { Slot.Helm,   new[] { "왕관", "가면", "기억", "눈" } },
            { Slot.Armor,  new[] { "외피", "껍데기", "맹세", "벽" } },
            { Slot.Gloves, new[] { "손아귀", "손길", "집게", "주먹" } },
            { Slot.Boots,  new[] { "발자국", "행진", "방랑", "걸음" } },
            { Slot.Belt,   new[] { "사슬", "매듭", "고리", "띠" } },
            { Slot.Ring,   new[] { "약속", "고리", "인장", "눈물" } },
            { Slot.Amulet, new[] { "기도", "부적", "심장", "불씨" } },
        };

        /// <summary>T1..T8 multipliers on the base affix range (GDD §8.2).</summary>
        public static readonly float[] TierScale = { 1f, 1.6f, 2.3f, 3.1f, 4f, 5f, 6.5f, 8f };
        static readonly int[] TierIlvl = { 1, 10, 20, 30, 40, 50, 65, 80 };

        public static int MaxTier(int ilvl)
        {
            int t = 1;
            for (int i = 0; i < TierIlvl.Length; i++) if (ilvl >= TierIlvl[i]) t = i + 1;
            return t;
        }

        static Dictionary<string, BaseDef> _bases;
        public static BaseDef Base(string id)
        {
            if (_bases == null)
            {
                _bases = new Dictionary<string, BaseDef>();
                foreach (var b in Bases) _bases[b.Id] = b;
            }
            return _bases[id];
        }

        public static bool HasBase(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            Base(Bases[0].Id); // build the lookup
            return _bases.ContainsKey(id);
        }

        public static AffixDef Affix(Stat s)
        {
            foreach (var a in Affixes) if (a.Stat == s) return a;
            return null;
        }

        public static EssenceDef Essence(string id)
        {
            foreach (var e in Essences) if (e.Id == id) return e;
            return null;
        }

        public static string RareName(SimRng rng, Slot slot) =>
            RareFirst[rng.Range(0, RareFirst.Length)] + " " + RareSecond[slot][rng.Range(0, RareSecond[slot].Length)];
    }
}
