using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// G 알림 기록 (was 사냥 일지): the last notices (jackpots, evolutions, copies, wick, achievements, act bosses) with how long ago they
    /// came — for someone who left the hunt running and looks back now. Banded rows on the GUI canvas, newest first.
    /// Four kind filters (UX plan E5; critique 5: 19 of 20 lines were salvage): 성장 · 장비 · 도감 · 분해, each toggled on or off; 성장 + 장비 at first.
    /// </summary>
    public sealed class JournalPanel
    {
        const float W = UiKit.MediumW, H = UiKit.WindowH, RowH = 20f, Top = 80f;
        const int Rows = 19;
        readonly RectTransform _win;
        readonly Text _count;
        readonly Text[] _ago = new Text[Rows], _line = new Text[Rows];
        // 12-02: a short tick in the kind's colour at each row's head, so 성장 · 장비 · 도감 · 분해 part at a glance.
        readonly Image[] _tick = new Image[Rows];
        static readonly Color[] KindColor =
        {
            UiKit.Gold, new Color(1f, 0.6f, 0.3f), new Color(0.55f, 0.85f, 0.62f), new Color(0.55f, 0.52f, 0.48f),
        };
        readonly GameObject _empty;
        readonly Text _emptyLine;
        // UX plan E5: kinds to show, toggled one by one; the first look is 성장 + 장비.
        static readonly string[] Kinds = { ToastView.KindGrowth, ToastView.KindGear, ToastView.KindCodex, ToastView.KindSalvage };
        readonly Text[] _tabText = new Text[4];
        readonly Image[] _tabBar = new Image[4];
        readonly bool[] _on = { true, true, false, false };
        public bool Visible { get; private set; }

        public JournalPanel(UiKit ui)
        {
            _win = ui.Window("Journal Panel", UiKit.WindowSize.Medium, "알림 기록", () => Show(false), out _,
                help: "지나간 알림을 최근 순으로 다시 봅니다. 위 분류는 여러 개를 함께 켤 수 있고, 마우스 휠로 넘깁니다.");
            // Critique 9 P1: these are filters that turn on one by one, not tabs where one is picked — a check box each,
            // not the gold tab bar (two lit "tabs" at once read as a fault).
            for (int t = 0; t < Kinds.Length; t++)
            {
                int tab = t;
                var b = ui.Button(_win, Kinds[t], 16f + t * 104f, UiKit.TabY, 100f, UiKit.TabH, () => { _on[tab] = !_on[tab]; _offset = 0; if (_history != null) Fill(_history); });
                _tabText[t] = b.GetComponentInChildren<Text>();
                _tabText[t].alignment = TextAnchor.MiddleLeft;
                _tabText[t].rectTransform.offsetMin = new Vector2(28f, _tabText[t].rectTransform.offsetMin.y);
                var box = UiKit.Fill(b.transform, "check box", 10f, (UiKit.TabH - 12f) / 2f, 12f, 12f, new Color(0.05f, 0.045f, 0.04f, 1f));
                UiKit.Edge(box.transform, 12f, 12f, new Color(0.78f, 0.6f, 0.36f, 1f));
                _tabBar[t] = UiKit.Fill(box.transform, "check", 3f, 3f, 6f, 6f, UiKit.Gold);
            }
            UiKit.TabRule(_win, W);
            _count = UiKit.Label(_win, "", 20f, 60f, W - 40f, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            for (int i = 0; i < Rows; i++)
            {
                float y = Top + i * RowH;
                if (i % 2 == 0) UiKit.Fill(_win, "band", 16f, y - 3f, W - 32f, RowH, new Color(0.075f, 0.068f, 0.062f, 0.9f));
                _tick[i] = UiKit.Fill(_win, "kind", 16f, y - 1f, 3f, RowH - 4f, UiKit.Gold);
                _ago[i] = UiKit.Label(_win, "", 26f, y, 78f, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim);
                _line[i] = UiKit.Label(_win, "", 104f, y, W - 128f, 14f, 12, TextAnchor.UpperLeft, UiKit.Ink);
                _line[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            _empty = RecordStyle.EmptyState(ui, _win, 16f, Top, W - 32f, Rows * RowH, out _emptyLine);
            // Row texts raycast, so the wheel bubbles up to the window root.
            _win.gameObject.AddComponent<WheelCatcher>().OnWheel = step =>
            {
                if (_history == null) return;
                _offset = Mathf.Clamp(_offset + step, 0, Mathf.Max(0, _shown.Count - Rows));
                Fill(_history);
            };
            Show(false);
        }

        public void Toggle(List<(DateTime at, string text, string kind)> history)
        {
            Show(!Visible);
            _offset = 0;
            if (Visible) Fill(history);
        }

        /// <summary>The mouse wheel pages through the 50 kept notices (only 19 rows fit).</summary>
        sealed class WheelCatcher : MonoBehaviour, UnityEngine.EventSystems.IScrollHandler
        {
            public Action<int> OnWheel;
            public void OnScroll(UnityEngine.EventSystems.PointerEventData e) => OnWheel?.Invoke(e.scrollDelta.y > 0f ? -3 : 3);
        }

        List<(DateTime at, string text, string kind)> _history;
        readonly List<(DateTime at, string text, string kind)> _shown = new List<(DateTime, string, string)>();
        int _offset;

        bool Shows(string kind)
        {
            int k = Array.IndexOf(Kinds, kind);
            return _on[k < 0 ? 0 : k];
        }

        void Fill(List<(DateTime at, string text, string kind)> history)
        {
            _history = history;
            _shown.Clear();
            foreach (var h in history) if (Shows(h.kind)) _shown.Add(h);
            for (int t = 0; t < Kinds.Length; t++) { _tabText[t].color = _on[t] ? UiKit.Gold : UiKit.Dim; _tabBar[t].enabled = _on[t]; }
            _offset = Mathf.Clamp(_offset, 0, Mathf.Max(0, _shown.Count - Rows));
            _empty.SetActive(_shown.Count == 0);
            _emptyLine.text = Array.IndexOf(_on, true) < 0 ? "보고 싶은 분류를 눌러 켜세요." : "이 분류의 기록이 아직 없습니다.";
            _count.text = _shown.Count == 0 ? ""
                : _shown.Count > Rows ? $"최근 {_shown.Count}개 · 게임을 껐다 켜도 남습니다 · 휠로 넘기기" : $"최근 {_shown.Count}개 · 게임을 껐다 켜도 남습니다";
            var now = DateTime.Now;
            for (int r = 0; r < Rows; r++)
            {
                int i = _shown.Count - 1 - r - _offset;
                _ago[r].text = i >= 0 ? Ago(now - _shown[i].at) : "";
                _line[r].text = i >= 0 ? _shown[i].text : "";
                _tick[r].enabled = i >= 0;
                if (i >= 0) { int k = Array.IndexOf(Kinds, _shown[i].kind); _tick[r].color = KindColor[k < 0 ? 0 : k]; }
            }
        }

        // 12-02: past a day it counts days ("51시간 전" made the reader do the sum).
        static string Ago(TimeSpan t) =>
            t.TotalSeconds < 60 ? "방금" : t.TotalMinutes < 60 ? $"{(int)t.TotalMinutes}분 전"
            : t.TotalHours < 24 ? $"{(int)t.TotalHours}시간 전" : $"{(int)t.TotalDays}일 전";

        void Show(bool v)
        {
            Visible = v;
            _win.gameObject.SetActive(v);
            if (v) _win.SetAsLastSibling();
        }
    }
}
