using System;
using System.Collections.Generic;
using System.Text;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 스킬 배치 (GDD §5.1; 희승 11-22: laid out like the skill bar it fills). Left: the four slots in a row, in cast order
    /// as on the bone bar, the basic attack under them; each link between neighbours is coloured by the resonance the
    /// order makes (bright for a forward resonance, grey for none) and named over it, the last slot's link back to the
    /// first named under the row; each slot shows its glyph, 숙련 level and a bar to the next one.
    /// Right: the chosen slot in detail (practice, copies, evolution two-of-three), then the skills and glyphs to put in it
    /// — hovering one previews the resonances it would make with its neighbours — and the recommended rings.
    /// Keys still work: R, 1–4, Q/E, A/D, P.
    /// </summary>
    public sealed class RingPanel
    {
        const float W = UiKit.LargeW, H = UiKit.WindowH, SlotSize = 44f; // the drawn round skill frame at its own size
        /// <summary>The basic attack's place, under the row of slots.</summary>
        static readonly Vector2 Center = new Vector2(218f, 298f); // up 32 with the row: room for the table's 중첩·약공명 line (loop 1)
        const float RowY = 128f;
        const float LevelW = 100f; // a slot's mastery line: inside the 104 pitch between slots (SlotPos)

        readonly UiKit _ui;
        readonly SimWorld _world;
        readonly RectTransform _win;
        readonly Text _title;
        public bool Visible { get; private set; }
        int _slot;
        int _stamp = -1;

        // the ring
        readonly Image[] _frames = new Image[4], _icons = new Image[4], _sigils = new Image[4], _sigilBack = new Image[4], _select = new Image[4];
        const string FrameKey = "ui/ui2_node_skill";
        readonly Image[] _barBack = new Image[4], _barFill = new Image[4];
        readonly Text[] _levels = new Text[4];
        readonly Image[] _links = new Image[4];
        readonly Text[] _linkNames = new Text[4];
        readonly Text[] _slotNums = new Text[4];
        // The skill picker's grid (12-02 polish): 8 a row in the card column (412 wide), a 40-unit well and two lines of name.
        const int PickCols = 8;
        const float PickPitch = 51f, PickRowH = 70f, PickTop = 280f;
        readonly Image _basicIcon;
        // detail
        readonly Image _detailIcon;
        readonly Text _detailName, _detailBody;
        readonly Image _detailBarBack, _detailBarFill;
        // pickers
        readonly RectTransform _skillGrid;
        readonly List<(Image frame, Image icon, Text badge, UiPointer ptr)> _skillCells = new List<(Image, Image, Text, UiPointer)>();
        readonly List<Text> _skillNames = new List<Text>();
        int _hoverPreview; // icons under the pointer: the idle line waits while one is
        readonly Text _preview, _resTable, _skillLabel;
        // What the empty hover line says (loop 1 P0-5: 31 nameless icons and corner numbers nobody explained).
        const string PreviewIdle = "<color=#8a8178>아이콘에 마우스를 올리면 설명이 표시됩니다 · 모서리 숫자는 배치 칸 번호</color>";

        // ---------- 보조 문양 tab (12-02, docs/specs/2026-12-02-glyph-rune-simplify.md) ----------
        // 희승: "오밀조밀 모여있으면 진짜 보기 싫어". Twenty-one 34 px icons with 8 pt names gave way to four groups (as PoE
        // tags its support gems) and a list of big rows: icon, name, the whole effect, and whether it is in use or this
        // skill's evolution glyph. The skill card steps aside on this tab: one decision at a time.
        static readonly (string name, Sigil[] glyphs)[] GlyphGroups =
        {
            ("위력", new[] { Sigil.Wide, Sigil.Focus, Sigil.Haste, Sigil.Split, Sigil.Execute, Sigil.Throng }),
            ("연쇄·공명", new[] { Sigil.Chain, Sigil.Echo, Sigil.DeepMark, Sigil.Conductor, Sigil.Ripple, Sigil.Feed }),
            ("원소 변환", new[] { Sigil.ToEmber, Sigil.ToFrost, Sigil.ToShock, Sigil.ToRot, Sigil.ToVoid }),
            ("특수", new[] { Sigil.Leech, Sigil.EmberGround, Sigil.Rewind }),
        };
        const int GlyphRows = 6; // the largest group
        const float GlyphRowH = 56f; // two lines of effect fit inside the row (build check 12-02: 연쇄's second line hung below)
        RectTransform _cardBox, _glyphBox, _glyphBody;
        Text _glyphHead, _glyphSub;
        readonly Text[] _groupText = new Text[4];
        readonly Image[] _groupBar = new Image[4];
        readonly (Image back, Image icon, Text name, Text effect, Text badge)[] _glyphRows = new (Image, Image, Text, Text, Text)[GlyphRows];
        int _group, _groupSlot = -1; // the open group, and the slot it was opened for (a new slot opens its own glyph's group)
        readonly List<Button> _presets = new List<Button>();
        List<SkillDef> _available = new List<SkillDef>();
        static readonly Sigil[] AllSigils = (Sigil[])Enum.GetValues(typeof(Sigil));

        public RingPanel(UiKit ui, SimWorld world)
        {
            _ui = ui;
            _world = world;
            _win = ui.Window("Ring Panel", UiKit.WindowSize.Large, "스킬 배치", Toggle, out _title,
                help: "스킬은 1번 칸부터 순서대로 발동합니다. 원소 순서를 맞추면 공명이 일어나니, 어렵다면 추천 배치를 고르세요. "
                    + "오른쪽 위 1·2·3은 로드아웃입니다. 배치·문양·트리·장비를 한 번에 전환합니다.");

            // ---------- tabs (11-24: 희승 "한 탭에서는 하나의 기능만") ----------
            // 스킬 배치: the ring, the slot's card and the pickers · 공명표: the resonance rules · 추천 배치: the sets, the
            // order trial, the branch set. Each tab's parts live under their own container, 26 px under the title.
            _place = UiKit.Rect(_win, "tab place", 0f, TabH, W, H - TabH);
            _resTab = UiKit.Rect(_win, "tab resonance", 0f, TabH + 24f, W, H - TabH - 24f); // under the tab bar (y 32–55)
            _presetTab = UiKit.Rect(_win, "tab presets", 0f, TabH + 24f, W, H - TabH - 24f);
            string[] tabNames = { "스킬 배치", "보조 문양", "공명표", "추천 배치" };
            for (int t = 0; t < 4; t++)
            {
                int tab = t;
                var btn = ui.Tab(_win, tabNames[t], 16f + t * 124f, 120f, () => ShowTab(tab));
                _tabText[t] = btn.GetComponentInChildren<Text>();
                _tabBar[t] = UiKit.TabUnderline(_win, 16f + t * 124f, 120f);
            }
            UiKit.TabRule(_win, W);
            // 로드아웃 (P2-32, GDD §7.3): three numbered tabs at the row's right end. The setup in use stays with its number.
            const float lw = 52f;
            float lx = W - 16f - SimWorld.LoadoutCount * lw;
            _loadLabel = UiKit.Label(_win, "로드아웃", lx - 124f, UiKit.TabY + 3f, 118f, 16f, 12, TextAnchor.UpperRight, UiKit.Dim);
            GlossaryHint.Attach(ui, _loadLabel);
            for (int k = 0; k < SimWorld.LoadoutCount; k++)
            {
                int idx = k;
                var btn = ui.Tab(_win, (k + 1).ToString(), lx + k * lw, lw - 4f, () => { if (_world.SwitchLoadout(idx)) Changed(); });
                _loadText[k] = btn.GetComponentInChildren<Text>();
                _loadBar[k] = UiKit.TabUnderline(_win, lx + k * lw, lw - 4f);
            }

            // ---------- ring ----------
            // A pool of lantern light under the ring (same language as the reliquary and the tree).
            var halo = UiKit.Fill(_place, "light", Center.x - 200f, RowY - 110f, 400f, 300f, new Color(1f, 0.72f, 0.4f, 0.24f));
            halo.sprite = UiKit.Glow(ui, 64);
            for (int i = 0; i < 4; i++)
            {
                _links[i] = UiKit.Fill(_place, "link", 0f, 0f, 1f, 2f, Color.clear);
                _linkNames[i] = UiKit.Label(_place, "", 0f, 0f, 90f, 14f, 12, TextAnchor.MiddleCenter, UiKit.Dim);
            }
            var basicFrame = ui.Sprite(_place, FrameKey, Center.x - 22f, Center.y - 22f, 44f, 44f);
            basicFrame.preserveAspect = false;
            basicFrame.color = new Color(0.75f, 0.72f, 0.68f);
            _basicIcon = ui.Sprite(_place, "icon/skill_ember_slash", Center.x - 16f, Center.y - 16f, 32f, 32f);
            UiKit.Label(_place, "기본 공격", Center.x - 40f, Center.y + 24f, 80f, 14f, 12, TextAnchor.UpperCenter, UiKit.Dim);
            // UX plan B4: the five resonances in one table (mark → the element that hits it = what goes off); the ones this
            // ring sets off are lit. The rule was nowhere in the game before (UX audit #6).
            _resTable = UiKit.Label(_resTab, "", 32f, 12f, 500f, 320f, 13, TextAnchor.UpperLeft, UiKit.Ink);
            BuildCycle(ui);
            _resTable.lineSpacing = 1.35f;
            // On the 배치 tab only the one line that matters now: how many resonances this order sets off, and the fix.
            _resHint = UiKit.Label(_place, "", 16f, 352f, 430f, 34f, 12, TextAnchor.UpperLeft, UiKit.Ink); // under the 기본 공격 label (critique 5 P0)
            // Critique 9 P0: 공명 · 약공명 · 중첩 explain themselves under the pointer, on this line and on the links.
            GlossaryHint.Attach(ui, _resHint);
            for (int i = 0; i < 4; i++) GlossaryHint.Attach(ui, _linkNames[i]);
            for (int i = 0; i < 4; i++)
            {
                var p = SlotPos(i);
                int slot = i;
                // The picked slot glows from behind (a soft gold pool) instead of a square outline.
                _select[i] = UiKit.Fill(_place, "sel", p.x - 18f, p.y - 18f, SlotSize + 36f, SlotSize + 36f, Color.clear);
                _select[i].sprite = UiKit.Glow(ui, 64);
                // Round frame: the square icon sits in a round mask under it so its corners never poke through.
                var mask = UiKit.Fill(_place, "icon mask", p.x + 6f, p.y + 6f, 32f, 32f, Color.white);
                mask.sprite = UiKit.Disc(ui, 32, 0);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                _frames[i] = ui.Sprite(_place, FrameKey, p.x, p.y, SlotSize, SlotSize);
                _frames[i].preserveAspect = false;
                _frames[i].raycastTarget = true;
                var ptr = _frames[i].gameObject.AddComponent<UiPointer>();
                ptr.LeftClick += () => SelectSlot(slot);
                _icons[i] = ui.Sprite(mask.transform, "icon/skill_ember_slash", 0f, 0f, 32f, 32f);
                // 12-02: the slot's glyph on a dark disc at the corner (it was a bare 16-unit icon lost on the skill's art);
                // 64/3 units draws the 16 px glyph at exactly ×2 on the 1080p screen (×1.5 UI).
                _sigilBack[i] = UiKit.Fill(_place, "glyph disc", p.x + SlotSize - 16f, p.y - 10f, 28f, 28f, new Color(0.05f, 0.05f, 0.09f, 0.95f));
                _sigilBack[i].sprite = UiKit.Disc(ui, 28, 0);
                _sigils[i] = ui.Sprite(_place, "icon/sigil_chain", p.x + SlotSize - 16f + (28f - 64f / 3f) / 2f, p.y - 10f + (28f - 64f / 3f) / 2f, 64f / 3f, 64f / 3f);
                _barBack[i] = UiKit.Fill(_place, "bar", p.x, p.y + SlotSize + 2f, SlotSize, 2f, new Color(0f, 0f, 0f, 0.6f));
                _barFill[i] = UiKit.Fill(_place, "bar fill", p.x, p.y + SlotSize + 2f, 0f, 2f, new Color(0.66f, 0.82f, 1f, 0.9f));
                _levels[i] = UiKit.Label(_place, "", p.x + SlotSize / 2f - LevelW / 2f, p.y + SlotSize + 8f, LevelW, 30f, 12, TextAnchor.UpperCenter, new Color(0.66f, 0.82f, 1f)); // clear of the practice bar (critique 7 P0)
                // 12-02 polish: the cast order written over each slot (a new player could not tell which slot fires first).
                _slotNums[i] = UiKit.Label(_place, (i + 1).ToString(), p.x + SlotSize / 2f - 14f, p.y - 26f, 28f, 18f, 15, TextAnchor.MiddleCenter, UiKit.Dim, title: true);
            }
            UiKit.Label(_place, "발동 순서 →", SlotPos(0).x - 8f, RowY - 52f, 200f, 14f, 12, TextAnchor.UpperLeft, new Color(0.54f, 0.5f, 0.47f));

            // ---------- detail ----------
            const float dx = 452f, dw = W - dx - 16f;
            // The skill card on burnt parchment, like the reliquary's stat card. In its own box: the 보조 문양 tab puts it away.
            _cardBox = UiKit.Rect(_place, "card", 0f, 0f, W, H - TabH);
            var card = ui.Sprite(_cardBox, "ui/ui2_parchment", dx - 12f, 30f, dw + 24f, 218f, sliced: true); // taller: the card now says what the skill does
            card.preserveAspect = false;
            card.color = new Color(0.42f, 0.36f, 0.32f, 1f);
            UiKit.Fill(_cardBox, "icon well", dx, 40f, 72f, 72f, new Color(0.05f, 0.04f, 0.04f, 0.85f));
            _detailIcon = ui.Sprite(_cardBox, "icon/skill_ember_slash", dx + 4f, 44f, 64f, 64f); // 32 px art at ×2
            _detailName = UiKit.Label(_cardBox, "", dx + 84f, 42f, dw - 84f, 16f, 14, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            _detailBody = UiKit.Label(_cardBox, "", dx + 84f, 62f, dw - 84f, 178f, 12, TextAnchor.UpperLeft, UiKit.Ink);
            _detailBody.lineSpacing = 1.12f;
            GlossaryHint.Attach(ui, _detailBody); // P2-34: the skill card's words, pointed at (body only: the name stays plain)
            _detailBarBack = UiKit.Fill(_cardBox, "bar", dx, 118f, 72f, 3f, new Color(0f, 0f, 0f, 0.6f));
            _detailBarFill = UiKit.Fill(_cardBox, "bar fill", dx, 118f, 0f, 3f, new Color(0.66f, 0.82f, 1f, 0.95f));
            // Critique 7 #3: nine lines in six colours. The card says three things; the rest waits behind 자세히.
            var more = ui.Button(_cardBox, "자세히", dx + dw - 64f, 222f, 64f, 20f, () => { _cardFull = !_cardFull; _stamp = -1; });
            _moreLabel = more.GetComponentInChildren<Text>();

            // ---------- pickers ----------
            // Critique 8: a switch inside the tab was a tab inside a tab. 스킬 배치 and 보조 문양 are now top tabs.
            _skillLabel = UiKit.Label(_cardBox, "", dx, 262f, dw, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            // Every icon carries its name underneath (loop 2 P0: 31 nameless icons; "확산" could not be found).
            _skillGrid = UiKit.Rect(_cardBox, "skills", dx, PickTop, dw, PickRowH * 2f);
            _preview = UiKit.Label(_cardBox, "", dx, PickTop + PickRowH * 2f + 2f, dw, 30f, 12, TextAnchor.UpperLeft, UiKit.Ink);
            BuildGlyphs(ui, dx, dw);

            var presets = SkillBook.PresetsFor(world.Hero.ClassId);
            UiKit.Label(_presetTab, "추천 배치", 40f, 24f, 300f, 16f, 14, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            // Gap audit P0-3: a pick replaces the ring in use (an arrangement of the player's own too) - 10 s to take it back.
            _undo = ui.Button(_presetTab, "", W - 40f - 220f, 20f, 220f, 22f, () => { _world.UndoPreset(); _undoUntil = -1f; Changed(); });
            _undoLabel = _undo.GetComponentInChildren<Text>();
            _undo.gameObject.SetActive(false);
            UiKit.Label(_presetTab, "직업에 맞춘 네 칸 구성입니다. 누르면 즉시 바뀌며, 스킬 배치 탭에서 칸을 수정하면 '직접 구성'이 됩니다.",
                40f, 46f, W - 80f, 16f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            // Two columns of roomy buttons (they were a cramped row under the pickers).
            float bw = (W - 80f - 12f) / 2f;
            for (int i = 0; i < presets.Length; i++)
            {
                int idx = i;
                // 12-02 polish: big rows like the 보조 문양 tab's (they were 28-unit buttons with 22-unit icons): the four
                // skills at their own 32 px, the set's name, and under it what it is made of, always written.
                var pb = ui.Button(_presetTab, presets[i].Name, 40f + (i % 2) * (bw + 12f), 74f + (i / 2) * PresetPitch, bw, PresetPitch - 8f, () =>
                {
                    bool changes = _world.Hero.UseCustomRing || _world.Hero.Preset != idx;
                    _world.ChoosePreset(idx);
                    if (changes) _undoUntil = Time.unscaledTime + UndoSeconds;
                    Changed();
                });
                // Critique 6 #9: each set shows its four skills, the name after them (left-aligned).
                var ring = presets[i].Ring;
                for (int k = 0; k < 4 && ring != null && k < ring.Length; k++)
                {
                    string key = "icon/skill_" + ring[k];
                    var well = UiKit.Fill(pb.transform, "well", 8f + k * 36f, 8f, 32f, 32f, new Color(0.03f, 0.03f, 0.05f, 1f));
                    well.raycastTarget = false;
                    var ic = ui.Sprite(pb.transform, ui.Catalog.Has(key) ? key : "ui/dot", 8f + k * 36f, 8f, 32f, 32f);
                    ic.raycastTarget = false;
                }
                var pt = pb.GetComponentInChildren<Text>();
                pt.alignment = TextAnchor.UpperLeft;
                pt.fontSize = 14;
                pt.rectTransform.offsetMin = new Vector2(160f, pt.rectTransform.offsetMin.y);
                pt.rectTransform.offsetMax = new Vector2(pt.rectTransform.offsetMax.x, -5f);
                var sum = UiKit.Label(pb.transform, PresetSummary(i), 160f, 25f, bw - 168f, 16f, 12, TextAnchor.UpperLeft, new Color(0.78f, 0.74f, 0.68f));
                sum.raycastTarget = false;
                if (sum.preferredWidth > bw - 168f) sum.fontSize = 11;
                // UX plan F5: what the set is, on the line under the buttons while the pointer is on it.
                var hover = pb.gameObject.AddComponent<UiPointer>();
                hover.Enter += () => { _presetHover = idx; _presetLine.text = PresetLine(idx); };
                hover.Exit += () => { if (_presetHover == idx) { _presetHover = -1; _presetLine.text = PresetIdle(); } };
                _presets.Add(pb);
            }
            float lineY = 74f + ((presets.Length + 1) / 2) * PresetPitch;
            _presetLine = UiKit.Label(_presetTab, "", 40f, lineY, W - 80f, 16f, 12, TextAnchor.UpperLeft, UiKit.Ink);
            _presetLine.horizontalOverflow = HorizontalWrapMode.Overflow;
            float py = lineY + 18f + 18f;
            UiKit.Fill(_presetTab, "rule", 40f, py - 8f, W - 80f, 1f, UiKit.Line);
            // 최적 순서 찾기 (재기획 §5.6 고리 시험): every order of these skills hunted 40 s from this moment, best first.
            ui.Button(_presetTab, "최적 순서 찾기", 40f, py + 4f, 160f, 24f, RunTrial);
            UiKit.Label(_presetTab, "현재 네 스킬의 순서를 모두 40초씩 사냥해 보고 가장 강한 순서를 찾습니다.", 212f, py + 9f, W - 252f, 16f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            // 갈래별 스킬 세트 (희승 11-22): a card of that branch switches back to what is kept here.
            ui.Button(_presetTab, "이 배치 저장", 40f, py + 36f, 160f, 24f, () => { _world.SaveBranchSet(); Changed(); });
            UiKit.Label(_presetTab, "갈래(증강·특성의 세 줄기)별 기본 세트로 현재 배치를 저장합니다. 그 갈래의 증강 카드를 고르면 이 세트로 돌아옵니다.", 212f, py + 41f, W - 252f, 16f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            _trial = UiKit.Rect(_presetTab, "trial", W - 40f - 330f, 70f, 330f, 200f);
            var tc = _trial.gameObject.AddComponent<Canvas>();
            tc.overrideSorting = true;
            tc.sortingOrder = ui.Canvas.sortingOrder + 5;
            _trial.gameObject.AddComponent<GraphicRaycaster>();
            var tb = _trial.gameObject.AddComponent<Image>();
            tb.color = new Color(0.04f, 0.035f, 0.05f, 1f);
            _trial.gameObject.SetActive(false);
            ShowPicker(false);
            ShowTab(0);
            SetVisible(false);
        }

        readonly Text _presetLine;
        int _presetHover = -1;
        const float UndoSeconds = 10f;
        readonly Button _undo;
        readonly Text _undoLabel;
        float _undoUntil = -1f;

        /// <summary>The 되돌리기 button, shown while its 10 s last (a countdown in whole seconds).</summary>
        void RenderUndo()
        {
            float left = _undoUntil - Time.unscaledTime;
            bool show = left > 0f && _world.CanUndoPreset;
            if (_undo.gameObject.activeSelf != show) _undo.gameObject.SetActive(show);
            if (show) _undoLabel.text = $"직전 배치 되돌리기 <color=#8a8178>({Mathf.CeilToInt(left)}초)</color>";
        }

        /// <summary>"파쇄 순환: 잿불 2 · 서리 1 · 전격 1 · 공명 2개 · 낙인을 터뜨리는 연계" for the set under the pointer.</summary>
        string PresetLine(int i)
        {
            var p = SkillBook.PresetsFor(_world.Hero.ClassId)[i];
            return $"<color=#ffcf5a>{p.Name}</color>: " + PresetSummary(i) + (string.IsNullOrEmpty(p.Blurb) ? "" : $" · {p.Blurb}");
        }

        const float PresetPitch = 56f;

        /// <summary>"잿불 2 · 서리 1 · 전격 1 · 공명 2": what a set is made of, on its row.</summary>
        string PresetSummary(int i)
        {
            string cls = _world.Hero.ClassId;
            var p = SkillBook.PresetsFor(cls)[i];
            var count = new Dictionary<Element, int>();
            var order = new List<Element>();
            foreach (var id in p.Ring)
            {
                var e = SkillBook.Get(id).Elem;
                if (!count.ContainsKey(e)) { count[e] = 0; order.Add(e); }
                count[e]++;
            }
            var parts = new List<string>();
            foreach (var e in order) parts.Add(SkillCard.Elem(e) + " " + count[e] + (order.Count == 1 ? "개" : ""));
            int res = SkillBook.ForwardResonances(cls, i);
            return string.Join(" · ", parts)
                + " · " + (res == 0 ? "<color=#8a8178>공명 없음</color>" : $"<color=#cfe9b4>공명 {res}</color>");
        }

        /// <summary>Unhovered: the set in use, or how to read the buttons.</summary>
        string PresetIdle()
        {
            var h = _world.Hero;
            return h.UseCustomRing ? "<color=#8a8178>버튼에 마우스를 올리면 배치의 원소 · 공명 수 · 성향이 표시됩니다</color>"
                : $"<color=#8a8178>사용 중 ·</color> {PresetLine(h.Preset)}";
        }

        const float TabH = 26f;
        readonly RectTransform _place, _resTab, _presetTab;
        readonly Text[] _tabText = new Text[4];
        readonly Image[] _tabBar = new Image[4];
        readonly Text _resHint;
        int _tab;
        readonly Text _loadLabel;
        readonly Text[] _loadText = new Text[SimWorld.LoadoutCount];
        readonly Image[] _loadBar = new Image[SimWorld.LoadoutCount];

        /// <summary>The loadout tabs: the number in use gold and underlined; all of them dim, and the label says why, while
        /// a boss fights.</summary>
        void RenderLoadouts()
        {
            bool locked = _world.BossFighting;
            for (int k = 0; k < _loadText.Length; k++)
            {
                bool on = k == _world.LoadoutIndex;
                _loadText[k].color = on ? UiKit.Gold : locked ? new Color(0.42f, 0.39f, 0.36f) : UiKit.Dim;
                _loadBar[k].enabled = on;
            }
            string label = locked ? "<color=#d08a6a>보스전</color> 로드아웃" : "로드아웃";
            if (_loadLabel.text != label) _loadLabel.text = GlossaryMarks.Mark(label); // P2-34: a coined word, pointed at
        }

        bool _cardFull;
        Text _moreLabel;

        /// <summary>The short card: what the skill does, its numbers line, and its 숙련 line (the first one that names it).</summary>
        static string Compact(string full)
        {
            var lines = full.Split('\n');
            var sb = new StringBuilder();
            int kept = 0;
            for (int i = 0; i < lines.Length && kept < 2; i++) { if (lines[i].Trim().Length == 0) continue; sb.Append(lines[i]).Append('\n'); kept++; }
            foreach (var l in lines) if (l.Contains("숙련 ") && !l.Contains("다음 숙련")) { sb.Append(l); break; }
            return sb.ToString().TrimEnd('\n');
        }

        bool _pickSigil;

        void ShowPicker(bool sigil)
        {
            _pickSigil = sigil;
            _cardBox.gameObject.SetActive(!sigil);
            _glyphBox.gameObject.SetActive(sigil);
            _groupSlot = -1; // opening the tab opens the group of the slot's own glyph
            _stamp = -1;
        }

        /// <summary>The 보조 문양 tab's right side: which slot, the four groups, up to six big rows, and 문양 빼기.</summary>
        void BuildGlyphs(UiKit ui, float dx, float dw)
        {
            _glyphBox = UiKit.Rect(_place, "glyphs", dx, 30f, dw, H - TabH - 34f);
            _glyphHead = UiKit.Label(_glyphBox, "", 0f, 0f, dw, 20f, 15, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            _glyphSub = UiKit.Label(_glyphBox, "", 0f, 22f, dw, 16f, 12, TextAnchor.UpperLeft, new Color(0.66f, 0.77f, 1f));
            _glyphBody = UiKit.Rect(_glyphBox, "body", 0f, 44f, dw, H - TabH - 78f);
            const float gap = 8f;
            float gw = (dw - gap * 3f) / 4f;
            for (int k = 0; k < GlyphGroups.Length; k++)
            {
                int group = k;
                var b = ui.Button(_glyphBody, GlyphGroups[k].name, k * (gw + gap), 0f, gw, 26f, () => { _group = group; _stamp = -1; });
                _groupText[k] = b.GetComponentInChildren<Text>();
                _groupText[k].fontSize = 13;
                if (_groupText[k].preferredWidth > gw - 8f) _groupText[k].fontSize = 11; // one line in every language
                _groupBar[k] = UiKit.Fill(_glyphBody, "group bar", k * (gw + gap) + 6f, 27f, gw - 12f, 2f, UiKit.Gold);
            }
            for (int r = 0; r < GlyphRows; r++)
            {
                int row = r;
                float y = 36f + r * GlyphRowH;
                var back = UiKit.Fill(_glyphBody, "glyph row", 0f, y, dw, GlyphRowH - 4f, new Color(0.08f, 0.07f, 0.07f, 0.95f));
                back.raycastTarget = true;
                var well = UiKit.Fill(back.transform, "well", 8f, 10f, 32f, 32f, new Color(0.03f, 0.03f, 0.05f, 1f));
                well.raycastTarget = false;
                var icon = ui.Sprite(back.transform, "icon/sigil_chain", 8f, 10f, 32f, 32f); // 16 px glyphs at ×2 (×3 on 1080p)
                var name = UiKit.Label(back.transform, "", 52f, 3f, dw - 52f - 120f, 18f, 14, TextAnchor.UpperLeft, new Color(0.95f, 0.9f, 0.81f));
                var badge = UiKit.Label(back.transform, "", dw - 128f, 4f, 120f, 16f, 12, TextAnchor.UpperRight, UiKit.Gold);
                var effect = UiKit.Label(back.transform, "", 52f, 21f, dw - 60f, 30f, 12, TextAnchor.UpperLeft, new Color(0.78f, 0.74f, 0.68f));
                effect.lineSpacing = 0.95f;
                var ptr = back.gameObject.AddComponent<UiPointer>();
                ptr.LeftClick += () =>
                {
                    var list = GlyphGroups[_group].glyphs;
                    if (row < list.Length) { _world.SetCustomSigil(_slot, list[row]); Changed(); }
                };
                _glyphRows[r] = (back, icon, name, effect, badge);
            }
            ui.Button(_glyphBody, "문양 빼기", 0f, 36f + GlyphRows * GlyphRowH, 120f, 24f, () => { _world.SetCustomSigil(_slot, Sigil.None); Changed(); });
        }

        /// <summary>Fills the 보조 문양 tab for the chosen slot (called from Rebuild).</summary>
        void RenderGlyphs(SkillRing ring, SkillDef sel, int open, bool sigilsOpen)
        {
            int next = (_slot + 1) % 4;
            _glyphHead.text = _slot >= open ? $"{_slot + 1}번 칸 · 잠김"
                : sel != null ? $"{_slot + 1}번 칸 · {sel.Name}에 넣을 보조 문양" : $"{_slot + 1}번 칸에 넣을 보조 문양";
            _glyphBody.gameObject.SetActive(sigilsOpen && _slot < open);
            if (!sigilsOpen) { _glyphSub.text = $"보조 문양 · 통합 레벨 {SkillBook.SigilLevel}에서 개방"; return; }
            if (_slot >= open) { _glyphSub.text = ""; return; }
            _glyphSub.text = next < open ? $"이 칸과 다음 칸({next + 1}번)에 함께 적용됩니다" : "이 칸에 적용됩니다";
            var worn = ring.Sigils[_slot];
            var evolve = sel != null && sel.EvolveTo != null && !_world.Hero.Evolved.Contains(sel.BaseId) ? sel.EvolveSigil : Sigil.None;
            if (_groupSlot != _slot)
            {
                // A slot opens the group of the glyph it wears, else of its skill's evolution glyph, else 위력.
                _groupSlot = _slot;
                _group = 0;
                var want = worn != Sigil.None ? worn : evolve;
                for (int k = 0; k < GlyphGroups.Length; k++) if (Array.IndexOf(GlyphGroups[k].glyphs, want) >= 0) _group = k;
            }
            for (int k = 0; k < GlyphGroups.Length; k++)
            {
                bool on = k == _group;
                _groupText[k].color = on ? UiKit.Gold : UiKit.Dim;
                _groupBar[k].enabled = on;
            }
            var list = GlyphGroups[_group].glyphs;
            for (int r = 0; r < GlyphRows; r++)
            {
                var row = _glyphRows[r];
                bool shown = r < list.Length;
                row.back.gameObject.SetActive(shown);
                if (!shown) continue;
                var g = list[r];
                // The effect is written whole, not only under the pointer; name and effect split at " — " after translation.
                string full = Loc.T(GameText.Sigil(g));
                int cut = full.IndexOf(" — ", StringComparison.Ordinal);
                row.name.text = cut > 0 ? full.Substring(0, cut) : full;
                row.effect.text = cut > 0 ? full.Substring(cut + 3) : "";
                row.effect.fontSize = 12;
                if (row.effect.preferredHeight > 31f) row.effect.fontSize = 11; // a long English line keeps to two lines
                row.icon.sprite = _ui.Catalog.Get(SigilIcon(g));
                bool inUse = g == worn;
                row.back.color = inUse ? new Color(0.16f, 0.2f, 0.32f, 0.95f) : new Color(0.08f, 0.07f, 0.07f, 0.95f);
                row.badge.text = inUse && g == evolve ? "<color=#9fd28a>사용 중</color> · 진화 조건"
                    : inUse ? "<color=#9fd28a>사용 중</color>" : g == evolve ? "진화 조건" : "";
            }
        }

        void ShowTab(int t)
        {
            _tab = t;
            _place.gameObject.SetActive(t <= 1);
            if (t <= 1) ShowPicker(t == 1);
            _resTab.gameObject.SetActive(t == 2);
            _presetTab.gameObject.SetActive(t == 3);
            for (int i = 0; i < 4; i++) { _tabText[i].color = i == t ? UiKit.Gold : UiKit.Dim; _tabBar[i].enabled = i == t; }
            if (t != 3 && _trial != null) _trial.gameObject.SetActive(false);
        }

        RectTransform _trial;
        readonly List<GameObject> _trialBits = new List<GameObject>();

        /// <summary>Runs the trial (about a second: 24 orders × 40 s of deterministic sim) and lists the five best.</summary>
        void RunTrial()
        {
            foreach (var g in _trialBits) UnityEngine.Object.Destroy(g);
            _trialBits.Clear();
            var results = RingTrial.Run(_world);
            var cur = new string[4]; // the ring in use, read only (the trial must not switch a preset ring to custom)
            for (int i = 0; i < 4; i++) cur[i] = _world.Hero.Ring.Slots[i]?.BaseId;
            string now = string.Join("|", cur);
            double baseDmg = 0;
            foreach (var r in results) if (string.Join("|", r.Order) == now) baseDmg = r.Damage;
            bool hasBase = baseDmg > 0; // the order in use was not among the trial's: show the ranks without a gain
            _trialBits.Add(UiKit.Label(_trial, $"<color=#ffcf5a>최적 순서 찾기</color>  <color=#8a8178>순서 {results.Count}가지 · 각 40초</color>", 10f, 8f, 310f, 14f, 12, TextAnchor.UpperLeft, UiKit.Ink).gameObject);
            for (int k = 0; k < results.Count && k < 5; k++)
            {
                var r = results[k];
                float y = 30f + k * 32f;
                for (int i = 0; i < 4; i++)
                {
                    var sk = r.Order[i] == null ? null : SkillBook.Get(r.Order[i]);
                    var icon = _ui.Sprite(_trial, sk != null && _ui.Catalog.Has("icon/skill_" + sk.Id) ? "icon/skill_" + sk.Id : "ui/dot", 10f + i * 30f, y, 26f, 26f);
                    if (sk == null) icon.color = new Color(0.2f, 0.2f, 0.2f);
                    _trialBits.Add(icon.gameObject);
                }
                double gain = hasBase ? r.Damage / baseDmg - 1.0 : 0.0;
                bool current = string.Join("|", r.Order) == now;
                string g = current ? "<color=#8a8178>현재 순서</color>" : !hasBase ? $"<color=#8a8178>{k + 1}위</color>"
                    : gain >= 0 ? $"<color=#9fd28a>피해 +{(gain * 100).ToString("0")}%</color>" : $"<color=#d08a6a>피해 {(gain * 100).ToString("0")}%</color>";
                _trialBits.Add(UiKit.Label(_trial, g, 134f, y + 6f, 100f, 14f, 12, TextAnchor.UpperLeft, UiKit.Ink).gameObject);
                if (!current)
                {
                    var order = r.Order;
                    _trialBits.Add(_ui.Button(_trial, "적용", 250f, y + 3f, 68f, 20f, () => { _world.SetCustomOrder(order); _trial.gameObject.SetActive(false); Changed(); }).gameObject);
                }
            }
            _trialBits.Add(_ui.Button(_trial, "×", 302f, 6f, 20f, 18f, () => _trial.gameObject.SetActive(false)).gameObject); // the one close mark (E3)
            _trial.gameObject.SetActive(true);
        }

        static Vector2 SlotPos(int i)
        {
            // left to right in cast order, like the bone bar
            return new Vector2(40f + i * 104f, RowY);
        }

        public void Toggle() => SetVisible(!Visible);

        void SetVisible(bool v)
        {
            Visible = v;
            _win.gameObject.SetActive(v);
            if (_trial != null && !v) _trial.gameObject.SetActive(false);
            if (v) _win.SetAsLastSibling();
            _stamp = -1;
        }

        public void SelectSlot(int slot) { _slot = Math.Max(0, Math.Min(3, slot)); _stamp = -1; }

        /// <summary>Raised after a click changes the ring, so the game saves soon (the keys already do).</summary>
        public Action OnChanged;

        void Changed()
        {
            if (_trial != null) _trial.gameObject.SetActive(false); // its orders were for the ring before this change
            _stamp = -1;
            OnChanged?.Invoke();
        }

        /// <summary>Q/E: next or previous unlocked skill for the selected slot.</summary>
        public void CycleSkill(int step)
        {
            var h = _world.Hero;
            var list = SkillBook.Available(h.ClassId, h.IntegratedLevel, TreeSkills(h));
            if (list.Count == 0 || _slot >= SkillBook.SlotsAt(h.IntegratedLevel)) return;
            string cur = h.Ring.Slots[_slot]?.BaseId;
            int i = list.FindIndex(s => s.Id == cur);
            i = ((i < 0 ? 0 : i + step) % list.Count + list.Count) % list.Count;
            _world.SetCustomSkill(_slot, list[i].Id);
            _stamp = -1;
        }

        /// <summary>A/D: next or previous glyph (from Lv12).</summary>
        public void CycleSigil(int step)
        {
            var h = _world.Hero;
            if (h.IntegratedLevel < SkillBook.SigilLevel) return;
            int n = AllSigils.Length;
            int cur = (int)h.Ring.Sigils[_slot];
            _world.SetCustomSigil(_slot, (Sigil)(((cur + step) % n + n) % n));
            _stamp = -1;
        }

        // ---------- render ----------

        public void Render()
        {
            if (!Visible) return;
            RenderUndo();
            RenderLoadouts();
            var h = _world.Hero;
            var ring = h.Ring;
            int stamp = _slot * 1000003 + h.IntegratedLevel * 7919 + (h.UseCustomRing ? 1 : 0) + h.Preset * 13;
            for (int i = 0; i < 4; i++)
            {
                stamp = stamp * 31 + (ring.Slots[i]?.Id.GetHashCode() ?? 0) + (int)ring.Sigils[i] * 7;
                var s = ring.Slots[i];
                if (s != null && h.SkillUses.TryGetValue(s.BaseId, out int u)) stamp = stamp * 17 + SkillBook.SkillLevel(u);
            }
            if (stamp == _stamp) return;
            _stamp = stamp;
            Rebuild();
        }

        void Rebuild()
        {
            var h = _world.Hero;
            var ring = h.Ring;
            int open = SkillBook.SlotsAt(h.IntegratedLevel);
            _title.text = $"스킬 배치 · {SkillBook.ClassName(h.ClassId)}"
                + (h.UseCustomRing ? "  <color=#9a948c>직접 구성</color>" : $"  <color=#9a948c>「{SkillBook.PresetsFor(h.ClassId)[h.Preset].Name}」 사용 중</color>"); // names the set in use, not a recommendation (loop 2); 배치 said once (critique 12 #15)
            // Basic attacks have no drawn icon of their own: the class weapon stands in.
            var basic = SkillBook.BasicFor(h.ClassId);
            // UX plan B8: the class's own weapon (all four showed the same sword).
            string weapon = h.ClassId == "windhunter" ? "icon/item_hunter_shortbow" : h.ClassId == "starseer" ? "icon/item_comet_wand"
                : h.ClassId == "oathknight" ? "icon/item_pilgrim_mace" : "icon/item_rusted_greatsword";
            _basicIcon.sprite = _ui.Catalog.Get(_ui.Catalog.Has("icon/skill_" + basic.Id) ? "icon/skill_" + basic.Id : _ui.Catalog.Has(weapon) ? weapon : "icon/item_sword");

            for (int i = 0; i < 4; i++)
            {
                var s = i < open ? ring.Slots[i] : null;
                bool locked = i >= open;
                // One drawn frame; evolutions burn orange-gold, empty and locked slots go dim.
                _frames[i].color = locked ? new Color(0.4f, 0.38f, 0.36f, 0.8f) : s == null ? new Color(0.7f, 0.66f, 0.62f) : s.IsEvolution ? new Color(1f, 0.72f, 0.4f) : Color.white;
                _icons[i].enabled = s != null;
                if (s != null) _icons[i].sprite = _ui.Catalog.Get(SkillIcon(s));
                var g = locked ? Sigil.None : ring.Sigils[i];
                _sigils[i].enabled = _sigilBack[i].enabled = g != Sigil.None;
                if (g != Sigil.None) _sigils[i].sprite = _ui.Catalog.Get(SigilIcon(g));
                // On the 보조 문양 tab the slot after the chosen one glows blue too: the glyph works on both (12-02).
                bool shares = _pickSigil && i == (_slot + 1) % 4 && i != _slot && _slot < open;
                _select[i].color = i == _slot ? new Color(1f, 0.8f, 0.4f, 0.6f) : shares && !locked ? new Color(0.5f, 0.68f, 1f, 0.8f) : Color.clear;
                _slotNums[i].color = i == _slot ? UiKit.Gold : locked ? new Color(0.36f, 0.34f, 0.32f) : UiKit.Dim;
                _levels[i].fontSize = 12;
                if (locked) { _levels[i].text = $"<color=#6a645c>Lv {(i == 1 ? 2 : i == 2 ? 4 : 8)}에서 개방</color>"; SetBar(_barFill[i], 0f, SlotSize); continue; }
                if (s == null) { _levels[i].text = "<color=#6a645c>비어 있음</color>"; SetBar(_barFill[i], 0f, SlotSize); continue; }
                h.SkillUses.TryGetValue(s.BaseId, out int uses);
                int lv = SkillBook.SkillLevel(uses);
                // The slot's element in its colour first: four shock skills read as four icons before (loop 2).
                _levels[i].text = $"숙련 {lv}" + (SkillBook.LevelCopies(lv) > 0 ? $"  <color=#ffd38a>분신 {SkillBook.LevelCopies(lv)}</color>" : "")
                    + "\n" + SkillCard.Elem(ElementOf(ring, i));
                // 12-01 English build check: "Mastery 28  Clone 2" ran into the next slot's line. Within the slot pitch,
                // a step smaller when it does not fit (Korean fits at 12).
                if (_levels[i].preferredWidth > LevelW) _levels[i].fontSize = 10;
                SetBar(_barFill[i], Progress(uses, lv), SlotSize);
            }

            // Links, clockwise: slot i marks, slot i+1 hits.
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                var a = SlotPos(i) + Vector2.one * (SlotSize / 2f);
                var b = SlotPos(j) + Vector2.one * (SlotSize / 2f);
                var dir = (b - a).normalized;
                var from = a + dir * (SlotSize * 0.62f);
                var to = b - dir * (SlotSize * 0.62f);
                var res = i < open && j < open && ring.Slots[i] != null && ring.Slots[j] != null
                    ? Elements.Resolve(ElementOf(ring, i), ElementOf(ring, j)) : Resonance.None;
                bool forward = Elements.IsForward(res);
                var col = forward ? FxView.ElementColor(ElementOf(ring, j)) : new Color(0.45f, 0.42f, 0.38f, 0.5f);
                bool wrap = j == 0; // the last slot back to the first: named under the row, no line across it
                if (wrap) _links[i].color = Color.clear;
                else Line(_links[i], from, to, forward ? 2f : 1f, col);
                var mid = (from + to) / 2f;
                _linkNames[i].rectTransform.anchoredPosition = wrap ? new Vector2(Mathf.Round(Center.x - 45f), -Mathf.Round(RowY + SlotSize + 44f))
                    : new Vector2(Mathf.Round(mid.x - 45f), -Mathf.Round(mid.y + 4f)); // under the line: over it, the name ran into the glyph disc (12-02)
                // UX plan B4: the link names the meeting — "잿불→서리 파쇄" — or says plainly that nothing goes off.
                string name = res == Resonance.None ? "" : forward
                    ? "<color=#cfe9b4>" + FxView.ResonanceName(res) + " ✓</color>" // the pair is spelled out in the table below
                    : res == Resonance.Stack ? "<color=#8a8178>중첩</color>" : "<color=#8a8178>약공명</color>";
                _linkNames[i].text = GlossaryMarks.Mark(j == 0 && name.Length > 0 ? "4 → 1  " + name : name);
                _linkNames[i].fontSize = 12;
                if (!wrap && _linkNames[i].preferredWidth > 56f) _linkNames[i].fontSize = 10; // between two frames in every language
            }

            _resTable.text = ResonanceTable(ring, open, advise: h.UseCustomRing); // no advice to break a recommended set (critique 8 P0)
            // With a recommended set in use, no advice to break it (critique 7 P0): the set's name and what it sets off.
            _resHint.text = GlossaryMarks.Mark(ResonanceHint(ring, open, h.UseCustomRing ? null : SkillBook.PresetsFor(h.ClassId)[h.Preset].Name));

            // Detail of the chosen slot.
            var sel = _slot < open ? ring.Slots[_slot] : null;
            if (sel == null)
            {
                _detailIcon.enabled = false;
                _detailName.text = _slot < open ? $"{_slot + 1}번 칸 · 비어 있음" : $"{_slot + 1}번 칸 · 잠김";
                _detailBody.text = GlossaryMarks.Mark(_slot < open ? "아래에서 스킬을 선택해 배치합니다." : $"통합 레벨 {(_slot == 1 ? 2 : _slot == 2 ? 4 : 8)}에서 개방됩니다.");
                SetBar(_detailBarFill, 0f, 72f);
            }
            else
            {
                _detailIcon.enabled = true;
                _detailIcon.sprite = _ui.Catalog.Get(SkillIcon(sel));
                _detailName.text = $"{_slot + 1}번 칸 · {sel.Name}";
                h.SkillUses.TryGetValue(sel.BaseId, out int uses);
                int lv = SkillBook.SkillLevel(uses);
                // The shared skill card (UX plan B2): what it does, numbers, the resonance it sets up, 숙련, evolution, glyph.
                var elem = ElementOf(ring, _slot);
                var sb = new StringBuilder(SkillCard.Build(h, sel, elem: elem, sigil: ring.Sigils[_slot], title: false));
                if (sel.EvolveTo != null && !h.Evolved.Contains(sel.BaseId))
                {
                    bool byUses = uses >= sel.EvolveUses, bySigil = ring.ModsFor(_slot).Has(sel.EvolveSigil), byEssence = h.Has(sel.EvolveEssence);
                    string Mark(bool ok) => ok ? "<color=#9fd28a>✓</color>" : "<color=#6a645c>·</color>";
                    sb.Append("\n<color=#8a8178>진화 조건 (셋 중 둘)</color>  ").Append(Mark(byUses)).Append(" 사용 ").Append(Math.Min(uses, sel.EvolveUses).ToString("N0")).Append('/').Append(sel.EvolveUses.ToString("N0"))
                      .Append("   ").Append(Mark(bySigil)).Append(" 문양 ").Append(sel.EvolveSigilName)
                      .Append("   ").Append(Mark(byEssence)).Append(" 전설·고유 효과"); // the glossary's name for 정수 (loop 3)
                }
                _detailBody.text = GlossaryMarks.Mark(_cardFull ? sb.ToString() : Compact(sb.ToString()));
                _moreLabel.text = _cardFull ? "간단히" : "자세히";
                SetBar(_detailBarFill, Progress(uses, lv), 72f);
            }

            // Skill picker: only skills taken in 기억의 나무 can go in the ring.
            _available = SkillBook.Available(h.ClassId, h.IntegratedLevel, TreeSkills(h));
            while (_skillCells.Count < _available.Count) AddSkillCell();
            for (int i = 0; i < _skillCells.Count; i++)
            {
                var c = _skillCells[i];
                bool on = i < _available.Count;
                c.frame.gameObject.SetActive(on);
                if (!on) continue;
                var s = _available[i];
                // The name and the picture it carries now: an evolved 휠윈드 is listed as 불꽃 소용돌이 with that form's icon,
                // as its card and slot show it (loop 3; critique 9: the list kept the old picture under the new name).
                var shown = s.EvolveTo != null && h.Evolved.Contains(s.BaseId) ? SkillBook.Get(s.EvolveTo) : s;
                c.icon.sprite = _ui.Catalog.Get(SkillIcon(shown));
                _skillNames[i].text = shown.Name;
                int at = -1;
                for (int k = 0; k < 4; k++) if (ring.Slots[k] != null && ring.Slots[k].BaseId == s.BaseId) at = k;
                c.badge.text = at >= 0 ? (at + 1).ToString() : "";
                c.badge.transform.parent.GetComponent<Image>().enabled = at >= 0;
                _skillNames[i].fontSize = 10;
                if (_skillNames[i].preferredHeight > 25f) _skillNames[i].fontSize = 9; // two lines in every language
                c.frame.color = at == _slot ? new Color(0.35f, 0.27f, 0.12f, 0.95f) : new Color(0.08f, 0.07f, 0.07f, 0.95f);
            }
            int pickRows = Math.Max(1, (_available.Count + PickCols - 1) / PickCols);
            _preview.rectTransform.anchoredPosition = new Vector2(_preview.rectTransform.anchoredPosition.x, -(PickTop + pickRows * PickRowH + 2f));
            // The chosen one by name beside the grid title (loop 1 P0-5).
            _skillLabel.text = sel != null ? $"이 칸에 배치할 스킬  <color=#f2e6cf>· 지금: {sel.Name}</color>" : "이 칸에 배치할 스킬";
            if (_hoverPreview == 0) _preview.text = PreviewIdle;
            RenderGlyphs(ring, sel, open, h.IntegratedLevel >= SkillBook.SigilLevel);
            for (int i = 0; i < _presets.Count; i++)
            {
                bool inUse = !h.UseCustomRing && h.Preset == i;
                var pl = _presets[i].GetComponentInChildren<Text>();
                pl.color = inUse ? UiKit.Gold : UiKit.Dim;
                pl.text = SkillBook.PresetsFor(h.ClassId)[i].Name + (inUse ? "   <color=#9fd28a>사용 중</color>" : "");
            }
            if (_presetHover < 0) _presetLine.text = PresetIdle();
        }

        void AddSkillCell()
        {
            int i = _skillCells.Count;
            // 12-02 polish: eight to a row with 10 pt names (8 pt names under ten 36-unit cells read as clutter, the same
            // complaint that rebuilt the 보조 문양 tab). The cell is the icon's well; the name hangs under it.
            var frame = UiKit.Fill(_skillGrid, "skill", (i % PickCols) * PickPitch + (PickPitch - 40f) / 2f, (i / PickCols) * PickRowH, 40f, 40f, new Color(0.08f, 0.07f, 0.07f, 0.95f));
            frame.raycastTarget = true;
            var icon = _ui.Sprite(frame.transform, "icon/skill_ember_slash", 4f, 4f, 32f, 32f);
            var nm = UiKit.Label(frame.transform, "", -(PickPitch - 40f) / 2f, 42f, PickPitch - 2f, 24f, 10, TextAnchor.UpperCenter, new Color(0.72f, 0.68f, 0.62f));
            nm.lineSpacing = 0.9f;
            _skillNames.Add(nm);
            // The slot number this skill sits in, on a dark disc so it reads over any icon.
            var badgeBack = UiKit.Fill(frame.transform, "badge disc", 26f, -6f, 18f, 18f, new Color(0.05f, 0.05f, 0.09f, 0.95f));
            badgeBack.sprite = UiKit.Disc(_ui, 18, 0);
            var badge = UiKit.Label(badgeBack.transform, "", 0f, 0f, 18f, 18f, 12, TextAnchor.MiddleCenter, UiKit.Gold);
            var ptr = frame.gameObject.AddComponent<UiPointer>();
            ptr.LeftClick += () =>
            {
                if (i >= _available.Count || _slot >= SkillBook.SlotsAt(_world.Hero.IntegratedLevel)) return;
                _world.SetCustomSkill(_slot, _available[i].Id);
                Changed();
            };
            ptr.Enter += () => { _hoverPreview++; if (i < _available.Count) _preview.text = Preview(_available[i]); };
            ptr.Exit += () => { _hoverPreview = Math.Max(0, _hoverPreview - 1); _preview.text = PreviewIdle; };
            _skillCells.Add((frame, icon, badge, ptr));
        }

        /// <summary>"넣으면": the skill's name and the resonances it would make with the slot before and after.</summary>
        string Preview(SkillDef s)
        {
            var h = _world.Hero;
            var ring = h.Ring;
            int open = SkillBook.SlotsAt(h.IntegratedLevel);
            var sb = new StringBuilder();
            sb.Append("<color=#f2e6cf>").Append(s.Name).Append("</color>  <color=#8a8178>").Append(ElementName(s.Elem))
              .Append(" · 재사용 대기시간 ").Append(s.Cooldown.ToString("0.#")).Append("초</color>");
            if (_slot >= open) return sb.ToString();
            var conv = ring.ModsFor(_slot).Convert;
            var e = conv != Element.None ? conv : s.Elem;
            int prev = (_slot + 3) % 4, next = (_slot + 1) % 4;
            sb.Append("\n넣으면  ");
            sb.Append(Pair(prev < open ? ring.Slots[prev] : null, prev, e, true)).Append("   ");
            sb.Append(Pair(next < open ? ring.Slots[next] : null, next, e, false));
            return sb.ToString();
        }

        string Pair(SkillDef other, int otherSlot, Element mine, bool otherFirst)
        {
            if (other == null) return "";
            var eo = ElementOf(_world.Hero.Ring, otherSlot);
            var res = otherFirst ? Elements.Resolve(eo, mine) : Elements.Resolve(mine, eo);
            string arrow = otherFirst ? ElementName(eo) + "→" + ElementName(mine) : ElementName(mine) + "→" + ElementName(eo);
            if (Elements.IsForward(res)) return "<color=#9fd28a>" + arrow + " " + FxView.ResonanceName(res) + " ✓</color>";
            return "<color=#6a645c>" + arrow + " —</color>";
        }

        // ---------- helpers ----------

        static HashSet<string> TreeSkills(Hero h)
        {
            var set = new HashSet<string>();
            foreach (var id in h.TreeNodes) if (id.StartsWith("s:", StringComparison.Ordinal)) set.Add(id.Substring(2));
            return set;
        }

        static float Progress(int uses, int lv)
        {
            if (lv >= SkillBook.MaxSkillLevel) return 1f;
            int a = SkillBook.UsesFor(lv), b = SkillBook.UsesFor(lv + 1);
            return b > a ? Mathf.Clamp01((uses - a) / (float)(b - a)) : 1f;
        }

        static void SetBar(Image fill, float frac, float width)
        {
            var rt = fill.rectTransform;
            rt.sizeDelta = new Vector2(Mathf.Round(width * Mathf.Clamp01(frac)), rt.sizeDelta.y);
        }

        static void Line(Image img, Vector2 from, Vector2 to, float thick, Color c)
        {
            var rt = img.rectTransform;
            var d = to - from;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(from.x, -from.y);
            rt.sizeDelta = new Vector2(d.magnitude, thick);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg);
            img.color = c;
        }

        static readonly (Element mark, string effect)[] Cycle =
        {
            (Element.Ember, "피해 +50%, 주변에 파편"), (Element.Frost, "1초 기절, 2명에게 전이"), (Element.Shock, "주변에 독과 각인 전이"),
            (Element.Rot, "피해 +20%, 생명력 회복"), (Element.Void, "피해 +50%, 주변 적 끌어당김"),
        };

        /// <summary>The resonance table: "잿불 각인 → 서리로 치면 = 파쇄 · …", lit where this ring sets it off.</summary>
        static string ResonanceTable(SkillRing ring, int open, bool advise = true)
        {
            var on = new HashSet<Resonance>();
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                if (i < open && j < open && ring.Slots[i] != null && ring.Slots[j] != null) on.Add(Elements.Resolve(ElementOf(ring, i), ElementOf(ring, j)));
            }
            // 대공명 named here too (loop 4: the hunt showed "대공명 · 과부하" and this table never said what it was).
            var sb = new StringBuilder("<color=#ffcf5a>공명표</color>  <color=#8a8178>각인 → 다음 칸 원소 = 폭발 · 공명이 스킬 칸 위 금빛 막대를 채우면 대공명</color>");
            // No forward link at all: say so, and the nearest fix (loop 3 P0: a ring of 중첩/약공명 went unremarked).
            bool anyForward = false;
            foreach (var r in on) if (Elements.IsForward(r)) anyForward = true;
            string fix = advise && !anyForward ? Fix(ring, open) : null;
            if (fix != null) sb.Append("\n").Append(CountLine(ring, open)).Append(" · ").Append(fix);
            foreach (var (mark, effect) in Cycle)
            {
                var res = Elements.Forward(mark);
                bool lit = on.Contains(res);
                // Readable beige for the rest, gold with ▶ for what this ring sets off (loop 2: the dark grey rows went unread).
                sb.Append("\n").Append(lit ? "<color=#ffcf5a>▶ </color>" : "<color=#b4ac98>").Append(lit ? SkillCard.Elem(mark) : SkillCard.ElementName(mark)).Append(" → ")
                  .Append(lit ? SkillCard.Elem(Elements.Next(mark)) : SkillCard.ElementName(Elements.Next(mark))).Append(" = ")
                  .Append(lit ? "<color=#ffcf5a>" + FxView.ResonanceName(res) + "</color>" : FxView.ResonanceName(res)).Append(" · ").Append(effect)
                  .Append(lit ? "" : "</color>");
            }
            // The two links the ring also names, 중첩 and 약공명, explained in the same table (loop 1 P0-7).
            bool stack = on.Contains(Resonance.Stack), spark = on.Contains(Resonance.Spark);
            sb.Append("\n<color=").Append(stack ? "#ffcf5a>▶ " : "#b4ac98>").Append("같은 원소 = 중첩 +10%씩 (최대 5회)</color>")
              .Append("<color=#6a645c> · </color><color=").Append(spark ? "#ffcf5a>▶ " : "#b4ac98>").Append("순서 밖 = 약공명 +30%</color>");
            return sb.ToString();
        }

        /// <summary>
        /// The 공명표 tab's picture: the five elements round a circle in their order, an arrow from each to the next and
        /// the resonance that link sets off written on it — the table's rule drawn once (11-24: the tab was text only).
        /// </summary>
        void BuildCycle(UiKit ui)
        {
            var c = new Vector2(W - 200f, 170f);
            const float r = 120f;
            var at = new Vector2[Cycle.Length];
            for (int i = 0; i < Cycle.Length; i++)
            {
                float ang = Mathf.Deg2Rad * (-90f + i * 360f / Cycle.Length);
                at[i] = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
            }
            var halo = UiKit.Fill(_resTab, "light", c.x - 170f, c.y - 160f, 340f, 320f, new Color(1f, 0.72f, 0.4f, 0.12f));
            halo.sprite = UiKit.Glow(ui, 64);
            for (int i = 0; i < Cycle.Length; i++)
            {
                Vector2 a = at[i], b = at[(i + 1) % Cycle.Length], d = (b - a).normalized;
                var from = a + d * 30f; var to = b - d * 30f;
                Line(UiKit.Fill(_resTab, "arrow", 0f, 0f, 1f, 2f, Color.white), from, to, 2f, new Color(1f, 0.83f, 0.5f, 0.55f));
                var tip = UiKit.Label(_resTab, "▶", to.x - 7f, to.y - 8f, 14f, 16f, 12, TextAnchor.MiddleCenter, new Color(1f, 0.83f, 0.5f, 0.8f));
                tip.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                tip.rectTransform.anchoredPosition = new Vector2(to.x, -to.y);
                tip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg);
                var mid = (a + b) / 2f + new Vector2(-d.y, d.x) * -30f; // the resonance's name clear outside the arrow (critique 6 P0)
                UiKit.Label(_resTab, "<color=#ffcf5a>" + FxView.ResonanceName(Elements.Forward(Cycle[i].mark)) + "</color>", mid.x - 40f, mid.y - 8f, 80f, 16f, 12, TextAnchor.MiddleCenter, UiKit.Ink);
                var disc = UiKit.Fill(_resTab, "element", a.x - 26f, a.y - 26f, 52f, 52f, new Color(0.08f, 0.07f, 0.07f, 0.95f));
                disc.sprite = UiKit.Disc(ui, 52, 0);
                UiKit.Label(_resTab, SkillCard.Elem(Cycle[i].mark), a.x - 30f, a.y - 9f, 60f, 18f, 14, TextAnchor.MiddleCenter, UiKit.Ink, title: true);
            }
            UiKit.Label(_resTab, "각인된 적을 화살표 방향의 다음 원소로 타격하면 폭발합니다", c.x - 170f, c.y + r + 40f, 340f, 16f, 12, TextAnchor.UpperCenter, UiKit.Dim);
        }

        /// <summary>
        /// "지금 공명 1 (파쇄) · 약공명 2 · 중첩 1": every link the slots name, counted in the same words the links use
        /// (critique 9 P0: three 약공명 on the links and "지금 공명 0개" under them read as a contradiction).
        /// </summary>
        static string CountLine(SkillRing ring, int open)
        {
            var names = new List<string>();
            int forward = 0, weak = 0, stack = 0;
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                if (i >= open || j >= open || ring.Slots[i] == null || ring.Slots[j] == null) continue;
                var r = Elements.Resolve(ElementOf(ring, i), ElementOf(ring, j));
                if (Elements.IsForward(r)) { forward++; if (!names.Contains(FxView.ResonanceName(r))) names.Add(FxView.ResonanceName(r)); }
                else if (r == Resonance.Stack) stack++;
                else if (r == Resonance.Spark) weak++;
            }
            var sb = new StringBuilder("현재 ");
            sb.Append(forward > 0 ? $"<color=#ffcf5a>공명 {forward} ({string.Join(" · ", names)})</color>" : "<color=#ff9a6a>공명 0</color>");
            if (weak > 0) sb.Append(" · 약공명 ").Append(weak);
            if (stack > 0) sb.Append(" · 중첩 ").Append(stack);
            return sb.ToString();
        }

        /// <summary>The nearest change that sets off a resonance, with what it does: "2번 칸을 서리 스킬로 → 파쇄 (피해 +50%,
        /// 주변에 파편)". Null when there is nothing to change.</summary>
        static string Fix(SkillRing ring, int open)
        {
            if (open < 2) return null;
            for (int i = 0; i < open; i++)
            {
                int j = (i + 1) % open;
                var ei = ElementOf(ring, i);
                if (ring.Slots[i] == null || ring.Slots[j] == null || ei == Element.None) continue;
                string effect = "";
                foreach (var (mark, e) in Cycle) if (mark == ei) effect = e;
                return $"{j + 1}번 칸을 {SkillCard.Elem(Elements.Next(ei))} 스킬로 → <color=#ffcf5a>{FxView.ResonanceName(Elements.Forward(ei))}</color> <color=#cfe9b4>({effect})</color>";
            }
            return null;
        }

        /// <summary>The 배치 tab's two lines: the count of every link (공명 · 약공명 · 중첩), then the nearest fix when nothing
        /// fires (or, for a recommended set, its name), else what a 약공명 is. The full rules are on 공명표.</summary>
        static string ResonanceHint(SkillRing ring, int open, string preset)
        {
            string counts = CountLine(ring, open);
            bool firing = counts.Contains("#ffcf5a>공명 ");
            string fix = preset == null && !firing ? Fix(ring, open) : null;
            string second = fix != null ? "→ " + fix
                : "약공명은 순서 밖 원소로 타격할 때 피해 +30%만 붙습니다. 규칙은 공명표 탭에서 확인합니다.";
            return counts + "\n<color=#8a8178>" + second + "</color>";
        }

        static Element ElementOf(SkillRing ring, int slot)
        {
            var s = ring.Slots[slot];
            if (s == null) return Element.None;
            var conv = ring.ModsFor(slot).Convert;
            return conv != Element.None ? conv : s.Elem;
        }

        string SkillIcon(SkillDef s) => _ui.Catalog.Has("icon/skill_" + s.Id) ? "icon/skill_" + s.Id : "icon/skill_" + s.BaseId;

        static string SigilIcon(Sigil g) => g == Sigil.None ? "icon/item_rune" : "icon/sigil_" + g.ToString().ToLowerInvariant();

        static string ElementName(Element e)
        {
            switch (e)
            {
                case Element.Ember: return "화염";
                case Element.Frost: return "냉기";
                case Element.Shock: return "번개";
                case Element.Rot: return "독";
                case Element.Void: return "암흑";
                default: return "무속성";
            }
        }
    }
}
