using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-02 HUD polish (docs/research/1202_polish_hud.md): the small finishing pieces the hunting HUD shares — a hard
    /// pixel edge for lines that sit over the moving world, a name plate that fades out instead of a dark box, and a quiet
    /// text button for the corner. Kept out of UiKit (owned by another pass).
    /// </summary>
    public static class HudPolish
    {
        static Sprite _fade;

        /// <summary>A one-pixel black outline on all sides (UiKit's shadow falls only down-right, and 1-px strokes of a
        /// glyph vanished into bright floor tiles).</summary>
        public static void Edge(Text t)
        {
            if (t.GetComponent<Outline>() != null) return;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f);
            o.effectDistance = new Vector2(1f, -1f);
        }

        /// <summary>A dark plate that is solid at its right end and fades out to the left (a name tag beside an icon).</summary>
        public static Image Plate(RectTransform parent, float x, float y, float w, float h)
        {
            var img = UiKit.Fill(parent, "tag back", x, y, w, h, Color.white);
            img.sprite = Fade();
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>16×1, transparent on the left to warm black on the right, drawn on 4-px steps (pixel bands, not a smooth web gradient).</summary>
        static Sprite Fade()
        {
            if (_fade != null) return _fade;
            var tex = new Texture2D(16, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 16; x++)
            {
                float a = Mathf.Min(1f, (x / 4 + 1) / 3f) * 0.82f; // 0.27, 0.55, 0.82, 0.82
                tex.SetPixel(x, 0, new Color(0.035f, 0.025f, 0.03f, a));
            }
            tex.Apply();
            return _fade = Sprite.Create(tex, new Rect(0f, 0f, 16f, 1f), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// A small right-aligned line of dim text that brightens under the pointer and runs <paramref name="onClick"/>:
        /// for a control that must be there in every frame without looking like a form button.
        /// </summary>
        public static Text QuietButton(RectTransform box, string text, float w, float h, Action onClick)
        {
            var plate = Plate(box, 0f, 0f, w, h);
            plate.raycastTarget = true; // the whole plate is the hit area
            var label = UiKit.Label(box, text, 0f, 0f, w - 6f, h, 10, TextAnchor.MiddleRight, UiKit.Dim);
            Edge(label);
            var p = plate.gameObject.AddComponent<UiPointer>();
            p.Enter = () => label.color = UiKit.Gold;
            p.Exit = () => label.color = UiKit.Dim;
            p.LeftClick = () => onClick?.Invoke();
            return label;
        }
    }
}
