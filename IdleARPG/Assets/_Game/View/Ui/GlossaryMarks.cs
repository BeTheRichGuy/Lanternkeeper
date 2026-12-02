using System;
using System.Collections.Generic;
using System.Text;
using Lanternkeeper.Sim;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Plan C3 / gap audit P2-34 (용어 밑줄·호버), the text half: finds the game's coined words (<see cref="GameText.Glossary"/>,
    /// nothing is listed here) in a description and paints them <see cref="Hex"/>. <see cref="GlossaryHint"/> draws the thin
    /// underline under each mark and answers a hover with the word's one line.
    ///
    /// Rules, so a mark never costs a line its meaning:
    ///   - the longest term wins at a spot ("대공명" over "공명", "막 보스" over "막");
    ///   - a term must start a word (never inside "마지막" or "대공명") and may be followed only by a Korean particle or an
    ///     ending ("각인이", "공명을", "진화한"), so the particle stays outside the mark and "막대" is not "막";
    ///   - tags already in the text stay: a term inside a plain (grey or body-ink) colour span is re-coloured and the span
    ///     reopens after it; inside a meaningful colour (an element, gold, red, green) it is left alone; inside nested
    ///     spans it is left alone; an already marked term is not marked twice;
    ///   - a name or title is never passed through here (the caller marks descriptions only).
    /// </summary>
    public static class GlossaryMarks
    {
        /// <summary>The colour of a marked term; the same blue-white the glossary card prints its heading in.</summary>
        public const string Hex = "#CFE6FF";

        /// <summary>
        /// The heading of a glossary line (the word it explains), one shade off <see cref="Hex"/> so that it is not itself taken
        /// for a mark: a card or a page never underlines the word it is about.
        /// </summary>
        public const string HeadHex = "#D0E6FF";

        const string OpenTag = "<color=" + Hex + ">", CloseTag = "</color>";

        /// <summary>
        /// <see cref="Mark"/> for a text whose first line is a name with its chips (a skill card's "쇠사슬 끌기 [공허] [궁극기] [끌기]"):
        /// that line stays as it is, the description under it is marked.
        /// </summary>
        public static string MarkBody(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            int nl = text.IndexOf('\n');
            return nl < 0 ? text : text.Substring(0, nl + 1) + Mark(text.Substring(nl + 1));
        }

        /// <summary>One marked term in a marked string: its characters are [Start, End) of that string.</summary>
        public readonly struct Span
        {
            public readonly int Start, End;
            public readonly string Term;
            public Span(int start, int end, string term) { Start = start; End = end; Term = term; }
        }

        // Longest first, built once from the glossary (the array is readonly, so the sorted copy never goes stale).
        static (string term, string meaning)[] _sorted;

        static (string term, string meaning)[] Sorted
        {
            get
            {
                if (_sorted != null) return _sorted;
                var list = new List<(string term, string meaning)>(GameText.Glossary);
                list.Sort((a, b) => b.term.Length.CompareTo(a.term.Length));
                return _sorted = list.ToArray();
            }
        }

        /// <summary>The glossary line for <paramref name="term"/>, or null when it is not a term.</summary>
        public static string Meaning(string term)
        {
            if (term == null) return null;
            foreach (var (t, m) in GameText.Glossary) if (t == term) return m;
            return null;
        }

        // What may follow a term inside the same word: case particles, their usual pairs and the verb endings after 진화·중첩…
        // Longest first. A term followed by Hangul that is none of these is part of a longer word and stays unmarked.
        static readonly string[] Endings =
        {
            "에서는", "에게는", "으로는", "으로도", "까지는", "부터는", "이라는", "이라고", "입니다", "합니다", "됩니다", "에게서",
            "에서", "에는", "에도", "에게", "으로", "로는", "로도", "까지", "부터", "처럼", "보다", "마다", "이나", "이며", "이고", "이다",
            "이라", "이란", "이면", "한테", "만은", "와는", "과는", "와의", "과의", "하는", "하면", "하고", "하며", "해서", "되는", "되면",
            "들은", "들이", "들을", "들의", "이", "가", "은", "는", "을", "를", "의", "에", "로", "와", "과", "도", "만", "나", "란", "인", "일",
            "들", "별", "하", "한", "해", "할", "합", "되", "된", "돼", "될",
        };

        // A term that is also an ordinary word stem ("막" is 막다's stem: "막을 수 있다"): only the plainest particles count.
        static readonly string[] AmbiguousStems = { "막" };
        static readonly string[] StemEndings = { "마다", "에서", "에는", "은", "는", "의" };

        static bool IsHangul(char c) => c >= '가' && c <= '힣';
        static bool IsLatin(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        /// <summary>The end of the tag that starts at <paramref name="i"/> (index of its '>'), or -1 when '&lt;' there is only text.</summary>
        static int TagEnd(string s, int i)
        {
            if (i + 2 >= s.Length || s[i] != '<') return -1;
            char n = s[i + 1];
            if (!(IsLatin(n) || n == '/')) return -1;
            int e = s.IndexOf('>', i + 1);
            return e < 0 || e - i > 48 ? -1 : e;
        }

        /// <summary>A grey or body-ink colour (little saturation): a mark may take a word out of it. A coloured word says something already.</summary>
        static bool Plain(string colorTag)
        {
            int h = colorTag.IndexOf('#');
            if (h < 0 || colorTag.Length < h + 7) return false;
            int r = Convert.ToInt32(colorTag.Substring(h + 1, 2), 16), g = Convert.ToInt32(colorTag.Substring(h + 3, 2), 16), b = Convert.ToInt32(colorTag.Substring(h + 5, 2), 16);
            int hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b));
            return hi > 0 && (hi - lo) / (float)hi < 0.2f;
        }

        /// <summary>
        /// <paramref name="text"/> with every glossary term in a plain spot wrapped in the mark colour. <paramref name="skip"/> is a
        /// term to leave alone (a card does not mark the word it is explaining). A null or term-free text comes back as it was.
        /// </summary>
        public static string Mark(string text, string skip = null)
        {
            // 12-01 다국어: the marks are cut into the Korean words; another language takes the plain text, which the label
            // then translates whole (the term cards stay Korean-only for now).
            if (string.IsNullOrEmpty(text) || !Loc.IsKorean) return text;
            // Panels set their text every frame; the same line gets the same answer without another scan.
            if (skip == null && Cache.TryGetValue(text, out var hit)) return hit;
            string made = Scan(text, skip);
            if (skip == null)
            {
                if (Cache.Count >= 600) Cache.Clear();
                Cache[text] = made;
            }
            return made;
        }

        static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();

        static string Scan(string text, string skip)
        {
            StringBuilder sb = null;
            int copied = 0;                                  // text[0..copied) is already in sb
            string openColor = null;                         // the single colour tag we are inside, or null
            int depth = 0;                                   // colour spans open
            bool inMark = false;                             // inside one of our own marks (or someone else's #CFE6FF)
            var terms = Sorted;
            for (int i = 0; i < text.Length;)
            {
                char c = text[i];
                if (c == '<')
                {
                    int e = TagEnd(text, i);
                    if (e > 0)
                    {
                        string tag = text.Substring(i, e - i + 1);
                        if (tag.StartsWith("<color", StringComparison.OrdinalIgnoreCase))
                        {
                            depth++;
                            openColor = depth == 1 ? tag : null;
                            inMark = depth == 1 && (tag.IndexOf(Hex, StringComparison.OrdinalIgnoreCase) >= 0 || tag.IndexOf(HeadHex, StringComparison.OrdinalIgnoreCase) >= 0);
                        }
                        else if (tag.StartsWith("</color", StringComparison.OrdinalIgnoreCase))
                        {
                            depth = Math.Max(0, depth - 1);
                            if (depth == 0) { openColor = null; inMark = false; }
                        }
                        i = e + 1;
                        continue;
                    }
                }
                bool allowed = !inMark && (depth == 0 || (depth == 1 && openColor != null && Plain(openColor)));
                int len = allowed ? MatchAt(text, i, terms, skip) : 0;
                if (len == 0) { i++; continue; }
                sb ??= new StringBuilder(text.Length + 40);
                sb.Append(text, copied, i - copied);
                // Leave the plain span for the mark and come back: no empty span when the word opens or closes it.
                if (depth == 1)
                {
                    if (EndsWith(sb, openColor)) sb.Length -= openColor.Length; else sb.Append(CloseTag);
                }
                sb.Append(OpenTag).Append(text, i, len).Append(CloseTag);
                i += len;
                if (depth == 1)
                {
                    if (string.CompareOrdinal(text, i, CloseTag, 0, CloseTag.Length) == 0)
                    {
                        i += CloseTag.Length; // the word was the span's last: its own closing tag is the one we already wrote
                        depth = 0; openColor = null;
                    }
                    else sb.Append(openColor);
                }
                copied = i;
            }
            if (sb == null) return text;
            sb.Append(text, copied, text.Length - copied);
            return sb.ToString();
        }

        static bool EndsWith(StringBuilder sb, string tail)
        {
            if (sb.Length < tail.Length) return false;
            for (int k = 0; k < tail.Length; k++) if (sb[sb.Length - tail.Length + k] != tail[k]) return false;
            return true;
        }

        /// <summary>The length of the term that starts at <paramref name="i"/> and stands as a word there, or 0.</summary>
        static int MatchAt(string s, int i, (string term, string meaning)[] terms, string skip)
        {
            // The word must begin here: nothing Hangul or Latin right before (digits are fine: "3막").
            for (int p = i - 1; p >= 0; p--)
            {
                char b = s[p];
                if (b == '>') { int open = s.LastIndexOf('<', p); if (open >= 0 && TagEnd(s, open) == p) { p = open; continue; } }
                if (IsHangul(b) || IsLatin(b)) return 0;
                break;
            }
            foreach (var (term, _) in terms)
            {
                if (term.Length > s.Length - i || string.CompareOrdinal(s, i, term, 0, term.Length) != 0) continue;
                if (term == skip) continue;
                if (EndsWell(s, i + term.Length, Array.IndexOf(AmbiguousStems, term) >= 0)) return term.Length;
            }
            return 0;
        }

        /// <summary>True when what follows (past any tags) is not Hangul, or is a particle or ending and then not Hangul.</summary>
        static bool EndsWell(string s, int at, bool stem)
        {
            int j = at;
            while (j < s.Length && s[j] == '<') { int e = TagEnd(s, j); if (e < 0) break; j = e + 1; }
            if (j >= s.Length || !IsHangul(s[j])) return true;
            foreach (var end in stem ? StemEndings : Endings)
            {
                if (j + end.Length > s.Length || string.CompareOrdinal(s, j, end, 0, end.Length) != 0) continue;
                int k = j + end.Length;
                if (k >= s.Length || !IsHangul(s[k])) return true;
            }
            return false;
        }

        /// <summary>The marked terms of a string <see cref="Mark"/> (or a caller with the same tag) produced, in reading order.</summary>
        public static List<Span> Spans(string marked)
        {
            var list = new List<Span>();
            if (string.IsNullOrEmpty(marked)) return list;
            int from = 0;
            while (true)
            {
                int o = marked.IndexOf(OpenTag, from, StringComparison.OrdinalIgnoreCase);
                if (o < 0) break;
                int start = o + OpenTag.Length;
                int c = marked.IndexOf(CloseTag, start, StringComparison.Ordinal);
                if (c < 0) break;
                string term = marked.Substring(start, c - start);
                if (Meaning(term) != null) list.Add(new Span(start, c, term));
                from = c + CloseTag.Length;
            }
            return list;
        }

        /// <summary>The distinct terms marked in <paramref name="marked"/>, in reading order.</summary>
        public static List<string> Terms(string marked)
        {
            var seen = new List<string>();
            foreach (var s in Spans(marked)) if (!seen.Contains(s.Term)) seen.Add(s.Term);
            return seen;
        }
    }
}
