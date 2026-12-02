using System;
using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 11-25 잿빛 마을 (docs/design/1125_town.md §3): the town drawn in the world on the Sim's town floor — the old camp's six
    /// pictures as buildings round a paved plaza, the board's stele, the trophy hall, a lantern gate for a portal and lamps
    /// that multiply as the town grows. Over it, in the screen GUI: a name plate with one state dot per place, the
    /// "going down in N s" strip, the return card and the board and hall windows. Nothing new was drawn for it: every piece
    /// is an act or camp sprite we already had.
    /// </summary>
    public sealed class TownView
    {
        readonly SimWorld _world;
        readonly SpriteCatalog _cat;
        readonly Material _lit, _plain;
        readonly LightRig _lights;
        readonly UiKit _ui;
        readonly Transform _group;
        readonly List<SpriteRenderer> _pool = new List<SpriteRenderer>();
        int _used;

        const int Places = 9, PortalIndex = 9; // the TownSpot places, then the portal
        /// <summary>The picture(s) of each place (index 8 = the portal): hover lights them, a click on any opens the place.</summary>
        readonly List<SpriteRenderer>[] _parts = new List<SpriteRenderer>[Places + 1];
        SpriteRenderer _portalGlow, _portalCore;
        readonly List<(SpriteRenderer sr, float phase, float y)> _bob = new List<(SpriteRenderer, float, float)>();

        // ---------- screen GUI ----------
        readonly RectTransform _plateRoot;
        readonly RectTransform[] _plate = new RectTransform[Places + 1];
        readonly Image[] _plateBack = new Image[Places + 1];
        readonly Text[] _name = new Text[Places + 1], _fn = new Text[Places + 1];
        readonly Image[] _dot = new Image[Places + 1];
        readonly TownReturnCard _card;
        public readonly TownBoard Board;
        public readonly TrophyHall Hall;

        /// <summary>A place clicked: 0–5 open the town window on that station (GameBootstrap), 6 and 7 are handled here.</summary>
        public Action<int> OpenCamp;
        /// <summary>Close every other window first (one window at a time).</summary>
        public Action CloseOthers;
        /// <summary>악몽의 문 clicked: NightmarePanel.Open (the door window, or why it is shut).</summary>
        public Action OpenNightmare;
        /// <summary>The hero went down: whatever window belonged to the town closes.</summary>
        public Action Left;
        public Action<string> Sound;

        int _hover = -1, _visitsSeen;
        bool _wasInTown;
        Vector2 _lastMouse;

        /// <summary>
        /// The nine places and the portal, in TownSpot order: the one set of names the plates and the town window's tabs
        /// both use (critique 11 2.N3: the window had six places under other words).
        /// </summary>
        public static readonly (string name, string fn)[] Labels =
        {
            ("대장장이", "장비 강화"), ("기름 저장고", "방치 시간"), ("지도 제작자", "사냥 방식"), ("모닥불", "환생"),
            ("변환 제단", "변환 · 소켓 · 룬"), ("수상한 행상인", "미확인 장비"), ("게시판", "오늘의 일"), ("전시관", "수집품"), ("악몽의 문", "악몽 던전"), ("포털", ""),
        };

        /// <summary>Screen boxes the plates never print under (the return card, the HUD's skill card): a plate they touch hides.</summary>
        public readonly List<RectTransform> Covers = new List<RectTransform>();
        readonly Vector3[] _corners = new Vector3[4], _coverCorners = new Vector3[4];

        /// <summary>
        /// Critique 11 §6 (8 s and it leaves, and no way to stay on screen): 머무르기 under the portal's plate holds the town
        /// until the portal is clicked or it is switched off. Any input still holds it for the 8 s as before.
        /// </summary>
        bool _stay;
        readonly Button _stayButton;
        readonly Text _stayText;

        // Critique 11 2.11: the plates' second line (22 px greyish brown on a see-through plate) sank into the paving.
        static readonly Color PlateBack = new Color(0.03f, 0.025f, 0.02f, 0.74f), FnInk = new Color(0.8f, 0.74f, 0.64f);

        /// <summary>The return card's screen box (for the plates to keep off it).</summary>
        public RectTransform ReturnCardBox => _card.Box;

        public TownView(Transform root, SimWorld world, SpriteCatalog catalog, Material lit, Material plain, LightRig lights, UiKit ui)
        {
            _world = world;
            _cat = catalog;
            _lit = lit;
            _plain = plain;
            _lights = lights;
            _ui = ui;
            _group = new GameObject("Town").transform;
            _group.SetParent(root, false);
            for (int i = 0; i < _parts.Length; i++) _parts[i] = new List<SpriteRenderer>();

            _plateRoot = UiKit.Rect(ui.Root, "Town Plates", 0f, 0f, 0f, 0f);
            _plateRoot.anchorMin = _plateRoot.anchorMax = _plateRoot.pivot = Vector2.zero;
            _plateRoot.anchoredPosition = Vector2.zero;
            _plateRoot.SetAsFirstSibling(); // under every window and the HUD
            for (int i = 0; i <= Places; i++)
            {
                var p = _plate[i] = UiKit.Rect(_plateRoot, "plate", 0f, 0f, 120f, 30f);
                p.anchorMin = p.anchorMax = Vector2.zero;
                p.pivot = new Vector2(0.5f, 0f);
                _plateBack[i] = UiKit.Fill(p, "back", 0f, 0f, 120f, 30f, PlateBack);
                _dot[i] = ui.Sprite(p, "ui/dot", 6f, 6f, 9f, 9f);
                _dot[i].sprite = UiKit.Disc(ui, 9, 0); // the HUD menu's dot, same size and colour (critique 11)
                _name[i] = UiKit.Label(p, Labels[i].name, 0f, 2f, 120f, 14f, 12, TextAnchor.UpperCenter, UiKit.Ink);
                _name[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                _fn[i] = UiKit.Label(p, Labels[i].fn, 0f, 16f, 120f, 12f, 11, TextAnchor.UpperCenter, FnInk);
                _fn[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            // 머무르기: a small toggle under the portal's plate (it moves with the plate).
            _stayButton = ui.Button(_plate[PortalIndex], "머무르기", 0f, 33f, 96f, 18f, () => { _stay = !_stay; Sound?.Invoke("ui_open"); if (_stay) _world.HoldTown(); });
            _stayText = _stayButton.GetComponentInChildren<Text>();
            _stayText.fontSize = 11;

            _card = new TownReturnCard(ui);
            Board = new TownBoard(ui, world);
            Hall = new TrophyHall(ui, world);
            SetGui(false);
        }

        // ---------- the diorama (WorldView.BuildFloor calls these) ----------

        public void Hide()
        {
            _group.gameObject.SetActive(false);
        }

        /// <summary>Lays the town out again (on every arrival: the lamps follow the town's growth).</summary>
        public void Build()
        {
            _group.gameObject.SetActive(true);
            for (int i = 0; i < _pool.Count; i++) _pool[i].gameObject.SetActive(false);
            _used = 0;
            foreach (var l in _parts) l.Clear();
            _bob.Clear();

            // Paving: a round stone plaza (carved slabs round the fire) and the road to the gate, over act I's sand. Only the
            // crypt kit's plain and carved slabs — its mossy and bloody ones would read as the dungeon.
            var plain = Stones("tile_0", "tile_1"); // 10 and 11 read as rubble in a plaza
            var carved = Stones("tile_12", "tile_13");
            var plaza = new Vec2(7.9f, 7.9f);
            for (int y = 1; y <= 14; y++)
            for (int x = 1; x <= 14; x++)
            {
                float dx = x + 0.5f - plaza.X, dy = y + 0.5f - plaza.Y;
                bool square = dx * dx + dy * dy <= 2.85f * 2.85f;
                bool road = Math.Abs(x - y) <= 1 && x + y >= 16;
                if (!square && !road || plain.Count == 0) continue;
                var t = Put("tile/floor", new Vec2(x + 0.5f, y + 0.5f), fixedOrder: -29995);
                if (t == null) continue;
                bool heart = (x == 7 || x == 8) && (y == 7 || y == 8);
                t.sprite = heart && carved.Count > 0 ? carved[(x + y) % carved.Count] : plain[(x * 7 + y * 13) % plain.Count];
                t.color = new Color(0.95f, 0.9f, 0.82f);
            }

            var S = TownMap.Spots;
            // 대장장이: the forge, an anvil and the quench trough.
            Part(0, Put("prop/camp_blacksmith_forge", S[0]));
            Part(0, Put("prop4/anvil", S[0] + new Vec2(1.5f, 1.3f)));
            Put("prop4/quench_trough", S[0] + new Vec2(1.2f, -1.6f));
            Light(S[0], new Color(1f, 0.48f, 0.18f), 1.0f, 2.6f, 0.8f, 0.4f);
            // 기름 저장고 with jars of oil beside it.
            Part(1, Put("prop/camp_oil_store", S[1]));
            Put("prop_sand/buried_jar", S[1] + new Vec2(1.3f, 1.2f));
            Put("prop4/ember_barrel", S[1] + new Vec2(0.9f, -1.5f));
            Light(S[1], new Color(1f, 0.72f, 0.3f), 0.6f, 1.8f, 0.3f, 0.3f);
            // 지도 제작자.
            Part(2, Put("prop/camp_cartographer_table", S[2]));
            Put("prop5/star_chart_disc", S[2] + new Vec2(1.4f, 1.1f));
            // 모닥불 in the plaza's heart, a bench before it.
            Part(3, Put("prop/camp_campfire", S[3]));
            Put("prop2/pew", S[3] + new Vec2(-1.3f, 0.6f));
            Light(S[3], new Color(1f, 0.55f, 0.22f), 1.3f, 3.6f, 1f, 0.3f);
            // 변환 제단 between two candelabra.
            Part(4, Put("prop/shrine_altar", S[4]));
            Put("prop2/candelabra", S[4] + new Vec2(-1.1f, 0.3f));
            Put("prop2/candelabra", S[4] + new Vec2(1.2f, 0.2f));
            Put("prop2/holy_water_font", S[4] + new Vec2(0.4f, 1.5f));
            Light(S[4], new Color(0.55f, 0.72f, 1f), 0.95f, 2.8f, 0.15f, 0.35f);
            Light(S[4] + new Vec2(-1.1f, 0.3f), new Color(1f, 0.82f, 0.55f), 0.7f, 2.0f, 0.6f, 0.7f);
            // 수상한 행상인: the old camp tent is his stall, his cart beside it.
            Part(5, Put("prop/camp_tent", S[5]));
            Part(5, Put("prop/merchant", S[5] + new Vec2(-1.4f, 0.8f)));
            Put("prop3/refugee_cart", S[5] + new Vec2(0.6f, 1.9f));
            Light(S[5] + new Vec2(-1.4f, 0.8f), new Color(1f, 0.8f, 0.55f), 0.6f, 1.8f, 0.5f, 0.5f);
            // 게시판: the pilgrims' stele, a torn banner by it.
            Part(6, Put("prop_sand/pilgrim_stele", S[6]));
            Put("prop_sand/tattered_banner", S[6] + new Vec2(-1.0f, -1.2f));
            // 전시관: the hourglass statue keeps the shelves; two pedestals carry the latest finds.
            Part(7, Put("prop_sand/hourglass_statue", S[7]));
            var pedestals = new[] { S[7] + new Vec2(2.0f, 0.2f), S[7] + new Vec2(0.2f, 2.0f) };
            for (int i = 0; i < pedestals.Length; i++)
            {
                Part(7, Put("prop_sand/column_stump", pedestals[i]));
                var t = i < _world.Trophies.Count ? _world.Trophies[_world.Trophies.Count - 1 - i] : null;
                var icon = t != null ? TrophyHall.IconKey(t) : null;
                if (icon != null && _cat.Has(icon))
                {
                    var sr = Put(icon, pedestals[i], bias: 30, lift: 0.85f);
                    float h = sr.sprite.bounds.size.y;
                    if (h > 0f) sr.transform.localScale = Vector3.one * (0.55f / h);
                    sr.sharedMaterial = _plain;
                    _bob.Add((sr, i * 1.7f, sr.transform.localPosition.y));
                    Light(pedestals[i], new Color(1f, 0.75f, 0.4f), 0.55f, 1.4f, 0.1f, 1.0f);
                }
            }
            // The well, crates and the cliff-side banners.
            var well = Put("prop_jungle/mossy_well", new Vec2(11.6f, 7.4f));
            if (well != null) well.color = new Color(0.95f, 0.85f, 0.7f);
            Put("prop_sand/tattered_banner", new Vec2(1.3f, 8.4f));
            Put("prop_sand/tattered_banner", new Vec2(8.4f, 1.3f));
            Put("prop_sand/sandstone_boulder", new Vec2(1.6f, 13.4f));
            Put("prop3/refugee_pack", new Vec2(5.6f, 11.4f));
            Put("prop_sand/buried_jar", new Vec2(11.0f, 5.4f));

            // P2-1 마을 단계: lamps along the road and the plaza, lit three plus one per facility level the town has bought.
            var lamps = new[]
            {
                new Vec2(11.2f, 12.9f), new Vec2(12.9f, 11.2f), new Vec2(5.4f, 9.9f), new Vec2(9.9f, 5.4f),
                new Vec2(8.6f, 12.4f), new Vec2(12.4f, 8.6f), new Vec2(4.6f, 4.6f), new Vec2(6.8f, 13.6f),
            };
            int lit = Mathf.Clamp(3 + _world.OilStoreLevel + _world.CartographerLevel + Mathf.Min(1, _world.Hero.Rebirths), 3, lamps.Length);
            for (int i = 0; i < lamps.Length; i++)
            {
                var sr = Put("prop_sand/dry_torch_stand", lamps[i]);
                if (sr == null) continue;
                if (i < lit) Light(lamps[i], new Color(1f, 0.74f, 0.42f), 1.1f, 3.2f, 0.9f, 0.5f);
                else sr.color = new Color(0.5f, 0.45f, 0.42f);
            }

            // The lantern gate: a shaft of light between two lanterns, a warm pool on the ground.
            var portal = TownMap.Portal;
            _portalCore = Put("prop_sand/light_shaft", portal);
            Part(PortalIndex, _portalCore);
            Part(PortalIndex, Put("prop5/lantern_first", portal + new Vec2(-1.1f, 0.6f)));
            Part(PortalIndex, Put("prop5/lantern_first", portal + new Vec2(0.6f, -1.1f)));
            _portalGlow = Put("fx/disc", portal, fixedOrder: -29980);
            if (_portalGlow != null)
            {
                _portalGlow.sharedMaterial = _plain;
                _portalGlow.transform.localScale = new Vector3(1.9f, 0.95f, 1f);
            }
            Light(portal, new Color(1f, 0.86f, 0.58f), 1.4f, 3.4f, 0.15f, 0.7f);

            // 악몽의 문: the crypt's portcullis in the corner of the right cliff, an abyss obelisk beside it, a void pool before
            // it — violet and crimson against the town's amber. Shut (dim, unlit) until the account reaches 통합 100.
            var gate = S[(int)TownSpot.NightGate];
            bool open = _world.NightmareUnlocked;
            var shade = open ? Color.white : new Color(0.5f, 0.47f, 0.52f);
            foreach (var sr in new[] { Put("prop/portcullis_gate", gate), Put("prop5/obelisk", gate + new Vec2(-1.2f, 0.4f)), Put("prop5/void_pool", gate + new Vec2(0.5f, 1.3f)) })
                if (sr != null) { sr.color = shade; Part((int)TownSpot.NightGate, sr); }
            if (open)
            {
                Light(gate, new Color(0.95f, 0.22f, 0.3f), 1.1f, 2.6f, 0.35f, 0.5f);
                Light(gate + new Vec2(-1.2f, 0.4f), new Color(0.68f, 0.45f, 1f), 0.9f, 2.4f, 0.15f, 1.1f);
                Light(gate + new Vec2(0.5f, 1.3f), new Color(0.6f, 0.4f, 1f), 0.6f, 1.6f, 0.2f, 0.1f);
            }
            Light(portal + new Vec2(-1.1f, 0.6f), new Color(1f, 0.8f, 0.55f), 0.5f, 1.4f, 0.5f, 0.3f);
            Light(portal + new Vec2(0.6f, -1.1f), new Color(1f, 0.8f, 0.55f), 0.5f, 1.4f, 0.5f, 0.3f);
        }

        readonly Dictionary<string, Sprite> _stones = new Dictionary<string, Sprite>();

        /// <summary>The crypt floor's slabs by file name (the catalog keeps them as one key with variants).</summary>
        List<Sprite> Stones(params string[] names)
        {
            if (_stones.Count == 0)
                for (int i = 0; i < 32; i++)
                {
                    var sp = _cat.Get("tile/floor", i);
                    if (sp != null && !_stones.ContainsKey(sp.name)) _stones[sp.name] = sp;
                }
            var list = new List<Sprite>();
            foreach (var n in names) if (_stones.TryGetValue(n, out var sp)) list.Add(sp);
            return list;
        }

        void Part(int place, SpriteRenderer sr) { if (sr != null) _parts[place].Add(sr); }

        void Light(Vec2 cell, Color c, float intensity, float radius, float flicker, float lift) =>
            _lights.AddProp(IsoProjection.ToWorld(cell) + new Vector3(0f, lift, 0f), c, intensity, radius, flicker);

        SpriteRenderer Put(string key, Vec2 cell, int bias = 0, float lift = 0f, int fixedOrder = 0, int variant = 0)
        {
            if (!_cat.Has(key)) return null;
            SpriteRenderer sr;
            if (_used < _pool.Count) sr = _pool[_used];
            else
            {
                sr = new GameObject("town").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(_group, false);
                _pool.Add(sr);
            }
            _used++;
            sr.gameObject.SetActive(true);
            var world = IsoProjection.ToWorld(cell);
            sr.transform.localPosition = world + new Vector3(0f, lift, 0f);
            sr.transform.localScale = Vector3.one;
            sr.sprite = _cat.Get(key, variant);
            sr.sharedMaterial = _lit;
            sr.color = Color.white;
            sr.flipX = false;
            sr.sortingOrder = fixedOrder != 0 ? fixedOrder : IsoProjection.SortOrder(world, bias);
            return sr;
        }

        // ---------- every frame ----------

        /// <summary>The fixed diorama view: the same 8.9 world units of height on every screen (1080p: ×1.9).</summary>
        // 11-25 capture: at ×0.95 the back cliff ran under the top lines and the gate under the skill bar. ×0.77 keeps the
        // whole town between the HUD's top lines (≈7% of the height) and the bone bar (≈18%).
        public static float Zoom() => Screen.height / 540f * 0.77f;
        /// <summary>The camera's still point: the middle of the town, raised for the buildings on the back walls.</summary>
        public static Vector3 CameraTarget => new Vector3(0f, -3.2f, 0f);

        public bool WindowOpen => Board.Visible || Hall.Visible;

        public void CloseWindows()
        {
            if (Board.Visible) Board.Toggle();
            if (Hall.Visible) Hall.Toggle();
        }

        /// <summary>Esc / right click: the town's own window closes. True when one did.</summary>
        public bool Escape()
        {
            if (!WindowOpen) return false;
            CloseWindows();
            return true;
        }

        public void OpenPlace(int i)
        {
            if (!_world.InTown) return;
            if (i == PortalIndex) { _world.LeaveTown(); return; }
            _world.TownWalkTo((TownSpot)i);
            Sound?.Invoke("ui_open");
            if (i < 6) { CloseWindows(); OpenCamp?.Invoke(i); return; }
            if (i == (int)TownSpot.NightGate) { CloseWindows(); CloseOthers?.Invoke(); OpenNightmare?.Invoke(); return; }
            CloseOthers?.Invoke();
            if (i == 6) { if (Hall.Visible) Hall.Toggle(); if (!Board.Visible) Board.Toggle(); }
            else { if (Board.Visible) Board.Toggle(); if (!Hall.Visible) Hall.Toggle(); }
        }

        /// <summary>A click in the world: the place under the pointer opens. False when there is none (the click goes on).</summary>
        public bool Click()
        {
            if (!_world.InTown || _hover < 0) return false;
            OpenPlace(_hover);
            return true;
        }

        /// <summary>
        /// Before the world takes input: the date for the board, the stay held while the player does anything, the hover,
        /// arrivals and departures. <paramref name="windowOpen"/>: some window is up over the town.
        /// </summary>
        /// <param name="cardCovered">Something else holds the top of the screen (a legendary's reveal card): the return card waits.</param>
        public void Update(Camera cam, Vector2 mouse, bool overGui, bool anyInput, bool windowOpen, bool hidden, bool cardCovered = false)
        {
            var now = DateTime.Now;
            _world.SetToday(now.Year * 10000 + now.Month * 100 + now.Day);
            bool inTown = _world.InTown;
            if (inTown && _world.TownVisits != _visitsSeen)
            {
                _visitsSeen = _world.TownVisits;
                var r = _world.LastTownReport;
                // A trip worth a card: a boss, a fall, or a requested return after some hunting (11-25 capture: a 0-kill card read as noise).
                if (r != null && r.Reason != TownReason.Return && (r.Reason != TownReason.Request || r.Kills > 0)) _card.Show(r, _world);
                var at = IsoProjection.ToWorld(TownMap.Portal);
                _lights.FlashAt(at + new Vector3(0f, 0.6f, 0f), new Color(1f, 0.85f, 0.55f), 2.4f, 4.5f, 0.9f);
                _lights.Glow(at + new Vector3(0f, 0.8f, 0f), new Color(1f, 0.85f, 0.55f), 2.4f, 0.5f, 0.7f);
                Sound?.Invoke("camp_open");
            }
            if (!inTown && _wasInTown)
            {
                CloseWindows();
                _card.Hide();
                Left?.Invoke();
                _hover = -1;
                _stay = false; // each visit starts on the clock again
            }
            _wasInTown = inTown;
            if (!inTown) { SetGui(false); return; }

            bool moved = (mouse - _lastMouse).sqrMagnitude > 4f;
            _lastMouse = mouse;
            if (_stay || anyInput || moved || windowOpen || WindowOpen || _card.Hovered) _world.HoldTown();

            // Hover: the front-most picture under the pointer.
            int hover = -1;
            if (!overGui && !windowOpen && !WindowOpen && !hidden)
            {
                var p = WorldPresenter.ScreenToWorld(cam, mouse);
                int best = int.MinValue;
                for (int i = 0; i <= Places; i++)
                    foreach (var sr in _parts[i])
                    {
                        var b = sr.bounds;
                        if (p.x < b.min.x || p.x > b.max.x || p.y < b.min.y + b.size.y * 0.08f || p.y > b.max.y - b.size.y * 0.04f) continue;
                        if (sr.sortingOrder > best) { best = sr.sortingOrder; hover = i; }
                    }
            }
            _hover = hover;
            SetGui(!hidden && !windowOpen && !WindowOpen);
            _card.Cover(hidden || windowOpen || WindowOpen || cardCovered);
        }

        void SetGui(bool on)
        {
            _plateRoot.gameObject.SetActive(on);
            if (!_world.InTown) _card.Hide();
        }

        /// <summary>After the camera has moved: plates over their buildings, the dots, the gate's breath.</summary>
        public void Render(Camera cam, float time)
        {
            Board.Render();
            Hall.Render();
            _card.Render(_world);
            if (!_world.InTown) return;

            for (int i = 0; i <= Places; i++)
            {
                bool hov = i == _hover;
                var tint = hov ? Color.white : new Color(0.9f, 0.88f, 0.85f);
                if (i == (int)TownSpot.NightGate && !_world.NightmareUnlocked) tint = new Color(0.5f, 0.47f, 0.52f); // shut: in shadow
                foreach (var sr in _parts[i]) if (sr != null) sr.color = tint;
            }
            if (_portalGlow != null)
                _portalGlow.color = new Color(1f, 0.82f, 0.5f, 0.32f + 0.12f * Mathf.Sin(time * 2.2f) + (_hover == PortalIndex ? 0.2f : 0f));
            foreach (var (sr, phase, y) in _bob) // the finds float over their pedestals, on whole art pixels
            {
                var pos = sr.transform.localPosition;
                sr.transform.localPosition = new Vector3(pos.x, y + Mathf.Round(Mathf.Sin(time * 1.6f + phase) * 2f) / 64f, pos.z);
            }

            if (!_plateRoot.gameObject.activeSelf) return;
            float scale = Mathf.Max(0.01f, _ui.Scale);
            for (int i = 0; i <= Places; i++)
            {
                var parts = _parts[i];
                if (parts.Count == 0) { _plate[i].gameObject.SetActive(false); continue; }
                _plate[i].gameObject.SetActive(true);
                // Above the tallest picture of the place, centred on its first one.
                var top = parts[0].bounds;
                // critique 14 12: the night gate's plate stands over the door itself, not over the obelisk beside it (the tallest picture).
                if (i != (int)TownSpot.NightGate) foreach (var sr in parts) top.Encapsulate(sr.bounds);
                var vp = cam.WorldToViewportPoint(new Vector3(parts[0].bounds.center.x, top.max.y + 0.06f, 0f));
                var at = new Vector2(Mathf.Round(vp.x * Screen.width / scale), Mathf.Round(vp.y * Screen.height / scale));
                _plate[i].anchoredPosition = at;

                int dot = i < Places ? _world.TownDot((TownSpot)i) : 0;
                string label = Labels[i].name;
                string fn = i == PortalIndex ? PortalLine() : Labels[i].fn;
                if (i == (int)TownSpot.Peddler) fn = _world.PeddlerNew ? "새 물건 입고" : $"입고까지 보스 {_world.PeddlerBossesLeft}";
                if (i == (int)TownSpot.Board && _world.BoardDay != 0) fn = _world.BoardClaimed ? "오늘 상자 수령" : $"오늘 {Mathf.Min(_world.BoardPoints, SimWorld.BoardGoal)} / {SimWorld.BoardGoal}점";
                if (i == (int)TownSpot.OilStore) fn = $"오프라인 {Mathf.RoundToInt((float)(_world.OfflineCapSeconds / 3600.0))}시간";
                bool shut = i == (int)TownSpot.NightGate && !_world.NightmareUnlocked;
                if (shut) fn = Edition.Demo ? Edition.LockedLine : $"통합 레벨 {SimWorld.IntegratedCap}에 열림";
                else if (i == (int)TownSpot.NightGate) fn = $"통합 레벨 {SimWorld.IntegratedCap} 달성 · 열림"; // not the makers' "엔드게임" (critique 11 2.N4)
                bool hov = i == _hover;
                // Critique 11: one mark, as on the HUD menu — the red dot, only where there is something to do. A new line of
                // talk (the old white dot) lights the plate's second line instead.
                bool todo = dot == 2;
                _name[i].text = label;
                _name[i].color = hov ? UiKit.Gold : shut ? UiKit.Dim : todo ? new Color(1f, 0.9f, 0.7f) : UiKit.Ink;
                _fn[i].text = fn;
                _fn[i].color = shut ? UiKit.Dim : dot == 1 ? UiKit.Ink : FnInk;
                float w = Mathf.Max(_name[i].preferredWidth, _fn[i].preferredWidth) + (todo ? 30f : 18f);
                w = Mathf.Ceil(w / 2f) * 2f;
                _plate[i].sizeDelta = new Vector2(w, 30f);
                _plateBack[i].rectTransform.sizeDelta = new Vector2(w, 30f);
                _plateBack[i].color = hov ? new Color(0.16f, 0.11f, 0.06f, 0.86f) : PlateBack;
                float textX = todo ? 8f : 0f;
                _name[i].rectTransform.anchoredPosition = new Vector2(textX, -2f);
                _name[i].rectTransform.sizeDelta = new Vector2(w - textX, 14f);
                _fn[i].rectTransform.anchoredPosition = new Vector2(textX, -16f);
                _fn[i].rectTransform.sizeDelta = new Vector2(w - textX, 12f);
                _dot[i].enabled = todo;
                if (todo)
                {
                    _dot[i].color = UiKit.Dot;
                    _dot[i].rectTransform.anchoredPosition = new Vector2(7f, -11f);
                }
                if (i == PortalIndex)
                {
                    _stayText.text = _stay ? "머무는 중 · 해제" : "머무르기";
                    _stayText.color = _stay ? UiKit.Gold : UiKit.Ink;
                    ((RectTransform)_stayButton.transform).anchoredPosition = new Vector2(Mathf.Round((w - 96f) / 2f), -33f);
                }
                // Nothing prints a plate under the return card or the HUD's skill card (critique 11 2.22 / 2.N4).
                if (Covered(_plate[i], i == PortalIndex ? 22f : 0f)) _plate[i].gameObject.SetActive(false);
            }
        }

        /// <summary>The plate (with <paramref name="below"/> px of its toggle under it) touches a cover that is up.</summary>
        bool Covered(RectTransform plate, float below)
        {
            plate.GetWorldCorners(_corners); // overlay canvas: screen pixels
            float x0 = _corners[0].x, x1 = _corners[2].x, y1 = _corners[1].y, y0 = _corners[0].y - below * Mathf.Max(0.01f, _ui.Scale);
            foreach (var c in Covers)
            {
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                var g = c.GetComponentInParent<CanvasGroup>();
                if (g != null && g.alpha <= 0.01f) continue;
                c.GetWorldCorners(_coverCorners);
                if (x1 < _coverCorners[0].x || x0 > _coverCorners[2].x || y1 < _coverCorners[0].y || y0 > _coverCorners[1].y) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The portal's plate carries the stay (it used to be a strip over the skill bar, which covered the gate itself):
        /// where it leads, and the seconds left once the player lets go. A click on the gate goes down at once.
        /// </summary>
        string PortalLine()
        {
            string where = $"막 {_world.ActNow.Numeral} {_world.FloorInAct + 1}층";
            if (_stay) return $"머무는 중 · 클릭 시 {where}으로"; // critique 11 §6: the state of the stay on screen
            if (_world.TownLeaving) return $"{where}으로 내려가는 중";
            return _world.TownStayLeft < _world.StayTicks * SimWorld.Dt - 0.15
                ? $"<color=#ffcf5a>{Mathf.CeilToInt((float)_world.TownStayLeft)}초</color> 뒤 {where}으로 · 클릭 시 즉시"
                : $"{where}으로 내려가기";
        }

    }
}
