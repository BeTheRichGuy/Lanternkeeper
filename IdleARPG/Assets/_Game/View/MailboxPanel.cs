using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// U: the story mailbox (GDD §26.6) on the GUI canvas. Left: the records, opened ones by title (new ones marked) as
    /// buttons, the rest as their hint in grey. Right: the selected record on burnt parchment. Q/E or a click move through
    /// the opened ones; reading marks it read.
    /// </summary>
    public sealed class MailboxPanel
    {
        const float W = UiKit.MediumW, H = UiKit.WindowH, ListW = 230f;
        readonly UiKit _ui;
        readonly SimWorld _world;
        readonly RectTransform _win, _list;
        readonly Text _count, _title, _body;
        readonly GameObject _rule, _empty;
        readonly List<GameObject> _rows = new List<GameObject>();
        public bool Visible { get; private set; }
        int _sel, _stamp = -1;

        public MailboxPanel(UiKit ui, SimWorld world)
        {
            _ui = ui;
            _world = world;
            _win = ui.Window("Mailbox Panel", UiKit.WindowSize.Medium, "이야기", Toggle, out _,
                help: "사냥하며 찾은 기록을 읽습니다. 회색 줄은 아직 못 찾은 기록과 실마리입니다. Q/E로 넘깁니다.");
            _count = UiKit.Label(_win, "", 20f, 32f, ListW, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            _list = UiKit.Rect(_win, "list", 16f, 52f, ListW, H - 76f);
            _list.gameObject.AddComponent<RectMask2D>(); // long hints stay one line, clipped at the list's edge
            var paper = ui.Sprite(_win, "ui/ui2_parchment", ListW + 32f, 30f, W - ListW - 48f, H - 64f, sliced: true);
            paper.preserveAspect = false;
            paper.color = new Color(0.42f, 0.36f, 0.32f, 1f); // dark enough for light text, like the reliquary card
            _title = UiKit.Label(_win, "", ListW + 56f, 50f, W - ListW - 96f, 18f, 16, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            // 12-02: a burnt-gold rule under the title, like a page heading, so the record reads as a page, not a text box.
            _rule = RecordStyle.Divider(ui, _win, ListW + 56f, 74f, W - ListW - 112f).gameObject;
            _body = UiKit.Label(_win, "", ListW + 56f, 90f, W - ListW - 96f, H - 130f, 12, TextAnchor.UpperLeft, new Color(0.9f, 0.85f, 0.76f));
            _body.lineSpacing = 1.35f;
            // Inside the frame, bottom right; the paper stops above it. Closing is the × alone (E3).
            UiKit.Label(_win, "Q/E 넘기기", W - 232f, H - 30f, 212f, 14f, 12, TextAnchor.UpperRight, UiKit.Dim);
            _empty = RecordStyle.EmptyState(ui, _win, ListW + 32f, 30f, W - ListW - 48f, H - 64f, out var emptyLine);
            emptyLine.text = "아직 찾은 기록이 없습니다. 사냥하다 보면 잿더미 속에서 첫 기록이 나옵니다.";
            emptyLine.color = new Color(0.78f, 0.72f, 0.64f);
            SetVisible(false);
        }

        public void Toggle() => SetVisible(!Visible);

        void SetVisible(bool v)
        {
            Visible = v;
            _win.gameObject.SetActive(v);
            if (v) _win.SetAsLastSibling();
            _stamp = -1;
        }

        List<LetterDef> Opened()
        {
            var list = new List<LetterDef>();
            foreach (var l in _world.LettersFor()) if (_world.Hero.Letters.Contains(l.Id)) list.Add(l);
            return list;
        }

        public void Move(int step)
        {
            int n = Opened().Count;
            if (n == 0) return;
            _sel = ((_sel + step) % n + n) % n;
            _stamp = -1;
        }

        public void Render()
        {
            if (!Visible) return;
            var h = _world.Hero;
            var opened = Opened();
            int stamp = _sel * 1000 + opened.Count * 10 + h.LettersRead.Count;
            if (stamp == _stamp) return;
            _stamp = stamp;
            if (_sel >= opened.Count) _sel = 0;

            foreach (var g in _rows) Object.Destroy(g);
            _rows.Clear();
            int total = 0;
            foreach (var _ in _world.LettersFor()) total++;
            // 12-02: how far along, not just how many ("5편" said nothing about the rest).
            _count.text = $"찾은 기록 {opened.Count} / {total}";
            // The opened records first (a window around the selection when there are more than fit), then the hints of
            // the rest in what room is left — every opened record stays reachable by click (review 11-21).
            const int Fit = 15;
            int first = opened.Count <= Fit ? 0 : Mathf.Clamp(_sel - Fit / 2, 0, opened.Count - Fit);
            float y = 0f;
            if (first > 0) { _rows.Add(UiKit.Label(_list, $"▲ {first}편 더", 4f, y + 2f, ListW - 8f, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim).gameObject); y += 18f; }
            for (int i = first; i < opened.Count && i < first + Fit; i++)
            {
                var l = opened[i];
                int index = i;
                bool sel = index == _sel;
                bool unread = !h.LettersRead.Contains(l.Id);
                var b = _ui.Button(_list, "", 0f, y, ListW, 19f, () => { _sel = index; _stamp = -1; });
                // 12-02: the open record carries a gold spine and a warm wash, the way a bookmark sits in a page —
                // gold text alone was easy to miss among the boxed rows.
                if (sel)
                {
                    UiKit.Fill(b.transform, "sel wash", 0f, 0f, ListW, 19f, new Color(1f, 0.7f, 0.3f, 0.1f)).raycastTarget = false;
                    UiKit.Fill(b.transform, "sel spine", 0f, 0f, 3f, 19f, UiKit.Gold).raycastTarget = false;
                }
                // Centred in its row (critique 8 §2.12: the titles sat on the row's bottom edge).
                UiKit.Label(b.transform, (sel ? "<color=#ffcf5a>" : "") + l.Title + (sel ? "</color>" : "") + (unread && !sel ? "  <color=#ff9a40>새 기록</color>" : ""),
                    8f, 0f, ListW - 16f, 19f, 12, TextAnchor.MiddleLeft, UiKit.Ink);
                _rows.Add(b.gameObject);
                y += 21f;
            }
            if (first + Fit < opened.Count) { _rows.Add(UiKit.Label(_list, $"▼ {opened.Count - first - Fit}편 더", 4f, y + 2f, ListW - 8f, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim).gameObject); y += 18f; }
            foreach (var l in _world.LettersFor())
            {
                if (y > H - 100f) break;
                if (h.Letters.Contains(l.Id)) continue;
                // Locked hints wrap instead of running off the list (critique 5 P0); two lines at most.
                // Critique 13: the dot stands apart so a wrapped second line hangs under the text, not under the dot.
                var hintColor = new Color(0.5f, 0.47f, 0.43f);
                _rows.Add(UiKit.Label(_list, "·", 4f, y + 3f, 10f, 14f, 12, TextAnchor.UpperLeft, hintColor).gameObject);
                var hint = UiKit.Label(_list, l.Hint, 14f, y + 3f, ListW - 18f, 38f, 12, TextAnchor.UpperLeft, hintColor);
                hint.verticalOverflow = VerticalWrapMode.Truncate;
                _rows.Add(hint.gameObject);
                y += hint.preferredHeight > 18f ? 40f : 20f;
            }
            _empty.SetActive(opened.Count == 0);
            _rule.SetActive(opened.Count > 0);
            if (opened.Count == 0) { _title.text = ""; _body.text = ""; return; }
            var cur = opened[_sel];
            _world.MarkRead(cur.Id);
            _title.text = cur.Title;
            _body.text = cur.Text;
        }
    }
}
