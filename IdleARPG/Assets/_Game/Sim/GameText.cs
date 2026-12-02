using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    /// <summary>
    /// In-game explanations for a newcomer (희승 11-23: "스킬들도 각각 설명이 없고 … 아이템 스탯같은것도 뭐가 더 유리한지
    /// 모르겠고 … 진입장벽이 크게 느껴진달까"): what each skill, glyph, stat, rarity, resonance, element and coined term
    /// does, in plain words. Every line states what the sim does (SkillData, SimWorld.Skills, SimWorld.Classes, Combat,
    /// Equipment, ItemGen) — when a number changes there, change it here. "공격력의 N%" is SkillDef.Power × 100;
    /// "스킬 피해의 N%" is a share of that skill's own hit.
    /// </summary>
    public static class GameText
    {
        // ---------- 1. skills ----------

        static readonly Dictionary<string, string> Skills = new Dictionary<string, string>
        {
            // 기본 공격
            { "basic", "전방의 적 하나를 공격력의 100%로 벱니다. 근접 직업은 대상 주변 적에게도 40% 피해를 줍니다." },
            { "bow_shot", "원거리의 적 하나에게 공격력의 100%로 화살을 쏩니다. 준비된 스킬이 없을 때 발동합니다." },
            { "star_orb", "원거리의 적 하나에게 공격력의 100%로 별빛 구슬을 쏩니다. 준비된 스킬이 없을 때 발동합니다." },

            // 잿불기사
            { "ember_slash", "적 하나를 공격력의 160%로 베고 화염 각인을 남깁니다. 자주 쓰는 기본기이자 공명의 시작점입니다." },
            { "ember_whirl", "2.5초 동안 회전하며 0.3초마다 주변 적을 공격력의 65%로 벱니다. 무리 사이를 누비며 정리합니다." },
            { "frost_brand", "적 하나를 공격력의 130%로 치고 냉기 각인을 남깁니다. 화염 각인이 새겨진 적을 치면 파쇄가 발동합니다." },
            { "heat_absorb", "주변을 공격력의 60%로 태우고, 쌓인 열기를 모두 소모해 생명력을 회복합니다. 열기가 가득 차면 20%를 회복하는 생존기입니다." },
            { "ash_leap", "적이 가장 밀집한 곳으로 도약해 착지 범위에 공격력의 150% 피해를 줍니다. 무리 진입과 정리에 유용합니다." },
            { "storm_cleave", "전방 부채꼴 범위를 공격력의 150% 번개 피해로 벱니다. 냉기 각인이 새겨진 적에게 과부하를 일으킵니다." },
            { "forge_strike", "적 하나를 공격력의 260%로 내려칩니다. 대상의 중첩을 모두 소모해 중첩·각인 하나당 피해 +40%. 보스에게 씁니다." },
            { "chain_hook", "대상 주변의 적을 한곳으로 끌어당기며 공격력의 130% 암흑 피해를 줍니다. 범위 스킬 전에 사용하면 좋습니다." },
            { "cinder_echo", "장전해 두면 각인된 적이 처치된 자리가 1.2초 뒤 공격력의 180%로 다시 폭발합니다. 사망 연쇄가 한 번 더 시작됩니다." },
            { "thorn_mail", "6초 동안 피격 시마다 공격자에게 받은 피해의 60%를 화염 피해로 되돌려줍니다(최소 공격력의 60%). 맞으면서 싸울 때 유용합니다." },
            { "fissure", "대상 방향으로 6칸을 내달리는 분출이 경로상의 적에게 공격력의 140% 피해를 줍니다. 일렬로 늘어선 무리를 정리합니다." },
            { "molten_heart", "생명력 8%를 소모해 4초 동안 각인된 적을 직접 타격하기만 해도 사망 연쇄가 시작됩니다. 연쇄 빌드의 핵심입니다." },
            { "frostfire_aura", "6초 동안 1초마다 주변 적에게 공격력의 35% 화염과 냉기 피해를 번갈아 줍니다. 혼자서도 파쇄가 계속 발동합니다." },
            { "smith_hammer", "0.8초 뒤 대상 위치에 망치가 떨어져 공격력의 180% 번개 피해를 줍니다. 중첩·각인마다 망치가 하나씩 추가됩니다(최대 3개)." },
            { "forge_judgment", "대상 주변 넓은 범위에 공격력의 300% 화염 피해를 주고 공명 게이지를 절반 채웁니다. 큰 무리와 보스전에 유용합니다." },
            { "undying_flame", "8초 동안 사망 연쇄가 약화되지 않고 3회 더 이어집니다. 큰 무리 한복판에서 쓰면 전장 전체가 폭발합니다." },

            { "evo_twin_ember", "잿불 베기가 두 번 벱니다. 단일 대상 피해가 두 배로 늘어나 정예와 보스에게 강해집니다." },
            { "evo_flame_vortex", "휠윈드의 범위가 넓어지고(2.2→2.8칸) 회전하며 주변 적을 끌어당깁니다. 무리가 알아서 모여듭니다." },
            { "evo_glacial_brand", "서리 낙인이 진화한 형태입니다. 현재는 기본형과 성능이 같습니다." },
            { "evo_ember_heart", "열기 흡수로 회복한 만큼의 피해를 주변 적에게 한 번 더 줍니다. 회복과 공격을 한 번에 합니다." },
            { "evo_meteor_fall", "잿더미 도약이 착지한 자리에 3초 동안 불타는 장판을 남깁니다. 뛰어든 자리의 무리를 계속 태웁니다." },
            { "evo_thunder_cleave", "폭풍 가르기가 빗나간 적에게 번개 3줄기가 튀어 스킬 피해의 60%를 줍니다. 부채꼴 범위 밖까지 닿습니다." },
            { "evo_molten_execution", "용광 일격으로 적을 처치하면 주변 적에게 화염 각인과 중첩 1을 남깁니다. 다음 일격이 더욱 강해집니다." },
            { "evo_abyss_chain", "쇠사슬 끌기로 끌어온 적들이 사슬로 결속됩니다. 한 명이 직접 받은 피해의 30%를 나머지도 함께 받습니다." },
            { "evo_cinder_grave", "재의 메아리가 2회 장전됩니다. 각인된 적 둘이 처치된 자리가 다시 폭발합니다." },
            { "evo_lava_mail", "가시 갑주의 반격이 공격자 하나가 아닌 주변 1.5칸 내의 모든 적에게 적용됩니다." },
            { "evo_triple_fissure", "화산 균열이 세 갈래로 갈라져 나갑니다. 넓게 흩어진 무리도 한 번에 덮칩니다." },
            { "evo_erupting_heart", "녹은 심장의 지속 시간이 4초에서 6초로 증가합니다." },
            { "evo_eternal_frostfire", "서리불꽃 갑옷의 범위가 2칸에서 3칸으로 넓어집니다." },
            { "evo_heaven_anvil", "대장장이의 망치가 떨어진 자리에 절반 위력의 폭발이 항상 한 번 더 일어납니다." },

            // 서약기사
            { "blessed_hammer", "주변의 모든 적을 공격력의 110% 번개 피해로 내려칩니다. 1.5초마다 시전하는 주력 무리 정리기입니다." },
            { "zeal", "적 하나를 공격력의 50%로 빠르게 4회 타격합니다. 단일 대상과 보스에게 유효합니다." },
            { "shield_bash", "적 하나를 공격력의 130%로 쳐 0.8초간 기절시키고 냉기 각인을 남깁니다. 번개 스킬 전에 쓰면 과부하가 발동합니다." },
            { "hallowed_aura", "6초 동안 1초마다 주변 적에게 공격력의 35% 번개 피해를 줍니다. 유지한 채 싸우는 보조 피해 기술입니다." },
            { "rallying_cry", "주변 적을 끌어당겨 공격력의 60%로 치고, 4초 동안 받는 피해가 30% 감소합니다. 맹세도 20 회복합니다." },
            { "judgment", "적 하나를 공격력의 220% 번개 피해로 내려칩니다. 재사용 대기시간이 짧은 강력한 한 방으로, 정예와 보스에게 유효합니다." },
            { "oath_barrier", "6초 동안 최대 생명력의 25%만큼 보호막을 두릅니다. 보호막이 깨지면 주변에 공격력의 150% 폭발을 일으킵니다." },
            { "martyr_chains", "6초 동안 주변 적 최대 6명을 사슬로 결속합니다. 자신이 받을 피해의 30%를 결속된 적들이 두 배로 대신 받습니다." },
            { "consecrate", "5초 동안 발밑 대지가 0.5초마다 공격력의 45%로 적을 타격합니다. 장판 위에 서 있으면 초당 생명력을 2% 회복합니다." },
            { "shield_throw", "방패를 던져 공격력의 100% 냉기 피해를 주고 근처 적 3명에게 80% 피해로 튕깁니다. 다수의 적에게 냉기 각인을 남깁니다." },
            { "bell_of_judgment", "주변 적을 공격력의 120%로 치며 각인을 일제히 터뜨려 각각 공명을 일으킵니다. 모든 맹세를 소모해 피해가 최대 2배 증가합니다." },
            { "holy_charge", "대상에게 돌진해 주변에 공격력의 140% 번개 피해를 주고 0.5초간 기절시킵니다. 무리 진입용 기술입니다." },
            { "grace_echo", "3회 장전되어, 피격 시마다 주변에 공격력의 100% 번개 폭발로 반격합니다. 포위당했을 때 유용합니다." },
            { "unbroken_vow", "5초 동안 생명력이 1 미만으로 내려가지 않습니다. 효과가 끝나면 그동안 받은 피해만큼 거대한 폭발로 되돌려줍니다." },
            { "heaven_spears", "가까운 적 3명 위로 창이 떨어져 각각 공격력의 140% 번개 피해를 줍니다. 흩어진 적을 처치할 때 유용합니다." },
            { "warding_sigil", "대상 위치에 6초간 유지되는 장판을 깔아 0.5초마다 공격력의 25% 냉기 피해를 줍니다. 냉기 각인을 지속적으로 남깁니다." },
            { "grand_judgment", "주변 넓은 범위에 공격력의 350% 번개 피해를 주고 공명 게이지를 절반 채웁니다. 큰 무리와 보스전에 유용합니다." },
            { "sanctuary", "8초 동안 받는 피해가 60% 감소하고, 피격 시마다 공격력의 80% 번개 파동으로 반격합니다. 위기 탈출용 기술입니다." },

            { "evo_rampart_bash", "방패 강타가 전방 부채꼴 전체를 타격해 범위 내 모든 적을 기절시킵니다." },
            { "evo_pilgrim_light", "성화 오라의 범위가 넓어지고(2.2→3칸) 유지되는 동안 초당 생명력을 0.5% 회복합니다." },
            { "evo_iron_cry", "도발의 외침이 각인이 없는 적에게 냉기 각인을 먼저 새긴 뒤 타격해 중첩까지 쌓습니다." },
            { "evo_double_judgment", "심판이 두 번 내려칩니다. 단일 대상 피해가 두 배로 증가합니다." },
            { "evo_retort_barrier", "맹세의 방벽이 파괴될 때의 폭발 피해가 두 배(공격력의 300%)로 증가합니다." },
            { "evo_confession_chains", "순교자의 사슬이 대신 받는 피해 비중이 30%에서 50%로 증가합니다." },
            { "evo_holy_ground", "축성된 대지의 범위가 2.5칸에서 3.5칸으로 넓어집니다." },
            { "evo_returning_shield", "방패 투척의 튕기는 횟수가 3회에서 6회로 증가합니다." },
            { "evo_cathedral_bell", "심판의 종 피해가 공격력의 120%에서 180%로 증가합니다." },
            { "evo_charge_of_light", "성스러운 돌진이 착지한 자리에 3초 동안 번개 장판을 남깁니다." },
            { "evo_grace_chorus", "은총의 메아리 장전 횟수가 3회에서 5회로 증가합니다." },
            { "evo_deathless_vow", "무너지지 않는 서약의 지속 시간이 5초에서 7초로 증가합니다." },
            { "evo_spear_rain", "천벌의 창 개수가 3개에서 5개로 증가합니다." },
            { "evo_hammer_storm", "축복의 망치 범위가 2.6칸에서 3.4칸으로 넓어집니다." },
            { "evo_fanaticism", "열성의 타격 횟수가 4회에서 6회로 증가합니다." },
            { "evo_sealing_sigil", "수호의 각인 장판이 타격할 때마다 적을 0.3초간 기절시킵니다. 장판 위의 적이 거의 움직이지 못합니다." },

            // 바람사냥꾼
            { "chain_arrow", "공격력의 120% 화살이 적중한 위치에서 근처 적 3명에게 갈라집니다(스킬 피해의 60%). 주력 무리 정리기입니다." },
            { "venom_arrow", "공격력의 130% 독 화살을 쏘고 3초 동안 중독(공격력의 90%)을 겁니다. 번개 각인이 새겨진 적에게 쏘면 역병 전도가 발동합니다." },
            { "whirling_blades", "자신 주변의 모든 적을 공격력의 120% 번개 피해로 벱니다. 적이 붙었을 때 쓰는 근접 정리기입니다." },
            { "roll_shot", "뒤로 구르며 거리를 벌린 뒤 공격력의 140% 화살을 쏩니다. 붙은 적에게서 빠져나올 때 유용합니다." },
            { "shock_trap", "대상 위치에 4초간 유지되는 덫을 깔아 0.5초마다 공격력의 50% 피해를 줍니다. 각인된 적은 처치되지 않아도 사망 연쇄가 발동합니다." },
            { "wind_path", "대상 방향으로 6칸 길이의 바람길을 내어 공격력의 90% 피해를 주고 적을 길 위로 끌어모읍니다. 범위 스킬 전에 사용합니다." },
            { "storm_eye", "6초 동안 공격 속도가 50% 증가하고 단일 화살이 근처 적 2명에게 추가로 튑니다. 화력을 몰아칠 때 사용합니다." },
            { "rot_cloud", "대상 위치에 5초간 유지되는 구름을 깔아 0.5초마다 공격력의 50% 독 피해를 줍니다. 독 각인을 지속적으로 남깁니다." },
            { "arrow_rain", "가까운 적 6명 위로 화살이 떨어져 각각 공격력의 110% 범위 피해를 줍니다. 무리 마무리용 기술입니다." },
            { "ricochet_arrow", "직선으로 날아가 벽에 3회 튕기는 화살이 경로상의 모든 적에게 공격력의 90% 피해를 줍니다. 좁은 방에서 위력을 발휘합니다." },
            { "hunters_mark", "공격력의 80%로 사격해 대상이 6초 동안 받는 피해를 30% 증가시킵니다. 지속 시간 내에 처치되면 사망 연쇄가 두 배 멀리 퍼집니다." },
            { "shadow_decoy", "대상 위치에 분신을 세워 4초 동안 적을 끌어모으고, 끝나면 공격력의 180%로 폭발합니다. 몰이용입니다." },
            { "void_lance", "대상 방향 8칸을 꿰뚫어 공격력의 200% 암흑 피해를 줍니다. 독 각인이 새겨진 적에게 포식을 일으킵니다." },
            { "gale_volley", "화살 8발을 연달아 발사합니다(발당 공격력의 55%). 대상이 처치되면 남은 화살은 근처 적에게 향합니다." },
            { "viper_nest", "4회 장전되어, 각인된 적이 처치되면 그 자리에 2초간 유지되는 독 구름이 남습니다. 무리가 연쇄적으로 녹아내립니다." },
            { "thunderstorm", "8초 동안 0.5초마다 6칸 내의 적 하나에게 공격력의 150% 벼락이 떨어집니다. 전투 내내 추가 피해를 줍니다." },
            { "hunt_time", "8초 동안 공격 속도가 2배로 증가하고 스킬 재사용 대기시간이 절반으로 줄어듭니다. 보스전에서 화력을 몰아칠 때 사용합니다." },

            { "evo_storm_arrow", "갈래 화살에서 갈라진 화살이 한 번 더 갈라집니다. 큰 무리 전체로 피해가 번집니다." },
            { "evo_plague_arrow", "독침 화살이 적중한 위치 1.5칸 내의 적에게도 스킬 피해의 50%를 줍니다." },
            { "evo_blade_storm", "회오리 칼날의 범위가 넓어지고(2.2→3칸) 주변 적을 안쪽으로 끌어당깁니다." },
            { "evo_triple_shot", "구르기 사격이 구른 뒤 화살을 3발 발사합니다." },
            { "evo_chain_trap", "전격 덫의 지속 시간이 4초에서 6초로 증가합니다." },
            { "evo_storm_path", "바람길이 세 갈래로 갈라져 나갑니다." },
            { "evo_typhoon_eye", "폭풍의 눈 지속 시간이 6초에서 8초로 증가합니다." },
            { "evo_plague_fog", "부패의 구름 범위가 2.5칸에서 3.5칸으로 넓어집니다." },
            { "evo_steel_rain", "화살비의 화살 수가 6발에서 10발로 증가합니다." },
            { "evo_prey_brand", "사냥꾼의 표식이 걸린 적이 추가로 받는 피해가 30%에서 50%로 증가합니다." },
            { "evo_ricochet_storm", "도탄 화살이 벽에 최대 6회 튕기고 사거리가 늘어납니다(16→24칸)." },
            { "evo_shadow_legion", "그림자 분신이 적을 끌어당기는 힘이 두 배로 증가합니다." },
            { "evo_abyss_lance", "공허 관통의 피해가 공격력의 200%에서 300%로 증가합니다." },
            { "evo_storm_volley", "속사의 화살 수가 8발에서 12발로 증가합니다." },
            { "evo_viper_den", "독사의 둥지 장전 횟수가 4회에서 6회로 증가합니다." },

            // 별점술사
            { "fireball", "공격력의 130% 화염구가 폭발해 주변 적에게도 절반의 피해를 줍니다. 맞은 적은 3초 동안 불타며 화상을 입습니다." },
            { "combustion", "대상 주변을 공격력의 100%로 폭발시키고, 남은 화상을 2.5배 피해로 한꺼번에 터뜨립니다. 화상이 주변 적에게 옮겨붙습니다." },
            { "ice_bolt", "공격력의 130% 얼음 화살을 쏩니다. 냉기 피해를 3번 입은 적은 1.5초 동안 빙결됩니다." },
            { "ice_shatter", "대상 주변에 공격력의 140% 냉기 피해를 줍니다. 빙결된 적에게는 2.5배의 피해를 줍니다." },
            { "blizzard", "대상 위치에 5초 동안 눈보라를 일으켜 0.5초마다 공격력의 45% 냉기 피해를 줍니다. 무리를 지속적으로 빙결시킵니다." },
            { "chain_lightning", "공격력의 110% 번개가 대상을 강타하고 근처 적 4명에게 튕깁니다(스킬 피해의 80%). 무리 정리에 유리합니다." },
            { "thunder_nova", "주변 모든 적에게 공격력의 160% 번개 피해를 줍니다. 적이 붙었을 때 쓰는 강력한 한 방입니다." },
            { "lightning_storm", "가까운 적 5명 위로 벼락이 떨어져 각각 공격력의 100% 범위 피해를 줍니다. 흩어진 무리를 처리합니다." },
            { "ball_lightning", "대상 방향으로 7칸 굴러가는 번개 구슬이 경로상의 적에게 공격력의 120% 피해를 줍니다." },
            { "meteor", "0.9초 후 가장 가까운 적 위로 운석이 떨어져 넓은 범위에 공격력의 240% 피해를 줍니다." },
            { "frost_nova", "주변 적에게 공격력의 100% 냉기 피해를 주고 0.6초 동안 기절시킵니다. 근접한 적에게서 벗어날 때 유용합니다." },
            { "nebula_burst", "대상 주변을 공격력의 160% 화염 피해로 폭발시킵니다. 뭉친 무리를 멀리서 터뜨립니다." },
            { "supernova", "주변 넓은 범위에 공격력의 280% 화염 피해를 줍니다. 재사용 대기시간이 길지만 가장 넓은 범위를 타격합니다." },
            { "starfall_field", "발밑에 5초 동안 장판을 생성하여 0.5초마다 공격력의 35% 냉기 피해를 줍니다. 다가오는 적을 빙결시킵니다." },
            { "star_collapse", "대상 주변 넓은 범위에 공격력의 400% 암흑 피해를 주고 공명 게이지를 절반 채웁니다. 대규모 무리와 보스전에 유용합니다." },
            { "eternal_moment", "6초 동안 재사용 대기시간 1/3, 공격 속도 +40%, 치명타 확률 +20% 효과를 얻습니다. 배치의 마지막 스킬이 첫 스킬을 60% 위력으로 다시 발동합니다." },

            { "evo_great_fireball", "화염구의 폭발 범위가 1.2칸에서 2칸으로 넓어집니다." },
            { "evo_inferno", "연소가 남은 화상을 2.5배 대신 4배 피해로 터뜨립니다." },
            { "evo_ice_lance", "얼음 화살이 두 번 적중합니다. 피해가 두 배로 늘고 빙결도 더 빠르게 적용됩니다." },
            { "evo_glacier_break", "빙결 파쇄의 범위가 2.2칸에서 3칸으로 넓어집니다." },
            { "evo_whiteout", "눈보라의 범위가 2.6칸에서 3.6칸으로 넓어집니다." },
            { "evo_storm_chain", "연쇄 번개가 튕기는 횟수가 4회에서 7회로 늘어납니다." },
            { "evo_thunder_crown", "번개 폭발의 범위가 2.8칸에서 3.6칸으로 넓어집니다." },
            { "evo_tempest", "번개 폭풍의 벼락이 5개에서 8개로 늘어납니다." },
            { "evo_twin_ball", "구슬 번개가 두 갈래로 발사됩니다." },
            { "evo_meteor_shower", "운석이 1개에서 3개로 늘어나 가까운 적 셋 위로 떨어집니다." },
            { "evo_glacial_nebula", "서리 별빛의 범위가 2.5칸에서 3.5칸으로 넓어집니다." },
            { "evo_great_nebula", "성운 폭발의 범위가 2.5칸에서 3.5칸으로 넓어집니다." },
            { "evo_hypernova", "초신성의 범위가 3.5칸에서 4.5칸으로 넓어집니다." },
            { "evo_radiant_field", "별빛 장판의 범위가 3칸에서 4칸으로 넓어집니다." },

            // 별점술사 이전 버전 스킬 (옛 저장 파일에 남아 있을 수 있음)
            { "star_bolt", "원거리의 적 하나에게 공격력의 130% 암흑 피해를 주고 암흑 각인을 남깁니다." },
            { "star_blessing", "6초 동안 공격 속도 +40%, 치명타 확률 +20% 효과를 얻습니다. 배치의 마지막 스킬이 첫 스킬을 60% 위력으로 다시 발동합니다." },
            { "black_hole", "대상 위치에 4초 동안 적을 빨아들이는 구멍을 만들고, 끝나면 폭발해 공격력의 200% 피해를 줍니다. 몰이용입니다." },
            { "constellation", "주변의 각인된 적을 최대 8명까지 연결합니다. 연결된 적이 많을수록 피해가 증가합니다(4명일 때 2배)." },
            { "prism_star", "직선으로 날아가 벽에 4번 튕기는 별탄이 경로상의 모든 적에게 공격력의 100% 피해를 줍니다." },
            { "time_stop", "주변 적을 3초 동안 정지시킵니다. 그동안 가한 피해는 누적되었다가 종료 시 1.5배로 한꺼번에 적용됩니다." },
            { "rewind", "배치된 다른 스킬들의 재사용 대기시간을 3초씩 감소시킵니다." },
            { "star_veil", "5초 동안 최대 생명력의 20%만큼 보호막을 얻습니다. 보호막이 파괴되면 주변에 공격력의 120% 냉기 폭발을 일으킵니다." },
            { "gravity_well", "대상 주변 4칸의 적을 한 점으로 강하게 끌어모으며 공격력의 80% 암흑 피해를 줍니다." },
            { "comet_trail", "대상 방향으로 7칸을 가르는 혜성이 공격력의 150% 피해를 주고, 지나간 자리를 2초 동안 불태웁니다." },

            { "evo_twin_star", "별똥 화살이 두 번 적중합니다." },
            { "evo_galaxy_blessing", "별의 축복 지속 시간이 6초에서 8초로 늘어납니다." },
            { "evo_event_horizon", "블랙홀의 범위가 2.8칸에서 3.5칸으로 넓어집니다." },
            { "evo_great_constellation", "별자리 잇기가 최대 8명 대신 12명까지 연결합니다." },
            { "evo_eternal_stop", "시간 정지가 종료될 때 누적 피해가 1.5배 대신 2배로 적용됩니다." },
            { "evo_prism_nova", "반사 별탄이 벽에 7번까지 튕기고 더 멀리(18→26칸) 날아갑니다." },
            { "evo_reverse_time", "되감기가 감소시키는 재사용 대기시간이 3초에서 5초로 늘어납니다." },
            { "evo_galaxy_veil", "별의 장막 보호막이 최대 생명력의 20%에서 30%로 증가합니다." },
            { "evo_singularity", "중력 붕괴가 끌어모으는 범위가 4칸에서 5칸으로 넓어집니다." },
            { "evo_twin_comet", "혜성 꼬리가 두 갈래로 발사됩니다." },
        };

        /// <summary>What the skill (or evolution) does and what it is good for; null when the id is unknown.</summary>
        public static string Skill(string id) => id != null && Skills.TryGetValue(id, out var text) ? text : null;

        // ---------- 2. roles and shapes ----------

        public static string Role(SkillRole r)
        {
            switch (r)
            {
                case SkillRole.Opener: return "개시 스킬 — 전투를 여는 스킬입니다. 재사용 대기시간이 짧고 적에게 각인을 남깁니다.";
                case SkillRole.Extender: return "연계 스킬 — 무리를 모으거나 넓게 쓸어 다음 스킬이 잘 맞게 합니다.";
                case SkillRole.Finisher: return "종결 스킬 — 앞 스킬이 남긴 각인을 터뜨리는 강력한 한 방입니다. 배치 뒤쪽 칸에 둡니다.";
                case SkillRole.Defense: return "방어 — 회복·보호막·피해 감소로 생존력을 높이는 스킬입니다.";
                case SkillRole.Special: return "특수 — 일정 시간 전투 규칙을 바꾸는 스킬입니다(강화·오라·장전).";
                case SkillRole.Ultimate: return "궁극기 — 재사용 대기시간이 30~40초인 가장 강력한 스킬입니다. 정예·보스나 대규모 무리를 만나면 자동으로 사용합니다.";
                default: return "";
            }
        }

        public static string Shape(SkillShape s)
        {
            switch (s)
            {
                case SkillShape.Single: return "단일 — 적 하나를 공격합니다.";
                case SkillShape.Circle: return "원형 — 자신이나 대상 주변의 모든 적을 공격합니다.";
                case SkillShape.Cone: return "부채꼴 — 바라보는 방향 전방을 넓게 공격합니다.";
                case SkillShape.Line: return "직선 — 대상 방향으로 뻗어 나가며 경로상의 적을 공격합니다.";
                case SkillShape.Leap: return "도약 — 지정 위치로 도약하여 착지 지점 주변을 공격합니다.";
                case SkillShape.Pull: return "끌기 — 대상 주변의 적을 한곳으로 끌어모읍니다.";
                case SkillShape.Delayed: return "낙하 — 잠시 후 적이 있던 위치에 떨어집니다.";
                case SkillShape.Buff: return "강화 — 일정 시간 자신에게 이로운 효과를 겁니다.";
                case SkillShape.Aura: return "오라 — 일정 시간 주변의 적을 지속적으로 공격합니다.";
                case SkillShape.Armed: return "장전 — 미리 걸어 두면 조건 충족 시(적 처치·피격) 발동합니다.";
                default: return "";
            }
        }

        // ---------- 3. sigils (보조 문양) ----------

        /// <summary>Name and effect of a 보조 문양. A glyph works on its own slot and on the next slot clockwise.</summary>
        public static string Sigil(Sigil s)
        {
            switch (s)
            {
                case Lanternkeeper.Sim.Sigil.Chain: return "연쇄 — 근접 단일 스킬이 근처 적 하나에게 한 번 더 튕깁니다(스킬 피해의 70%). 원래 튕기는 스킬은 1회 더 튕깁니다.";
                case Lanternkeeper.Sim.Sigil.Split: return "분열 — 직선 스킬은 2갈래, 낙하 스킬은 2발이 추가됩니다. 대신 피해 −25%.";
                case Lanternkeeper.Sim.Sigil.Wide: return "확산 — 스킬 범위 +40%. 단일 대상 스킬에는 적용되지 않습니다.";
                case Lanternkeeper.Sim.Sigil.Focus: return "집중 — 범위 −30%, 피해 +35%. 단일 대상 스킬은 피해만 증가합니다.";
                case Lanternkeeper.Sim.Sigil.Haste: return "가속 — 재사용 대기시간 −25%, 피해 −15%. 스킬을 더 자주 사용합니다.";
                case Lanternkeeper.Sim.Sigil.Execute: return "처형 — 생명력이 30% 미만인 적에게 주는 피해 +60%.";
                case Lanternkeeper.Sim.Sigil.Throng: return "군중 제어 — 대상 주변 3칸 내 적 하나당 피해 +3%(최대 +30%). 대규모 무리에 유리합니다.";
                case Lanternkeeper.Sim.Sigil.Echo: return "메아리 — 0.6초 후 같은 위치에 절반 위력의 폭발이 한 번 더 발생합니다.";
                case Lanternkeeper.Sim.Sigil.DeepMark: return "깊은 각인 — 이 스킬이 일으키는 공명의 피해 +25%.";
                case Lanternkeeper.Sim.Sigil.Conductor: return "전도체 — 이 스킬로 시작된 사망 연쇄가 1회 더 이어집니다.";
                case Lanternkeeper.Sim.Sigil.Ripple: return "파문 — 이 스킬로 시작된 사망 연쇄의 폭발 범위 +30%.";
                case Lanternkeeper.Sim.Sigil.ToEmber: return "변환: 화염 — 스킬의 원소가 화염으로 바뀝니다. 배치의 공명 순서를 맞출 때 사용합니다.";
                case Lanternkeeper.Sim.Sigil.ToFrost: return "변환: 냉기 — 스킬의 원소가 냉기로 바뀝니다. 배치의 공명 순서를 맞출 때 사용합니다.";
                case Lanternkeeper.Sim.Sigil.ToShock: return "변환: 번개 — 스킬의 원소가 번개로 바뀝니다. 배치의 공명 순서를 맞출 때 사용합니다.";
                case Lanternkeeper.Sim.Sigil.ToRot: return "변환: 독 — 스킬의 원소가 독으로 바뀝니다. 배치의 공명 순서를 맞출 때 사용합니다.";
                case Lanternkeeper.Sim.Sigil.ToVoid: return "변환: 암흑 — 스킬의 원소가 암흑으로 바뀝니다. 배치의 공명 순서를 맞출 때 사용합니다.";
                case Lanternkeeper.Sim.Sigil.EmberGround: return "잔불 지대 — 대상 위치에 2초 동안 불타는 장판을 남깁니다(0.5초마다 스킬 피해의 20%).";
                case Lanternkeeper.Sim.Sigil.Leech: return "흡혈 — 이 스킬로 준 피해의 2%만큼 생명력을 회복합니다.";
                case Lanternkeeper.Sim.Sigil.Rewind: return "되감기 — 이 스킬 사용 시 1번 칸 스킬의 재사용 대기시간이 1초 감소합니다.";
                case Lanternkeeper.Sim.Sigil.Feed: return "공명 공급 — 이 스킬이 일으킨 공명이 공명 게이지를 50% 더 채웁니다.";
                default: return "";
            }
        }

        // ---------- 4. item stats ----------

        /// <summary>What the stat does in plain words, and who wants it.</summary>
        public static string Stat(Stat s)
        {
            switch (s)
            {
                case Lanternkeeper.Sim.Stat.FlatDamage: return "공격력 — 모든 스킬 피해의 기반이 되는 수치입니다. 모든 직업에 가장 확실한 공격 옵션입니다.";
                case Lanternkeeper.Sim.Stat.DamagePct: return "피해 % — 가하는 모든 피해가 증가합니다. 모든 직업에 유용합니다.";
                case Lanternkeeper.Sim.Stat.AttackSpeedPct: return "공격 속도 % — 스킬과 기본 공격을 더 빠르게 사용합니다. 재사용 대기시간이 짧은 스킬과 기본 공격 위주일수록 유리합니다.";
                case Lanternkeeper.Sim.Stat.MaxHp: return "최대 생명력 — 더 많이 맞고 버팁니다. 자주 죽는다면 가장 먼저 챙기세요.";
                case Lanternkeeper.Sim.Stat.DamageReductionPct: return "받는 피해 감소 % — 받는 모든 피해가 줄어듭니다(장비 합계 최대 60%). 근접 전투 직업에 중요합니다.";
                case Lanternkeeper.Sim.Stat.CritChancePct: return "치명타 확률 % — 치명타가 더 자주 발생합니다(기본 5%, 최대 75%). 치명타 피해와 함께 올리면 효율이 높습니다.";
                case Lanternkeeper.Sim.Stat.CritDamagePct: return "치명타 피해 % — 치명타 위력이 강해집니다(기본 1.5배). 치명타 확률이 높을수록 가치가 큽니다.";
                case Lanternkeeper.Sim.Stat.MoveSpeedPct: return "이동 속도 % — 방과 방 사이를 빠르게 이동해 사냥 속도가 빨라집니다. 피해량에는 영향을 주지 않습니다.";
                case Lanternkeeper.Sim.Stat.EmberPct: return "화염 피해 % — 화염 스킬의 피해만 증가합니다. 잿불기사와 화염 별점술사에게 유리합니다.";
                case Lanternkeeper.Sim.Stat.FrostPct: return "냉기 피해 % — 냉기 스킬의 피해만 증가합니다. 냉기 스킬을 많이 배치했을 때만 유리합니다.";
                case Lanternkeeper.Sim.Stat.ShockPct: return "번개 피해 % — 번개 스킬의 피해만 증가합니다. 서약기사·바람사냥꾼·번개 별점술사에게 유리합니다.";
                case Lanternkeeper.Sim.Stat.RotPct: return "독 피해 % — 독 스킬의 피해만 증가합니다. 독침 화살·부패의 구름을 사용하는 바람사냥꾼에게 유리합니다.";
                case Lanternkeeper.Sim.Stat.VoidPct: return "암흑 피해 % — 암흑 스킬의 피해만 증가합니다. 공허 관통·사냥꾼의 표식을 쓰는 바람사냥꾼과 별의 붕괴를 쓰는 별점술사에게 유리합니다.";
                case Lanternkeeper.Sim.Stat.ResonancePct: return "공명 피해 % — 각인을 다른 원소로 터뜨릴 때 발생하는 추가 피해가 증가합니다. 여러 원소를 섞어 쓰는 배치에 유리합니다.";
                case Lanternkeeper.Sim.Stat.ChainRadiusPct: return "연쇄 범위 % — 각인된 적이 죽을 때의 폭발 범위가 넓어져 사망 연쇄가 더 잘 이어집니다.";
                case Lanternkeeper.Sim.Stat.RegenPct: return "초당 생명력 회복 % — 매초 최대 생명력의 일정 비율만큼 회복합니다(전투 중 기본 1%). 장기전에 유리합니다.";
                case Lanternkeeper.Sim.Stat.XpPct: return "경험치 획득량 % — 레벨이 더 빠르게 오릅니다. 현재 전투력에는 영향을 주지 않습니다.";
                case Lanternkeeper.Sim.Stat.MagicFindPct: return "마법 아이템 발견 % — 희귀·전설·고유 장비가 더 자주 떨어집니다. 전투력에는 영향을 주지 않습니다.";
                case Lanternkeeper.Sim.Stat.AreaPct: return "스킬 범위 % — 범위 스킬의 타격 범위가 넓어집니다. 무리 정리에 유리하며 특히 원거리 직업에 효과적입니다.";
                case Lanternkeeper.Sim.Stat.ProjectileCount: return "투사체 및 분신 — 발사하거나 대상에게 쓰는 스킬이 근처 다른 적에게 한 번 더 나갑니다(위력 60%). 원거리 직업에 매우 유리합니다.";
                case Lanternkeeper.Sim.Stat.RangePct: return "사거리 % — 원거리 공격과 직선·낙하 스킬의 사거리가 늘어납니다. 바람사냥꾼·별점술사용이며 근접 직업에는 효과가 적습니다.";
                case Lanternkeeper.Sim.Stat.CooldownPct: return "재사용 대기시간 감소 % — 배치한 스킬이 더 빨리 돌아옵니다(장비 합계 최대 40%). 재사용 대기시간이 긴 스킬을 쓸수록 유리합니다.";
                // 11-24 P2-25
                case Lanternkeeper.Sim.Stat.EliteDamagePct: return "정예·보스 피해 % — 정예, 보스, 떠도는 챔피언에게 주는 스킬 피해가 증가합니다. 보스 공략이 막힐 때 유용합니다.";
                case Lanternkeeper.Sim.Stat.CloseDamagePct: return "가까운 적 피해 % — 2.5칸 이내의 적에게 주는 스킬 피해가 증가합니다. 근접 전투를 벌이는 잿불기사·서약기사용입니다.";
                case Lanternkeeper.Sim.Stat.FarDamagePct: return "먼 적 피해 % — 4칸 밖의 적에게 주는 스킬 피해가 증가합니다. 원거리에서 공격하는 바람사냥꾼·별점술사용입니다.";
                case Lanternkeeper.Sim.Stat.ExecuteDamagePct: return "쇠약한 적 피해 % — 생명력이 35% 미만인 적에게 주는 스킬 피해가 증가합니다. 적을 빠르게 마무리할 수 있습니다.";
                case Lanternkeeper.Sim.Stat.MarkedDamagePct: return "각인된 적 피해 % — 원소 각인이 남은 적에게 주는 스킬 피해가 증가합니다. 여러 스킬을 섞어 쓸수록 자주 적용됩니다.";
                case Lanternkeeper.Sim.Stat.ControlDamagePct: return "기절·빙결된 적 피해 % — 기절하거나 빙결된 적에게 주는 스킬 피해가 증가합니다. 방패 강타·과부하·냉기 스킬을 쓰는 배치에 유리합니다.";
                case Lanternkeeper.Sim.Stat.ChainDamagePct: return "사망 연쇄 피해 % — 각인된 적이 죽을 때 번지는 폭발 피해가 증가합니다. 연쇄 범위와 함께 올리면 무리를 한꺼번에 처치할 수 있습니다.";
                case Lanternkeeper.Sim.Stat.DotDamagePct: return "지속 피해 % — 불타는 장판·독 웅덩이·화상 등 시간에 걸쳐 가하는 피해가 증가합니다. 장판을 설치하는 원거리 직업에 유리합니다.";
                case Lanternkeeper.Sim.Stat.GaugePct: return "공명 게이지 충전 % — 공명 게이지가 더 빠르게 차올라 대공명이 더 자주 발동합니다.";
                case Lanternkeeper.Sim.Stat.GrandDamagePct: return "대공명 피해 % — 공명 게이지가 가득 찼을 때 발동하는 대공명의 피해가 증가합니다. 공명 게이지 충전과 함께 올리면 유리합니다.";
                case Lanternkeeper.Sim.Stat.BasicDamagePct: return "기본 공격 피해 % — 배치한 스킬이 모두 재사용 대기 중일 때 사용하는 기본 공격이 강해집니다. 활과 구슬을 자주 쓰는 원거리 직업에 유리합니다.";
                case Lanternkeeper.Sim.Stat.LifeOnKillPct: return "처치 시 생명력 회복 % — 적을 처치할 때마다 최대 생명력의 일정 비율만큼 회복합니다. 무리를 빠르게 처치할수록 생존력이 높아집니다.";
                case Lanternkeeper.Sim.Stat.LeechPct: return "생명력 흡수 % — 스킬로 직접 준 피해의 일정 비율만큼 생명력을 회복합니다. 근접 전투를 벌이는 직업에 유리합니다.";
                case Lanternkeeper.Sim.Stat.ThornsPct: return "반격 피해 % — 피격 시 공격한 적에게 공격력의 일정 비율만큼 피해를 되돌려 줍니다. 피격 빈도가 높은 근접 직업에 유리합니다.";
                case Lanternkeeper.Sim.Stat.DodgePct: return "회피 확률 % — 적의 공격을 일정 확률로 완전히 회피합니다(장비 합계 최대 30%). 보스의 광역 기술은 회피할 수 없습니다.";
                case Lanternkeeper.Sim.Stat.LowLifeReductionPct: return "위기 시 받는 피해 감소 % — 생명력이 절반 미만일 때 받는 피해가 감소합니다(장비 합계 최대 50%). 치명적인 상황에서 버틸 수 있습니다.";
                case Lanternkeeper.Sim.Stat.MaxHpPct: return "최대 생명력 % — 최대 생명력이 비율로 증가합니다. 레벨이 오르고 생명력 옵션이 쌓일수록 가치가 커집니다.";
                case Lanternkeeper.Sim.Stat.KillSpeedPct: return "처치 후 공격 속도 % — 적을 처치하면 2초 동안 공격 속도가 증가합니다. 무리 사냥 시 거의 상시 유지됩니다.";
                default: return "";
            }
        }

        /// <summary>0 공격, 1 방어, 2 유틸.</summary>
        public static int StatGroup(Stat s)
        {
            switch (s)
            {
                case Lanternkeeper.Sim.Stat.MaxHp:
                case Lanternkeeper.Sim.Stat.DamageReductionPct:
                case Lanternkeeper.Sim.Stat.RegenPct:
                case Lanternkeeper.Sim.Stat.LifeOnKillPct:
                case Lanternkeeper.Sim.Stat.LeechPct:
                case Lanternkeeper.Sim.Stat.DodgePct:
                case Lanternkeeper.Sim.Stat.LowLifeReductionPct:
                case Lanternkeeper.Sim.Stat.MaxHpPct:
                    return 1;
                case Lanternkeeper.Sim.Stat.MoveSpeedPct:
                case Lanternkeeper.Sim.Stat.XpPct:
                case Lanternkeeper.Sim.Stat.MagicFindPct:
                    return 2;
                default:
                    return 0;
            }
        }

        public static string StatGroupName(int g) => g == 1 ? "방어" : g == 2 ? "유틸" : "공격";

        // ---------- 4b. 루트 필터 (P2-21) ----------

        public static string FilterName(FilterPreset p)
        {
            switch (p)
            {
                case FilterPreset.Beginner: return "초보";
                case FilterPreset.Normal: return "보통";
                case FilterPreset.Strict: return "엄격";
                case FilterPreset.Endgame: return "엔드게임";
                case FilterPreset.ClassFit: return "직업 맞춤";
                case FilterPreset.StarHunt: return "★ 사냥";
                default: return "사용자 지정";
            }
        }

        public static string FilterBlurb(FilterPreset p)
        {
            switch (p)
            {
                case FilterPreset.Beginner: return "필터 없음. 자동 분해 단계만 따릅니다.";
                case FilterPreset.Normal: return "일반 등급만 분해하고 나머지는 모두 보관합니다.";
                case FilterPreset.Strict: return "소켓이 2칸 이상인 장비만 남기고 마법 등급 이하는 분해합니다.";
                case FilterPreset.Endgame: return "소켓이 3칸인 장비와 ★ · 전설 등급 이상만 남깁니다.";
                case FilterPreset.ClassFit: return "내 직업에 맞는 옵션이 2줄 이상 붙은 장비만 남깁니다.";
                case FilterPreset.StarHunt: return "★ 대옵션 · 전설 등급 이상 · 소켓 3칸 장비만 남깁니다.";
                default: return "직접 설정한 규칙 목록을 따릅니다.";
            }
        }

        static readonly string[] RarityShort = { "일반", "마법", "희귀", "전설", "고유", "유물", "신화" };

        /// <summary>One loot rule in plain words ("일반 등급 이하는 분해").</summary>
        public static string RuleLine(LootRule r)
        {
            string act = r.Action == LootAction.Salvage ? "분해" : "보관";
            string rar = RarityShort[System.Math.Max(0, System.Math.Min(RarityShort.Length - 1, r.Value))];
            switch (r.Cond)
            {
                case RuleCond.RarityAtLeast: return $"{rar} 등급 이상은 {act}";
                case RuleCond.RarityAtMost: return r.Value == 0 ? $"일반 등급은 자동 {act}" : $"{rar} 등급 이하는 자동 {act}";
                case RuleCond.StarsAtLeast: return $"★ {r.Value}개 이상은 {act}";
                case RuleCond.SocketsAtLeast: return $"소켓 {r.Value}칸 이상은 {act}";
                case RuleCond.ClassFitAtLeast: return $"내 직업 옵션 {r.Value}줄 이상은 {act}";
                default: return $"나머지는 모두 {act}";
            }
        }

        // ---------- 5. rarity ----------

        /// <summary>일반 &lt; 마법 &lt; 희귀 &lt; 전설 &lt; 고유 &lt; 유물 &lt; 신화. Every item also has its base's own line (기본 옵션).</summary>
        public static string Rarity(Rarity r)
        {
            switch (r)
            {
                case Lanternkeeper.Sim.Rarity.Common: return "일반 — 가장 낮은 등급입니다. 장비 종류마다 정해진 기본 옵션 1줄만 붙습니다.";
                case Lanternkeeper.Sim.Rarity.Magic: return "마법 — 일반보다 높은 등급입니다. 기본 옵션에 추가 옵션이 1~2줄 붙습니다.";
                case Lanternkeeper.Sim.Rarity.Rare: return "희귀 — 마법보다 높은 등급입니다. 추가 옵션이 3~4줄 붙으며, 수치가 1.5배인 ★ 대옵션이 나올 수 있습니다.";
                case Lanternkeeper.Sim.Rarity.Legendary: return "전설 — 희귀보다 높은 등급입니다. 추가 옵션 3줄과 직업 스킬의 작동 방식을 바꾸는 전설 효과 1개가 붙으며, ★ 대옵션도 나올 수 있습니다.";
                case Lanternkeeper.Sim.Rarity.Unique: return "고유 — 전설보다 높은 등급입니다. 직업별 전용 장비 5종과 공용 장신구 5종이 있으며, 정해진 옵션 4줄과 그 장비만의 고유 효과가 붙습니다. 통합 레벨 15부터 나옵니다.";
                case Lanternkeeper.Sim.Rarity.Relic: return "유물 — 전설의 윗등급. 추가 옵션 5줄에 전설 효과가 하나 붙고, 그 수치가 1.5배가 됩니다. 악몽 던전 클리어 상자에서만 나옵니다.";
                case Lanternkeeper.Sim.Rarity.Mythic: return "신화 — 최고 등급. 고유 장비가 깨어난 모습(12종)으로, 고유 효과에 신화 효과가 하나 더 붙고 옵션 5줄 중 1줄은 반드시 ★입니다. 악몽 던전 클리어 상자에서만 나옵니다.";
                default: return "";
            }
        }

        // ---------- 6. resonance ----------

        /// <summary>How it is set off (the mark on the enemy + the element that hits it) and what happens.</summary>
        public static string Resonance(Resonance r)
        {
            switch (r)
            {
                case Lanternkeeper.Sim.Resonance.Shatter: return "파쇄 — 화염 각인이 새겨진 적을 냉기 공격으로 적중시키면 발동합니다. 해당 타격 피해 +50%, 주변 1.2칸 내 적에게 타격 피해의 50%만큼 파편 피해를 줍니다.";
                case Lanternkeeper.Sim.Resonance.Overload: return "과부하 — 냉기 각인이 새겨진 적을 번개 공격으로 적중시키면 발동합니다. 대상을 1초 동안 기절시키고 근처 적 2명에게 타격 피해의 40%만큼 피해를 줍니다.";
                case Lanternkeeper.Sim.Resonance.Plague: return "역병 전도 — 번개 각인이 새겨진 적을 독 공격으로 적중시키면 발동합니다. 주변 2칸 내 적에게 독 각인을 옮기고 3초 동안 타격 피해의 60%만큼 독 피해를 줍니다.";
                case Lanternkeeper.Sim.Resonance.Devour: return "포식 — 독 각인이 새겨진 적을 암흑 공격으로 적중시키면 발동합니다. 해당 타격 피해 +20%, 최대 생명력 2% 회복, 공명 게이지가 추가로 찹니다.";
                case Lanternkeeper.Sim.Resonance.Collapse: return "붕괴 — 암흑 각인이 새겨진 적을 화염 공격으로 적중시키면 발동합니다. 해당 타격 피해 +50%, 주변 2.5칸 내 적을 대상 쪽으로 끌어당깁니다.";
                case Lanternkeeper.Sim.Resonance.Spark: return "약공명 — 순환 순서에 맞지 않는 원소로 각인을 적중시키면 발동합니다. 해당 타격 피해 +30%가 적용되며 각인이 새 원소로 바뀝니다.";
                case Lanternkeeper.Sim.Resonance.Stack: return "중첩 — 각인과 같은 원소로 거듭 적중시키면 최대 5회까지 쌓입니다. 중첩당 해당 타격 피해 +10%.";
                default: return "";
            }
        }

        // ---------- 7. elements ----------

        /// <summary>What the element's mark is good for. The cycle: 잿불 → 서리 → 전격 → 부패 → 공허 → 잿불.</summary>
        public static string Element(Element e)
        {
            switch (e)
            {
                case Lanternkeeper.Sim.Element.Ember: return "화염 — 적에게 화염 각인을 남깁니다. 이 각인에 냉기를 적중시키면 파쇄, 암흑 각인에 화염을 적중시키면 붕괴가 발동합니다. 별점술사의 화염은 적을 3초 동안 불태워 화상 피해를 줍니다.";
                case Lanternkeeper.Sim.Element.Frost: return "냉기 — 적에게 냉기 각인을 남깁니다. 이 각인에 번개를 적중시키면 과부하, 화염 각인에 냉기를 적중시키면 파쇄가 발동합니다. 별점술사의 냉기는 3회 적중 시 적을 빙결시킵니다.";
                case Lanternkeeper.Sim.Element.Shock: return "번개 — 적에게 번개 각인을 남깁니다. 이 각인에 독을 적중시키면 역병 전도, 냉기 각인에 번개를 적중시키면 과부하가 발동합니다. 별점술사의 번개는 적을 짧게 기절시키고 주위 적에게 튕겨 감전시킵니다.";
                case Lanternkeeper.Sim.Element.Rot: return "독 — 적에게 독 각인을 남깁니다. 이 각인에 암흑을 적중시키면 포식, 번개 각인에 독을 적중시키면 역병 전도가 발동합니다.";
                case Lanternkeeper.Sim.Element.Void: return "암흑 — 적에게 암흑 각인을 남깁니다. 이 각인에 화염을 적중시키면 붕괴, 독 각인에 암흑을 적중시키면 포식이 발동합니다.";
                default: return "무속성 — 각인을 남기지 않으며 공명도 일으키지 않습니다.";
            }
        }

        // ---------- 8. glossary ----------

        /// <summary>Coined terms the UI uses, from the most basic to the advanced; one plain sentence each.</summary>
        public static readonly (string term, string meaning)[] Glossary =
        {
            ("공격력", "모든 스킬 피해의 기준이 되는 능력치입니다. 예를 들어 「공격력의 150%」는 공격력의 1.5배 피해를 뜻합니다."),
            ("위력", "스킬 하나가 주는 피해의 크기(공격력의 몇 %인지)로, 숙련과 변형으로 늘어납니다."),
            ("막", "모래에서 심연까지 이어지는 여섯 개의 큰 지역입니다. 막마다 13층을 내려가면 마지막 층에서 막 보스를 만납니다."),
            ("정예", "「증식하는」「보호막」 같은 특수 능력을 지닌 강한 적입니다. 처치 시 장비와 룬을 더 많이 떨어뜨립니다."),
            ("떠도는 용사", "이벤트 방에서 마주치는 강인한 정예 적입니다. 처치 시 마법 등급 이상 장비를 3개 떨어뜨립니다."),
            ("막 보스", "각 막의 마지막 층을 지키는 보스입니다. 처치 시 전설 1개를 포함해 장비 8개를 떨어뜨립니다."),
            ("스킬 배치", "스킬을 장착하는 4개의 칸(R)입니다. 영웅은 1번 칸부터 준비된 스킬을 순서대로 시전하며, 모두 재사용 대기 중일 때는 기본 공격을 합니다."),
            ("재사용 대기시간", "스킬을 시전한 뒤 다시 사용할 수 있을 때까지 기다려야 하는 시간입니다."),
            ("궁극기", "통합 레벨 30에 스킬 트리에서 둘 중 하나를 선택하는 가장 강력한 스킬입니다. 정예·보스나 대규모 무리를 만나면 자동으로 시전합니다."),
            ("원소", "스킬이 지닌 속성입니다. 화염 → 냉기 → 번개 → 독 → 암흑 → 다시 화염 순으로 순환합니다."),
            ("각인", "원소 스킬에 맞은 적에게 남는 원소 표식입니다. 다음에 맞는 원소에 따라 공명이 발동합니다."),
            ("공명", "각인이 새겨진 적을 순환 순서의 다음 원소로 적중시키면 발동하는 추가 효과입니다. 파쇄·과부하·역병 전도·포식·붕괴의 다섯 가지가 있습니다."),
            ("약공명", "순환 순서에 맞지 않는 원소로 각인을 적중시켰을 때 발생하는 추가 피해(+30%)입니다."),
            ("중첩", "각인과 같은 원소로 계속 적중시키면 최대 5회까지 쌓입니다. 중첩당 해당 타격 피해가 10% 증가합니다."),
            ("화상", "화염 스킬에 맞은 적이 3초 동안 불타며 계속 피해를 입는 상태입니다(별점술사)."),
            ("빙결", "냉기 피해를 3번 맞은 적이 1.5초 동안 얼어붙는 상태입니다(별점술사)."),
            ("감전", "번개 스킬에 맞은 적이 짧게 기절하고 옆의 적에게 피해가 튀는 효과입니다(별점술사)."),
            ("사망 연쇄", "각인이 새겨진 적이 죽을 때 폭발하며 주변 적에게 각인을 옮기는 현상입니다. 폭발로 죽은 적도 연쇄 폭발하며, 기본 최대 6회까지 이어집니다."),
            ("공명 게이지", "공명이 발동할 때마다 차오르는 스킬 칸 상단의 금빛 막대입니다. 가득 차면 대공명이 발동합니다."),
            ("대공명", "공명 게이지가 가득 차면 주변 5칸 내 모든 적에게 마지막으로 발동한 공명을 한꺼번에 일으키는 대폭발입니다."),
            ("자원", "화면 우측 하단 구슬에 차오르는 직업 고유 에너지(잿불기사 열기, 서약기사 맹세, 바람사냥꾼 집중, 별점술사 예지)입니다. 가득 차면 다음 스킬이 위력 1.5배·범위 +30%로 나갑니다."),
            ("숙련", "스킬 사용 횟수에 따라 오르는 스킬별 레벨(최대 60)입니다. 1레벨마다 해당 스킬의 위력 +5%, 범위 +1.5%가 적용됩니다."),
            ("분신", "근처의 다른 적에게 스킬이 위력 60%로 한 번 더 시전되는 효과입니다. 숙련 10레벨마다 분신 수가 1씩 증가합니다."),
            ("진화", "숙련 10레벨을 달성한 스킬을 스킬 트리의 진화 칸에서 더욱 강력한 형태로 강화하는 시스템입니다."),
            ("스킬 트리", "통합 레벨이 오를 때마다 얻는 포인트로 스킬·변형·진화·핵심 칸을 활성화하는 성장판입니다. 초기화는 언제든 무료입니다."),
            ("갈래", "스킬 트리를 이루는 세 줄기(공격·방어·공명 계열)입니다. 한 갈래에 포인트를 투자할수록 해당 갈래의 핵심이 개방됩니다."),
            ("변형", "스킬 하나만 강화하는 트리 칸입니다. 위력 +20%·범위 +20%·재사용 대기시간 −15%·분신 +1 중 두 가지 효과가 스킬마다 정해져 있습니다."),
            ("핵심", "한 갈래에 포인트를 4·9·15 이상 투자하면 활성화할 수 있는 칸입니다. 단순 수치가 아닌 전투 규칙 자체를 바꿉니다."),
            ("자동 분배", "현재 스킬 배치에 맞춰 스킬 트리 포인트를 자동으로 투자하는 기능입니다. 켜 두면 스킬 트리를 일일이 열지 않아도 됩니다."),
            ("보조 문양", "통합 레벨 12부터 배치 칸마다 하나씩 장착하는 강화 문양입니다. 장착된 칸과 바로 다음 칸의 스킬에 함께 적용됩니다."),
            ("추천 배치", "직업마다 준비된 추천 스킬 배치입니다. 선택하면 현재 레벨에 맞춰 스킬과 문양이 자동으로 채워집니다."),
            ("최적 순서 찾기", "현재 배치된 스킬의 모든 순서를 각각 40초씩 시험해 보고 피해가 가장 큰 순서를 찾아 주는 기능입니다."),
            ("로드아웃", "스킬 배치·보조 문양·스킬 트리·장비를 한 벌로 저장하는 3개의 칸입니다. 번호를 누르면 즉시 전환되며 쓰던 구성은 원래 번호에 그대로 남습니다(보스전 중에는 변경 불가)."),
            ("기본 옵션", "장비 종류마다 고정으로 부여되는 첫 번째 줄 옵션입니다. 등급과 무관하게 항상 붙습니다."),
            ("★ 대옵션", "희귀 이상 장비에 낮은 확률로 붙는 금색 옵션입니다. 같은 옵션보다 수치가 1.5배 높습니다. 악몽 던전에서 나온 장비는 3.5배이고, 단계가 높을수록 잘 붙습니다."),
            ("요구 레벨", "장비 효과를 적용받기 위해 필요한 통합 레벨입니다. 레벨이 부족하면 착용해도 옵션이 발동하지 않습니다."),
            ("전설·고유 효과", "전설 및 고유 장비에 부여되는 특수 효과입니다. 단순 수치가 아니라 스킬이나 사망 연쇄의 작동 방식을 바꿉니다."),
            // 11-25 엔드게임 장비 (docs/design/1125_endgame_gear.md)
            ("유물", "전설의 윗등급 장비로, 옵션 5줄과 수치가 1.5배인 전설 효과가 붙습니다. 악몽 던전 클리어 상자에서만 나옵니다."),
            ("신화", "최고 등급(12종)으로, 고유 장비에 신화 효과가 하나 더 붙고 ★ 줄이 하나 이상 있습니다. 악몽 던전 클리어 상자에서만 나오고, 단계가 높을수록 잘 나옵니다."),
            ("신화 조각", "유물(1개, ★가 있으면 3개)이나 신화(5개)를 분해하면 나오는 재료로, 30개를 모으면 변환 제단에서 원하는 신화 하나를 만들 수 있습니다."),
            ("소켓", "무기·갑옷·투구에 뚫려 있을 수 있는 홈(2~3칸)으로, 이곳에 룬을 장착합니다."),
            ("룬", "소켓에 장착해 옵션 1줄을 추가하는 돌입니다. 적을 처치하면 낮은 확률로 떨어지며, 정예와 보스에게서 더 자주 얻을 수 있습니다."),
            ("룬 등급", "룬 12개는 3개씩 네 등급으로 나뉩니다: 일반(잿·서리·천둥) · 고급(부패·공허·등불) · 희귀(맹세·피·별) · 전설(바람·뼈·문). 높은 룬일수록 수치가 크고(문은 잿의 약 1.9배), 소켓 테두리의 굵기·점 개수와 색으로 등급을 구분합니다. 같은 룬 3개를 변환 제단에 넣으면 다음 룬 1개가 됩니다."),
            ("룬어", "정해진 룬을 정해진 순서대로 하나의 장비에 모두 장착하면 발동하는 강력한 추가 효과입니다."),
            ("잿 파편", "장비를 분해해 얻는 재료입니다. 마을의 강화·재굴림·재련 및 행상인 거래에 사용합니다."),
            ("등불 기름", "던전 층에서 간혹 발견되는 등불 기름 샘에서 얻는 귀중한 재료로, 마을 강화에 사용합니다."),
            ("자동 분해", "설정한 등급 이하의 장비를 획득 즉시 잿 파편으로 분해하는 필터입니다. 전설 이상·★ 대옵션·소켓 2칸 이상 장비는 항상 남깁니다."),
            ("마을", "막 I의 보스를 처음 처치하면 개방되는 잿빛 마을입니다. 이곳에서 장비 강화·룬 승급·행상인 거래·환생을 진행할 수 있습니다. 막 보스를 처치하거나 사망하면 포털을 통해 복귀하며, Y 키로 언제든 돌아올 수 있습니다."),
            ("대장간 강화", "마을 대장장이가 장비 한 벌의 모든 옵션을 +1~+10단계로 올려 주는 일로, 한 단계에 4%(+5와 +10은 더 크게)씩 오르고 높을수록 성공률이 낮아집니다. 실패해도 장비가 부서지거나 내려가지 않습니다."),
            ("장인의 기운", "대장간 강화에 실패할 때마다 그 단계 성공률의 절반만큼 차는 막대로, 가득 차면 다음 시도는 반드시 성공합니다. 단계가 오르면 비워집니다."),
            ("재굴림", "장비의 추가 옵션 한 줄을 새로 뽑습니다. 한 장비에서는 처음 고른 한 줄만 계속 바꿀 수 있습니다."),
            ("재련", "장비에 추가 옵션 한 줄을 더합니다. 마법은 2줄, 희귀와 전설은 4줄까지 늘릴 수 있습니다."),
            ("안정도", "장비마다 정해진 제작 횟수 예산(마법 10, 희귀 20, 전설·유물 30)입니다. 재굴림에 4, 재련에 6이 들며 다 써도 장비는 부서지지 않습니다."),
            ("등불 점화", "Space나 등불 클릭으로 30초 동안 피해를 15% 올립니다. 3분마다 쓸 수 있으며 층에서 처음 켜면 숨은 보물(희귀 장비 2개)도 찾습니다."),
            ("태세", "전투 사이 영웅이 쉬는 방식입니다. 균형(생명력 35% 미만 시 75%까지 휴식)·돌격(쉬지 않음)·신중(70% 미만 시 95%까지 휴식) 중 하나를 고르며 주고받는 피해는 같습니다."),
            ("통합 레벨", "현재 레벨에 잔불 레벨을 더한 값(최대 100)입니다. 능력치·스킬 해금·장비 착용이 모두 이 레벨을 따릅니다."),
            ("환생", "레벨 60에 마을 모닥불에서 할 수 있습니다. 레벨은 1로 돌아가지만 장비는 유지되며, 쌓인 잔불 레벨만큼 강해진 채 다시 내려갑니다."),
            ("잔불 레벨", "레벨 60 이후 쌓은 경험치가 환생 시 전환되는 보너스 레벨(최대 40)입니다. 환생해도 사라지지 않고 계속 쌓입니다."),
            ("심지 레벨", "통합 레벨 100 이후 경험치로 끝없이 오르는 레벨입니다. 1레벨마다 피해 +1%, 스킬 범위 +0.5%, 공격 속도 +0.2%, 이동 속도 +0.1%가 붙습니다."),
            ("증강 카드", "한 번의 삶마다 새로 고르는 강화 카드입니다. 시작할 때·레벨 20·레벨 40에 세 장 중 한 장을 고르고 환생하면 다시 뽑습니다."),
            // 11-25 악몽 던전 (docs/design/1125_nightmare_dungeon.md)
            ("악몽 던전", "영웅 하나가 통합 레벨 100에 도달하면 열리는 마지막 도전입니다. 통합 100인 내 영웅 최대 넷이 함께 악몽 층 셋과 보스 층을 제한 시간 안에 돌파하며 실패해도 잃는 것은 없습니다."),
            ("악몽 단계", "악몽 던전의 난이도(1~100)입니다. 한 단계마다 적 생명력 ×1.12, 피해 ×1.06씩(25단계부터는 ×1.095, ×1.04씩, 혼자면 생명력 ×1.16씩) 늘며, 시간 안에 돌파하면 남은 시간에 따라 1~3단계가 더 열립니다. 단계가 높을수록 유물·신화와 ★ 줄이 잘 나옵니다."),
            ("징조", "악몽 단계 5부터 판마다 붙는 적의 특수 규칙(가속·소환사·반사 등)입니다. 단계 20부터 둘, 50부터 셋이 붙으며 입장 전에 미리 보입니다."),
            ("처치율", "악몽 층에서 적을 잡을 때 차는 게이지(일반 1, 정예 4, 층 보스 10점)입니다. 100%가 되면 보스의 문이 열립니다."),
            ("위협", "적이 누구를 노릴지 정하는 수치입니다. 준 피해에 역할 계수(탱커 ×5, 브루저 ×1.5, 딜러 ×1)를 곱해 쌓이며, 서약기사의 도발은 4초 동안 적을 붙잡습니다."),
        };

        // ---------- 9. classes ----------

        /// <summary>Playstyle, what to look for on items, which skills to try first; null when the class is unknown.</summary>
        public static string ClassIntro(string classId)
        {
            switch (classId)
            {
                case "ashknight":
                    return "대검을 들고 적 무리 한가운데서 싸우는 전사입니다. 휠윈드로 돌면서 쓸어 담고, 잿불 베기 다음에 서리 낙인을 쳐서 파쇄를 터뜨려 보세요. "
                        + "장비는 공격력·화염 피해·공격 속도를 먼저 보고, 자주 죽는다면 최대 생명력과 받는 피해 감소를 챙기세요.";
                case "oathknight":
                    return "방패와 금빛 번개로 버티면서 싸우는 성기사입니다. 축복의 망치로 주변을 치고, 방패 강타(냉기) 다음에 심판(번개)을 써서 과부하를 일으켜 보세요. "
                        + "장비는 공격력·번개 피해에 최대 생명력과 받는 피해 감소를 함께 챙기면 안정적입니다.";
                case "windhunter":
                    return "거리를 두고 화살을 퍼붓는 궁수입니다. 갈래 화살과 속사가 주력이고, 적이 붙으면 회오리 칼날이나 구르기 사격으로 벗어납니다. "
                        + "장비는 공격력·번개 피해·투사체 및 분신·사거리가 좋고, 몸이 약하니 최대 생명력도 조금 챙기세요.";
                case "starseer":
                    return "화염·냉기·번개 마법을 멀리서 쏟아붓는 마법사입니다. 화염구(화상)·얼음 화살(빙결)·연쇄 번개(감전) 중 한 원소로 시작해 같은 갈래의 스킬을 이어서 배우세요. "
                        + "장비는 고른 원소의 피해 %와 스킬 범위·투사체 및 분신·재사용 대기시간 감소가 좋습니다.";
                default:
                    return null;
            }
        }

        /// <summary>첫 안내 F4: one line about the class's own play, shown once after the welcome line; null when unknown.</summary>
        public static string ClassTip(string classId)
        {
            switch (classId)
            {
                case "ashknight": return "잿불기사: 열기가 가득 차면 다음 스킬이 강화판으로 나갑니다. 무리 한가운데서 싸우며 채우세요.";
                case "oathknight": return "서약기사: 맹세가 가득 차면 다음 스킬이 강화판으로 나갑니다. 방패 강타(냉기) 뒤 심판(번개)이 과부하를 냅니다.";
                case "windhunter": return "바람사냥꾼: 집중이 가득 차면 다음 스킬이 강화판으로 나갑니다. 적이 붙으면 구르기 사격으로 벗어납니다.";
                case "starseer": return "별점술사: 예지가 가득 차면 다음 스킬이 강화판으로 나갑니다. 한 원소로 시작해 같은 갈래를 이어 배우세요.";
                default: return null;
            }
        }

        // ---------- 10. menus (UX plan D2, D5, D6) ----------

        /// <summary>The window's own title, as the menu column names it.</summary>
        public static string MenuName(MenuId m)
        {
            switch (m)
            {
                case MenuId.Bag: return "가방";
                case MenuId.Ring: return "스킬 배치";
                case MenuId.Tree: return "스킬 트리";
                case MenuId.Camp: return "마을";
                case MenuId.Codex: return "도감";
                case MenuId.Story: return "이야기";
                case MenuId.Journal: return "알림 기록";
                case MenuId.Settings: return "설정";
                case MenuId.Help: return "도움말";
                default: return "능력치";
            }
        }

        /// <summary>What the window is for, one short clause.</summary>
        public static string MenuWhat(MenuId m)
        {
            switch (m)
            {
                case MenuId.Bag: return "주운 장비를 보고 바꿔 낍니다";
                case MenuId.Ring: return "쓸 스킬과 쓰는 순서를 정합니다";
                case MenuId.Tree: return "포인트로 스킬을 열고 강화합니다";
                case MenuId.Camp: return "장비 강화·방치 시간·환생을 맡는 돌아갈 곳입니다";
                case MenuId.Codex: return "만난 적·스킬 진화·공명·도전 과제·얻은 고유와 전설 효과를 모아 둡니다";
                case MenuId.Story: return "등불이 되찾은 기억 조각을 읽습니다";
                case MenuId.Journal: return "지나간 알림을 다시 봅니다";
                case MenuId.Settings: return "화면·소리·편의 설정을 바꿉니다";
                case MenuId.Help: return "조작과 용어를 찾아봅니다";
                default: return "영웅의 능력치를 봅니다";
            }
        }

        /// <summary>When a locked menu opens: <c>Lv 4에 열립니다</c>, <c>석관 군주를 처치하면 열립니다</c>.</summary>
        public static string MenuOpensWhen(MenuId m)
        {
            if (m == MenuId.Camp)
            {
                string boss = EnemyRoster.Acts[0].Boss != null ? EnemyRoster.Acts[0].Boss.Name : "막 I 보스";
                return $"{Eul(boss)} 처치하면 열립니다";
            }
            if (m == MenuId.Story) return "첫 이야기 조각을 얻으면 열립니다";
            return $"Lv {SimWorld.MenuLevel(m)}에 열립니다";
        }

        /// <summary>The locked menu's hover and its key's notice: <c>Lv 4에 열립니다 · 스킬 트리: 포인트로 스킬을 열고 강화합니다</c>.</summary>
        public static string MenuLocked(MenuId m) => $"{MenuOpensWhen(m)} · {MenuName(m)}: {MenuWhat(m)}";

        /// <summary>The notice as a menu opens: <c>스킬 트리가 열렸습니다 (T)</c>.</summary>
        public static string MenuOpened(MenuId m, string key) => $"{Ga(MenuName(m))} 열렸습니다 ({key})";

        /// <summary>
        /// UX plan D5: the one-line card at the top of a window the first time it opens; null for windows without one
        /// (설정, 도움말 explain themselves).
        /// </summary>
        public static string WindowIntro(MenuId m)
        {
            switch (m)
            {
                // One line in the bag's narrow foot: two would cover the bag's last row.
                case MenuId.Bag: return "가방: ▲는 알아서 낍니다. ⇄ 교환은 직접 비교해 고르세요.";
                case MenuId.Ring: return "스킬 배치: 쓸 스킬과 순서를 고릅니다. 다음 칸이 다음 원소로 이어지면 공명이 터집니다.";
                case MenuId.Tree: return "스킬 트리: 포인트는 자동으로 찍힙니다. 바꾸고 싶을 때만 누르세요.";
                case MenuId.Camp: return "마을: 건물을 누르면 그 일을 봅니다. 잿 파편과 등불 기름으로 장비를 강화하고 방치 시간을 늘립니다.";
                case MenuId.Codex: return "도감: 한 종류를 100·1,000·10,000마리 잡을 때마다 메달과 그 적에게 피해 +1%가 붙습니다.";
                case MenuId.Story: return "이야기: 사냥하면서 되찾은 기억 조각이 여기 쌓입니다. 시간 날 때 읽으세요.";
                case MenuId.Journal: return "알림 기록: 놓친 알림은 여기서 다시 봅니다. 사냥은 멈추지 않습니다.";
                case MenuId.Character: return "능력치: 장비와 스킬 트리가 더한 값이 모두 여기 모입니다.";
                default: return null;
            }
        }

        /// <summary>D6: where each camp currency comes from (the purse's hover).</summary>
        public const string AshSource = "잿 파편: 장비를 분해해서 얻습니다 (자동 분해 포함).";
        public const string OilSource = "등불 기름: 사냥 중 만나는 등불 기름 샘 이벤트에서 얻습니다.";

        /// <summary>
        /// 11-25 악몽 던전: a menu that would change the hero mid-run says why it is shut, in one line. The run is played by
        /// copies made at the door, so what changed inside would be thrown away on the way home.
        /// </summary>
        public static string NightmareLocked(string what) => $"악몽 던전 중에는 {Ga(what)} 잠깁니다 · 문에 들어설 때의 모습 그대로 싸웁니다";

        public const string NightmareNoTown = "악몽 던전 중에는 마을로 갈 수 없습니다 · 돌아가려면 Esc → 포기하고 귀환";

        /// <summary>을/를 by the last syllable's final consonant.</summary>
        static string Eul(string word) => word + (HasBatchim(word) ? "을" : "를");

        /// <summary>이/가 by the last syllable's final consonant.</summary>
        static string Ga(string word) => word + (HasBatchim(word) ? "이" : "가");

        static bool HasBatchim(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            char c = word[word.Length - 1];
            return c >= '가' && c <= '힣' && (c - '가') % 28 != 0;
        }
    }
}
