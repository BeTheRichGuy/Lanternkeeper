using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-02 (마을·기록 화면 다듬기): the small pieces the record screens (이야기 · 알림 기록) share so they stop reading as
    /// plain list boxes — a burnt-gold divider with a diamond at its heart and an empty state with an ember in the dark
    /// instead of one grey line. Built from UiKit's procedural shapes; no new art.
    /// </summary>
    public static class RecordStyle
    {
        public static readonly Color Rule = new Color(0.78f, 0.6f, 0.36f, 0.55f);
        public static readonly Color Ember = new Color(1f, 0.55f, 0.22f, 1f);

        static Image Shape(Transform parent, Sprite s, float x, float y, float w, float h, Color c)
        {
            var img = UiKit.Fill(parent, "shape", x, y, w, h, c);
            img.sprite = s;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A thin rule of width <paramref name="w"/> centred on a small diamond: ──◆──.</summary>
        public static RectTransform Divider(UiKit ui, Transform parent, float x, float y, float w)
        {
            var root = UiKit.Rect(parent, "divider", x, y, w, 7f);
            float half = w / 2f - 9f;
            UiKit.Fill(root, "rule l", 0f, 3f, half, 1f, Rule).raycastTarget = false;
            UiKit.Fill(root, "rule r", w - half, 3f, half, 1f, Rule).raycastTarget = false;
            Shape(root, UiKit.Diamond(ui, 7), w / 2f - 3.5f, 0f, 7f, 7f, new Color(Rule.r, Rule.g, Rule.b, 1f));
            return root;
        }

        /// <summary>
        /// An empty list: a faint ember glow, a diamond, the line and a rule under it, centred in the given box.
        /// Shown and hidden through the returned root.
        /// </summary>
        public static GameObject EmptyState(UiKit ui, Transform parent, float x, float y, float w, float h, out Text line)
        {
            var root = UiKit.Rect(parent, "empty state", x, y, w, h);
            float cy = h * 0.42f;
            Shape(root, UiKit.Glow(ui), w / 2f - 70f, cy - 70f, 140f, 140f, new Color(1f, 0.45f, 0.15f, 0.16f));
            Shape(root, UiKit.Glow(ui), w / 2f - 18f, cy - 18f, 36f, 36f, new Color(1f, 0.62f, 0.3f, 0.5f));
            Shape(root, UiKit.Diamond(ui, 9), w / 2f - 4.5f, cy - 4.5f, 9f, 9f, Ember);
            line = UiKit.Label(root, "", 0f, cy + 30f, w, 32f, 12, TextAnchor.UpperCenter, UiKit.Dim);
            Divider(ui, root, w / 2f - 60f, cy + 66f, 120f);
            return root.gameObject;
        }
    }
}
