using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 11-25 소켓 표시 (docs/design/1125_sockets_runes.md §2; 희승: "디아블로 처럼 아이템 그림 위에 룬 칸 개수만큼"):
    /// one hole per socket over the bottom of the item picture. Empty = a dark hole with a bone rim; filled = the rune's
    /// glyph in the hole under its grade ring (1 px · 1 px + one prong · 2 px + two · 2 px + glow + three, so the grade
    /// reads without its colour); a finished runeword links the holes with gold. Three sizes from the art
    /// (art/pixellab/tools_1125/sockets_1125.lua): large holes (13 px) over 64 px pictures, small (9 px) over 32 px ones,
    /// grade dots (5 px) where the place is under 34 px.
    /// </summary>
    public sealed class SocketRow
    {
        public enum Size { Large, Small, Dot }

        const int Max = 3;
        readonly UiKit _ui;
        readonly Size _size;
        readonly Image[] _hole = new Image[Max], _glyph = new Image[Max], _ring = new Image[Max];
        readonly Image[] _link = new Image[Max - 1];
        float _x, _y, _w, _h;

        // canvas, hole margin inside the canvas, step between holes, glyph offset, link size
        float Canvas => _size == Size.Large ? 17f : _size == Size.Small ? 11f : 7f;
        float Margin => _size == Size.Large ? 2f : 1f;
        float Step => _size == Size.Large ? 17f : _size == Size.Small ? 11f : 7f;
        float GlyphAt => _size == Size.Large ? 5f : 2f;

        public SocketRow(UiKit ui, Transform parent, Size size)
        {
            _ui = ui;
            _size = size;
            // the gold links sit under the holes: only the part between two rims shows
            for (int i = 0; i < _link.Length; i++) _link[i] = UiKit.Fill(parent, "rune link", 0f, 0f, 1f, 1f, Color.clear);
            float c = Canvas;
            for (int i = 0; i < Max; i++)
            {
                _hole[i] = Make(parent, "rune hole", c);
                _glyph[i] = Make(parent, "rune glyph", 7f);
                _ring[i] = Make(parent, "rune ring", c);
            }
        }

        static Image Make(Transform parent, string name, float s)
        {
            var img = UiKit.Fill(parent, name, 0f, 0f, s, s, Color.clear);
            img.preserveAspect = false;
            return img;
        }

        /// <summary>The item picture's rect in the parent (UiKit coordinates: top left, y down).</summary>
        public void Place(float x, float y, float w, float h)
        {
            _x = x; _y = y; _w = w; _h = h;
        }

        public static Size For(float iconSize, float placeSize) => iconSize >= 60f ? Size.Large : placeSize >= 34f ? Size.Small : Size.Dot;

        /// <param name="lift">Raise the row this many px (a bag cell lifts it off its ★ and ◆ corner marks).</param>
        public void Show(Item item, float lift = 0f)
        {
            int n = item == null ? 0 : Mathf.Clamp(item.Sockets, 0, Max);
            bool word = item?.Runeword != null;
            float c = Canvas, step = Step;
            float row = (n - 1) * step + c;
            float x0 = Mathf.Floor(_x + (_w - row) / 2f);
            // the holes' bottom rim one pixel above the picture's bottom (large), on it (small), dots just inside it
            float y0 = _y + _h - c + (_size == Size.Large ? Margin - 1f : _size == Size.Small ? Margin : 0f) - lift;
            for (int i = 0; i < Max; i++)
            {
                bool on = i < n;
                var r = on && i < item.RuneSlots.Count ? (Rune)item.RuneSlots[i] : Rune.None;
                int grade = Runes.Grade(r);
                float x = x0 + i * step;
                if (_size == Size.Dot)
                {
                    Set(_hole[i], on, "ui/rune_dot_g" + grade, x, y0, c);
                    Set(_glyph[i], false, null, 0f, 0f, 0f);
                    Set(_ring[i], false, null, 0f, 0f, 0f);
                    continue;
                }
                string s = _size == Size.Large ? "l" : "s";
                Set(_hole[i], on, "ui/rune_socket_" + s, x, y0, c);
                Set(_glyph[i], on && grade > 0, grade > 0 ? ItemStyle.RuneGlyph(r) : null, x + GlyphAt, y0 + GlyphAt, 7f);
                Set(_ring[i], on && grade > 0, grade > 0 ? "ui/rune_ring_" + s + "_g" + grade : null, x, y0, c);
            }
            // runeword: a gold bar through the row's middle, seen in the gaps between the rims (PoE's links)
            float hole = c - 2f * Margin, thick = _size == Size.Large ? 3f : 2f;
            for (int i = 0; i < _link.Length; i++)
            {
                bool on = word && _size != Size.Dot && i < n - 1;
                var img = _link[i];
                img.color = on ? new Color(1f, 0.82f, 0.36f, 1f) : Color.clear;
                if (!on) continue;
                float lx = x0 + i * step + Margin + hole - 1f;
                img.rectTransform.anchoredPosition = new Vector2(lx, -(y0 + Mathf.Floor(c / 2f) - Mathf.Floor(thick / 2f)));
                img.rectTransform.sizeDelta = new Vector2(step - hole + 2f, thick);
            }
        }

        void Set(Image img, bool on, string key, float x, float y, float s)
        {
            if (!on || key == null || !_ui.Catalog.Has(key)) { img.color = Color.clear; return; }
            img.sprite = _ui.Catalog.Get(key);
            img.color = Color.white;
            img.rectTransform.anchoredPosition = new Vector2(x, -y);
            img.rectTransform.sizeDelta = new Vector2(s, s);
        }

        /// <summary>Brings the row in front of whatever its parent drew after it (labels stay on top if added later).</summary>
        public void ToFront()
        {
            foreach (var l in _link) l.transform.SetAsLastSibling();
            for (int i = 0; i < Max; i++) { _hole[i].transform.SetAsLastSibling(); _glyph[i].transform.SetAsLastSibling(); _ring[i].transform.SetAsLastSibling(); }
        }
    }
}
