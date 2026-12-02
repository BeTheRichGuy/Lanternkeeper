using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// Gap audit P2-34 (C3 용어 밑줄·호버): the marking function (longest match, particles, existing tags, no marks inside names)
    /// and where the marked words land on a Text (the TextGenerator side of the hover).
    /// </summary>
    public class GlossaryMarksTests
    {
        const string M = "<color=#CFE6FF>", E = "</color>";

        [Test]
        public void The_longest_term_wins_and_particles_stay_outside()
        {
            Assert.That(GlossaryMarks.Mark("대공명이 터집니다"), Is.EqualTo(M + "대공명" + E + "이 터집니다"));
            Assert.That(GlossaryMarks.Mark("공명 게이지가 찹니다"), Is.EqualTo(M + "공명 게이지" + E + "가 찹니다"));
            Assert.That(GlossaryMarks.Mark("각인을 남깁니다"), Is.EqualTo(M + "각인" + E + "을 남깁니다"));
            Assert.That(GlossaryMarks.Mark("분신은 숙련으로 늘어납니다"), Is.EqualTo(M + "분신" + E + "은 " + M + "숙련" + E + "으로 늘어납니다"));
            Assert.That(GlossaryMarks.Mark("스킬 배치에서 고릅니다"), Is.EqualTo(M + "스킬 배치" + E + "에서 고릅니다"));
        }

        [Test]
        public void A_term_inside_a_longer_word_is_left_alone()
        {
            Assert.That(GlossaryMarks.Mark("마지막 층"), Is.EqualTo("마지막 층"), "마지막 is not 막");
            Assert.That(GlossaryMarks.Mark("막대 모양"), Is.EqualTo("막대 모양"));
            Assert.That(GlossaryMarks.Mark("공격을 막을 수 있습니다"), Is.EqualTo("공격을 막을 수 있습니다"), "막 as a verb stem");
            Assert.That(GlossaryMarks.Mark("약공명이 납니다"), Is.EqualTo(M + "약공명" + E + "이 납니다"), "약공명 is a term of its own, not 공명 inside a word");
            Assert.That(GlossaryMarks.Mark("막 보스를 잡으면"), Is.EqualTo(M + "막 보스" + E + "를 잡으면"));
            Assert.That(GlossaryMarks.Mark("3막은 끝"), Is.EqualTo("3" + M + "막" + E + "은 끝"));
            Assert.That(GlossaryMarks.Mark("진화한 스킬"), Is.EqualTo(M + "진화" + E + "한 스킬"), "a verb ending is not part of the mark");
        }

        [Test]
        public void Existing_tags_are_kept()
        {
            // A meaningful colour (gold, an element) says something already: the word keeps it.
            Assert.That(GlossaryMarks.Mark("<color=#ffd38a>분신 +1</color>"), Is.EqualTo("<color=#ffd38a>분신 +1</color>"));
            Assert.That(GlossaryMarks.Mark("<color=#FF8A4A>각인</color>"), Is.EqualTo("<color=#FF8A4A>각인</color>"));
            // A plain grey or body-ink span is split round the word and picks up after it.
            Assert.That(GlossaryMarks.Mark("<color=#8a8178>이 분신이 늘어납니다</color>"),
                Is.EqualTo("<color=#8a8178>이 </color>" + M + "분신" + E + "<color=#8a8178>이 늘어납니다</color>"));
            Assert.That(GlossaryMarks.Mark("<color=#E8E0D0>각인</color>"), Is.EqualTo(M + "각인" + E), "no empty span left behind");
            // Bold and other tags pass through, the word inside is marked.
            Assert.That(GlossaryMarks.Mark("<b>숙련</b>이 오릅니다"), Is.EqualTo("<b>" + M + "숙련" + E + "</b>이 오릅니다"));
            // Nested colour spans are not touched.
            string nested = "<color=#8a8178>a <color=#ff0000>b</color> 분신</color>";
            Assert.That(GlossaryMarks.Mark(nested), Is.EqualTo(nested));
        }

        [Test]
        public void Marking_twice_changes_nothing_and_a_skipped_term_stays_plain()
        {
            string once = GlossaryMarks.Mark("공명은 각인을 치면 터집니다");
            Assert.That(GlossaryMarks.Mark(once), Is.EqualTo(once));
            Assert.That(GlossaryMarks.Mark("<color=#cfe6ff>각인</color>이 있는 적"), Is.EqualTo("<color=#cfe6ff>각인</color>이 있는 적"), "a hand-marked word is not marked again");
            Assert.That(GlossaryMarks.Mark("각인을 남깁니다", skip: "각인"), Is.EqualTo("각인을 남깁니다"));
            Assert.That(GlossaryMarks.Mark(null), Is.Null);
            Assert.That(GlossaryMarks.Mark(""), Is.EqualTo(""));
        }

        [Test]
        public void A_glossary_heading_and_the_first_line_of_a_body_text_stay_plain()
        {
            string head = "<color=" + GlossaryMarks.HeadHex + ">각인</color>  적에게 남는 표식";
            Assert.That(GlossaryMarks.Mark(head), Is.EqualTo(head), "the heading is the word itself");
            Assert.That(GlossaryMarks.Mark(head + " 원소"), Does.StartWith(head).And.Contain(M + "원소" + E), "but a word after it is marked");
            Assert.That(GlossaryMarks.MarkBody("각인 [궁극기]\n각인을 남깁니다"), Is.EqualTo("각인 [궁극기]\n" + M + "각인" + E + "을 남깁니다"));
            Assert.That(GlossaryMarks.MarkBody("각인만 있는 한 줄"), Is.EqualTo("각인만 있는 한 줄"), "one line only: it is the name line");
        }

        [Test]
        public void Spans_point_at_the_marked_words()
        {
            string marked = GlossaryMarks.Mark("그 각인을 대공명이 터뜨립니다");
            var spans = GlossaryMarks.Spans(marked);
            Assert.That(spans.Select(s => s.Term), Is.EqualTo(new[] { "각인", "대공명" }));
            foreach (var s in spans) Assert.That(marked.Substring(s.Start, s.End - s.Start), Is.EqualTo(s.Term));
            Assert.That(GlossaryMarks.Terms(marked), Is.EqualTo(new[] { "각인", "대공명" }));
        }

        [Test]
        public void Every_glossary_term_marks_itself_where_it_stands_alone()
        {
            foreach (var (term, meaning) in GameText.Glossary)
            {
                string marked = GlossaryMarks.Mark("그 " + term + " 입니다");
                Assert.That(marked, Does.Contain(M + term + E), term);
                Assert.That(GlossaryMarks.Meaning(term), Is.EqualTo(meaning), term);
            }
        }

        [Test]
        public void A_skill_cards_name_line_is_never_marked_but_its_description_can_be()
        {
            var h = new Hero();
            int described = 0, marked = 0;
            foreach (var list in new[] { SkillBook.Ashknight, SkillBook.Oathknight, SkillBook.Windhunter })
                foreach (var s in list)
                {
                    string card = SkillCard.Build(h, s, title: true);
                    string after = GlossaryMarks.MarkBody(card);
                    int nl = card.IndexOf('\n');
                    Assert.That(after.Substring(0, after.IndexOf('\n')), Is.EqualTo(card.Substring(0, nl)), s.Id + ": the name line is plain");
                    // The same card without its title is the description alone (the ring and tree panels print it so): all of it is open to marks.
                    Assert.That(GlossaryMarks.Mark(SkillCard.Build(h, s, title: false)), Does.Not.Contain("<color=#CFE6FF></color>"));
                    described++;
                    if (after != card) marked++;
                }
            Assert.That(described, Is.GreaterThan(10));
            Assert.That(marked, Is.GreaterThan(described / 2), "most skill descriptions hold at least one glossary word");
        }

        [Test]
        public void The_new_status_terms_are_in_the_glossary()
        {
            foreach (var t in new[] { "위력", "화상", "빙결", "감전" }) Assert.That(GlossaryMarks.Meaning(t), Is.Not.Null.And.Not.Empty, t);
        }

        // ---------- where the words land on a Text ----------

        static Text MakeText(float width, string text)
        {
            var go = new GameObject("probe", typeof(RectTransform), typeof(Canvas));
            var tgo = new GameObject("t", typeof(RectTransform));
            tgo.transform.SetParent(go.transform, false);
            var t = tgo.AddComponent<Text>();
            t.font = UiFont.Body;
            t.fontSize = 12;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.alignment = TextAnchor.UpperLeft;
            var rt = (RectTransform)tgo.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(width, 200f);
            t.text = text;
            return t;
        }

        [Test]
        public void A_marked_word_is_found_at_the_x_it_is_drawn_at()
        {
            var t = MakeText(300f, GlossaryMarks.Mark("가나다 각인을 남깁니다"));
            try
            {
                var runs = GlossaryHint.Locate(t, t.text, new TextGenerator());
                Assert.That(runs.Count, Is.EqualTo(1));
                Assert.That(runs[0].Term, Is.EqualTo("각인"));
                // The same words with no tags: the 각 sits where the plain text puts it.
                var plain = new TextGenerator();
                plain.Populate("가나다 각인을 남깁니다", t.GetGenerationSettings(t.rectTransform.rect.size));
                Assert.That(runs[0].Box.x, Is.EqualTo(plain.characters[4].cursorPos.x).Within(0.01f));
                Assert.That(runs[0].Box.width, Is.GreaterThan(10f).And.LessThan(40f));
                Assert.That(runs[0].Box.height, Is.GreaterThan(8f));
                Assert.That(runs[0].Box.yMax, Is.LessThanOrEqualTo(0.01f), "the first line sits at the top of the rect");
            }
            finally { Object.DestroyImmediate(t.transform.parent.gameObject); }
        }

        [Test]
        public void A_word_that_wraps_gets_a_run_on_each_line_and_a_later_line_sits_lower()
        {
            var t = MakeText(60f, GlossaryMarks.Mark("가나다라마 스킬 배치를 봅니다"));
            try
            {
                var runs = GlossaryHint.Locate(t, t.text, new TextGenerator());
                Assert.That(runs.Count, Is.GreaterThanOrEqualTo(1));
                for (int i = 1; i < runs.Count; i++) Assert.That(runs[i].Box.y, Is.LessThan(runs[i - 1].Box.y), "each later line is lower");
                foreach (var r in runs) Assert.That(r.Term, Is.EqualTo("스킬 배치"));
            }
            finally { Object.DestroyImmediate(t.transform.parent.gameObject); }
        }

        [Test]
        public void A_text_without_marks_has_no_runs()
        {
            var t = MakeText(200f, "각인을 남깁니다");
            try { Assert.That(GlossaryHint.Locate(t, t.text, new TextGenerator()), Is.Empty); }
            finally { Object.DestroyImmediate(t.transform.parent.gameObject); }
        }
    }
}
