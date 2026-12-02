using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Plan C3 / gap audit P2-34 (용어 밑줄·호버), the screen half. A text that went through <see cref="GlossaryMarks.Mark"/> gets
    /// a thin underline under each marked word; with <c>hover</c> on, pointing at a word shows that word's one line in the
    /// bordered card, and a word inside that line (marked the same way) shows its own line in a second card: two levels,
    /// no more. The card stays while the pointer is on it, so the inner words can be reached.
    ///
    /// Where a word sits is read from <see cref="TextGenerator"/> (the generator indexes characters by position in the raw string
    /// and gives each its cursor x and its line), the same layout the Text draws with.
    ///
    /// Tooltips that vanish when the pointer leaves their slot (the item tooltip, the HUD skill card) cannot be pointed at:
    /// they register with <see cref="Tooltip"/>, and holding Alt shows a companion card with the lines of the words they hold
    /// (Path of Exile 2 and Last Epoch's Alt tooltip, in short).
    /// </summary>
    public sealed class GlossaryHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const float Dwell = 0.12f, Grace = 0.25f, CardW = 320f, TextW = 300f;
        static readonly Color MarkLine = new Color(0.81f, 0.9f, 1f, 0.4f);

        /// <summary>One marked word as it sits on screen: its line box (in the text's local space) and where its underline goes.</summary>
        public readonly struct Run
        {
            public readonly string Term;
            public readonly Rect Box;
            public readonly float LineY;
            public Run(string term, Rect box, float lineY) { Term = term; Box = box; LineY = lineY; }
        }

        sealed class Card
        {
            public RectTransform Rect;
            public Text Body;
            public bool Shown;
            public string Term;
        }

        static readonly Card[] Cards = new Card[3]; // 0 the word's card, 1 a word inside it, 2 the Alt companion
        static UiKit _ui;
        static Driver _driver;

        // ---------- attaching ----------

        /// <summary>
        /// Underlines the glossary words in <paramref name="text"/> (set it through <see cref="GlossaryMarks.Mark"/>) and, with
        /// <paramref name="hover"/>, explains them when pointed at (the text then takes pointer events).
        /// </summary>
        public static GlossaryHint Attach(UiKit ui, Text text, bool hover = true)
        {
            if (text == null) return null; // a caller that attaches before the text exists must not take the window down
            Ensure(ui);
            var h = text.GetComponent<GlossaryHint>();
            if (h == null) h = text.gameObject.AddComponent<GlossaryHint>(); // not "??": a Unity object that is missing is not a C# null
            h._text = text;
            h._hover = hover;
            h._level = 0;
            if (hover) text.raycastTarget = true;
            return h;
        }

        static void Ensure(UiKit ui)
        {
            if (Cards[0] != null && Cards[0].Rect != null && _ui == ui) return;
            _ui = ui;
            for (int i = 0; i < Cards.Length; i++) Cards[i] = Build(ui, i);
            var go = new GameObject("Glossary Driver");
            go.transform.SetParent(ui.Root, false);
            _driver = go.AddComponent<Driver>();
            // The word's card carries its own hint: the words inside the line it prints can be pointed at (level 1).
            var inner = Cards[0].Body.gameObject.AddComponent<GlossaryHint>();
            inner._text = Cards[0].Body;
            inner._hover = true;
            inner._level = 1;
            Cards[0].Body.raycastTarget = true;
        }

        static Card Build(UiKit ui, int index)
        {
            var c = new Card();
            c.Rect = UiKit.Rect(ui.Root, "Glossary Hint " + index, 0f, 0f, CardW, 40f);
            c.Rect.anchorMin = c.Rect.anchorMax = Vector2.zero;
            c.Rect.pivot = new Vector2(0f, 1f);
            // Critique 11 P0-3: the item tooltip's own box and frame (with no edge it read as the page's next lines).
            var back = c.Rect.gameObject.AddComponent<Image>();
            back.color = new Color(0.02f, 0.02f, 0.03f, 0.95f);
            back.raycastTarget = index == 0; // only the first card is a place to stand on
            var frame = ui.Sprite(c.Rect, UiFrame.Tooltip, -3f, -3f, CardW + 6f, 46f, sliced: true);
            frame.preserveAspect = false;
            frame.raycastTarget = false;
            var fr = frame.rectTransform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one;
            fr.offsetMin = new Vector2(-3f, -3f); fr.offsetMax = new Vector2(3f, 3f);
            c.Body = UiKit.Label(c.Rect, "", 10f, 8f, TextW, 20f, 12, TextAnchor.UpperLeft, UiKit.Ink);
            c.Body.lineSpacing = 1.15f;
            c.Rect.gameObject.SetActive(false);
            return c;
        }

        // ---------- the underlines and what is under the pointer ----------

        Text _text;
        bool _hover, _in;
        int _level;
        string _seen;
        Vector2 _seenSize;
        float _seenScale;
        TextGenerator _gen;
        readonly List<Run> _runs = new List<Run>();
        readonly List<Image> _lines = new List<Image>();

        /// <summary>The marked words of <paramref name="text"/> where they stand, one run per line a word spans.</summary>
        public static List<Run> Locate(Text text, string marked, TextGenerator gen)
        {
            var runs = new List<Run>();
            var spans = GlossaryMarks.Spans(marked);
            if (spans.Count == 0 || text == null || text.font == null) return runs;
            float ppu = Mathf.Max(1e-4f, text.pixelsPerUnit), ls = Mathf.Max(0.5f, text.lineSpacing);
            gen.Populate(marked, text.GetGenerationSettings(text.rectTransform.rect.size));
            var chars = gen.characters;
            var lines = gen.lines;
            if (lines.Count == 0) return runs;
            foreach (var span in spans)
            {
                int line = -1;
                float x0 = 0f, x1 = 0f;
                for (int i = span.Start; i <= span.End; i++)
                {
                    int li = i < span.End && i < chars.Count ? LineOf(lines, i) : -2;
                    if (li != line)
                    {
                        if (line >= 0)
                        {
                            var l = lines[line];
                            runs.Add(new Run(span.Term, new Rect(x0 / ppu, (l.topY - l.height) / ppu, (x1 - x0) / ppu, l.height / ppu), (l.topY - l.height / ls) / ppu));
                        }
                        line = li;
                        if (li < 0) break;
                        x0 = chars[i].cursorPos.x;
                        x1 = x0;
                    }
                    x1 = Mathf.Max(x1, chars[i].cursorPos.x + chars[i].charWidth);
                }
            }
            return runs;
        }

        static int LineOf(IList<UILineInfo> lines, int charIndex)
        {
            int at = 0;
            for (int k = 0; k < lines.Count; k++) { if (lines[k].startCharIdx <= charIndex) at = k; else break; }
            return at;
        }

        void Update()
        {
            if (_text == null) return;
            bool live = _text.isActiveAndEnabled;
            if (!live) { ShowLines(0); _in = false; _seen = null; return; }
            string now = _text.text;
            var size = _text.rectTransform.rect.size;
            if (now != _seen || size != _seenSize || !Mathf.Approximately(_seenScale, _text.pixelsPerUnit)) Rebuild(now, size);
            if (_in && _hover && _runs.Count > 0) Point();
        }

        void Rebuild(string now, Vector2 size)
        {
            _seen = now;
            _seenSize = size;
            _seenScale = _text.pixelsPerUnit;
            _runs.Clear();
            if (now != null && now.IndexOf("<color=#", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _gen ??= new TextGenerator();
                _runs.AddRange(Locate(_text, now, _gen));
            }
            ShowLines(_runs.Count);
            var rect = _text.rectTransform.rect;
            for (int i = 0; i < _runs.Count; i++)
            {
                var r = _runs[i];
                var img = _lines[i];
                var rt = img.rectTransform;
                // Anchored to the text's top-left corner; the generator's space has its origin at the text's pivot.
                rt.anchoredPosition = new Vector2(r.Box.x - rect.xMin, r.LineY - rect.yMax);
                rt.sizeDelta = new Vector2(Mathf.Max(1f, r.Box.width), 1f);
            }
        }

        /// <summary>Exactly <paramref name="count"/> underline images on: made on demand, the rest off.</summary>
        void ShowLines(int count)
        {
            while (_lines.Count < count)
            {
                var img = UiKit.Fill(_text.transform, "term mark", 0f, 0f, 1f, 1f, MarkLine);
                img.raycastTarget = false;
                _lines.Add(img);
            }
            for (int i = 0; i < _lines.Count; i++) if (_lines[i].gameObject.activeSelf != i < count) _lines[i].gameObject.SetActive(i < count);
        }

        void Point()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_text.rectTransform, mouse.position.ReadValue(), null, out var local);
            foreach (var r in _runs)
            {
                if (!r.Box.Contains(local)) continue;
                var rt = _text.rectTransform;
                var world0 = rt.TransformPoint(new Vector3(r.Box.xMin, r.Box.yMin, 0f));
                var world1 = rt.TransformPoint(new Vector3(r.Box.xMax, r.Box.yMax, 0f));
                _driver.Want(_level, r.Term, world0, world1);
                return;
            }
        }

        /// <summary>
        /// Capture and tests: shows the card of <paramref name="term"/> as if it were pointed at inside <paramref name="text"/>
        /// (a body text takes the first card, the first card's own text the second). False when that text has no such mark.
        /// The card stays until something else is pointed at.
        /// </summary>
        public static bool Preview(Text text, string term)
        {
            var h = text != null ? text.GetComponent<GlossaryHint>() : null;
            if (h == null || _driver == null) return false;
            h.Rebuild(text.text, text.rectTransform.rect.size);
            foreach (var r in h._runs)
            {
                if (r.Term != term) continue;
                var rt = text.rectTransform;
                _driver.ShowNow(h._level, term, rt.TransformPoint(new Vector3(r.Box.xMin, r.Box.yMin, 0f)), rt.TransformPoint(new Vector3(r.Box.xMax, r.Box.yMax, 0f)));
                return true;
            }
            return false;
        }

        /// <summary>The marked words of this text that sit on screen now (tests and capture).</summary>
        public IReadOnlyList<Run> Runs => _runs;

        /// <summary>The card of a level (0 or 1) is showing, and which word it explains (tests and capture).</summary>
        public static string ShownTerm(int level) => Cards[level] != null && Cards[level].Shown ? Cards[level].Term : null;

        /// <summary>Hides the cards <see cref="Preview"/> opened (they stay until something else is pointed at).</summary>
        public static void HidePreview()
        {
            for (int l = 1; l >= 0; l--) Driver.HideLevel(l);
        }

        /// <summary>The text of a card (tests and capture: <see cref="Preview"/> on card 0's body opens the second card).</summary>
        public static Text CardBody(int level) => Cards[level]?.Body;

        public void OnPointerEnter(PointerEventData e) { _in = true; }

        public void OnPointerExit(PointerEventData e) { _in = false; }

        void OnDisable() { _in = false; _seen = null; }

        // ---------- the Alt companion ----------

        static readonly Dictionary<RectTransform, string> Tips = new Dictionary<RectTransform, string>();

        /// <summary>Holding Alt shows the companion card even with no key held (capture and tests).</summary>
        public static bool ForceCompanion;

        /// <summary>
        /// A tooltip box that cannot be pointed at says what it holds: <paramref name="marked"/> is its text after
        /// <see cref="GlossaryMarks.Mark"/>. Alt then lists the words' lines beside it while the box is on screen.
        /// </summary>
        public static void Tooltip(RectTransform box, string marked)
        {
            if (box == null) return;
            if (string.IsNullOrEmpty(marked) || marked.IndexOf("<color=#", System.StringComparison.OrdinalIgnoreCase) < 0) Tips.Remove(box);
            else Tips[box] = marked;
        }

        // ---------- the one driver: dwell, grace, the cards ----------

        sealed class Driver : MonoBehaviour
        {
            readonly string[] _want = new string[2];
            readonly Vector3[] _w0 = new Vector3[2], _w1 = new Vector3[2];
            readonly int[] _wantFrame = { -1, -1 };
            readonly string[] _cur = new string[2];
            readonly float[] _since = new float[2], _seen = new float[2];
            readonly List<RectTransform> _dead = new List<RectTransform>();
            readonly Vector3[] _corners = new Vector3[4];

            public void Want(int level, string term, Vector3 w0, Vector3 w1)
            {
                _want[level] = term; _w0[level] = w0; _w1[level] = w1; _wantFrame[level] = Time.frameCount;
            }

            public void ShowNow(int level, string term, Vector3 w0, Vector3 w1) => Show(level, term, w0, w1);

            void LateUpdate()
            {
                if (Cards[0] == null || Cards[0].Rect == null) return; // statics reset under a live scene (a domain reload in play mode)
                float now = Time.unscaledTime;
                for (int l = 0; l < 2; l++) Tick(l, now);
                Companion();
            }

            void Tick(int l, float now)
            {
                var card = Cards[l];
                if (l == 1 && !Cards[0].Shown) { Hide(1); _cur[1] = null; return; }
                string want = _wantFrame[l] == Time.frameCount ? _want[l] : null;
                if (want != null)
                {
                    if (want != _cur[l]) { _cur[l] = want; _since[l] = now; if (card.Shown && card.Term != want) card.Shown = false; }
                    _seen[l] = now;
                    if (!card.Shown && (now - _since[l] >= Dwell || ShownBefore(l))) Show(l, want, _w0[l], _w1[l]);
                    return;
                }
                if (_cur[l] == null) return;
                bool over = Over(card) || (l == 0 && Over(Cards[1]));
                if (over) _seen[l] = now;
                else if (now - _seen[l] > Grace) { _cur[l] = null; Hide(l); if (l == 0) Hide(1); }
            }

            // Moving from one word to the next while a card is up changes it at once (a tooltip delay is for the first one).
            static bool ShownBefore(int l) => Cards[l].Rect != null && Cards[l].Rect.gameObject.activeSelf;

            static bool Over(Card c)
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                return c.Shown && mouse != null && RectTransformUtility.RectangleContainsScreenPoint(c.Rect, mouse.position.ReadValue(), null);
            }

            void Show(int level, string term, Vector3 w0, Vector3 w1)
            {
                string meaning = GlossaryMarks.Meaning(term);
                if (meaning == null) return;
                var c = Cards[level];
                c.Term = term;
                string head = "<color=" + GlossaryMarks.HeadHex + ">" + term + "</color>  ";
                // One level of nesting: the first card marks its own words, the second does not.
                Fill(c, head + (level == 0 ? GlossaryMarks.Mark(meaning, term) : meaning));
                c.Shown = true;
                c.Rect.gameObject.SetActive(true);
                c.Rect.SetAsLastSibling();
                // The inner word's card goes under the first card as a whole (under the word it would cover the card's next lines).
                if (level == 1) { Cards[0].Rect.GetWorldCorners(_corners); w0 = _corners[0]; w1 = _corners[2]; }
                Place(c, w0, w1, below: true);
            }

            static void Fill(Card c, string text)
            {
                c.Body.text = text;
                c.Body.rectTransform.sizeDelta = new Vector2(TextW, 20f);
                float h = Mathf.Ceil(c.Body.preferredHeight) + 16f;
                c.Body.rectTransform.sizeDelta = new Vector2(TextW, h - 16f);
                c.Rect.sizeDelta = new Vector2(CardW, h);
            }

            public static void HideLevel(int l) => Hide(l);

            static void Hide(int l)
            {
                var c = Cards[l];
                c.Shown = false;
                c.Term = null;
                if (c.Rect != null) c.Rect.gameObject.SetActive(false);
            }

            /// <summary>Under the word (12 px of air, never on the line it explains), or over it when the screen ends below.</summary>
            void Place(Card c, Vector3 w0, Vector3 w1, bool below)
            {
                var root = (RectTransform)c.Rect.parent;
                var r = root.rect;
                Vector2 a = root.InverseTransformPoint(w0), b = root.InverseTransformPoint(w1);
                float left = Mathf.Min(a.x, b.x), bottom = Mathf.Min(a.y, b.y), top = Mathf.Max(a.y, b.y);
                float ch = c.Rect.sizeDelta.y;
                float y = bottom - r.yMin - 6f; // the card's top edge (pivot top-left)
                if (!below || y - ch < 4f) y = Mathf.Min(r.height - 4f, top - r.yMin + 6f + ch);
                float x = Mathf.Clamp(left - r.xMin - 8f, 4f, r.width - CardW - 4f);
                c.Rect.anchoredPosition = new Vector2(Mathf.Round(x), Mathf.Round(y));
            }

            // ---- Alt ----

            void Companion()
            {
                var c = Cards[2];
                var kb = UnityEngine.InputSystem.Keyboard.current;
                bool alt = ForceCompanion || (kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed));
                RectTransform at = null;
                var terms = new List<string>();
                if (alt && Tips.Count > 0)
                {
                    _dead.Clear();
                    foreach (var kv in Tips)
                    {
                        if (kv.Key == null) { _dead.Add(kv.Key); continue; }
                        if (!kv.Key.gameObject.activeInHierarchy) continue;
                        at = kv.Key;
                        foreach (var t in GlossaryMarks.Terms(kv.Value)) if (!terms.Contains(t)) terms.Add(t);
                    }
                    foreach (var d in _dead) Tips.Remove(d);
                }
                if (terms.Count == 0)
                {
                    if (c.Shown) Hide(2);
                    return;
                }
                if (terms.Count > 5) terms.RemoveRange(5, terms.Count - 5);
                var sb = new System.Text.StringBuilder();
                foreach (var t in terms)
                    sb.Append(sb.Length > 0 ? "\n" : "").Append("<color=").Append(GlossaryMarks.HeadHex).Append('>').Append(t).Append("</color>  ")
                      .Append(GlossaryMarks.Mark(GlossaryMarks.Meaning(t), t));
                if (!c.Shown || c.Body.text != sb.ToString())
                {
                    Fill(c, sb.ToString());
                    c.Shown = true;
                    c.Rect.gameObject.SetActive(true);
                    c.Rect.SetAsLastSibling();
                }
                at.GetWorldCorners(_corners);
                Place(c, _corners[0], _corners[2], below: true);
            }
        }
    }
}
