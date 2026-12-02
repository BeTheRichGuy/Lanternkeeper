using System;
using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Critique 15 (next batch): the demo's last screen, in the bone-and-wax window frame like every other big window instead
    /// of the plain confirm box. Top half: what carries over, shown (the hero's bust, class, Lv 60, the best worn pieces).
    /// Bottom half: what the full game opens, as a row of icons (rebirth and ember, the nightmare dungeon, the other three
    /// classes). Buttons: with a store address the store page leads and 계속 사냥하기 follows; without one, 계속 사냥하기 alone.
    /// Existing portraits and props only.
    /// </summary>
    public sealed class DemoEndCard
    {
        const float W = UiKit.MediumW, H = 428f;
        const int MaxPieces = 7;
        readonly UiKit _ui;
        readonly RectTransform _win, _veil;
        readonly ItemTooltip _tip;
        readonly List<GameObject> _bits = new List<GameObject>();
        readonly List<SlotView> _slots = new List<SlotView>();
        Action _onStore;
        public bool Visible { get; private set; }

        public DemoEndCard(UiKit ui)
        {
            _ui = ui;
            _veil = UiKit.Rect(ui.Root, "Demo End Veil", 0f, 0f, 0f, 0f);
            _veil.anchorMin = Vector2.zero; _veil.anchorMax = Vector2.one;
            _veil.offsetMin = _veil.offsetMax = Vector2.zero;
            _veil.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            _veil.gameObject.AddComponent<UiPointer>().LeftClick += Hide; // a click beside the window goes on hunting
            _win = ui.Window("Demo End Card", UiKit.WindowSize.Medium, Edition.EndTitle.Split('·')[0].Trim(), Hide, out _, height: H);
            _tip = new ItemTooltip(ui, "Demo End Tooltip");
            Hide();
        }

        public void Hide()
        {
            Visible = false;
            _tip.Hide();
            foreach (var s in _slots) s.ClearHover();
            _win.gameObject.SetActive(false);
            _veil.gameObject.SetActive(false);
        }

        /// <summary>Raised by the store button (the game opens the address; the card closes first).</summary>
        public void Show(SimWorld w, string storeUrl, Action openStore)
        {
            foreach (var g in _bits) UnityEngine.Object.Destroy(g);
            _bits.Clear();
            _slots.Clear();
            _onStore = openStore;
            var hero = w.Hero;
            var gold = new Color(1f, 0.81f, 0.35f);

            // ---- what carries over ----
            Add(UiKit.Label(_win, "이어지는 것", 24f, 42f, 300f, 14f, 12, TextAnchor.UpperLeft, new Color(0.72f, 0.94f, 0.78f)));
            Add(UiKit.Fill(_win, "rule", 24f, 60f, W - 48f, 1f, UiKit.Line));
            var glow = UiKit.Fill(_win, "light", 24f - 14f, 66f - 12f, 144f, 136f, new Color(1f, 0.72f, 0.4f, 0.2f));
            glow.sprite = UiKit.Glow(_ui, 64);
            Add(glow);
            string portrait = ClassSelectPanel.PortraitOf(hero.ClassId);
            if (portrait != null && _ui.Catalog.Has(portrait)) Add(_ui.Sprite(_win, portrait, 24f, 66f, 112f, 112f));
            float x0 = 160f;
            Add(UiKit.Label(_win, SkillBook.ClassName(hero.ClassId) + "   <color=#ffcf5a>Lv " + hero.Level + "</color>", x0, 70f, W - x0 - 24f, 20f, 16, TextAnchor.UpperLeft, new Color(0.95f, 0.88f, 0.75f), title: true));
            Add(UiKit.Label(_win, "이 캐릭터와 장비·마을·도감은\n정식판에 그대로 이어집니다.", x0, 98f, W - x0 - 24f, 30f, 12, TextAnchor.UpperLeft, UiKit.Ink));
            Add(UiKit.Label(_win, "착용 장비", x0, 138f, 200f, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim));
            var worn = new List<Item>();
            foreach (var it in hero.Gear.Spots) if (it != null) worn.Add(it);
            worn.Sort((a, b) => b.Rarity != a.Rarity ? b.Rarity.CompareTo(a.Rarity) : b.GreaterCount.CompareTo(a.GreaterCount));
            for (int i = 0; i < worn.Count && i < MaxPieces; i++)
            {
                var item = worn[i];
                var sv = new SlotView(_ui, _win, x0 + i * 50f, 156f, 46f, 46f, SlotStyle.Socket, "ui/ui2_socket_medallion");
                sv.Show(item, null);
                sv.Pointer.Enter += () => { _tip.Show(item, "착용 중"); _tip.PlaceBeside(sv.Root); };
                sv.Pointer.Exit += () => _tip.Hide();
                _slots.Add(sv);
                Add(sv.Root.gameObject);
            }
            if (worn.Count > MaxPieces)
                Add(UiKit.Label(_win, $"외 {worn.Count - MaxPieces}개", x0 + MaxPieces * 50f, 172f, 60f, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim));

            // ---- what the full game opens ----
            Add(UiKit.Fill(_win, "rule", 24f, 212f, W - 48f, 1f, UiKit.Line));
            Add(UiKit.Label(_win, "정식판에서 열리는 것", 24f, 220f, 300f, 14f, 12, TextAnchor.UpperLeft, new Color(0.62f, 0.82f, 0.54f)));
            var tiles = new List<(string icon, string name, string sub)>
            {
                ("prop/camp_campfire", "환생과 잔불", $"통합 레벨 {SimWorld.IntegratedCap}"),
                ("prop/portcullis_gate", "악몽 던전", ""),
            };
            foreach (var id in SkillBook.PlayableClasses)
                if (id != hero.ClassId) tiles.Add((ClassSelectPanel.PortraitOf(id), SkillBook.ClassName(id), "직업"));
            const float TileW = 112f, TileH = 106f, Gap = 10f;
            float left = (W - (tiles.Count * TileW + (tiles.Count - 1) * Gap)) / 2f;
            for (int i = 0; i < tiles.Count; i++)
            {
                float x = left + i * (TileW + Gap);
                var back = UiKit.Fill(_win, "tile", x, 242f, TileW, TileH, new Color(0.075f, 0.068f, 0.062f, 1f));
                Add(back);
                UiKit.Edge(back.transform, TileW, TileH, new Color(0.62f, 0.5f, 0.34f, 0.35f));
                if (tiles[i].icon != null && _ui.Catalog.Has(tiles[i].icon)) _ui.Sprite(back.transform, tiles[i].icon, (TileW - 64f) / 2f, 8f, 64f, 64f);
                UiKit.Label(back.transform, tiles[i].name, 0f, 76f, TileW, 14f, 12, TextAnchor.UpperCenter, UiKit.Ink);
                if (tiles[i].sub.Length > 0) UiKit.Label(back.transform, tiles[i].sub, 0f, 90f, TileW, 14f, 11, TextAnchor.UpperCenter, UiKit.Dim);
            }

            // ---- the hunt goes on ----
            Add(UiKit.Label(_win, "데모에서도 계속 사냥하며 장비를 모을 수 있습니다.", 24f, 358f, W - 48f, 14f, 12, TextAnchor.UpperCenter, UiKit.Dim));
            bool store = !string.IsNullOrEmpty(storeUrl);
            const float BtnH = 32f, BtnY = 380f;
            float bw = store ? 200f : 220f, total = store ? 2 * bw + 16f : bw, bx = (W - total) / 2f;
            if (store)
            {
                var b = _ui.Button(_win, "상점 페이지 열기", bx, BtnY, bw, BtnH, () => { var open = _onStore; Hide(); open?.Invoke(); });
                b.GetComponentInChildren<Text>().color = UiKit.Gold;
                Add(b.gameObject);
                bx += bw + 16f;
            }
            Add(_ui.Button(_win, "계속 사냥하기", bx, BtnY, bw, BtnH, Hide).gameObject);

            Visible = true;
            _veil.gameObject.SetActive(true);
            _veil.SetAsLastSibling();
            _win.gameObject.SetActive(true);
            _win.SetAsLastSibling();
        }

        void Add(Component c) => _bits.Add(c.gameObject);
        void Add(GameObject g) => _bits.Add(g);
    }
}
