using System.Collections.Generic;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>12-01 다국어: how a shown Korean string finds its translation (Loc.T) and how a template is filled (Loc.F).</summary>
    public class LocTests
    {
        static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            { "가방", "Bag" },
            { "전설", "Legendary" },
            { "치명타 피해 +{0}%", "Critical Damage +{0}%" },
            { "새 스킬: {0}", "New skill: {0}" },
            { "서리 낙인", "Frost Brand" },
            { "레벨 {0} 달성", "Level {0} reached" },
            { "이어하기", "Continue" },
        };

        [SetUp] public void English() => Loc.UseForTests("en", new Dictionary<string, string>(Table));
        [TearDown] public void Korean() => Loc.UseForTests("ko", null);

        [Test]
        public void A_whole_string_is_looked_up()
        {
            Assert.That(Loc.T("가방"), Is.EqualTo("Bag"));
            Assert.That(Loc.T("없는 문장"), Is.EqualTo("없는 문장"), "a missing line stays Korean");
            Assert.That(Loc.T("Lv 26"), Is.EqualTo("Lv 26"), "no Hangul: untouched");
        }

        [Test]
        public void A_template_matches_and_its_filled_part_is_translated()
        {
            Assert.That(Loc.T("치명타 피해 +25%"), Is.EqualTo("Critical Damage +25%"));
            Assert.That(Loc.T("새 스킬: 서리 낙인"), Is.EqualTo("New skill: Frost Brand"));
            Loc.UseForTests("en", new Dictionary<string, string>(Table) { { "{0} 쓰러졌다", "{0} fell" }, { "모래 늑대", "Sand Wolf" } });
            Assert.That(Loc.T("모래 늑대가 쓰러졌다"), Is.EqualTo("Sand Wolf fell"), "a name with its particle (Ga(name)) is found without it");
        }

        [Test]
        public void Colour_tags_spaces_lines_and_dots_are_kept()
        {
            Assert.That(Loc.T("<color=#ffcf5a>전설</color>"), Is.EqualTo("<color=#ffcf5a>Legendary</color>"));
            Assert.That(Loc.T("  이어하기"), Is.EqualTo("  Continue"));
            Assert.That(Loc.T("가방\n레벨 15 달성"), Is.EqualTo("Bag\nLevel 15 reached"));
            Assert.That(Loc.T("전설 · 가방"), Is.EqualTo("Legendary · Bag"));
        }

        [Test]
        public void Wide_gaps_and_leftover_words_use_the_glossary()
        {
            var terms = new Dictionary<string, string> { { "열기", "Heat" }, { "분신", "Clone" }, { "막", "Act" } };
            Loc.UseForTests("en", new Dictionary<string, string>(Table) { { "열기", "Open" }, { "자원 {0}", "Resource {0}" } }, terms);
            Assert.That(Loc.T("가방  전설"), Is.EqualTo("Bag  Legendary"), "parts a wide gap keeps apart");
            Assert.That(Loc.T("자원 열기"), Is.EqualTo("Resource Heat"), "a fill is the game word, not the button");
            Assert.That(Loc.T("분신 2"), Is.EqualTo("Clone 2"), "leftover Korean words from the glossary");
            Assert.That(Loc.T("막 III"), Is.EqualTo("Act III"));
            Assert.That(Loc.T("열기"), Is.EqualTo("Open"), "a whole string keeps its own translation");
            Assert.That(Loc.T("<color=#ffd38a>분신 2</color> 전설"), Is.EqualTo("<color=#ffd38a>Clone 2</color> Legendary"), "text between tags, piece by piece");
        }

        [Test]
        public void A_card_of_lines_is_not_cut_by_a_layout_template()
        {
            // Build check 12-01: "{0} · {1}" matched a whole skill card and its description came out half Korean.
            const string desc = "공격력의 120% 화살이 적중한 위치에서 근처 적 3명에게 갈라집니다.";
            var table = new Dictionary<string, string>(Table)
            {
                { "{0} · {1}", "{0} · {1}" }, { desc, "Fires an arrow that splits to 3 nearby enemies." }, { "{0}번 칸", "Slot {0}" },
            };
            Loc.UseForTests("en", table, new Dictionary<string, string> { { "적", "Enemies" }, { "공격력", "Attack Power" } });
            string card = Loc.T("1번 칸 · 갈래 화살\n" + desc + "\n전설 · 가방");
            Assert.That(card, Does.Contain("Fires an arrow that splits to 3 nearby enemies."));
            Assert.That(card, Does.Contain("Legendary · Bag"));
            Assert.That(Loc.T("근처 적에게 화살이 갈라지는 아주 긴 문장입니다"), Does.Not.Contain("Enemies"), "a long sentence is not mixed word by word");
        }

        [Test]
        public void The_shipped_english_table_translates_a_real_skill_card()
        {
            Loc.UseShippedForTests("en");
            string desc = GameText.Skill("chain_arrow");
            string card = "<color=#ffd38a>갈래 화살</color>  <color=#8a8178>[번개]</color>\n<color=#d8d0c0>" + desc + "</color>\n<color=#8a8178>공격력의 120% (지금 약 153) · 재사용 2초 · 범위 5.5칸</color>";
            string shown = Loc.T(card);
            Assert.That(shown, Does.Not.Contain(desc), shown);
            // The skill loadout's compact card starts with the description line (build check 12-01).
            string compact = "<color=#d8d0c0>" + desc + "</color>\n<color=#8a8178>공격력의 120% (지금 약 153) · 재사용 2초</color>";
            Assert.That(Loc.T(compact), Does.Not.Contain(desc), Loc.T(compact));
            // The mastery line of the full card (SkillCard): its bracket stayed Korean in the English build (12-01).
            string mastery = card + "\n<color=#cfe6ff>숙련 28</color>  위력 +135% · 범위 +41% · 분신 2<color=#8a8178> (다른 적에게 2번 더)</color>";
            Assert.That(Loc.T(mastery), Does.Not.Contain("다른 적에게"), Loc.T(mastery));
        }

        [Test]
        public void A_new_string_costs_little_with_the_shipped_table()
        {
            // The HUD and notices set new strings while hunting: each first sight walks the templates (cached after).
            Loc.UseShippedForTests("en");
            Loc.T("가방"); // load
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 500; i++)
            {
                Loc.T($"공격력의 {100 + i}% (지금 약 {i * 3}) · 재사용 {i % 9}초");
                Loc.T($"<color=#ffcf5a>Lv {i}</color>  처치 {i * 7}");
            }
            double perString = watch.Elapsed.TotalMilliseconds / 1000.0;
            TestContext.WriteLine($"Loc.T first sight: {perString:0.000} ms per string");
            Assert.That(perString, Is.LessThan(0.5), "a frame can afford a few new strings");
        }

        [Test]
        public void A_rolled_item_name_joins_its_affix_and_base()
        {
            // English build check 12-01: three-word names stayed Korean (word by word stops at two words).
            Loc.UseForTests("en", new Dictionary<string, string>(Table) { { "썩어 내리는", "Festering" }, { "역병 석궁", "Plague Crossbow" } });
            Assert.That(Loc.T("썩어 내리는 역병 석궁"), Is.EqualTo("Festering Plague Crossbow"));
            Assert.That(Loc.T("썩어 내리는 이상한 낡은 석궁"), Is.EqualTo("썩어 내리는 이상한 낡은 석궁"), "a half not in the table: left whole");
        }

        [Test]
        public void A_word_fill_is_not_taken_for_a_particle_and_a_fill_does_not_span_dots()
        {
            // English build check 12-01: the silver augment card read "Rarity"; the HUD line read "Floor Lv 26 …".
            Loc.UseForTests("en", new Dictionary<string, string>(Table) { { "─ {0} 등급 ─", "─ {0} Rarity ─" }, { "{0} / {1}층", "Floor {0} / {1}" } },
                new Dictionary<string, string> { { "은", "Silver" } });
            Assert.That(Loc.T("─ 은 등급 ─"), Is.EqualTo("─ Silver Rarity ─"));
            Assert.That(Loc.T("전설 · 4 / 13층"), Is.EqualTo("Legendary · Floor 4 / 13"));
            Loc.UseForTests("en", new Dictionary<string, string>(Table) { { "개방: {0}", "Unlocks: {0}" }, { "전설 · 가방", "Legendary and Bag" } });
            Assert.That(Loc.T("개방: 전설 · 가방"), Is.EqualTo("Unlocks: Legendary and Bag"), "a fill that is a whole line keeps its dots");
            Loc.UseForTests("en", new Dictionary<string, string>(Table) { { "<color=#e8d8a8>도감 메달 · {0} ({1})</color>", "<color=#e8d8a8>Codex Medal · {0} ({1})</color>" }, { "동", "Bronze" }, { "모래 늑대", "Sand Wolf" } });
            Assert.That(Loc.T("<color=#e8d8a8>도감 메달 · 모래 늑대 (동)</color>"), Is.EqualTo("<color=#e8d8a8>Codex Medal · Sand Wolf (Bronze)</color>"), "a template written with its colour");
            Assert.That(Loc.T("모래 늑대 (동)"), Is.EqualTo("Sand Wolf (Bronze)"), "a name and a word in brackets");
            Loc.UseForTests("en", new Dictionary<string, string>(Table) { { "분신 {0}", "Clone {0}" }, { "(다른 적에게 {0}번 더)", "({0} more to other foes)" } });
            Assert.That(Loc.T("분신 2 (다른 적에게 2번 더)"), Is.EqualTo("Clone 2 (2 more to other foes)"), "brackets kept with the line in the table");
            Loc.UseForTests("en", new Dictionary<string, string>(Table) { { "<color=#e8d8a8>도감 메달 · {0} ({1})</color>", "<color=#e8d8a8>Codex Medal · {0} ({1})</color>" }, { "동", "Bronze" }, { "모래 늑대", "Sand Wolf" } });
            Assert.That(Loc.T("<color=#ffcf5a>→ 모래 늑대</color>"), Is.EqualTo("<color=#ffcf5a>→ Sand Wolf</color>"), "a mark in front is kept");
            Loc.UseForTests("en", new Dictionary<string, string>(Table) { { "막 {0} · {1}{2}", "Act {0} · {1}{2}" }, { "막 {0} · {1}", "Act {0} · {1}" }, { "모래 무덤 동굴", "Sand Tomb Caverns" } });
            Assert.That(Loc.T("막 I · 모래 무덤 동굴"), Is.EqualTo("Act I · Sand Tomb Caverns"), "holes side by side are not cut one letter in");
        }

        [Test]
        public void F_translates_the_template_and_string_values()
        {
            Assert.That(Loc.F("새 스킬: {0}", "서리 낙인"), Is.EqualTo("New skill: Frost Brand"));
            Loc.UseForTests("ko", null);
            Assert.That(Loc.F("새 스킬: {0}", "서리 낙인"), Is.EqualTo("새 스킬: 서리 낙인"), "Korean: formatted as written");
        }
    }
}
