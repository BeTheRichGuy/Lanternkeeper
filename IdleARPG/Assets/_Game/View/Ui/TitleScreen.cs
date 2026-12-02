using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-02 메인 화면 (docs/specs/2026-12-02-main-menu.md §1; was the 12-01 veil over the waiting hunt): the store key art
    /// (the lantern-keeper at the abyss stairs) fills the screen at whole art pixels, star ash falls through it, the keeper's
    /// lantern breathes and throws sparks, and a column on the left holds the bold pixel mark and 이어하기 (or 새로 시작 on the
    /// first launch) · 캐릭터 선택 · 설정 · 크레딧 · 게임 종료. Not shown on a scene reload (the nightmare's door, a class
    /// switch) nor when the login started the game minimized: it is a game left running.
    /// </summary>
    public sealed class TitleScreen
    {
        const float ColW = 336f, BW = 240f, BH = 36f, Gap = 8f;
        // The key art (Resources/UI/title_keyart.png, from docs/release/keyart) in its own pixels, and its lantern.
        const float ArtW = 396f, ArtH = 168f;
        static readonly Vector2 Lamp = new Vector2(222f, 100f);
        readonly UiKit _ui;
        readonly RectTransform _veil, _stage;
        readonly Text _primary, _summary;
        readonly Image _glow, _fade;
        readonly Motes _ash, _sparks;
        Vector2Int _fitFor;
        float _t;
        public bool Visible { get; private set; }
        public Action OnContinue, OnCharacters, OnSettings, OnCredits, OnQuit;

        public TitleScreen(UiKit ui)
        {
            _ui = ui;
            _veil = UiKit.Rect(ui.Root, "Title Screen", 0f, 0f, 0f, 0f);
            _veil.anchorMin = Vector2.zero; _veil.anchorMax = Vector2.one;
            _veil.offsetMin = _veil.offsetMax = Vector2.zero;
            _veil.gameObject.AddComponent<Image>().color = new Color(0.012f, 0.01f, 0.016f, 1f); // the hunt no longer shows through

            // The scene, in the art's own pixels; Fit scales it by whole screen pixels to cover the window.
            _stage = UiKit.Centered(_veil, "key art", ArtW, ArtH);
            var art = Resources.Load<Sprite>("UI/title_keyart");
            if (art != null)
            {
                var img = UiKit.Fill(_stage, "art", 0f, 0f, ArtW, ArtH, Color.white);
                img.sprite = art;
            }
            _glow = UiKit.Fill(_stage, "lantern light", Lamp.x - 30f, Lamp.y - 30f, 60f, 60f, new Color(1f, 0.62f, 0.3f, 0.25f));
            _glow.sprite = UiKit.Glow(ui, 64);
            // Star ash: the art's falling specks, alive (cold white, a slow sway, a twinkle).
            _ash = new Motes(_stage, 46, 1f, 11)
            {
                Spawn = r => new Vector2((float)r.NextDouble() * ArtW, -2f - (float)r.NextDouble() * 20f),
                Velocity = new Vector2(-0.6f, 5.5f), Jitter = new Vector2(1.2f, 2.5f),
                LifeMin = 14f, LifeMax = 30f, Sway = 2.5f, Twinkle = 0.6f,
                ColorA = new Color(0.85f, 0.9f, 1f, 0.75f), ColorB = new Color(1f, 0.82f, 0.6f, 0.9f),
            };
            // The lantern's sparks rise and die within a few art pixels.
            _sparks = new Motes(_stage, 12, 1f, 23)
            {
                Spawn = r => Lamp + new Vector2((float)r.NextDouble() * 4f - 2f, (float)r.NextDouble() * 3f - 1f),
                Velocity = new Vector2(0f, -7f), Jitter = new Vector2(2f, 3f),
                LifeMin = 1.2f, LifeMax = 2.6f, Sway = 1.5f, Twinkle = 0.3f,
                ColorA = new Color(1f, 0.85f, 0.4f, 1f), ColorB = new Color(1f, 0.45f, 0.15f, 0.9f),
            };

            // Darkness on the left for the column (the keeper stays in the light in the middle) and along the bottom.
            var left = UiKit.Fill(_veil, "left shade", 0f, 0f, 0f, 0f, Color.white);
            left.sprite = Ramp(true);
            Stretch(left.rectTransform, new Vector2(0f, 0f), new Vector2(0.55f, 1f));
            var low = UiKit.Fill(_veil, "low shade", 0f, 0f, 0f, 0f, new Color(1f, 1f, 1f, 0.8f));
            low.sprite = Ramp(false);
            Stretch(low.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.22f));

            // The column: left of centre, standing in the middle of the height.
            var col = UiKit.Rect(_veil, "title column", 0f, 0f, ColW, 500f);
            col.anchorMin = col.anchorMax = col.pivot = new Vector2(0f, 0.5f);
            col.anchoredPosition = new Vector2(88f, 0f);
            // 12-01 이름 확정 (희승): "Emberlast" in every language, the store's bold pixel mark (tools/store/make_capsules.py
            // writes Resources/UI/emberlast_logo.png), scaled by a whole number of UI units.
            float y = 0f;
            var mark = Resources.Load<Sprite>("UI/emberlast_logo");
            if (mark != null)
            {
                const float k = 4f; // 84×25 art pixels → 336×100
                float mw = mark.rect.width * k, mh = mark.rect.height * k;
                var logo = UiKit.Fill(col, "logo", (ColW - mw) / 2f, 0f, mw, mh, Color.white);
                logo.sprite = mark;
                y = mh + 6f;
                // 12-02 희승 (시안 3): the Korean edition's subtitle under the mark, at half its scale; other languages none.
                var sub = Loc.Lang == "ko" ? Resources.Load<Sprite>("UI/emberlast_subtitle_ko") : null;
                if (sub != null)
                {
                    float sw = sub.rect.width * k / 2f, sh = sub.rect.height * k / 2f;
                    var line = UiKit.Fill(col, "subtitle", (ColW - sw) / 2f, y, sw, sh, Color.white);
                    line.sprite = sub;
                    y += sh + 4f;
                }
            }
            else { UiKit.Label(col, Credits.Title, 0f, 0f, ColW, 56f, 44, TextAnchor.UpperCenter, UiKit.Gold, title: true); y = 64f; }

            y += 30f;
            _summary = UiKit.Label(col, "", 0f, y, ColW, 16f, 12, TextAnchor.UpperCenter, UiKit.Dim);
            y += 22f;
            (string label, Action act)[] rows =
            {
                ("이어하기", () => OnContinue?.Invoke()),
                ("캐릭터 선택", () => OnCharacters?.Invoke()),
                ("설정", () => OnSettings?.Invoke()),
                ("크레딧", () => OnCredits?.Invoke()),
                ("게임 종료", () => OnQuit?.Invoke()),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var b = ui.Button(col, rows[i].label, (ColW - BW) / 2f, y, BW, BH, rows[i].act);
                var t = b.GetComponentInChildren<Text>();
                t.fontSize = 14;
                t.rectTransform.anchoredPosition += new Vector2(0f, 3f); // as the game menu: the words sat on the stone's lower lip
                if (i == 0) { _primary = t; t.color = UiKit.Gold; }
                y += BH + Gap;
            }

            var maker = UiKit.Label(_veil, "© 2026 Heeseung Goh", 0f, 0f, 300f, 16f, 12, TextAnchor.LowerLeft, UiKit.Dim);
            Corner(maker.rectTransform, new Vector2(0f, 0f), new Vector2(16f, 12f));
            var ver = UiKit.Label(_veil, Credits.Version, 0f, 0f, 300f, 16f, 12, TextAnchor.LowerRight, UiKit.Dim);
            Corner(ver.rectTransform, new Vector2(1f, 0f), new Vector2(-16f, 12f));
            // The screen comes up out of black.
            _fade = UiKit.Fill(_veil, "fade", 0f, 0f, 0f, 0f, Color.black);
            Stretch(_fade.rectTransform, Vector2.zero, Vector2.one);
            _veil.gameObject.SetActive(false);
        }

        static void Corner(RectTransform rt, Vector2 anchor, Vector2 offset)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = offset;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Sprite _rampH, _rampV;

        /// <summary>Black fading to nothing: left to right (<paramref name="across"/>) or bottom to top.</summary>
        static Sprite Ramp(bool across)
        {
            var have = across ? _rampH : _rampV;
            if (have != null) return have;
            const int n = 64;
            var tex = new Texture2D(across ? n : 1, across ? 1 : n, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < n; i++)
            {
                float u = i / (n - 1f);
                float a = 0.92f * (1f - u) * (1f - u * 0.4f);
                tex.SetPixel(across ? i : 0, across ? 0 : i, new Color(0.01f, 0.008f, 0.012f, a));
            }
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            if (across) _rampH = s; else _rampV = s;
            return s;
        }

        /// <summary>The art covers the window at a whole number of screen pixels per art pixel (1080p: ×7), centred.</summary>
        void Fit()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == _fitFor) return;
            _fitFor = size;
            int px = Mathf.Max(Mathf.CeilToInt(size.y / ArtH), Mathf.CeilToInt(size.x / ArtW));
            float k = px / Mathf.Max(0.01f, _ui.Scale);
            _stage.localScale = new Vector3(k, k, 1f);
        }

        /// <param name="summary">"잿불기사 · Lv 42 · 막 III 3/10층" over 이어하기, or null on the first launch (the button then
        /// reads 새로 시작).</param>
        public void Show(string summary)
        {
            _primary.text = summary == null ? "새로 시작" : "이어하기";
            _summary.text = summary ?? "";
            _t = 0f;
            Visible = true;
            _veil.gameObject.SetActive(true);
            _veil.SetAsLastSibling();
            _fitFor = default;
            Fit();
            _ash.Prewarm();
            _sparks.Prewarm();
            _fade.color = Color.black;
        }

        public void Hide()
        {
            Visible = false;
            _veil.gameObject.SetActive(false);
        }

        /// <summary>The lantern's light breathes (about one breath in four seconds) with a small flicker; ash falls.</summary>
        public void Update(float dt)
        {
            if (!Visible) return;
            _t += dt;
            Fit();
            float k = 0.5f + 0.5f * Mathf.Sin(_t * Mathf.PI * 0.5f);
            float flick = 0.04f * Mathf.Sin(_t * 11f) + 0.03f * Mathf.Sin(_t * 17.3f);
            _glow.color = new Color(1f, 0.62f, 0.3f, 0.2f + 0.16f * k + flick);
            _ash.Update(dt);
            _sparks.Update(dt);
            _fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(1f - _t / 1.1f));
            _fade.raycastTarget = false;
        }
    }
}
