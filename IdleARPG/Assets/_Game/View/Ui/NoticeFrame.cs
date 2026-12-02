using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-02 희승 "공지 박스에 왼쪽 줄 있는 디자인 클로드 티 나니깐": the small notice boxes (top-left notices, first tips,
    /// the event prompt, a window's first-open line) lose their coloured left stripe for a band: a bone rule over and under
    /// it (a 9-slice pixel map, one texel = one UI pixel) and a diamond stud over each end in the box's colour (its kind or
    /// rarity). Chosen over a full bone frame with corner studs and over iron corner brackets (both still read as a web
    /// card; docs/progress/1202_notice_legend). It stretches with the box; the box keeps its own body colour.
    /// </summary>
    public sealed class NoticeFrame
    {
        // k rim, B bone rule, . clear. Rows top to bottom; border 4.
        static readonly string[] Band =
        {
            "kkkkkkkkk",
            "BBBBBBBBB",
            "kkkkkkkkk",
            ".........",
            ".........",
            ".........",
            "kkkkkkkkk",
            "BBBBBBBBB",
            "kkkkkkkkk",
        };

        static readonly Color32 Rim = new Color32(6, 5, 8, 255), Bone = new Color32(178, 160, 124, 255);
        static Sprite _band;

        readonly Image[] _studs;

        /// <summary>The box's colour: its kind or its rarity.</summary>
        public Color Accent { set { foreach (var s in _studs) s.color = value; } }

        NoticeFrame(Image[] studs) { _studs = studs; }

        /// <summary>Lays the band over <paramref name="box"/> (stretched to it, drawn over what the box already holds:
        /// call it right after the box's background so the text and icon come after it).</summary>
        public static NoticeFrame Dress(RectTransform box, Color accent)
        {
            Stretched(box, BandSprite());
            var studs = new Image[2];
            for (int side = 0; side < 2; side++)
            {
                Stud(box, side, 11f, new Color(Rim.r / 255f, Rim.g / 255f, Rim.b / 255f, 1f)); // a dark diamond, the colour inside it
                studs[side] = Stud(box, side, 7f, accent);
            }
            return new NoticeFrame(studs);
        }

        static Image Stud(RectTransform box, int side, float size, Color c)
        {
            var img = UiKit.Fill(box, "stud", 0f, 0f, size, size, c);
            img.sprite = UiKit.Diamond(null, (int)size);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(side, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            return img;
        }

        static void Stretched(RectTransform box, Sprite s)
        {
            var img = UiKit.Fill(box, "band", 0f, 0f, 0f, 0f, Color.white);
            img.sprite = s;
            img.type = Image.Type.Sliced;
            var canvas = box.GetComponentInParent<Canvas>();
            // One texel per UI pixel whatever the canvas's reference pixels per unit.
            img.pixelsPerUnitMultiplier = (canvas != null ? canvas.rootCanvas.referencePixelsPerUnit : 100f) / s.pixelsPerUnit;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>The band's pixel map as a 9-slice sprite.</summary>
        static Sprite BandSprite()
        {
            if (_band != null) return _band;
            int h = Band.Length, w = Band[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char ch = Band[h - 1 - y][x]; // texture rows go bottom-up
                    px[y * w + x] = ch == 'k' ? Rim : ch == 'B' ? Bone : new Color32(0, 0, 0, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            _band = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
            return _band;
        }
    }
}
