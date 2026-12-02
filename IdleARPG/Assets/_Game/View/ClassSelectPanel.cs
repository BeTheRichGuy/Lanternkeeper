using System;
using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 캐릭터 선택 (GDD §7.1: 4 classes, each its own character and save), 12-02 at the campfire
    /// (docs/specs/2026-12-02-main-menu.md §2, after Diablo II): the four stand around a fire in the dark and watch it. Hover
    /// turns one to face you; a click or 1–4 walks that one round the fire to the front and opens its card on the right;
    /// 시작하기, Enter or a second click on the one in front chooses (<see cref="OnPick"/>). At first launch, and any time from
    /// 설정 → 캐릭터 선택.
    /// </summary>
    public sealed class ClassSelectPanel
    {
        // The scene in art pixels (the class sprites' own), drawn at 2 UI units per art pixel: 1280×720 UI, ×3 at 1080p.
        const float SceneW = 640f, SceneH = 360f, K = 2f, WalkSpeed = 120f;
        static readonly Vector2 Fire = new Vector2(320f, 200f), Front = new Vector2(320f, 300f);
        static readonly Vector2[] Slots = { new Vector2(190f, 212f), new Vector2(262f, 160f), new Vector2(378f, 160f), new Vector2(450f, 212f) };
        // The way round the fire to the front, on each side (no one walks through it).
        static readonly Vector2 WayLeft = new Vector2(232f, 262f), WayRight = new Vector2(408f, 262f);
        const float PanelX = 980f, PanelY = 130f, PanelW = 280f, PanelH = 440f, FeetBelowCentre = 30f;

        readonly RectTransform _root, _bodies, _fireGroup, _panel;
        readonly Image _pool, _flame;
        readonly Sprite[] _flameFrames;
        readonly float _flameFps;
        readonly Motes _embers;
        readonly UiKit _ui;
        readonly Text[] _status = new Text[4];
        readonly RectTransform[] _plates = new RectTransform[4];
        readonly GameObject _back;
        readonly Text _intro, _pName, _pTag, _pRole, _pGear, _pSkillHead, _pAxis, _pStatus, _pRecommend, _pStart;
        readonly Image _pRule2;
        readonly Button _pDelete;
        float _t;
        int _hover = -1, _sel = -1;
        string _current;
        Func<string, string> _statusOf;

        sealed class Body
        {
            public RectTransform Rt, Hit;
            public Image Img, Pool;
            public Vector2 Pos;
            public readonly List<Vector2> Path = new List<Vector2>();
            public int Dir;
            public float AnimT;
        }
        readonly Body[] _heroes = new Body[4];

        public bool Visible { get; private set; }
        const string IntroHint = "<color=#8a8178>영웅에게 마우스를 올리면 직업 소개가 나옵니다.</color>";
        /// <summary>Opened from the game (not the first launch): Esc or 돌아가기 closes it.</summary>
        public bool Closable { get; private set; }
        public Action<string> OnPick;
        /// <summary>P2-36: the 삭제 button on a class that has a character (the game asks, then moves the save to the trash).</summary>
        public Action<string> OnDelete;
        /// <summary>P2-36: the 휴지통 button; the game answers with <see cref="ShowTrash"/>.</summary>
        public Action OnTrash;
        readonly Text _trashLabel;
        readonly RectTransform _trashBox;
        RectTransform _trashRows;
        Text _trashNote;

        static readonly (string id, string portrait, string role, string axis)[] Classes =
        {
            ("ashknight",  "portrait/ember_knight_B_lantern",      "전사 — 대검을 들고 적진 한가운데로",         "휠윈드 · 잿불 베기 · 잿더미 도약"),
            ("oathknight", "portrait/oath_knight_E_unveiled", "성기사 — 방패와 신성한 번개로 버틴다",             "축복의 망치 · 열성 · 천벌"),
            ("windhunter", "portrait/wind_hunter_A_hooded_ranger",  "궁수 — 거리를 두고 화살을 퍼붓는다",         "속사 · 갈래 화살 · 화살비"),
            ("starseer",   "portrait/star_seer_A_astrologer",       "마법사 — 화염·냉기·번개를 다룬다",          "화염구 · 얼음 화살 · 연쇄 번개"),
        };

        /// <summary>Puts a label at its own place or <paramref name="under"/>, whichever is lower; returns its bottom.</summary>
        static float Flow(Text t, float y, float under)
        {
            y = Mathf.Max(y, under);
            var rt = t.rectTransform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -y);
            return y + Mathf.Max(rt.sizeDelta.y > 20f ? 0f : rt.sizeDelta.y, t.preferredHeight);
        }

        /// <summary>무기 · 갑옷 · 자원 per class: base weapon and armor kinds from ItemData, resource names from the GameText glossary.</summary>
        static string Gear(string id)
        {
            switch (id)
            {
                case "oathknight": return $"철퇴 · 판금 · 자원 {ResourceOf(id)}";
                case "windhunter": return $"활 · 가죽 · 자원 {ResourceOf(id)}";
                case "starseer": return $"지팡이 · 로브 · 자원 {ResourceOf(id)}";
                default: return $"대검 · 판금 · 자원 {ResourceOf(id)}";
            }
        }

        /// <summary>The class resource's name, as the card and the HUD's thin bar both say it (loop 4).</summary>
        public static string ResourceOf(string id)
        {
            switch (id)
            {
                case "oathknight": return "맹세";
                case "windhunter": return "집중";
                case "starseer": return "예지"; // 11-26: "시간 13%" read as a time limit (critique 12 #27)
                default: return "열기";
            }
        }

        public ClassSelectPanel(UiKit ui)
        {
            _ui = ui;
            _root = UiKit.Rect(ui.Root, "Class Select", 0f, 0f, 0f, 0f);
            _root.anchorMin = Vector2.zero; _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;
            _root.gameObject.AddComponent<Image>().color = new Color(0.014f, 0.011f, 0.014f, 1f); // night; the hunt waits unseen

            // ---- the scene (art pixels, scaled ×2) ----
            var scene = UiKit.Centered(_root, "campfire", SceneW, SceneH);
            scene.localScale = new Vector3(K, K, 1f);
            _pool = UiKit.Fill(scene, "fire light", Fire.x - 230f, Fire.y - 150f, 460f, 300f, new Color(1f, 0.55f, 0.25f, 0.3f));
            _pool.sprite = UiKit.Glow(ui, 64);
            if (ui.Catalog.Has("prop/camp_tent")) ui.Sprite(scene, "prop/camp_tent", 118f, 92f, 64f, 64f).color = new Color(0.42f, 0.38f, 0.36f);
            var pools = UiKit.Rect(scene, "feet lights", 0f, 0f, SceneW, SceneH);
            _bodies = UiKit.Rect(scene, "bodies", 0f, 0f, SceneW, SceneH);
            _fireGroup = UiKit.Rect(_bodies, "fire", Fire.x - 32f, Fire.y - 32f, 64f, 64f);
            ui.Sprite(_fireGroup, "prop/camp_campfire", 0f, 0f, 64f, 64f);
            // The fire burns: the burning status's looping flames over the logs (the fire art alone stood still).
            if (ui.Catalog.TryGetClip("vfx/pvfx_status_burning/whole", out _flameFrames, out _flameFps, out _))
            {
                _flame = UiKit.Fill(_fireGroup, "flame", 8f, -22f, 48f, 64f, Color.white);
                _flame.sprite = _flameFrames[0];
            }
            for (int i = 0; i < 4; i++)
            {
                var h = _heroes[i] = new Body();
                h.Pool = UiKit.Fill(pools, "feet light", 0f, 0f, 48f, 16f, new Color(1f, 0.7f, 0.4f, 0f));
                h.Pool.sprite = UiKit.Glow(ui, 64);
                h.Img = ui.Sprite(_bodies, "hero/" + Classes[i].id, 0f, 0f, 64f, 64f);
                h.Img.preserveAspect = false;
                h.Rt = h.Img.rectTransform;
                h.Rt.pivot = new Vector2(0.5f, 0.5f); // the frame's centre: a mirrored frame flips about it
            }
            _embers = new Motes(scene, 30, 1f, 31)
            {
                Spawn = r => Fire + new Vector2((float)r.NextDouble() * 18f - 9f, -6f - (float)r.NextDouble() * 6f),
                Velocity = new Vector2(0f, -26f), Jitter = new Vector2(6f, 10f),
                LifeMin = 1.2f, LifeMax = 2.8f, Sway = 5f, Twinkle = 0.35f,
                ColorA = new Color(1f, 0.85f, 0.4f, 1f), ColorB = new Color(1f, 0.38f, 0.12f, 0.9f),
            };

            // ---- words and hit areas (UI units over the same 1280×720) ----
            var box = UiKit.Centered(_root, "words", SceneW * K, SceneH * K);
            UiKit.Label(box, "직업 선택", 0f, 22f, box.sizeDelta.x, 22f, 16, TextAnchor.UpperCenter, UiKit.Gold, title: true);
            UiKit.Label(box, Edition.Demo ? "클릭하거나 1~4로 고르세요. 데모에서는 캐릭터 하나만 키울 수 있고, 정식판에서 그대로 이어집니다."
                : "클릭하거나 1~4로 고르세요. 직업마다 캐릭터가 따로 저장되며, 게임 메뉴(Esc)나 타이틀에서 언제든 바꿀 수 있습니다.",
                200f, 48f, box.sizeDelta.x - 400f, 14f, 12, TextAnchor.UpperCenter, UiKit.Dim);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                string id = Classes[i].id;
                var s = Slots[i] * K;
                _plates[i] = UiKit.Rect(box, "plate", s.x - 80f, s.y + 4f, 160f, 36f);
                UiKit.Label(_plates[i], "<color=#8a8178>" + (i + 1) + "</color>  " + SkillBook.ClassName(id), 0f, 0f, 160f, 18f, 14, TextAnchor.UpperCenter, new Color(0.95f, 0.88f, 0.75f), title: true);
                _status[i] = UiKit.Label(_plates[i], "새 캐릭터", 0f, 18f, 160f, 14f, 12, TextAnchor.UpperCenter, UiKit.Gold);
                var hit = UiKit.Fill(box, "hit " + id, 0f, 0f, 72f, 116f, Color.clear);
                hit.raycastTarget = true;
                _heroes[i].Hit = hit.rectTransform;
                var p = hit.gameObject.AddComponent<UiPointer>();
                p.Enter = () => { _hover = index; UiKit.Play(UiKit.UiSound.Hover); };
                p.Exit = () => { if (_hover == index) _hover = -1; };
                p.LeftClick = () => Select(index);
            }
            _intro = UiKit.Label(box, IntroHint, 190f, 640f, box.sizeDelta.x - 380f, 46f, 12, TextAnchor.UpperCenter, new Color(0.86f, 0.82f, 0.75f));
            _back = ui.Button(box, "돌아가기 (Esc)", 24f, 20f, 140f, 22f, () => Show(false)).gameObject;
            var trash = ui.Button(box, "휴지통", box.sizeDelta.x - 24f - 130f, 20f, 130f, 22f, () => OnTrash?.Invoke());
            _trashLabel = trash.GetComponentInChildren<Text>();

            // ---- the chosen one's card (right) ----
            _panel = UiKit.Rect(box, "card", PanelX, PanelY, PanelW, PanelH);
            UiKit.Fill(_panel, "body", 0f, 0f, PanelW, PanelH, new Color(0.05f, 0.045f, 0.045f, 0.94f));
            var frame = ui.Sprite(_panel, "ui/ui2_window_iron", -4f, -4f, PanelW + 8f, PanelH + 8f, sliced: true);
            frame.preserveAspect = false;
            _pName = UiKit.Label(_panel, "", 0f, 18f, PanelW, 20f, 16, TextAnchor.UpperCenter, UiKit.Gold, title: true);
            _pTag = UiKit.Label(_panel, "", 0f, 42f, PanelW, 14f, 12, TextAnchor.UpperCenter, UiKit.Dim);
            UiKit.Fill(_panel, "rule", 24f, 64f, PanelW - 48f, 1f, UiKit.Line);
            _pRole = UiKit.Label(_panel, "", 16f, 74f, PanelW - 32f, 40f, 12, TextAnchor.UpperCenter, new Color(0.82f, 0.76f, 0.68f));
            _pGear = UiKit.Label(_panel, "", 12f, 118f, PanelW - 24f, 14f, 12, TextAnchor.UpperCenter, new Color(0.78f, 0.75f, 0.66f));
            _pSkillHead = UiKit.Label(_panel, "대표 스킬", 12f, 142f, PanelW - 24f, 14f, 12, TextAnchor.UpperCenter, UiKit.Dim);
            _pAxis = UiKit.Label(_panel, "", 16f, 158f, PanelW - 32f, 52f, 12, TextAnchor.UpperCenter, new Color(0.6f, 0.75f, 0.9f));
            _pRule2 = UiKit.Fill(_panel, "rule", 24f, 218f, PanelW - 48f, 1f, UiKit.Line);
            _pStatus = UiKit.Label(_panel, "", 8f, 228f, PanelW - 16f, 14f, 12, TextAnchor.UpperCenter, UiKit.Gold);
            _pRecommend = UiKit.Label(_panel, "", 16f, 252f, PanelW - 32f, 44f, 12, TextAnchor.UpperCenter, new Color(0.62f, 0.86f, 0.55f));
            var start = ui.Button(_panel, "시작하기", (PanelW - 220f) / 2f, PanelH - 104f, 220f, 36f, Confirm);
            _pStart = start.GetComponentInChildren<Text>();
            _pStart.fontSize = 14;
            _pStart.color = UiKit.Gold;
            _pStart.rectTransform.anchoredPosition += new Vector2(0f, 3f);
            UiKit.Label(_panel, "<color=#8a8178>Enter 또는 영웅을 다시 클릭</color>", 0f, PanelH - 62f, PanelW, 14f, 12, TextAnchor.UpperCenter, UiKit.Dim);
            _pDelete = ui.Button(_panel, "삭제", PanelW - 64f, PanelH - 30f, 52f, 18f, () => { if (_sel >= 0) OnDelete?.Invoke(Classes[_sel].id); });
            _panel.gameObject.SetActive(false);

            _trashBox = BuildTrashBox();
            Show(false);
        }

        /// <summary>Opens the screen with each class's character (from <paramref name="status"/>: "Lv 23 · 3막 5층", or null
        /// for none yet); the one in play stands in front already. <paramref name="locked"/>: the demo's shut classes (Edition),
        /// which say 정식판에서 열립니다 instead.</summary>
        public void Open(string current, Func<string, string> status, bool closable, Func<string, bool> locked = null)
        {
            Closable = closable;
            _back.SetActive(closable);
            _statusOf = status;
            _current = closable ? current : null;
            _sel = -1;
            _hover = -1;
            for (int i = 0; i < Classes.Length; i++)
            {
                string s = status?.Invoke(Classes[i].id);
                bool here = Classes[i].id == _current;
                _status[i].text = here ? "<color=#9fd28a>▶</color> " + (s ?? "") : s ?? "<color=#8a8178>새 캐릭터</color>"; // ▶ = this one (loop 4)
                if (s == null && locked != null && locked(Classes[i].id)) _status[i].text = "<color=#8a8178>" + Edition.LockedLine + "</color>";
                var h = _heroes[i];
                h.Path.Clear();
                h.Pos = here ? Front : Slots[i];
                if (here) _sel = i;
            }
            if (_sel >= 0) FillCard();
            _panel.gameObject.SetActive(_sel >= 0);
            _t = 0f;
            _embers.Prewarm();
            Show(true);
            Update(0f);
        }

        // ---------- choosing ----------

        static Vector2 WayOf(int i) => Slots[i].x < Fire.x ? WayLeft : WayRight;

        /// <summary>A click or 1–4: that one walks round the fire to the front (the one there walks back); the one already in
        /// front is chosen.</summary>
        public void Select(int i)
        {
            if (i < 0 || i >= 4) return;
            if (i == _sel) { Confirm(); return; }
            if (_sel >= 0) Walk(_sel, Slots[_sel]);
            _sel = i;
            Walk(i, Front);
            UiKit.Play(UiKit.UiSound.Tab);
            FillCard();
            _panel.gameObject.SetActive(true);
        }

        void Walk(int i, Vector2 to)
        {
            var h = _heroes[i];
            h.Path.Clear();
            h.Path.Add(WayOf(i));
            h.Path.Add(to);
        }

        /// <summary>시작하기 / Enter: the one in front is chosen.</summary>
        public void Confirm()
        {
            if (_sel >= 0) OnPick?.Invoke(Classes[_sel].id);
        }

        /// <summary>Esc at the first launch: the one in front goes back to the fire. False when no one was sent back.</summary>
        public bool StepBack()
        {
            if (_sel < 0 || Classes[_sel].id == _current) return false;
            Walk(_sel, Slots[_sel]);
            _sel = -1;
            _panel.gameObject.SetActive(false);
            return true;
        }

        void FillCard()
        {
            var (id, _, role, axis) = Classes[_sel];
            _pName.text = SkillBook.ClassName(id);
            _pTag.text = HeroStats.IsMeleeClass(id) ? "<color=#ff9966>근접</color>" : "<color=#8cccff>원거리</color>";
            _pRole.text = role.Replace(" — ", "\n");
            _pGear.text = Gear(id);
            _pAxis.text = axis.Replace(" · ", "\n");
            _pStatus.text = _status[_sel].text;
            // Both knights share the melee guard in the sim; the first-timer pick is the 잿불기사 for its self-heal (열기 흡수).
            _pRecommend.text = id == "ashknight" ? "처음이면 추천\n열기 흡수로 회복해 생존력이 높음" : "";
            // 12-01 English build check: each block starts at its Korean place or under the one above, whichever is lower.
            float b = Flow(_pRole, 74f, 0f);
            b = Flow(_pGear, 118f, b + 4f);
            b = Flow(_pSkillHead, 142f, b + 6f);
            b = Flow(_pAxis, 158f, b + 1f);
            float rule = Mathf.Max(218f, b + 6f);
            _pRule2.rectTransform.anchoredPosition = new Vector2(24f, -rule);
            b = Flow(_pStatus, rule + 10f, 0f);
            Flow(_pRecommend, rule + 34f, b + 8f);
            string s = _statusOf?.Invoke(id);
            _pStart.text = s == null ? "시작하기" : "이어하기";
            _pDelete.gameObject.SetActive(s != null && id != _current); // the character in play is not deleted from under itself
        }

        // ---------- the scene ----------

        static int DirOf(Vector2 d)
        {
            float a = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; // 0 = facing the screen (south), 90 = east; y runs down
            return ((Mathf.RoundToInt(a / 45f) % 8) + 8) % 8;
        }

        /// <summary>The fire flickers and the four breathe, turn and walk (call every frame while the screen is up).</summary>
        public void Update(float dt)
        {
            if (!Visible) return;
            _t += dt;
            float flick = 0.06f * Mathf.Sin(_t * 9.1f) + 0.04f * Mathf.Sin(_t * 15.7f + 1f) + 0.03f * Mathf.Sin(_t * 23.3f);
            _pool.color = new Color(1f, 0.55f, 0.25f, 0.3f + flick);
            if (_flame != null) _flame.sprite = _flameFrames[(int)(_t * _flameFps) % _flameFrames.Length];
            _embers.Update(dt);
            var cat = _ui.Catalog;
            for (int i = 0; i < 4; i++)
            {
                var h = _heroes[i];
                bool moving = h.Path.Count > 0;
                h.AnimT += dt;
                if (moving)
                {
                    var d = h.Path[0] - h.Pos;
                    float step = WalkSpeed * dt;
                    if (d.sqrMagnitude > 0.01f) h.Dir = DirOf(d);
                    if (d.magnitude <= step) { h.Pos = h.Path[0]; h.Path.RemoveAt(0); }
                    else h.Pos += d.normalized * step;
                }
                else if (i == _sel || i == _hover) h.Dir = 0; // in front, or noticed: it looks at you
                else h.Dir = DirOf(Fire - h.Pos); // otherwise it watches the fire
                var frame = cat.GetAnim("hero/" + Classes[i].id, moving ? "walk" : "idle", h.Dir, h.AnimT, true, 1f, out _, out bool flip);
                h.Img.sprite = frame;
                // Each class's frames have their own canvas (64, 84, 88 px), drawn at their own size; in all of them the feet
                // stand about 30 art pixels under the centre.
                if (frame != null) h.Rt.sizeDelta = frame.rect.size;
                h.Rt.anchoredPosition = new Vector2(Mathf.Round(h.Pos.x), -(Mathf.Round(h.Pos.y) - FeetBelowCentre));
                h.Rt.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
                // The fire lights them by distance; the one in front stands in its full light.
                float l = Mathf.Clamp(1.2f - Vector2.Distance(h.Pos, Fire) / 230f, 0.5f, 1f) * (1f + flick * 0.5f);
                if (i == _sel) l = Mathf.Min(1f, l + 0.2f);
                h.Img.color = new Color(l, l * 0.93f, l * 0.86f);
                h.Pool.rectTransform.anchoredPosition = new Vector2(Mathf.Round(h.Pos.x) - 24f, -Mathf.Round(h.Pos.y) + 6f);
                h.Pool.color = new Color(1f, 0.7f, 0.4f, i == _sel ? 0.5f : i == _hover ? 0.4f : 0.1f);
                h.Hit.anchoredPosition = new Vector2(h.Pos.x * K - 36f, -(h.Pos.y * K - 116f));
                _plates[i].gameObject.SetActive(!moving && h.Pos == Slots[i]);
            }
            SortBodies();
            int show = _hover >= 0 ? _hover : _sel;
            _intro.text = show >= 0 ? "<color=#ffcf5a>" + SkillBook.ClassName(Classes[show].id) + "</color>  " + GameText.ClassIntro(Classes[show].id) : IntroHint;
        }

        readonly List<(float y, Transform t)> _order = new List<(float, Transform)>(5);

        /// <summary>Nearer the bottom of the screen draws later: the fire stands between those behind it and those before it.</summary>
        void SortBodies()
        {
            _order.Clear();
            _order.Add((Fire.y + 26f, _fireGroup));
            foreach (var h in _heroes) _order.Add((h.Pos.y, h.Rt));
            _order.Sort((a, b) => a.y.CompareTo(b.y));
            for (int i = 0; i < _order.Count; i++) _order[i].t.SetSiblingIndex(i);
        }

        // ---------- the trash (P2-36) ----------

        /// <summary>The 휴지통 button's count.</summary>
        public void SetTrashCount(int n) => _trashLabel.text = n > 0 ? $"휴지통 ({n})" : "휴지통";

        public bool TrashOpen => _trashBox.gameObject.activeSelf;

        /// <summary>Esc closes the trash list before the screen. False when it was not open.</summary>
        public bool CloseTrash()
        {
            if (!TrashOpen) return false;
            _trashBox.gameObject.SetActive(false);
            return true;
        }

        const float TrashW = 600f, TrashRowH = 28f;
        const int TrashMaxRows = 8;

        RectTransform BuildTrashBox()
        {
            var veil = UiKit.Rect(_root, "trash veil", 0f, 0f, 0f, 0f);
            veil.anchorMin = Vector2.zero; veil.anchorMax = Vector2.one; veil.offsetMin = veil.offsetMax = Vector2.zero;
            veil.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            var box = UiKit.Centered(veil, "trash box", TrashW, 100f + TrashMaxRows * TrashRowH);
            var back = box.gameObject.AddComponent<Image>();
            back.color = new Color(0.035f, 0.032f, 0.045f, 1f);
            UiKit.Label(box, "휴지통", 16f, 10f, 200f, 22f, 16, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            UiKit.Label(box, $"{SaveTrash.KeepDays}일 동안 보관합니다. 복원하려면 해당 직업 칸이 비어 있어야 합니다.", 16f, 36f, TrashW - 32f, 16f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            _trashRows = UiKit.Rect(box, "rows", 16f, 62f, TrashW - 32f, TrashMaxRows * TrashRowH);
            _trashNote = UiKit.Label(box, "", 16f, 62f + TrashMaxRows * TrashRowH + 6f, TrashW - 32f, 16f, 12, TextAnchor.UpperLeft, new Color(1f, 0.55f, 0.45f));
            _ui.Button(box, "닫기 (Esc)", TrashW - 16f - 110f, 10f, 110f, 22f, () => CloseTrash());
            veil.gameObject.SetActive(false);
            return veil;
        }

        /// <summary>Lists the trashed characters (newest first, as many as fit): each line has its own 복원 button. <paramref name="note"/> is a line in red under the list (a failed restore).</summary>
        public void ShowTrash(IList<(string text, Action restore)> rows, string note)
        {
            foreach (Transform c in _trashRows) UnityEngine.Object.Destroy(c.gameObject);
            if (rows.Count == 0) UiKit.Label(_trashRows, "휴지통이 비어 있습니다.", 0f, 8f, TrashW - 32f, 16f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            for (int i = 0; i < rows.Count && i < TrashMaxRows; i++)
            {
                var restore = rows[i].restore;
                float y = i * TrashRowH;
                UiKit.Label(_trashRows, rows[i].text, 0f, y + 4f, TrashW - 32f - 80f, 18f, 12, TextAnchor.UpperLeft, UiKit.Ink);
                _ui.Button(_trashRows, "복원", TrashW - 32f - 70f, y + 2f, 70f, 20f, () => restore());
            }
            _trashNote.text = note ?? "";
            _trashBox.gameObject.SetActive(true);
            _trashBox.SetAsLastSibling();
        }

        public void Show(bool v)
        {
            Visible = v;
            _root.gameObject.SetActive(v);
            if (!v) _trashBox.gameObject.SetActive(false);
            if (v) _root.SetAsLastSibling(); // over the HUD, the notices and every window
        }

        public static string PortraitOf(string classId)
        {
            foreach (var c in Classes) if (c.id == classId) return c.portrait;
            return null;
        }

        public static string ClassAt(int index) => Classes[Mathf.Clamp(index, 0, Classes.Length - 1)].id;
    }
}
