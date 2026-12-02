using Lanternkeeper.Sim;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// Gap audit P0 #2: words the game no longer uses stay out of what the player reads — the ring is "스킬 배치", the
    /// unique colour is gold, the rebirth button is "환생".
    /// </summary>
    public class TermsTests
    {
        static readonly string[] Retired =
        {
            "고리 스킬", "스킬 고리", "잔불 점화", "보라는 고유", "보라색은 고유", "야영지", // 11-25: 야영지 → 마을
            // 11-26 text polish (docs/text/style_guide.md): standard RPG words. Rune grades keep the bracket so the
            // adjectives (가장 단단한 적, 단단한 껍질, 귀중한) stay legal; '잔불 지대' is a sigil name, so 지대 is not listed.
            "평범(", "단단(", "귀한(", "우두머리", "사망 전파", "죽음의 연쇄", "명품화",
            "잿불 피해", "서리 피해", "전격 피해", "부패 피해", "공허 피해",
            "잿불(화염)", "서리(냉기)", "전격(번개)", "부패(독)",
        };

        static void Check(string where, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (var w in Retired) Assert.That(text.Contains(w), Is.False, where + " still says \"" + w + "\": " + text);
        }

        [Test]
        public void Glossary_uses_current_terms()
        {
            foreach (var (term, meaning) in GameText.Glossary) { Check("glossary " + term, term); Check("glossary " + term, meaning); }
        }

        [Test]
        public void Item_powers_and_lore_use_current_terms()
        {
            foreach (var e in ItemData.Essences) Check("essence " + e.Id, e.Text);
            foreach (var u in ItemData.Uniques) { Check("unique " + u.Id, u.Name); Check("unique " + u.Id, u.Flavor); }
        }

        [Test]
        public void Town_lines_and_menu_names_use_current_terms()
        {
            foreach (var l in TownText.Lines) Check("town line " + l.Id, l.Text);
            for (int m = 0; m < SimWorld.MenuCount; m++) { Check("menu " + m, GameText.MenuName((MenuId)m)); Check("menu " + m, GameText.MenuWhat((MenuId)m)); }
        }

        [Test]
        public void Item_lines_sigils_and_runewords_use_current_terms()
        {
            foreach (var a in ItemData.Affixes) Check("affix " + a.Stat, a.Label);
            foreach (Sigil g in System.Enum.GetValues(typeof(Sigil))) Check("sigil " + g, GameText.Sigil(g));
            foreach (var w in Runes.Words) Check("runeword " + w.Id, w.Text);
        }

        [Test]
        public void Stat_descriptions_use_current_terms()
        {
            foreach (Stat s in System.Enum.GetValues(typeof(Stat))) Check("stat " + s, GameText.Stat(s));
        }
    }
}
