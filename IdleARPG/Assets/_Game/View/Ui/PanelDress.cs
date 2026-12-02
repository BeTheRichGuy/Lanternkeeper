using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-02 장비 화면 다듬기 (docs/research/1202_polish_gear.md): small pieces that turn a flat box into a carved plate —
    /// a recessed plate (dark fill, a 1 px lit top edge, a 1 px shadow bottom edge, bronze studs in the corners) and a soft
    /// coloured halo behind a headline. Only UiKit's own Fill / Glow are used, so nothing new has to be drawn or loaded.
    /// </summary>
    public static class PanelDress
    {
        /// <summary>Warm near-black, the windows' own ink (the tooltip's old navy belonged to no other screen).</summary>
        public static readonly Color PlateFill = new Color(0.045f, 0.035f, 0.03f, 0.94f);
        /// <summary>The bone-and-bronze the window frames are drawn in, as a multiply tint for older steel sprites.</summary>
        public static readonly Color BronzeTint = new Color(1f, 0.84f, 0.62f, 1f);
        static readonly Color LitEdge = new Color(1f, 0.85f, 0.6f, 0.14f), ShadowEdge = new Color(0f, 0f, 0f, 0.55f),
            Stud = new Color(0.62f, 0.47f, 0.3f, 0.9f);

        /// <summary>A recessed plate at (x, y) of w x h: fill, lit top, dark bottom, four 2 px studs.</summary>
        public static Image Plate(Transform parent, string name, float x, float y, float w, float h, float fillAlpha = 0.45f)
        {
            var back = UiKit.Fill(parent, name, x, y, w, h, new Color(0f, 0f, 0f, fillAlpha));
            back.raycastTarget = false;
            Line(parent, x, y, w, LitEdge);
            Line(parent, x, y + h - 1f, w, ShadowEdge);
            foreach (var (sx, sy) in new[] { (x + 2f, y + 2f), (x + w - 4f, y + 2f), (x + 2f, y + h - 4f), (x + w - 4f, y + h - 4f) })
                UiKit.Fill(parent, "stud", sx, sy, 2f, 2f, Stud).raycastTarget = false;
            return back;
        }

        static void Line(Transform parent, float x, float y, float w, Color c) =>
            UiKit.Fill(parent, "edge", x, y, w, 1f, c).raycastTarget = false;

        /// <summary>A soft light of <paramref name="c"/> behind a headline (a number, an item's name).</summary>
        public static Image Halo(UiKit ui, Transform parent, string name, float x, float y, float w, float h, Color c, float alpha)
        {
            var img = UiKit.Fill(parent, name, x, y, w, h, new Color(c.r, c.g, c.b, alpha));
            img.sprite = UiKit.Glow(ui, 64);
            img.raycastTarget = false;
            return img;
        }
    }
}
