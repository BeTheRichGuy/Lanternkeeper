using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-01 다국어 (docs/specs/2026-12-01-localization.md): the game is written in Korean and every shown string is looked up
    /// by its Korean text in the language table (Resources/Locale/&lt;code&gt;.txt, `ko&lt;TAB&gt;translation` lines built by
    /// tools/i18n/build_runtime.py from the Gemini-translated, checked tables). Korean is never looked up.
    /// <see cref="T"/> tries, in order: the whole string, the inside of one colour tag around it, a "{0}" template that
    /// matches it (the filled parts translated too), then line by line and " · " part by part. What has no translation
    /// stays Korean, so a missing line is visible rather than wrong.
    /// </summary>
    public static class Loc
    {
        public const string PrefKey = "ui_lang";

        /// <summary>Codes and names in their own language, in the menu's order. A language is offered once its table exists.</summary>
        public static readonly (string code, string name)[] Languages =
        {
            ("ko", "한국어"), ("en", "English"), ("ru", "Русский"), ("ja", "日本語"), ("de", "Deutsch"), ("fr", "Français"),
            ("es", "Español"), ("pt-BR", "Português (Brasil)"), ("pl", "Polski"), ("tr", "Türkçe"), ("uk", "Українська"),
            ("it", "Italiano"), ("zh-Hans", "简体中文"), ("zh-Hant", "繁體中文"),
        };

        static string _lang;
        static Dictionary<string, string> _map;
        static Dictionary<string, string> _terms = new Dictionary<string, string>(); // the glossary ("@" lines): one rendering per game word
        static List<Template> _templates;
        static readonly Dictionary<string, string> _cache = new Dictionary<string, string>();
        // One colour span around the whole text, with no other colour tag inside (a card of coloured lines is not one span).
        static readonly Regex OuterColor = new Regex("^(<color=[^>]+>)((?:(?!</?color).)*)(</color>)$", RegexOptions.Singleline);
        static readonly Regex Hangul = new Regex("[가-힣]");
        static readonly Regex Hole = new Regex(@"\{(\d+)\}");

        /// <summary>Korean particles the code picks for a name (이/가, 을/를 ...): a filled value that is only one of these is
        /// dropped in other languages, whose grammar the translated template already carries.</summary>
        static readonly HashSet<string> Particles = new HashSet<string>
        {
            "이", "가", "을", "를", "은", "는", "와", "과", "으로", "로", "이나", "나", "이랑", "랑", "아", "야", "이여", "여", "의", "에", "에게", "께", "도", "만",
            "(이)", "(가)", "(을)", "(를)", "(은)", "(는)", "(와)", "(과)", "(으)", "(으)로", "이(가)", "을(를)", "은(는)", "와(과)",
        };

        sealed class Template
        {
            public string Target, Chunk;
            public Regex Pattern;
            public int Holes;
            public bool Multi, Dots, Tags;
        }

        /// <summary>The language this run shows (read once; a change applies on the next start, like the font).</summary>
        public static string Lang
        {
            get
            {
                if (_lang != null) return _lang;
                string pick = null;
                // Build checks: "-lang en" shows that language for this run only (nothing is stored).
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-lang");
                if (at >= 0 && at + 1 < args.Length && Has(args[at + 1])) return _lang = args[at + 1];
                try { pick = PlayerPrefs.GetString(PrefKey, ""); } catch { }
                if (string.IsNullOrEmpty(pick) || !Has(pick)) pick = SystemDefault();
                _lang = pick;
                return _lang;
            }
        }

        public static bool IsKorean => Lang == "ko";

        /// <summary>Scripts the smooth Korean fonts lack (Cyrillic, kana and kanji, Latin Extended-A): the pixel font draws them.</summary>
        public static bool NeedsWideFont => Lang is "ru" or "uk" or "ja" or "pl" or "tr" or "zh-Hans" or "zh-Hant";

        static string SystemDefault()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.Russian: return Pick("ru");
                case SystemLanguage.Japanese: return Pick("ja");
                case SystemLanguage.German: return Pick("de");
                case SystemLanguage.French: return Pick("fr");
                case SystemLanguage.Spanish: return Pick("es");
                case SystemLanguage.Portuguese: return Pick("pt-BR");
                case SystemLanguage.Polish: return Pick("pl");
                case SystemLanguage.Turkish: return Pick("tr");
                case SystemLanguage.Ukrainian: return Pick("uk");
                case SystemLanguage.Italian: return Pick("it");
                case SystemLanguage.ChineseTraditional: return Pick("zh-Hant");
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.Chinese: return Pick("zh-Hans");
                default: return Pick("en");
            }
        }

        static string Pick(string code) => Has(code) ? code : Has("en") ? "en" : "ko";

        /// <summary>Korean, or a language whose table ships in Resources.</summary>
        public static bool Has(string code) => code == "ko" || Resources.Load<TextAsset>("Locale/" + code) != null;

        /// <summary>The languages this build can show, in menu order.</summary>
        public static List<string> Available()
        {
            var list = new List<string>();
            foreach (var (code, _) in Languages) if (Has(code)) list.Add(code);
            return list;
        }

        public static string NameOf(string code)
        {
            foreach (var (c, n) in Languages) if (c == code) return n;
            return code;
        }

        /// <summary>The language the next start shows (설정 → 시스템 → 언어).</summary>
        public static string Next
        {
            get
            {
                string n = null;
                try { n = PlayerPrefs.GetString(PrefKey, ""); } catch { }
                return string.IsNullOrEmpty(n) || !Has(n) ? Lang : n;
            }
        }

        public static void CycleNext()
        {
            var all = Available();
            string to = all[(all.IndexOf(Next) + 1) % all.Count];
            if (!GameBootstrap.NoSaves) { try { PlayerPrefs.SetString(PrefKey, to); } catch { } }
        }

        /// <summary>Tests: show this language from this table.</summary>
        public static void UseForTests(string lang, Dictionary<string, string> table, Dictionary<string, string> terms = null)
        {
            _lang = lang;
            _cache.Clear();
            _templates = null;
            _map = table;
            _terms = terms ?? new Dictionary<string, string>();
        }

        /// <summary>Tests: show this language from its shipped file.</summary>
        public static void UseShippedForTests(string lang)
        {
            _lang = lang;
            _cache.Clear();
            _templates = null;
            _map = null;
            _terms = new Dictionary<string, string>();
            Load();
        }

        static void Load()
        {
            if (_map != null) return;
            _map = new Dictionary<string, string>();
            if (IsKorean) return;
            var asset = Resources.Load<TextAsset>("Locale/" + Lang);
            if (asset == null) return;
            foreach (var line in asset.text.Split('\n'))
            {
                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                string ko = Unescape(line.Substring(0, tab)), tr = Unescape(line.Substring(tab + 1).TrimEnd('\r'));
                if (tr.Length == 0) continue;
                if (ko[0] == '@') _terms[ko.Substring(1)] = tr;
                else _map[ko] = tr;
            }
        }

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    sb.Append(n == 'n' ? '\n' : n == 't' ? '\t' : n == 'r' ? '\r' : n);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static void BuildTemplates()
        {
            if (_templates != null) return;
            _templates = new List<Template>();
            foreach (var kv in _map)
            {
                if (kv.Key.IndexOf('{') < 0) continue;
                var holes = Hole.Matches(kv.Key);
                if (holes.Count == 0) continue;
                // The literal pieces between the holes: the longest is the quick filter before the regex runs.
                var pieces = Hole.Split(kv.Key);
                string chunk = "";
                for (int i = 0; i < pieces.Length; i += 2) if (pieces[i].Length > chunk.Length) chunk = pieces[i];
                if (chunk.Trim().Length == 0) continue; // "{0}{1}" alone would match anything
                // A template with no Korean outside its holes ("{0} · {1}", "({0})") is layout, not a sentence: matching it
                // would cut a card's lines apart at the wrong place (build check 12-01).
                if (!Hangul.IsMatch(Hole.Replace(kv.Key, ""))) continue;
                // Two holes side by side ("막 {0} · {1}{2}") cannot be told apart: the first took one letter, "모래 무덤 동굴"
                // came out "Sa" + "e Tomb Caverns" (English build check 12-01). Left to the other ways.
                if (kv.Key.IndexOf("}{", StringComparison.Ordinal) >= 0) continue;
                int n = 0;
                foreach (Match h in holes) n = Math.Max(n, int.Parse(h.Groups[1].Value) + 1);
                string pattern = "^" + Hole.Replace(Regex.Escape(kv.Key).Replace(@"\{", "{"), m => "(?<a" + m.Groups[1].Value + ">.+?)") + "$";
                try { _templates.Add(new Template { Target = kv.Value, Chunk = chunk, Holes = n, Dots = kv.Key.IndexOf(" · ", StringComparison.Ordinal) >= 0, Tags = kv.Key.IndexOf('<') >= 0, Multi = kv.Key.IndexOf('\n') >= 0, Pattern = new Regex(pattern, RegexOptions.Singleline) }); }
                catch (ArgumentException) { } // left to the exact match
            }
            _templates.Sort((a, b) => b.Chunk.Length.CompareTo(a.Chunk.Length)); // the most specific first
        }

        /// <summary>The shown form of a Korean string (itself in Korean, or when nothing matches).</summary>
        public static string T(string s)
        {
            if (string.IsNullOrEmpty(s) || IsKorean || !Hangul.IsMatch(s)) return s;
            if (_cache.TryGetValue(s, out var hit)) return hit;
            Load();
            string r = Resolve(s, 0);
            if (_cache.Count > 8192) _cache.Clear();
            _cache[s] = r;
            return r;
        }

        /// <summary>A "{0}" template from the code, translated, then filled (string values translated as well).</summary>
        public static string F(string template, params object[] args)
        {
            if (IsKorean) return string.Format(template, args);
            for (int i = 0; i < args.Length; i++)
                if (args[i] is string a) args[i] = Particles.Contains(a) ? "" : T(a);
            Load();
            string t = _map.TryGetValue(template, out var tr) ? tr : template;
            try { return string.Format(t, args); }
            catch (FormatException) { return string.Format(template, args); }
        }

        static string Resolve(string s, int depth)
        {
            if (_map.TryGetValue(s, out var tr)) return tr;
            if (depth > 4 || !Hangul.IsMatch(s)) return s;
            // Spaces around the text are the layout's, not the sentence's.
            string trimmed = s.Trim();
            if (trimmed.Length != s.Length && trimmed.Length > 0)
            {
                string inner = Resolve(trimmed, depth + 1);
                if (inner != trimmed)
                {
                    int lead = s.Length - s.TrimStart().Length;
                    return s.Substring(0, lead) + inner + s.Substring(lead + trimmed.Length);
                }
            }
            string outerHalf = null;
            var m = OuterColor.Match(s);
            if (m.Success)
            {
                string inner = Resolve(m.Groups[2].Value, depth + 1);
                // Half done inside (split at " · "), a template written with its colour may still take the whole line
                // ("<color>도감 메달 · {0} ({1})</color>", English build check 12-01); failing that, the half is kept.
                if (inner != m.Groups[2].Value)
                {
                    if (!Hangul.IsMatch(inner)) return m.Groups[1].Value + inner + m.Groups[3].Value;
                    outerHalf = m.Groups[1].Value + inner + m.Groups[3].Value;
                }
            }
            // A mark in front ("→ 폭풍 갈래 화살", "✓ 일반"): the words after it, the mark kept (English build check 12-01).
            var mark = LeadMark.Match(s);
            if (mark.Success)
            {
                string rest = Resolve(mark.Groups[2].Value, depth + 1);
                if (rest != mark.Groups[2].Value) return mark.Groups[1].Value + rest;
            }
            // A card of several lines meets only templates of several lines; failing those it goes line by line (a one-line
            // template must not swallow a whole card).
            bool multi = s.IndexOf('\n') >= 0;
            BuildTemplates();
            foreach (var t in _templates)
            {
                if (t.Multi != multi) continue;
                if (s.IndexOf(t.Chunk, StringComparison.Ordinal) < 0) continue;
                var tm = t.Pattern.Match(s);
                if (!tm.Success) continue;
                var args = new object[t.Holes];
                bool spans = false;
                for (int i = 0; i < t.Holes; i++)
                {
                    var g = tm.Groups["a" + i];
                    // A fill holding " · " took in the parts around the sentence: "{0} / {1}층" over the whole HUD line read
                    // "Floor Lv 26 …" (English build check 12-01). Left to the " · " split below.
                    // Unless the fill is a whole line of the table ("개방: {0}" with a building's "강화 … · 재굴림 …" line).
                    bool whole = g.Success && _map.ContainsKey(g.Value.Trim());
                    if (!whole && !t.Dots && g.Success && g.Value.IndexOf(" · ", StringComparison.Ordinal) >= 0) { spans = true; break; }
                    // Nor a colour tag a tagless template never had: "분신 {0}" took "2<color> (다른 적에게 2번 더)</color>" (12-01).
                    if (!whole && !t.Tags && g.Success && g.Value.IndexOf('<') >= 0) { spans = true; break; }
                    // A lone 은 here is a word (silver: "─ {0} 등급 ─"), not a particle (English build check 12-01).
                    args[i] = !g.Success ? "" : ResolveArg(g.Value, depth + 1);
                }
                if (spans) continue;
                try { return string.Format(t.Target, args); } catch (FormatException) { }
            }
            if (outerHalf != null) return outerHalf;
            if (multi) return Join(s, "\n", depth);
            if (s.IndexOf(" · ", StringComparison.Ordinal) >= 0) return Join(s, " · ", depth);
            if (s.IndexOf("  ", StringComparison.Ordinal) >= 0) return JoinGaps(s, depth);
            if (s.IndexOf('<') >= 0) return JoinTags(s, depth);
            // Word by word only for a short label: a sentence half in two languages reads worse than one left whole.
            // "모래 늑대 (동)": a name and a word in brackets, each translated on its own (a codex medal toast).
            var pm = Paren.Match(s);
            if (pm.Success)
            {
                string a = Resolve(pm.Groups[1].Value, depth + 1);
                // The brackets may be part of the line in the table: "(다른 적에게 {0}번 더)" (a mastery tooltip, 12-01).
                string pb = Resolve("(" + pm.Groups[2].Value + ")", depth + 1);
                if (!Hangul.IsMatch(a) && !Hangul.IsMatch(pb)) return a + " " + pb;
                string b = Resolve(pm.Groups[2].Value, depth + 1);
                if (!Hangul.IsMatch(a) && !Hangul.IsMatch(b)) return a + " (" + b + ")";
            }
            // A rolled item name ("썩어 내리는 역병 석궁"): an affix and a base, each a whole line of the table.
            string r = WordCount.Matches(s).Count <= 2 ? Words(s) : Halves(s) ?? s;
            if (Hangul.IsMatch(r)) NoteMissing(s); // only what the player still sees in Korean
            return r;
        }

        /// <summary>Two halves split at a space, both found whole (the glossary first): joined in the same order.</summary>
        static string Halves(string s)
        {
            for (int i = s.IndexOf(' '); i > 0; i = s.IndexOf(' ', i + 1))
            {
                string a = s.Substring(0, i), b = s.Substring(i + 1);
                if ((_terms.TryGetValue(a, out var ta) || _map.TryGetValue(a, out ta)) && (_terms.TryGetValue(b, out var tb) || _map.TryGetValue(b, out tb)))
                    return ta + " " + tb;
            }
            return null;
        }

        // ---------- build checks: what the player saw untranslated (tools/i18n/extract.py takes it in) ----------

        static string _missingPath;
        static bool _missingRead;
        static readonly HashSet<string> _missing = new HashSet<string>();
        static readonly Regex Number = new Regex(@"\d+(?:[.,]\d+)*");

        /// <summary>"-locmissing &lt;file&gt;": the smallest pieces left Korean, numbers as {0} {1}, gathered for translation.</summary>
        static void NoteMissing(string piece)
        {
            if (!_missingRead)
            {
                _missingRead = true;
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-locmissing");
                if (at >= 0 && at + 1 < args.Length) _missingPath = args[at + 1];
            }
            if (_missingPath == null) return;
            int n = 0;
            string key = Number.Replace(piece.Trim(), m => "{" + (n++) + "}");
            if (key.Length == 0 || !Hangul.IsMatch(key) || !_missing.Add(key)) return;
            // Written on every new piece (only in a build check): the capture scripts end the game by killing it, and a
            // 3-second throttle lost the last pieces seen (12-01: a skill tree tooltip's line never reached the file).
            try { System.IO.File.WriteAllLines(_missingPath, _missing); } catch { }
        }

        static readonly Regex WordCount = new Regex("[가-힣]+");
        static readonly Regex Paren = new Regex(@"^(.+?) \(([^()]+)\)$");
        static readonly Regex LeadMark = new Regex(@"^([→←✓•★▲▼※►]+\s+)(.*[가-힣].*)$", RegexOptions.Singleline);

        static readonly Regex Gap = new Regex("( {2,})");
        static readonly Regex Tag = new Regex("(<[^>]+>)");

        /// <summary>"&lt;color&gt;숙련 28&lt;/color&gt; 위력 +135%": the text between tags, piece by piece.</summary>
        static string JoinTags(string s, int depth)
        {
            var parts = Tag.Split(s);
            if (parts.Length < 3) return Words(s);
            bool any = false;
            for (int i = 0; i < parts.Length; i += 2)
            {
                if (parts[i].Length == 0) continue;
                string p = Resolve(parts[i], depth + 1);
                if (p != parts[i]) { parts[i] = p; any = true; }
            }
            return any ? string.Join("", parts) : s;
        }
        static readonly Regex Run = new Regex("[가-힣]+(?: [가-힣]+)*");

        /// <summary>"라벨 값  라벨 값": the parts a wide gap keeps apart are translated one by one.</summary>
        static string JoinGaps(string s, int depth)
        {
            var parts = Gap.Split(s);
            bool any = false;
            for (int i = 0; i < parts.Length; i += 2)
            {
                string p = Resolve(parts[i], depth + 1);
                if (p != parts[i]) { parts[i] = p; any = true; }
            }
            return any ? string.Join("", parts) : s;
        }

        /// <summary>The last resort: each run of Korean words found as a game word (the glossary first), then word by word
        /// with its particle taken off. Better a label in the player's words than a Korean one.</summary>
        static string Words(string s) => Run.Replace(s, m =>
        {
            string run = m.Value;
            if (_terms.TryGetValue(run, out var t) || _map.TryGetValue(run, out t)) return t;
            var words = run.Split(' ');
            bool any = false;
            for (int i = 0; i < words.Length; i++)
            {
                string w = Word(words[i]);
                if (w != null) { words[i] = w; any = true; }
            }
            return any ? string.Join(" ", words) : run;
        });

        static string Word(string w)
        {
            if (_terms.TryGetValue(w, out var t) || _map.TryGetValue(w, out t)) return t;
            foreach (var e in Endings)
            {
                if (w.Length <= e.Length || !w.EndsWith(e, StringComparison.Ordinal)) continue;
                string stem = w.Substring(0, w.Length - e.Length);
                if (_terms.TryGetValue(stem, out t) || _map.TryGetValue(stem, out t)) return t;
            }
            return null;
        }

        static readonly string[] Endings = { "으로", "이나", "에게", "이", "가", "을", "를", "은", "는", "와", "과", "로", "의", "에", "도" };

        /// <summary>A filled value: a name the code joined with its particle (Ga(name) → "골렘이") is found without it.</summary>
        static string ResolveArg(string v, int depth)
        {
            if (_terms.TryGetValue(v, out var term)) return term; // a fill is a game word: "자원 {0}" with 열기 is Heat, not Open
            string r = Resolve(v, depth);
            if (r != v) return r;
            foreach (var e in Endings)
            {
                if (v.Length <= e.Length || !v.EndsWith(e, StringComparison.Ordinal)) continue;
                string stem = v.Substring(0, v.Length - e.Length);
                string rs = Resolve(stem, depth);
                if (rs != stem) return rs;
            }
            return r;
        }

        static string Join(string s, string sep, int depth)
        {
            var parts = s.Split(new[] { sep }, StringSplitOptions.None);
            bool any = false;
            for (int i = 0; i < parts.Length; i++)
            {
                string p = Resolve(parts[i], depth + 1);
                if (p != parts[i]) { parts[i] = p; any = true; }
            }
            return any ? string.Join(sep, parts) : s;
        }
    }
}
