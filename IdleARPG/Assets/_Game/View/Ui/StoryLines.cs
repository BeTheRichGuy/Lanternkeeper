using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-01 (docs/specs/2026-12-01-full-journey.md §4·§5): the few words that open and close the story — no cutscene, no
    /// voices (GDD §26.6), only lines in the dark. The first launch opens with <see cref="Opening"/>; the act VI boss's first
    /// fall and the nightmare's last tier close with their own. Written in the style guide's plain dark prose.
    /// </summary>
    public static class StoryText
    {
        public static readonly string[] Opening =
        {
            "별이 하나씩 꺼져 땅으로 떨어졌다.",
            "별의 재는 안개가 되었고, 안개를 마신 이들은 제 이름부터 잊었다.",
            "마지막 불씨를 등불에 받은 이가 심연으로 내려갔다.",
            "그의 이름은, 그 자신도 기억하지 못한다.",
        };

        public const string ActEndTitle = "꺼진 하늘";

        public static readonly string[] ActEnd =
        {
            "꺼진 별의 사도가 쓰러지자, 심연 밑바닥에 다시 정적이 내렸다.",
            "별이 떨어지던 밤을 기다리던 이들은 이제 아무것도 기다리지 않는다.",
            "등불은 그들의 마지막 기억을 받아 조금 더 밝게 탔다.",
            "그러나 흩어진 조각들은 아직 서로를 알아보지 못한다.",
        };

        public const string ActEndFoot = "이야기는 여기서 한 매듭을 짓습니다. 사냥은 같은 길을 더 깊은 어둠으로 다시 걷습니다.";

        public const string LastTitle = "등불을 삼킨 자";

        public static readonly string[] Last =
        {
            "불씨를 삼켜 꺼진 별이 되려던 자가 무릎을 꿇었다.",
            "그는 조각나기 전의 등불지기였다. 분노도, 맹세도, 두려움도, 죄책감도 아직 하나였던 사람.",
            "네 조각은 처음으로 같은 얼굴을 보았다. 그리고 등불이 다시 그들을 떼어 놓았다.",
            "기억은 타야 빛이 된다. 등불은 오늘도 무언가를 잊으며 길을 밝힌다.",
        };
    }

    /// <summary>
    /// The lines on a dark veil, one after another (each fades in over about a second, the next after <see cref="Beat"/>).
    /// A click or a key shows the next line at once; after the last, the buttons appear, or with none a press (or a few
    /// seconds) ends it. The game holds the world while it is up.
    /// </summary>
    public sealed class StoryLines
    {
        const float ColW = 760f, Beat = 3.2f, Fade = 1.1f, LineH = 30f;
        readonly UiKit _ui;
        readonly RectTransform _veil, _col;
        readonly Image _veilImage;
        readonly System.Collections.Generic.List<GameObject> _bits = new System.Collections.Generic.List<GameObject>();
        Text[] _lines = Array.Empty<Text>();
        Text _title, _foot;
        RectTransform _buttons;
        float _t, _shownAt;
        int _shown;
        Action _onDone;
        public bool Visible { get; private set; }

        public StoryLines(UiKit ui)
        {
            _ui = ui;
            _veil = UiKit.Rect(ui.Root, "Story Lines", 0f, 0f, 0f, 0f);
            _veil.anchorMin = Vector2.zero; _veil.anchorMax = Vector2.one;
            _veil.offsetMin = _veil.offsetMax = Vector2.zero;
            _veilImage = _veil.gameObject.AddComponent<Image>();
            _veilImage.color = Color.black;
            _col = UiKit.Centered(_veil, "story column", ColW, 360f);
            _veil.gameObject.SetActive(false);
        }

        /// <param name="title">A gold heading over the lines, or null.</param>
        /// <param name="foot">A dim line under them once all are shown, or null.</param>
        /// <param name="buttons">Shown after the last line; each closes the lines and then does its part. None: a press ends it.</param>
        /// <param name="onDone">Runs when lines without buttons close (a button runs only its own action).</param>
        public void Play(string title, string[] lines, string foot, (string label, Action act)[] buttons, Action onDone)
        {
            foreach (var g in _bits) UnityEngine.Object.Destroy(g);
            _bits.Clear();
            _onDone = onDone;
            float y = 0f;
            _title = null;
            if (title != null)
            {
                _title = UiKit.Label(_col, title, 0f, y, ColW, 40f, 26, TextAnchor.UpperCenter, UiKit.Gold, title: true);
                _bits.Add(_title.gameObject);
                y += 58f;
            }
            _lines = new Text[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                _lines[i] = UiKit.Label(_col, lines[i], 0f, y, ColW, LineH, 15, TextAnchor.UpperCenter, UiKit.Ink, title: true);
                _bits.Add(_lines[i].gameObject);
                y += LineH + (lines[i].Length > 40 ? 10f : 4f);
            }
            _foot = null;
            if (foot != null)
            {
                _foot = UiKit.Label(_col, foot, 0f, y + 18f, ColW, 20f, 12, TextAnchor.UpperCenter, UiKit.Dim);
                _bits.Add(_foot.gameObject);
                y += 40f;
            }
            _buttons = null;
            if (buttons != null && buttons.Length > 0)
            {
                const float bw = 180f, gap = 16f;
                float total = buttons.Length * bw + (buttons.Length - 1) * gap;
                _buttons = UiKit.Rect(_col, "story buttons", (ColW - total) / 2f, y + 24f, total, 36f);
                _bits.Add(_buttons.gameObject);
                for (int i = 0; i < buttons.Length; i++)
                {
                    var (label, act) = buttons[i];
                    _ui.Button(_buttons, label, i * (bw + gap), 0f, bw, 36f, () => { Close(false); act?.Invoke(); });
                }
                y += 64f;
            }
            // Centre the block on the screen whatever its height.
            _col.sizeDelta = new Vector2(ColW, y);
            _t = 0f;
            _shown = 0;
            _shownAt = 0f;
            Visible = true;
            _veil.gameObject.SetActive(true);
            _veil.SetAsLastSibling();
            Paint();
        }

        /// <summary>Each frame (unscaled time). <paramref name="advance"/>: a click or key this frame.</summary>
        public void Update(float dt, bool advance)
        {
            if (!Visible) return;
            _t += dt;
            int due = Mathf.Min(_lines.Length, 1 + Mathf.FloorToInt(_t / Beat));
            if (advance)
            {
                if (_shown < _lines.Length) { due = _shown + 1; _t = (due - 1) * Beat; }
                else if (_buttons == null && _t - _shownAt > 0.4f) { Close(true); return; }
            }
            if (due > _shown) { _shown = due; if (_shown == _lines.Length) _shownAt = _t; }
            // With no button the last line stands a while, then the lines go by themselves.
            if (_buttons == null && _shown == _lines.Length && _t - _shownAt > Beat + 2.5f) { Close(true); return; }
            Paint();
        }

        void Paint()
        {
            float a0 = Mathf.Clamp01(_t / Fade);
            if (_title != null) _title.color = WithA(UiKit.Gold, a0);
            for (int i = 0; i < _lines.Length; i++)
            {
                float a = i < _shown ? Mathf.Clamp01((_t - i * Beat) / Fade) : 0f;
                if (i < _shown - 1) a = Mathf.Max(a, 1f); // a skipped line is simply there
                _lines[i].color = WithA(UiKit.Ink, a * (i < _shown - 1 ? 0.75f : 1f)); // the older lines settle a little
            }
            bool all = _shown == _lines.Length;
            float af = all ? Mathf.Clamp01((_t - _shownAt) / Fade) : 0f;
            if (_foot != null) _foot.color = WithA(UiKit.Dim, af);
            if (_buttons != null) _buttons.gameObject.SetActive(all && af > 0.5f);
        }

        static Color WithA(Color c, float a) { c.a = a; return c; }

        /// <summary>Esc: away at once, as the last button would leave it (an ending's 계속 사냥; nothing else runs).</summary>
        public void Dismiss() { if (Visible) Close(_buttons == null); }

        void Close(bool runDone)
        {
            Visible = false;
            _veil.gameObject.SetActive(false);
            var done = _onDone;
            _onDone = null;
            if (runDone) done?.Invoke();
        }
    }
}
