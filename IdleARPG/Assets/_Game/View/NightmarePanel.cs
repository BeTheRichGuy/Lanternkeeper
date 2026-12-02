using System;
using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 악몽 던전의 화면 (docs/design/1125_nightmare_dungeon.md §5, E4): the door window (tier, what it asks, omens, the party
    /// of 통합 100 characters with their roles), the HUD while a run is on (time, kill gauge, omens, the party's life, the
    /// boss's phase) and the result card with the way home. The dungeon is its own <see cref="SimWorld"/>: entering parks
    /// the idle world here and reloads the scene on the dungeon world; going home hands the rewards over and reloads on the
    /// parked world, exactly as it was left (the idle hunt is not ticked meanwhile).
    /// </summary>
    public sealed class NightmarePanel
    {
        // ---------- the gate across the scene reload ----------

        static SimWorld _parked;
        static NightmareRun _active;
        static bool _justReturned;

        /// <summary>
        /// The editor keeps statics between play sessions (domain reload off on entering play): a run left open when play
        /// stopped came back on the next Play. Cleared as each play session starts; the door's own scene reloads happen
        /// inside one session and are not affected.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlay()
        {
            _parked = null;
            _active = null;
            _justReturned = false;
            OpenDoor = null;
        }

        /// <summary>
        /// GameBootstrap.Awake: the world to play after a door reload, if any — the dungeon's (<paramref name="inDungeon"/>),
        /// or the parked idle world coming home. False on an ordinary start.
        /// </summary>
        public static bool TakeWorld(out SimWorld world, out bool inDungeon)
        {
            world = null;
            inDungeon = false;
            if (_active != null) { world = _active.World; inDungeon = true; return true; }
            if (_parked != null) { world = _parked; _parked = null; _justReturned = true; return true; }
            return false;
        }

        /// <summary>True once, right after coming home (the caller saves at once).</summary>
        static bool _endingPending;

        /// <summary>12-01: the last tier's first clear — the game plays the story's last lines once home (GameBootstrap).</summary>
        public static bool TakeEnding()
        {
            bool r = _endingPending;
            _endingPending = false;
            return r;
        }

        public static bool TakeJustReturned()
        {
            bool r = _justReturned;
            _justReturned = false;
            return r;
        }

        public static bool InDungeon => _active != null;

        /// <summary>
        /// The town's 악몽의 문 calls this (TownView, when the player clicks the door): the door window, or the line that
        /// says what keeps it shut. GameBootstrap sets <see cref="OpenDoor"/> each scene; W does the same thing.
        /// </summary>
        public static void Open() => OpenDoor?.Invoke();

        public static Action OpenDoor;

        /// <summary>Opens the door: the idle world waits here, the scene reloads on the dungeon.</summary>
        public static void Enter(SimWorld idle, NightmareRun run, Action reload)
        {
            _parked = idle;
            _active = run;
            reload();
        }

        /// <summary>UxCapture: the other classes' heroes built in memory, so the door shows a full party without reading any save.</summary>
        public static Dictionary<string, SaveData> CapturePartySaves;

        /// <summary>UxCapture / tests in play mode: a dungeon from saves built in memory (nothing read or written on disk).</summary>
        public static void CaptureEnter(SimWorld idle, SaveData leader, List<SaveData> others, int tier, int seed)
        {
            var run = SimWorld.StartNightmare(leader, others, tier, seed);
            if (run == null) { Debug.LogWarning("[Lanternkeeper] capture dungeon: the leader is not 통합 100"); return; }
            Enter(idle, run, () => GameBootstrap.CaptureReload(GameBootstrap.FreshClass));
        }

        // ---------- shared look ----------

        static readonly Color Violet = new Color(0.72f, 0.45f, 1f), Ember = new Color(1f, 0.52f, 0.32f), Card = new Color(0.07f, 0.06f, 0.08f, 1f);

        /// <summary>§3: one colour and shape per role (shield ring, diamond, star, disc), so a role reads without its name.</summary>
        static Color RoleColor(PartyRole r) =>
            r == PartyRole.Tank ? new Color(0.45f, 0.68f, 1f) : r == PartyRole.Bruiser ? new Color(1f, 0.6f, 0.3f)
            : r == PartyRole.Support ? new Color(0.8f, 0.62f, 1f) : new Color(0.55f, 0.9f, 0.5f);

        Image RoleIcon(Transform parent, PartyRole r, float x, float y, float size)
        {
            var img = UiKit.Fill(parent, "role", x, y, size, size, RoleColor(r));
            img.sprite = r == PartyRole.Tank ? UiKit.Disc(_ui, 16, 4) : r == PartyRole.Bruiser ? UiKit.Diamond(_ui, 16)
                : r == PartyRole.Ranged ? UiKit.Star(_ui, 16) : UiKit.Disc(_ui, 16, 0);
            return img;
        }

        /// <summary>Omens by what they do: speed and bulk amber, positioning teal, punishing red, swarms green.</summary>
        static Color OmenColor(OmenId o)
        {
            switch (o)
            {
                case OmenId.Haste: case OmenId.Juggernaut: return new Color(1f, 0.75f, 0.35f);
                case OmenId.Vortex: case OmenId.Teleporter: case OmenId.Waller: return new Color(0.45f, 0.85f, 0.95f);
                case OmenId.Reflect: case OmenId.Vampiric: case OmenId.BurningGround: return new Color(1f, 0.45f, 0.42f);
                default: return new Color(0.6f, 0.9f, 0.55f);
            }
        }

        /// <summary>An omen's mark: a diamond in its colour with the name's first syllable on it.</summary>
        void OmenIcon(Transform parent, OmenId o, float x, float y, float size)
        {
            var d = UiKit.Fill(parent, "omen", x, y, size, size, OmenColor(o) * new Color(1f, 1f, 1f, 0.9f));
            d.sprite = UiKit.Diamond(_ui, 16);
            var def = Nightmare.Omen(o);
            // critique 14 11: 소용돌이 and 소환사 both begin with 소 (same mark, only the colour told them apart): they take another syllable.
            string mark = o == OmenId.Vortex ? "돌" : o == OmenId.Summoner ? "환" : def.Name.Substring(0, 1);
            UiKit.Label(d.transform, mark, 0f, 0f, size, size, Mathf.RoundToInt(size * 0.48f), TextAnchor.MiddleCenter, new Color(0.08f, 0.05f, 0.07f), title: true)
                .GetComponent<Shadow>().enabled = false;
        }

        static string OmenTip(OmenId o)
        {
            var d = Nightmare.Omen(o);
            return $"<color=#ffd27f>{d.Name}</color>\n{d.Text}\n<color=#8c8580>노리는 것: {d.Aims}</color>";
        }

        static string Glossary(string term)
        {
            foreach (var (t, m) in GameText.Glossary) if (t == term) return $"<color=#cfe6ff>{t}</color>  {m}";
            return null;
        }

        /// <summary>m:ss. Time left rounds up, time taken down (<paramref name="up"/> false), so the two add to the limit.</summary>
        static string Clock(double seconds, bool up = true)
        {
            int s = Mathf.Max(0, up ? (int)Math.Ceiling(seconds - 1e-6) : (int)Math.Floor(seconds));
            return $"{s / 60}:{s % 60:00}";
        }

        /// <summary>The face of a class's portrait, cropped from its bust (the HUD and the result show heads, not busts).</summary>
        RawImage Face(Transform parent, string classId, float x, float y, float size)
        {
            var rt = UiKit.Rect(parent, "face", x, y, size, size);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            var key = ClassSelectPanel.PortraitOf(classId);
            var sp = key != null && _ui.Catalog.Has(key) ? _ui.Catalog.Get(key) : null;
            if (sp == null) { raw.color = new Color(0.2f, 0.18f, 0.2f); return raw; }
            raw.texture = sp.texture;
            var r = sp.rect;
            float tw = sp.texture.width, th = sp.texture.height;
            // The bust's upper middle: the head and the collar.
            raw.uvRect = new Rect((r.x + r.width * 0.22f) / tw, (r.y + r.height * 0.36f) / th, r.width * 0.56f / tw, r.height * 0.56f / th);
            return raw;
        }

        // ---------- the hover card (omens, roles, the words) ----------

        RectTransform _tip;
        Text _tipText;
        object _tipFor;

        void Hover(RectTransform target, Func<string> text)
        {
            if (!target.TryGetComponent<UiPointer>(out var p)) p = target.gameObject.AddComponent<UiPointer>();
            if (target.TryGetComponent<Graphic>(out var g)) g.raycastTarget = true;
            p.Enter = () => ShowTip(target, text());
            p.Exit = () => { if (_tipFor == (object)target) HideTip(); };
        }

        void ShowTip(RectTransform target, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (_tip == null)
            {
                _tip = UiKit.Rect(_ui.Root, "Nightmare Tip", 0f, 0f, 280f, 40f);
                var back = _tip.gameObject.AddComponent<Image>();
                back.color = new Color(0.04f, 0.035f, 0.05f, 0.97f);
                back.raycastTarget = false;
                _tipText = UiKit.Label(_tip, "", 10f, 8f, 260f, 20f, 12, TextAnchor.UpperLeft, UiKit.Ink);
                _tipText.lineSpacing = 1.15f;
            }
            _tipFor = target;
            _tipText.text = text;
            float h = Mathf.Ceil(_tipText.preferredHeight) + 16f;
            _tipText.rectTransform.sizeDelta = new Vector2(260f, h - 16f);
            _tip.sizeDelta = new Vector2(280f, h);
            var old = _tip.Find("edges");
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);
            var edges = UiKit.Rect(_tip, "edges", 0f, 0f, 280f, h);
            UiKit.Edge(edges, 280f, h, new Color(1f, 0.83f, 0.5f, 0.45f));
            // Under the thing pointed at (pivots are top-left), kept on the screen; over it when there is no room below.
            var root = _ui.Root.rect;
            var top = (Vector2)_ui.Root.InverseTransformPoint(target.TransformPoint(Vector3.zero));
            var lp = new Vector2(top.x, top.y - target.rect.height - 4f);
            if (lp.y - h < root.yMin + 4f) lp.y = top.y + h + 4f;
            lp.x = Mathf.Clamp(lp.x, root.xMin + 4f, root.xMax - 284f);
            _tip.position = _ui.Root.TransformPoint(lp);
            _tip.gameObject.SetActive(true);
            _tip.SetAsLastSibling();
        }

        void HideTip()
        {
            _tipFor = null;
            if (_tip != null) _tip.gameObject.SetActive(false);
        }

        // ---------- the door window ----------

        const float W = UiKit.MediumW, H = 520f, CardW = 142f, CardH = 170f, CardGap = 10f;
        readonly UiKit _ui;
        readonly RectTransform _win;
        readonly Text _tierText, _tierSub, _detail, _omenHead, _partyHead, _warn;
        readonly RectTransform _omenRow;
        readonly RectTransform[] _cards = new RectTransform[4];
        readonly SimWorld _world;
        readonly Func<string, SaveData> _load;
        readonly string[] _classes = new string[4];
        readonly SaveData[] _saves = new SaveData[4];
        readonly bool[] _on = new bool[4];
        readonly Button _start;
        int _tier = 1, _seed, _omensFor = -1;

        /// <summary>Opens the door with the chosen party (leader's save first): the caller saves, parks and reloads.</summary>
        public Action<NightmareRun> OnStart;
        public bool Visible => _win.gameObject.activeSelf;

        public NightmarePanel(UiKit ui, SimWorld world, Func<string, SaveData> loadClass)
        {
            _ui = ui;
            _world = world;
            _load = loadClass;
            _win = ui.Window("Nightmare Door", UiKit.WindowSize.Medium, "악몽의 문", () => Show(false), out _,
                help: "통합 레벨 100 캐릭터만 들어갑니다. 현재 캐릭터가 대장이고, 통합 100인 다른 직업 캐릭터가 최대 셋 함께합니다. 악몽 세 층에서 처치율을 채우면 보스의 문이 열리고, 제한 시간 안에 보스를 쓰러뜨리면 다음 단계가 열립니다. 실패해도 잃는 것은 없습니다.",
                height: H);

            // 단계: the number, the arrows, what it asks.
            var tierHead = UiKit.Label(_win, "악몽 단계", 20f, 40f, 120f, 18f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            Hover(tierHead.rectTransform, () => Glossary("악몽 단계"));
            ui.Button(_win, "◀", 20f, 62f, 30f, 34f, () => SetTier(_tier - 1));
            _tierText = UiKit.Label(_win, "", 52f, 60f, 92f, 38f, 30, TextAnchor.MiddleCenter, UiKit.Gold, title: true);
            ui.Button(_win, "▶", 146f, 62f, 30f, 34f, () => SetTier(_tier + 1));
            ui.Button(_win, "최고", 184f, 68f, 50f, 22f, () => SetTier(_world.NightmareRecord.MaxTier));
            _tierSub = UiKit.Label(_win, "", 20f, 100f, 220f, 16f, 11, TextAnchor.UpperLeft, UiKit.Dim);
            UiKit.Fill(_win, "split", 250f, 44f, 1f, 100f, UiKit.Line);
            _detail = UiKit.Label(_win, "", 264f, 40f, W - 284f, 104f, 12, TextAnchor.UpperLeft, UiKit.Ink); // 11-26: six short lines
            _detail.lineSpacing = 1f; // 11-26: six lines in the block, the last clear of the rule
            GlossaryHint.Attach(ui, _detail);
            UiKit.Fill(_win, "rule", 16f, 152f, W - 32f, 1f, UiKit.Line);

            // 징조
            _omenHead = UiKit.Label(_win, "징조", 20f, 160f, 200f, 18f, 13, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            Hover(_omenHead.rectTransform, () => Glossary("징조"));
            UiKit.Label(_win, "단계 5부터 1개 · 20부터 2개 · 50부터 3개", W - 300f, 162f, 280f, 16f, 11, TextAnchor.UpperRight, UiKit.Dim);
            _omenRow = UiKit.Rect(_win, "omens", 20f, 182f, W - 40f, 58f);
            UiKit.Fill(_win, "rule", 16f, 248f, W - 32f, 1f, UiKit.Line);

            // 파티
            _partyHead = UiKit.Label(_win, "파티", 20f, 256f, 200f, 18f, 13, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            var roleLine = UiKit.Label(_win, GlossaryMarks.Mark("역할은 직업이 정합니다 · 탱커가 위협을 붙잡고 후열이 집중 공격합니다"), W - 420f, 258f, 400f, 16f, 11, TextAnchor.UpperRight, UiKit.Dim);
            GlossaryHint.Attach(ui, roleLine); // P2-34: the word 위협 itself, where the whole line used to be the target
            for (int i = 0; i < 4; i++)
            {
                _cards[i] = UiKit.Rect(_win, "member " + i, 20f + i * (CardW + CardGap), 278f, CardW, CardH);
                _cards[i].gameObject.AddComponent<CanvasGroup>();
            }

            // One line under the cards: a warning when the party has a gap, else what a run costs (nothing).
            _warn = UiKit.Label(_win, "", 20f, 455f, W - 40f, 16f, 11, TextAnchor.UpperCenter, UiKit.Bad);
            _start = ui.Button(_win, "악몽 입장", (W - 220f) / 2f, H - 46f, 220f, 36f, Begin);
            _start.GetComponentInChildren<Text>().fontSize = 14;
            Show(false);
        }

        public void Toggle() => Show(!Visible);

        public void Show(bool v)
        {
            if (v) Gather();
            _win.gameObject.SetActive(v);
            HideTip();
            if (v) { _win.SetAsLastSibling(); _omensFor = -1; BuildCards(); Refresh(); }
        }

        /// <summary>Who can come: this character first, then the other classes' saves (통합 100 only, chosen by default).</summary>
        void Gather()
        {
            Array.Clear(_classes, 0, 4);
            Array.Clear(_saves, 0, 4);
            _classes[0] = _world.Hero.ClassId;
            _saves[0] = _world.ToSave();
            _on[0] = true;
            int n = 1;
            foreach (var c in SkillBook.PlayableClasses)
            {
                if (c == _classes[0] || n >= 4) continue;
                _classes[n] = c;
                _saves[n] = CapturePartySaves != null && CapturePartySaves.TryGetValue(c, out var made) ? made : _load?.Invoke(c);
                _on[n] = Nightmare.Qualifies(_saves[n]);
                n++;
            }
            var rec = _world.NightmareRecord;
            _tier = Mathf.Clamp(Mathf.Max(rec.BestTier, 1), 1, Mathf.Max(1, rec.MaxTier));
            _seed = unchecked(_world.Hero.Id * 7919 + rec.RunCount * 104729 + (int)(DateTime.UtcNow.Ticks & 0xFFFFF));
        }

        void SetTier(int t)
        {
            int was = _tier;
            _tier = Mathf.Clamp(t, 1, Mathf.Max(1, _world.NightmareRecord.MaxTier));
            if (_tier == was) { if (t != was) UiKit.Play(UiKit.UiSound.Error); return; } // past the highest open tier, or under 1
            UiKit.Play(UiKit.UiSound.Tab);
            Refresh();
        }

        int PartySize()
        {
            int n = 0;
            for (int i = 0; i < 4; i++) if (_on[i] && Nightmare.Qualifies(_saves[i])) n++;
            return n;
        }

        bool HasRole(PartyRole r)
        {
            for (int i = 0; i < 4; i++) if (_on[i] && Nightmare.Qualifies(_saves[i]) && Nightmare.RoleOf(_classes[i]) == r) return true;
            return false;
        }

        /// <summary>
        /// 예상 난이도 from the account's record (it is the only honest measure here): a tier already beaten is familiar, one
        /// or two past the best a challenge, more than that dangerous. The measured ladder (design §7.3) adds two warnings:
        /// alone from tier 10, and a party with no tank.
        /// </summary>
        string Expectation(out Color c)
        {
            int best = _world.NightmareRecord.BestTier;
            string s;
            if (_tier <= best) { s = "익숙함"; c = UiKit.Good; }
            else if (_tier <= best + 2) { s = "도전"; c = UiKit.Gold; }
            else if (_tier <= best + 5) { s = "위험"; c = Ember; }
            else { s = "매우 위험"; c = UiKit.Bad; }
            return s;
        }

        void Refresh()
        {
            var rec = _world.NightmareRecord;
            int size = PartySize();
            _tierText.text = _tier.ToString();
            _tierSub.text = $"열린 단계 {Mathf.Max(1, rec.MaxTier)} · 최고 정복 {(rec.BestTier > 0 ? rec.BestTier.ToString() : "없음")}";
            double limit = Nightmare.LimitFor(size);
            int best = rec.BestTenthsFor(_tier);
            // 11-26 critique 12: six short lines that never wrap — the numbers, the clock, the record and last floor, the
            // forecast and first-clear prize, the chest, and its small print (the sure piece and the pity) in grey.
            var lines = new List<string>
            {
                $"적 생명력 <color=#ffd27f>×{Mul(Nightmare.HpMul(_tier, size))}</color> · 피해 <color=#ffd27f>×{Mul(Nightmare.DmgMul(_tier))}</color> · 정예 2배",
                $"제한 시간 <color=#ffd27f>{Clock(limit)}</color> ({(size > 1 ? "파티" : "혼자")}) · 쓰러지면 −0:30",
                best > 0 ? $"최단 기록 {Clock(best / 10.0)}" : "기록 없음",
            };
            var expect = Expectation(out var ec);
            lines.Add($"예상 난이도 <color=#{ColorUtility.ToHtmlStringRGB(ec)}>{expect}</color>");
            var nem = Nightmare.NemesisFor(_tier);
            if (nem != null) lines[2] += $" · 마지막 층 <color=#ff8c60>{nem.Name}</color>";
            if (Nightmare.FirstClearTier(_tier) && !rec.FirstClears.Contains(_tier)) lines[3] += " · <color=#e0bc74>첫 정복: 고유 1개</color>";
            // 11-25 클리어 상자 (1125_endgame_gear.md §2–3): the tier's chances per party member, then the sure piece and the pity.
            var sure = Nightmare.NemesisGear(_tier);
            string relicHex = ItemStyle.Hex(Rarity.Relic), mythHex = ItemStyle.Hex(Rarity.Mythic);
            lines.Add($"상자(1인당) <color={relicHex}>유물 {Nightmare.RelicChance(_tier) * 100f:0.#}%</color> · <color={mythHex}>신화 {Nightmare.MythicChance(_tier) * 100f:0.#}%</color> · ★ 대옵션 {Nightmare.StarChance(_tier, Rarity.Rare) * 100f:0.#}% (×{ItemGen.NightmareGreaterMul:0.#})");
            lines.Add(sure != Rarity.Common && !rec.GearFirstClears.Contains(_tier)
                ? $"<color=#8c8580>첫 정복 {ItemStyle.RarityName(sure)} 확정 · 천장 유물 {Mathf.Max(1, Nightmare.RelicPity - rec.RelicDry)}판 · 신화 {Mathf.Max(1, Nightmare.MythicPity - rec.MythicDry)}판</color>"
                : $"<color=#8c8580>천장 유물 {Mathf.Max(1, Nightmare.RelicPity - rec.RelicDry)}판 · 신화 {Mathf.Max(1, Nightmare.MythicPity - rec.MythicDry)}판</color>");
            _detail.text = GlossaryMarks.Mark(string.Join("\n", lines)); // P2-34

            if (_omensFor != _tier) BuildOmens();

            _partyHead.text = $"파티 <color=#8c8580>({size}/4)</color>";
            for (int i = 0; i < 4; i++) RefreshCard(i);
            bool leaderOk = Nightmare.Qualifies(_saves[0]);
            _start.interactable = leaderOk;
            _warn.color = UiKit.Bad;
            if (!leaderOk) _warn.text = "현재 캐릭터가 통합 레벨 100이 되어야 대장으로 입장합니다";
            else if (size > 1 && !HasRole(PartyRole.Tank)) _warn.text = "탱커가 없습니다 · 위협을 붙잡을 영웅이 없어 후열이 자주 쓰러집니다";
            else if (size == 1 && _tier >= 10) { _warn.color = UiKit.Gold; _warn.text = "혼자 입장합니다 · 통합 레벨 100인 다른 캐릭터와 함께 가면 더 안전합니다"; }
            else { _warn.color = UiKit.Dim; _warn.text = "실패해도 잃는 것은 없습니다 · 입장한 동안 방치 사냥이 멈춥니다"; }
        }

        /// <summary>A multiplier short enough for one line: ×12.8, ×436, ×3.1만 (critique 12: ×31362.7 read as a code).</summary>
        /// <summary>A big count in Korean units: 6,855만, 1.2억 (critique 12: +68,554,244 was a wall of digits).</summary>
        static string Big(long x) => x >= 100000000 ? $"{(x / 100000000.0).ToString("0.#")}억" : x >= 10000 ? $"{(x / 10000).ToString("N0")}만" : x.ToString("N0");

        static string Mul(double x) => x >= 10000 ? $"{(x / 10000).ToString("0.#")}만" : x >= 100 ? x.ToString("0") : x.ToString("0.0");

        /// <summary>The omens this door would deal (deterministic per seed and tier): a chip each, its rule on hover.</summary>
        void BuildOmens()
        {
            _omensFor = _tier;
            for (int i = _omenRow.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_omenRow.GetChild(i).gameObject);
            var omens = Nightmare.RollOmens(_tier, _seed);
            _omenHead.text = omens.Length == 0 ? "징조" : $"징조 <color=#8c8580>({omens.Length})</color>";
            if (omens.Length == 0)
            {
                GlossaryHint.Attach(_ui, UiKit.Label(_omenRow, GlossaryMarks.Mark("징조 없음 — 단계 5부터 판마다 적의 특수 규칙이 붙습니다"), 0f, 16f, W - 40f, 18f, 12, TextAnchor.UpperLeft, UiKit.Dim));
                return;
            }
            float cw = (W - 40f - 2f * 10f) / 3f;
            for (int i = 0; i < omens.Length; i++)
            {
                var o = omens[i];
                var chip = UiKit.Rect(_omenRow, "omen " + o, i * (cw + 10f), 0f, cw, 58f);
                var bg = chip.gameObject.AddComponent<Image>();
                bg.color = Card;
                UiKit.Edge(chip, cw, 58f, OmenColor(o) * new Color(1f, 1f, 1f, 0.45f));
                OmenIcon(chip, o, 10f, 15f, 28f);
                var d = Nightmare.Omen(o);
                UiKit.Label(chip, d.Name, 46f, 6f, cw - 52f, 18f, 13, TextAnchor.UpperLeft, OmenColor(o), title: true);
                UiKit.Label(chip, d.Text, 46f, 25f, cw - 52f, 30f, 11, TextAnchor.UpperLeft, UiKit.Ink).lineSpacing = 1f;
                var oo = o;
                Hover(chip, () => OmenTip(oo));
            }
        }

        // One card per hero: portrait, class, role, level, the come/stay toggle.
        readonly Text[] _cardLevel = new Text[4], _cardToggle = new Text[4];
        readonly Button[] _cardButton = new Button[4];
        readonly RectTransform[] _cardCheck = new RectTransform[4];
        readonly Image[] _cardTick = new Image[4];
        readonly Image[][] _cardEdges = new Image[4][];

        void BuildCards()
        {
            for (int i = 0; i < 4; i++)
            {
                var card = _cards[i];
                for (int k = card.childCount - 1; k >= 0; k--) UnityEngine.Object.Destroy(card.GetChild(k).gameObject);
                _cardButton[i] = null;
                string cls = _classes[i];
                card.gameObject.SetActive(cls != null);
                if (cls == null) continue;
                if (!card.TryGetComponent<Image>(out var bg)) bg = card.gameObject.AddComponent<Image>();
                bg.color = Card;
                var edge = UiKit.Rect(card, "edges", 0f, 0f, CardW, CardH);
                UiKit.Edge(edge, CardW, CardH, Color.white);
                _cardEdges[i] = edge.GetComponentsInChildren<Image>();
                var role = Nightmare.RoleOf(cls);
                // The bust at twice its art on a 1080p screen (85⅓ UI px × 1.5).
                var key = ClassSelectPanel.PortraitOf(cls);
                if (key != null && _ui.Catalog.Has(key)) _ui.Sprite(card, key, (CardW - 85.333f) / 2f, 4f, 85.333f, 85.333f);
                if (i == 0)
                {
                    var tag = UiKit.Fill(card, "leader", 6f, 6f, 34f, 16f, new Color(1f, 0.83f, 0.5f, 0.9f));
                    UiKit.Label(tag.transform, "대장", 0f, 0f, 34f, 16f, 10, TextAnchor.MiddleCenter, new Color(0.1f, 0.07f, 0.04f), title: true).GetComponent<Shadow>().enabled = false;
                }
                UiKit.Label(card, Nightmare.ClassName(cls), 0f, 90f, CardW, 18f, 14, TextAnchor.UpperCenter, UiKit.Ink, title: true);
                RoleIcon(card, role, CardW / 2f - 34f, 113f, 11f);
                UiKit.Label(card, Nightmare.RoleName(role), CardW / 2f - 20f, 110f, 80f, 16f, 11, TextAnchor.UpperLeft, RoleColor(role));
                var roleHit = UiKit.Rect(card, "role hit", CardW / 2f - 36f, 109f, 90f, 16f);
                roleHit.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
                var rr = role;
                Hover(roleHit, () => RoleTip(rr));
                _cardLevel[i] = UiKit.Label(card, "", 6f, 127f, CardW - 12f, 16f, 11, TextAnchor.UpperCenter, UiKit.Dim);
                if (i == 0)
                {
                    UiKit.Label(card, "현재 캐릭터", 6f, 147f, CardW - 12f, 16f, 11, TextAnchor.UpperCenter, UiKit.Gold);
                    continue;
                }
                int k2 = i;
                _cardButton[i] = _ui.Button(card, "", 14f, 144f, CardW - 28f, 20f, () => { _on[k2] = !_on[k2]; Refresh(); });
                _cardToggle[i] = _cardButton[i].GetComponentInChildren<Text>();
                // Critique 11: a check box, so the line reads as a state (on/off) and not as a button to press once.
                var box = _cardCheck[i] = UiKit.Rect(_cardButton[i].transform, "check", 8f, 4f, 12f, 12f);
                UiKit.Edge(box, 12f, 12f, new Color(1f, 0.85f, 0.6f, 0.8f));
                _cardTick[i] = UiKit.Fill(box, "tick", 3f, 3f, 6f, 6f, UiKit.Gold);
            }
        }

        static string RoleTip(PartyRole r)
        {
            switch (r)
            {
                case PartyRole.Tank: return "<color=#73adff>탱커</color> (서약기사)\n위협 ×5. 무리 정면에서 적을 붙잡고, 아군을 치는 적부터 떼어 옵니다. 도발의 외침은 4초간 적을 고정합니다.";
                case PartyRole.Bruiser: return "<color=#ff9a4d>브루저</color> (잿불기사)\n위협 ×1.5. 탱커가 잡은 적의 옆구리를 치는 앞줄 딜러입니다.";
                case PartyRole.Support: return "<color=#cc9eff>딜러·버퍼</color> (별점술사)\n위협 ×1. 탱커 뒤 사거리 80% 지점에서 집중 사격 표적을 치고, 별의 축복을 아군이 모였을 때 씁니다.";
                default: return "<color=#8ce680>딜러</color> (바람사냥꾼)\n위협 ×1. 탱커 뒤에서 치유·소환형 → 원거리 → 정예 순으로 집중 사격합니다.";
            }
        }

        void RefreshCard(int i)
        {
            string cls = _classes[i];
            if (cls == null) return;
            var s = _saves[i];
            bool ok = Nightmare.Qualifies(s);
            bool going = i == 0 ? ok : ok && _on[i];
            var role = Nightmare.RoleOf(cls);
            var edgeColor = i == 0 ? new Color(1f, 0.83f, 0.5f, 0.85f) : going ? RoleColor(role) * new Color(1f, 1f, 1f, 0.7f) : new Color(1f, 1f, 1f, 0.12f);
            if (_cardEdges[i] != null) foreach (var e in _cardEdges[i]) e.color = edgeColor;
            _cards[i].GetComponent<CanvasGroup>().alpha = going || i == 0 ? 1f : s == null || !ok ? 0.45f : 0.62f;
            if (s == null) _cardLevel[i].text = "<color=#8c8580>캐릭터 없음</color>";
            else
            {
                int lv = Mathf.Min(SimWorld.IntegratedCap, Mathf.Max(1, s.Level) + Mathf.Clamp(s.EmberLevel, 0, SimWorld.EmberCap));
                _cardLevel[i].text = ok ? $"통합 {lv}" : $"<color=#ff7a70>통합 {lv} · 100 필요</color>";
            }
            if (_cardButton[i] == null) return;
            _cardButton[i].interactable = ok;
            _cardToggle[i].text = s == null ? "" : !ok ? "함께 갈 수 없음" : "함께 감"; // no character: the card says so once
            _cardToggle[i].color = ok && _on[i] ? UiKit.Gold : UiKit.Dim;
            _cardCheck[i].gameObject.SetActive(ok);
            _cardTick[i].enabled = _on[i];
        }

        void Begin()
        {
            if (!Nightmare.Qualifies(_saves[0])) { UiKit.Play(UiKit.UiSound.Error); return; }
            var others = new List<SaveData>();
            for (int i = 1; i < 4; i++) if (_on[i] && _saves[i] != null) others.Add(_saves[i]);
            var run = SimWorld.StartNightmare(_saves[0], others, _tier, _seed, _world.NightmareRecord);
            if (run == null) return;
            Show(false);
            OnStart?.Invoke(run);
        }

        // ---------- the HUD (top left, built once per scene) ----------

        const float HudW = 300f, Gauge = 276f, RowH = 40f;
        RectTransform _hud, _card, _omenStrip, _gaugeBox;
        Text _hudTitle, _hudFloor, _hudTime, _hudTimeSub, _gaugeLabel, _gaugePct;
        Image _gauge, _hudBand;
        readonly Image[] _bars = new Image[4], _barBacks = new Image[4];
        readonly RawImage[] _faces = new RawImage[4];
        readonly Text[] _names = new Text[4], _hpText = new Text[4];
        readonly RectTransform[] _rows = new RectTransform[4];
        bool _cardBuilt;
        int _omenCount = -1;

        /// <summary>Where the notice list may start (UI px from the top): under the run's HUD panel, which holds the clock and the party's life.</summary>
        public float HudBottom => _hud != null && _hud.gameObject.activeSelf ? 12f + _hud.sizeDelta.y + 6f : 8f;

        /// <summary>Called each frame on the dungeon world: draws the run's state, and the result once it is over.</summary>
        public void RenderRun(SimWorld dungeon, Action goHome, bool hidden)
        {
            var run = dungeon.Dungeon;
            if (run == null) return;
            if (_hud == null) BuildHud(run);
            _hud.gameObject.SetActive(!hidden && !_cardBuilt);
            if (!hidden && !_cardBuilt) DrawHud(dungeon, run);
            if (run.State != NightmareState.Running && run.Result != null) ShowResult(run, goHome);
        }

        void BuildHud(NightmareRun run)
        {
            _hud = UiKit.Rect(_ui.Root, "Nightmare HUD", 12f, 12f, HudW, 200f);
            _hud.SetAsFirstSibling(); // under every window
            var back = _hud.gameObject.AddComponent<Image>();
            back.color = new Color(0.03f, 0.02f, 0.045f, 0.84f);
            back.raycastTarget = false;            _hudBand = UiKit.Fill(_hud, "band", 0f, 0f, HudW, 2f, Violet);
            var title = UiKit.Rect(_hud, "title hit", 12f, 8f, 170f, 20f);
            title.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            Hover(title, () => Glossary("악몽 던전"));
            _hudTitle = UiKit.Label(_hud, "", 12f, 8f, 180f, 20f, 15, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            _hudFloor = UiKit.Label(_hud, "", HudW - 120f, 10f, 108f, 18f, 12, TextAnchor.UpperRight, UiKit.Ink);
            _hudTime = UiKit.Label(_hud, "", 12f, 30f, 110f, 30f, 26, TextAnchor.UpperLeft, UiKit.Ink, title: true);
            _hudTimeSub = UiKit.Label(_hud, "", 116f, 34f, HudW - 128f, 30f, 11, TextAnchor.UpperRight, UiKit.Dim);
            _hudTimeSub.lineSpacing = 1.1f;

            // 처치율 (the boss box takes the same place on the boss floor).
            _gaugeBox = UiKit.Rect(_hud, "gauge", 12f, 66f, Gauge, 28f);
            _gaugeLabel = UiKit.Label(_gaugeBox, "처치율", 0f, 0f, 160f, 16f, 11, TextAnchor.UpperLeft, UiKit.Dim);
            var gHit = UiKit.Rect(_gaugeBox, "gauge hit", 0f, 0f, Gauge, 28f);
            gHit.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            Hover(gHit, () => Glossary("처치율"));
            _gaugePct = UiKit.Label(_gaugeBox, "", Gauge - 80f, 0f, 80f, 16f, 11, TextAnchor.UpperRight, UiKit.Ink);
            UiKit.Fill(_gaugeBox, "gauge back", 0f, 17f, Gauge, 9f, new Color(1f, 1f, 1f, 0.1f));
            _gauge = UiKit.Fill(_gaugeBox, "gauge", 0f, 17f, 0f, 9f, Violet);
            UiKit.Edge(UiKit.Rect(_gaugeBox, "gauge edge", 0f, 17f, Gauge, 9f), Gauge, 9f, new Color(1f, 0.85f, 0.6f, 0.25f));

            // Critique 11: the boss's life is the top-centre bar only (HudBar, with the phase notches); two bars in two colours
            // read as two bosses. On the boss floor this box closes up.

            _omenStrip = UiKit.Rect(_hud, "omens", 12f, 100f, Gauge, 22f);
            for (int i = 0; i < run.Members.Count && i < 4; i++)
            {
                var m = run.Members[i];
                var row = _rows[i] = UiKit.Rect(_hud, "member " + i, 12f, 0f, Gauge, RowH - 4f);
                var bg = row.gameObject.AddComponent<Image>();
                bg.color = new Color(1f, 1f, 1f, 0.035f);
                _faces[i] = Face(row, m.Hero.ClassId, 2f, 2f, 32f);
                UiKit.Edge(UiKit.Rect(row, "face edge", 2f, 2f, 32f, 32f), 32f, 32f, new Color(1f, 0.85f, 0.6f, 0.3f));
                RoleIcon(row, m.Role, 25f, 25f, 11f);
                _names[i] = UiKit.Label(row, "", 42f, 2f, Gauge - 46f, 16f, 12, TextAnchor.UpperLeft, UiKit.Ink);
                _hpText[i] = UiKit.Label(row, "", Gauge - 110f, 3f, 106f, 14f, 10, TextAnchor.UpperRight, UiKit.Dim);
                _barBacks[i] = UiKit.Fill(row, "life back", 42f, 21f, Gauge - 46f, 8f, new Color(1f, 1f, 1f, 0.1f));
                _bars[i] = UiKit.Fill(_barBacks[i].transform, "life", 0f, 0f, Gauge - 46f, 8f, new Color(0.82f, 0.22f, 0.2f));
                var rr = m.Role;
                Hover(row, () => RoleTip(rr));
            }
        }

        // Perf 11-26: the HUD's words are written only when what they say changes (every frame built some thirty strings).
        int _shownTier = -1, _shownFloor = -1, _shownSecs = -1, _shownPct = -1;
        int _subDeaths = -1, _subPenalty = -1, _subLimit = -1, _subStep = int.MinValue;
        readonly int[] _shownRow = { -1, -1, -1, -1 };

        static int ClockSeconds(double seconds) => Mathf.Max(0, (int)Math.Ceiling(seconds - 1e-6)); // what Clock shows (up)

        void DrawHud(SimWorld dungeon, NightmareRun run)
        {
            if (run.Tier != _shownTier) { _shownTier = run.Tier; _hudTitle.text = $"악몽 단계 {run.Tier}"; }
            int floorKey = run.OnBossFloor ? int.MaxValue : run.FloorNumber;
            if (floorKey != _shownFloor)
            {
                _shownFloor = floorKey;
                _hudFloor.text = run.OnBossFloor ? "<color=#ff9a70>보스 층</color>" : $"{run.FloorNumber + 1}층 <color=#8c8580>/ {Nightmare.Floors}</color>";
            }

            // Time: plain while there is plenty, gold under half, ember under a quarter, red and beating in the last minute.
            double left = run.TimeLeft, limit = Math.Max(1.0, run.LimitSeconds);
            float share = (float)(left / limit);
            var tc = share > 0.5f ? UiKit.Ink : share > 0.25f ? UiKit.Gold : left > 60 ? Ember : UiKit.Bad;
            if (left <= 60 && run.State == NightmareState.Running) tc.a = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f));
            _hudTime.color = tc;
            int secs = ClockSeconds(left);
            if (secs != _shownSecs) { _shownSecs = secs; _hudTime.text = Clock(left); }
            int step = Nightmare.TierStep(left, limit);
            int penalty = ClockSeconds(run.Penalty), limitSecs = ClockSeconds(limit);
            if (run.Deaths != _subDeaths || penalty != _subPenalty || limitSecs != _subLimit || step != _subStep)
            {
                _subDeaths = run.Deaths; _subPenalty = penalty; _subLimit = limitSecs; _subStep = step;
                _hudTimeSub.text = run.Deaths > 0 ? $"<color=#ff7a70>쓰러짐 {run.Deaths} · −{Clock(run.Penalty)}</color>\n지금 정복하면 <color=#ffd27f>+{step}단계</color>" : $"제한 {Clock(limit)}\n지금 정복하면 <color=#ffd27f>+{step}단계</color>";
            }

            // 처치율; on the boss floor the boss's own bar (top centre) says it all and this row closes up.
            bool boss = run.OnBossFloor;
            _gaugeBox.gameObject.SetActive(!boss);
            if (!boss)
            {
                float p = run.Progress;
                _gauge.rectTransform.sizeDelta = new Vector2(Gauge * p, 9f);
                bool open = run.GateOpen || p >= 1f;
                _gauge.color = open ? Color.Lerp(Ember, UiKit.Gold, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) : Violet;
                _gaugeLabel.text = open ? "<color=#ffd27f>보스 문이 열립니다</color>" : "처치율";
                int pct = Mathf.FloorToInt(p * 100f);
                if (pct != _shownPct) { _shownPct = pct; _gaugePct.text = $"{pct}%"; }
            }

            // Omens: built once (they never change in a run).
            float y = boss ? 66f : 100f;
            _omenStrip.anchoredPosition = new Vector2(12f, -y);
            if (_omenCount != run.Omens.Length)
            {
                _omenCount = run.Omens.Length;
                for (int i = _omenStrip.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_omenStrip.GetChild(i).gameObject);
                float x = 0f;
                foreach (var o in run.Omens)
                {
                    var holder = UiKit.Rect(_omenStrip, "omen", x, 0f, 22f + 6f + 60f, 22f);
                    holder.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
                    OmenIcon(holder, o, 0f, 0f, 22f);
                    UiKit.Label(holder, Nightmare.Omen(o).Name, 26f, 4f, 62f, 16f, 11, TextAnchor.UpperLeft, OmenColor(o));
                    var oo = o;
                    Hover(holder, () => OmenTip(oo));
                    x += 92f;
                }
            }
            _omenStrip.gameObject.SetActive(run.Omens.Length > 0);
            if (run.Omens.Length > 0) y += 28f;

            // The party: face, role, name, life (a fallen one shows its count back to its feet).
            for (int i = 0; i < run.Members.Count && i < 4; i++)
            {
                var m = run.Members[i];
                var row = _rows[i];
                row.anchoredPosition = new Vector2(12f, -y);
                y += RowH;
                string name = Nightmare.ClassName(m.Hero.ClassId);
                if (m.Down)
                {
                    _shownRow[i] = -1; // written again when it stands
                    _names[i].text = $"<color=#8c8580>{name}</color>";
                    _hpText[i].text = $"<color=#ff7a70>쓰러짐 · {Math.Max(0, m.DownedUntil - dungeon.Time):0}초</color>";
                    _bars[i].rectTransform.sizeDelta = new Vector2(0f, 8f);
                    _faces[i].color = new Color(0.4f, 0.35f, 0.38f, 1f);
                    // The way back fills the bar's back: 15 s to stand again.
                    float back = 1f - Mathf.Clamp01((float)((m.DownedUntil - dungeon.Time) / Nightmare.ReviveSeconds));
                    _barBacks[i].color = Color.Lerp(new Color(1f, 1f, 1f, 0.06f), new Color(1f, 1f, 1f, 0.22f), back);
                }
                else
                {
                    float f = Mathf.Clamp01(m.Hero.Stats.Hp / Mathf.Max(1f, m.Hero.Stats.MaxHp));
                    int rowKey = m.Deaths * 1000 + Mathf.CeilToInt(f * 100f);
                    if (rowKey != _shownRow[i])
                    {
                        _shownRow[i] = rowKey;
                        _names[i].text = (i == 0 ? $"<color=#ffd27f>{name}</color>" : name) + $" <color=#{ColorUtility.ToHtmlStringRGB(RoleColor(m.Role))}>{Nightmare.RoleName(m.Role)}</color>";
                        _hpText[i].text = m.Deaths > 0 ? $"쓰러짐 {m.Deaths} · {Mathf.CeilToInt(f * 100f)}%" : $"{Mathf.CeilToInt(f * 100f)}%";
                    }
                    _bars[i].rectTransform.sizeDelta = new Vector2((Gauge - 46f) * f, 8f);
                    _bars[i].color = f > 0.5f ? new Color(0.82f, 0.22f, 0.2f) : f > 0.25f ? new Color(0.95f, 0.45f, 0.15f) : new Color(1f, 0.25f, 0.2f) * (0.75f + 0.25f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)));
                    _faces[i].color = Color.white;
                    _barBacks[i].color = new Color(1f, 1f, 1f, 0.1f);
                }
            }
            _hud.sizeDelta = new Vector2(HudW, y + 4f);
            _hudBand.color = run.OnBossFloor ? new Color(1f, 0.4f, 0.3f) : Violet;
        }

        // ---------- the result card ----------

        void ShowResult(NightmareRun run, Action goHome)
        {
            if (_cardBuilt) return;
            _cardBuilt = true;
            HideTip();
            var r = run.Result;
            var rec = run.RecordAtStart;
            if (r.Cleared && r.Tier >= Nightmare.MaxTier && !rec.FirstClears.Contains(r.Tier)) _endingPending = true; // 12-01 등불을 삼킨 자
            var lines = new List<string>();
            if (r.Cleared)
            {
                lines.Add($"심지 경험치 <color=#ffd27f>+{Big(r.XpEach)}</color> <color=#8c8580>(파티 전체)</color>");
                var by = new int[(int)Rarity.Mythic + 1];
                foreach (var it in r.Loot) by[(int)it.Rarity]++;
                var parts = new List<string>();
                for (int k = by.Length - 1; k >= 0; k--) if (by[k] > 0) parts.Add($"<color={ItemStyle.Hex((Rarity)k)}>{ItemStyle.RarityName((Rarity)k)} {by[k]}</color>"); // 일반 too: the parts add up to the count
                lines.Add(parts.Count > 0 ? $"전리품 {r.Loot.Count}개 — {string.Join(" · ", parts)} <color=#8c8580>(대장 가방으로 이동, 자동 분해 적용)</color>" : $"전리품 {r.Loot.Count}개 <color=#8c8580>(대장 가방으로 이동, 자동 분해 적용)</color>");
                if (r.FirstClear != null) lines.Add($"첫 정복 보상 <color={ItemStyle.Hex(r.FirstClear.Rarity)}>{r.FirstClear.Name}</color>");
                // 11-25 클리어 상자: every relic and mythic by name (with its ★ count).
                if (r.Chest.Count > 0)
                {
                    var names = new List<string>();
                    foreach (var it in r.Chest) names.Add($"<color={ItemStyle.Hex(it.Rarity)}>{(it.GreaterCount > 0 ? new string('★', it.GreaterCount) + " " : "")}{it.Name}</color>");
                    lines.Add($"클리어 상자 {string.Join(" · ", names)}");
                }
                else lines.Add($"<color=#8c8580>클리어 상자: 이번엔 유물·신화 없음 · 천장까지 유물 {Mathf.Max(1, Nightmare.RelicPity - r.RelicDry)}판</color>");
                var best = BestItem(r.Loot);
                if (best != null && best != r.FirstClear && best.Rarity >= Rarity.Legendary) lines.Add($"최고 전리품 <color={ItemStyle.Hex(best.Rarity)}>{best.Name}</color>");
            }
            else lines.Add("<color=#8c8580>보상 없음 — 던전에서 얻은 전리품은 돌파해야만 가져갈 수 있습니다</color>");
            // Four lines fit between the rules; the best-piece line is a fifth and the card grows by what it needs (critique 14: it ran into 파티), and shrinks to one line.
            float extra = Mathf.Max(-3, lines.Count - 4) * 22f; // a failed run has one line: the card closes up instead of leaving a hollow
            const float CW = UiKit.MediumW;
            float CH = 448f + extra;
            _card = _ui.Window("Nightmare Result", UiKit.WindowSize.Medium, r.Cleared ? "악몽 정복" : "악몽에 삼켜짐", goHome, out _, height: CH);
            UiKit.Play(r.Cleared ? UiKit.UiSound.Reward : UiKit.UiSound.Error);

            string head = r.Cleared ? $"악몽 단계 {r.Tier} 정복" : r.Wiped ? $"악몽 단계 {r.Tier} · 전원 쓰러짐" : $"악몽 단계 {r.Tier} · 시간 초과";
            UiKit.Label(_card, head, 20f, 42f, CW - 40f, 30f, 24, TextAnchor.UpperCenter, r.Cleared ? UiKit.Gold : UiKit.Bad, title: true);
            int stepUp = r.NextTier - r.Tier;
            string sub = r.Cleared
                ? $"남은 시간 {Clock(r.SecondsLeft)} — 다음 단계가 {stepUp}개 더 열렸습니다"
                : r.Wiped ? "파티가 한꺼번에 쓰러졌습니다. 잃은 것은 없습니다." : "제한 시간 안에 보스를 쓰러뜨리지 못했습니다. 잃은 것은 없습니다.";
            UiKit.Label(_card, sub, 20f, 76f, CW - 40f, 18f, 12, TextAnchor.UpperCenter, UiKit.Dim);

            // Three boxes: time, tier change, record.
            int tenths = (int)Math.Round(r.Seconds * 10.0), prev = rec.BestTenthsFor(r.Tier);
            bool newTime = r.Cleared && (prev < 0 || tenths < prev), newTier = r.Cleared && r.Tier > rec.BestTier;
            float bw = (CW - 40f - 2f * 12f) / 3f;
            StatBox(0, bw, "걸린 시간", Clock(r.Seconds, false), r.Deaths > 0 ? $"<color=#ff7a70>쓰러짐 {r.Deaths}회 · −{Clock(r.Deaths * Nightmare.DeathPenalty)}</color>" : "쓰러짐 없음");
            StatBox(1, bw, "단계", r.Cleared ? $"{r.Tier} <color=#8c8580>→</color> {r.NextTier}" : $"{r.Tier}",
                r.Cleared ? $"<color=#8ce680>+{stepUp}단계</color> (남은 시간 {(stepUp >= 3 ? "50%" : stepUp == 2 ? "25%" : "25% 미만")})" : "열린 단계 그대로");
            int bestAfter = Math.Max(rec.BestTier, r.Cleared ? r.Tier : 0);
            StatBox(2, bw, "기록", bestAfter > 0 ? $"최고 {bestAfter}" : "정복 없음", // "기록 없음" over "기록만 남습니다" contradicted itself (critique 14)
                newTier ? "<color=#ffd27f>새 최고 단계!</color>" : newTime ? "<color=#ffd27f>이 단계 최단 기록!</color>"
                : prev > 0 ? $"이 단계 최단 {Clock(prev / 10.0)}" : r.Cleared ? "" : "이 판은 도전 기록에 남습니다");

            // Rewards.
            UiKit.Fill(_card, "rule", 16f, 184f, CW - 32f, 1f, UiKit.Line);
            UiKit.Label(_card, "보상", 20f, 192f, 100f, 18f, 13, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            var rewardText = UiKit.Label(_card, GlossaryMarks.Mark(string.Join("\n", lines)), 20f, 214f, CW - 40f, 80f, 12, TextAnchor.UpperLeft, UiKit.Ink);
            rewardText.lineSpacing = 1.25f;
            GlossaryHint.Attach(_ui, rewardText); // P2-34: 자동 분해 and the like

            // The party, with each one's falls.
            UiKit.Fill(_card, "rule", 16f, 300f + extra, CW - 32f, 1f, UiKit.Line);
            UiKit.Label(_card, "파티", 20f, 308f + extra, 100f, 18f, 13, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            float pw = (CW - 40f - 3f * 10f) / 4f;
            for (int i = 0; i < run.Members.Count && i < 4; i++)
            {
                var m = run.Members[i];
                var box = UiKit.Rect(_card, "member", 20f + i * (pw + 10f), 330f + extra, pw, 44f);
                box.gameObject.AddComponent<Image>().color = Card;
                UiKit.Edge(box, pw, 44f, i == 0 ? new Color(1f, 0.83f, 0.5f, 0.6f) : RoleColor(m.Role) * new Color(1f, 1f, 1f, 0.45f));
                Face(box, m.Hero.ClassId, 6f, 6f, 32f);
                RoleIcon(box, m.Role, 28f, 28f, 11f);
                UiKit.Label(box, Nightmare.ClassName(m.Hero.ClassId), 46f, 6f, pw - 50f, 16f, 12, TextAnchor.UpperLeft, i == 0 ? UiKit.Gold : UiKit.Ink, title: true);
                UiKit.Label(box, m.Deaths > 0 ? $"<color=#ff7a70>쓰러짐 {m.Deaths}회</color>" : "쓰러짐 없음", 46f, 24f, pw - 50f, 14f, 11, TextAnchor.UpperLeft, UiKit.Dim);
            }

            var home = _ui.Button(_card, "마을로 복귀", (CW - 220f) / 2f, CH - 60f, 220f, 36f, goHome);
            home.GetComponentInChildren<Text>().fontSize = 14;
            UiKit.Label(_card, "Enter · Esc", 20f, CH - 20f, CW - 40f, 14f, 10, TextAnchor.UpperCenter, UiKit.Dim);
            _card.SetAsLastSibling();
        }

        void StatBox(int i, float bw, string label, string big, string small)
        {
            var box = UiKit.Rect(_card, "stat", 20f + i * (bw + 12f), 104f, bw, 70f);
            box.gameObject.AddComponent<Image>().color = Card;
            UiKit.Edge(box, bw, 70f, new Color(1f, 0.85f, 0.6f, 0.22f));
            UiKit.Label(box, label, 0f, 6f, bw, 14f, 11, TextAnchor.UpperCenter, UiKit.Dim);
            UiKit.Label(box, big, 0f, 22f, bw, 26f, 20, TextAnchor.UpperCenter, UiKit.Ink, title: true);
            UiKit.Label(box, small, 4f, 50f, bw - 8f, 14f, 10, TextAnchor.UpperCenter, UiKit.Dim);
        }

        static Item BestItem(List<Item> items)
        {
            Item best = null;
            foreach (var it in items) if (best == null || it.Rarity > best.Rarity || (it.Rarity == best.Rarity && it.Ilvl > best.Ilvl)) best = it;
            return best;
        }

        /// <summary>The result is over the screen (keys belong to it).</summary>
        public bool ResultShowing => _cardBuilt;

        /// <summary>
        /// Home: the rewards go to the parked idle world (the leader) and to the other heroes' saves (<paramref name="saveOther"/>
        /// writes one; null in a capture), then the scene reloads on the idle world.
        /// </summary>
        public static void GoHome(Action<SimWorld> saveOther, Func<string, SaveData> loadClass, Action reload)
        {
            var run = _active;
            _active = null;
            if (run?.Result != null && _parked != null)
            {
                _parked.ApplyNightmareResult(run.Result, true);
                if (saveOther != null && loadClass != null)
                    for (int i = 1; i < run.Members.Count; i++)
                    {
                        var s = loadClass(run.Members[i].Hero.ClassId);
                        if (s == null) continue;
                        var other = SimWorld.FromSave(s);
                        other.ApplyNightmareResult(run.Result, false);
                        other.NightmareRecord = NightmareRecord.Merge(other.NightmareRecord, _parked.NightmareRecord);
                        saveOther(other);
                    }
            }
            reload();
        }
    }
}
