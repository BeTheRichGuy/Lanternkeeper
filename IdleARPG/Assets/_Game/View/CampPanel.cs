using System;
using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 마을 창 (11-25: the old 야영지 window, now opened from the town's buildings; GDD §14, 재기획 §5.9): a small diorama hub instead of a text menu. Six stations stand around the fire —
    /// blacksmith, oil store, cartographer, the fire itself (rebirth), the transmute altar and the merchant — drawn with
    /// the camp props we have; click one to see its card below with the action and its price. The blacksmith and the
    /// merchant work on the equipment spot picked in the row of worn pieces; reroll works on the affix line picked in
    /// the item card. Keys still work: C toggles, Q/E spot, A/D line, 1–3 the picked station's actions top to bottom.
    /// </summary>
    public sealed class CampPanel
    {
        const float W = UiKit.LargeW, H = UiKit.WindowH;
        readonly UiKit _ui;
        readonly SimWorld _world;
        readonly RectTransform _win, _detail;
        readonly Text _purse, _quoteText, _note;
        readonly Image[] _stationGlow = new Image[9];
        readonly Text[] _stationName = new Text[9];
        readonly Image[] _stationProp = new Image[9];
        readonly Image[] _stationBase = new Image[9]; // the gold base under the picked station (critique 8 §2.7: they are the camp's tabs)
        /// <summary>The six workshops have their card here; 게시판, 전시관 and 악몽의 문 (6–8) open their own windows.</summary>
        const int Workshops = 6;
        /// <summary>A link tab (6–8) was clicked in the town: TownView.OpenPlace opens that place's window.</summary>
        public Action<int> OpenPlace;
        readonly Text _oil, _purseHint, _todoLine;
        readonly Image _firelight;
        readonly SlotView[] _spots = new SlotView[9];
        readonly Image[] _spotMark = new Image[9];
        readonly ItemTooltip _tip;
        readonly List<GameObject> _cardBits = new List<GameObject>(); // the station card, rebuilt on a change
        public bool Visible { get; private set; }
        public Action OnChanged;

        int _station, _spot, _line, _shelf, _stamp = -1;
        /// <summary>
        /// 11-25 대장간 강화: the [목표까지 자동] target (−1: next level + 2), the run in progress (one try every 0.14 s so each
        /// success and failure is seen — idle-friendly, no clicking per try), its spot, goal and running totals.
        /// </summary>
        int _enhTarget = -1, _autoGoal = -1, _autoSpot, _enhTries, _mythicPick;
        /// <summary>Which button started the run in progress (EnhAuto or EnhSure): only that one turns into [멈춤].</summary>
        int _autoWhich;
        float _autoNext;
        SimWorld.EnhanceResult _autoSum;
        /// <summary>The last try's flash on the meter: +1 success (gold), −1 failure (grey), 0 none; and when.</summary>
        int _enhFlash;
        float _enhFlashAt = -10f;
        /// <summary>What the picked station's keeper said on opening it (SimWorld.HearLine: one new line per visit).</summary>
        string _townLine;
        string _noteText = "";
        float _noteAt = -10f;

        /// <summary>
        /// Stations: prop, drawn size, left x and what it is for, in the town's TownSpot order; the name and the grey
        /// one-liner are the town plates' own (TownView.Labels). Critique 11 2.N3: the window showed six of the nine places
        /// the hero walks between, under other words — now all nine, the last three opening their own windows. Each prop
        /// keeps a whole multiple of its art (the merchant and the statue at ×1, the altar at ×2).
        /// </summary>
        static readonly (string prop, float size, float x, string what)[] Stations =
        {
            ("prop/camp_blacksmith_forge", 128f, 24f, "강화 +1~+10 모든 옵션 · 재굴림 옵션 한 줄 다시 뽑기 · 재련 옵션 줄 추가"),
            ("prop/camp_oil_store", 96f, 160f, "오프라인 사냥 가능 시간을 늘립니다."),
            ("prop/camp_cartographer_table", 96f, 264f, "사냥터 선택 방식을 하나씩 개방합니다."),
            ("prop/camp_campfire", 64f, 368f, "레벨 상한에서 환생합니다. 장비는 그대로 두고, 잔불만큼 강해져 다시 내려갑니다."),
            ("prop/shrine_altar", 96f, 440f, "룬 승급 · 전설 3 → 1 · 고유 수치 재굴림 · 소켓 추가 · 룬 빼기 · 신화 제작"),
            ("prop/merchant", 64f, 544f, "미확인 장비 4칸 · 보스 세 마리마다 새로 입고 · 아이템 발견 +150%"),
            ("prop_sand/pilgrim_stele", 64f, 616f, "오늘의 일감 다섯 줄 · 100점이면 상자 하나 · 사냥으로만 채웁니다."),
            ("prop_sand/hourglass_statue", 96f, 688f, "고유 장비 · 막 보스 · 도감 금메달이 모이는 곳."),
            ("prop/portcullis_gate", 64f, 792f, $"통합 {SimWorld.IntegratedCap}부터 · 내 캐릭터 넷이 함께 가는 악몽 던전."),
        };

        static string StationName(int i) => TownView.Labels[i].name;

        /// <summary>Distance from this building's middle to the nearest other building's middle.</summary>
        static float NearestGap(int i)
        {
            float mid = Stations[i].x + Stations[i].size * 0.5f, gap = float.MaxValue;
            for (int j = 0; j < Stations.Length; j++)
                if (j != i) gap = Mathf.Min(gap, Mathf.Abs(Stations[j].x + Stations[j].size * 0.5f - mid));
            return gap;
        }

        /// <summary>11-25: the keeper's line (TownText, one new line a visit), in the old quote's place.</summary>
        string QuoteFor(int station) =>
            string.IsNullOrEmpty(_townLine) || TownText.Speakers[station].Length == 0 ? "" : "<i>" + TownText.Speakers[station] + ": \"" + _townLine + "\"</i>";

        /// <summary>A station picked (a building in the town, a tab here): its keeper speaks; a gift comes every fifth new line.</summary>
        void Pick(int station)
        {
            // 게시판 · 전시관 · 악몽의 문: in the town they open their own windows (closed, the window only says what they are).
            if (station >= Workshops && _world.InTown && _world.CampUnlocked) { OpenPlace?.Invoke(station); return; }
            _station = station;
            _stamp = -1;
            _townLine = null;
            if (!_world.CampUnlocked) return;
            _townLine = _world.HearLine((TownSpot)station, out var gift);
            if (gift != null)
            {
                string who = TownText.Speakers[station];
                char last = who.Length > 0 ? who[who.Length - 1] : ' ';
                bool batchim = last >= '가' && last <= '힣' && (last - '가') % 28 != 0; // 이/가 by the last syllable's final consonant
                _noteText = $"<color=#9fd28a>{who}{(batchim ? "이" : "가")} 건넨 것 · {gift}</color>";
                _noteAt = Time.unscaledTime;
            }
            if (station == 5) _world.MarkPeddlerSeen();
        }

        /// <summary>The town: a building was clicked — the window opens on its station.</summary>
        public void OpenStation(int station)
        {
            if (!Visible) SetVisible(true);
            Pick(station);
            _win.SetAsLastSibling();
        }

        public CampPanel(UiKit ui, SimWorld world)
        {
            _ui = ui;
            _world = world;
            _win = ui.Window("Camp Panel", UiKit.WindowSize.Large, TownText.TownName, Toggle, out _,
                help: "잿 파편과 등불 기름으로 장비를 다듬고 방치 기능을 엽니다. 마을의 건물이나 위의 그림을 누르면 할 수 있는 일이 나옵니다. 건물 주인은 방문할 때마다 새 이야기를 한 마디씩 합니다.");
            // D6: each currency is its own hover target, and the hover says where it comes from. Left of the ? and ×.
            _purse = UiKit.Label(_win, "", W - 404f, 8f, 150f, 14f, 12, TextAnchor.UpperRight, UiKit.Ink); // 11-25: room for 신화 조각
            _oil = UiKit.Label(_win, "", W - 250f, 8f, 186f, 14f, 12, TextAnchor.UpperRight, UiKit.Ink);
            _purseHint = UiKit.Label(_win, "", W - 544f, 24f, 480f, 14f, 11, TextAnchor.UpperRight, new Color(0.81f, 0.9f, 1f));
            foreach (var (label, hint) in new[] { (_purse, GameText.AshSource), (_oil, GameText.OilSource) })
            {
                label.raycastTarget = true;
                var hp = label.gameObject.AddComponent<UiPointer>();
                hp.Enter = () => _purseHint.text = hint;
                hp.Exit = () => _purseHint.text = "";
            }
            // D3: why the menu wears its orange dot, in the window's head.
            _todoLine = UiKit.Label(_win, "", 90f, 11f, 320f, 14f, 12, TextAnchor.UpperLeft, new Color(1f, 0.6f, 0.2f));

            // ---------- the diorama: a pool of firelight, the tent behind the fire, the stations around it ----------
            const float ground = 196f;
            float fireMid = Stations[3].x + Stations[3].size * 0.5f; // the pool and the tent stand round the fire
            var pool = _firelight = UiKit.Fill(_win, "firelight", fireMid - 240f, 40f, 480f, 220f, new Color(1f, 0.62f, 0.3f, 0.26f));
            pool.sprite = UiKit.Glow(ui, 64);
            UiKit.Fill(_win, "ground line", 16f, ground + 2f, W - 32f, 1f, UiKit.Line);
            if (ui.Catalog.Has("prop/camp_tent")) ui.Sprite(_win, "prop/camp_tent", fireMid - 64f, ground - 118f, 128f, 128f).color = new Color(0.7f, 0.66f, 0.62f);
            for (int i = 0; i < Stations.Length; i++)
            {
                int index = i;
                var st = Stations[i];
                var glow = UiKit.Fill(_win, "station glow", st.x - 20f, ground - st.size - 10f, st.size + 40f, st.size + 30f, new Color(1f, 0.8f, 0.45f, 0f));
                glow.sprite = UiKit.Glow(ui, 64);
                _stationGlow[i] = glow;
                var prop = _stationProp[i] = ui.Sprite(_win, ui.Catalog.Has(st.prop) ? st.prop : "ui/dot", st.x, ground - st.size, st.size, st.size);
                prop.raycastTarget = true;
                _stationBase[i] = UiKit.Fill(_win, "station base", st.x + st.size * 0.5f - 40f, ground + 1f, 80f, 3f, UiKit.Gold);
                _stationName[i] = UiKit.Label(_win, StationName(i), st.x - 20f, ground + 6f, st.size + 40f, 14f, 12, TextAnchor.UpperCenter, UiKit.Dim);
                _stationName[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                // 12-01 English build check: "Transmute · Sockets" ran into the next building's line. Inside the gap to the
                // nearest building, wrapping, a size smaller when it still does not fit (Korean fits as before).
                float fnW = Loc.Lang == "ko" ? 104f : Mathf.Min(104f, NearestGap(i) - 6f);
                var fn = UiKit.Label(_win, TownView.Labels[i].fn, st.x + st.size * 0.5f - fnW / 2f, ground + 20f, fnW, 12f, 11, TextAnchor.UpperCenter, new Color(0.46f, 0.44f, 0.41f));
                if (Loc.Lang != "ko" && fn.preferredWidth > fnW) fn.fontSize = 10;
                var p = prop.gameObject.AddComponent<UiPointer>();
                p.LeftClick = () => { Pick(index); UiKit.Play(UiKit.UiSound.Tab); };
                p.Enter = () => { if (_station != index) { _stationName[index].color = UiKit.Ink; _stationProp[index].color = PropColor(index, true); } };
                p.Exit = () => { if (_station != index) { _stationName[index].color = UiKit.Dim; _stationProp[index].color = PropColor(index, false); } };
            }
            // 25 px below the facility captions (11-23 loop 2 #13: the quote ran into them and read as one block) and clear of the card under it (critique 14: its feet were cut by the card).
            _quoteText = UiKit.Label(_win, "", 16f, ground + 57f, W - 32f, 14f, 12, TextAnchor.UpperCenter, new Color(0.66f, 0.61f, 0.55f));

            // ---------- the station card ----------
            _detail = UiKit.Rect(_win, "detail", 16f, ground + 74f, W - 32f, H - ground - 98f);
            var back = _detail.gameObject.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0f, 0.3f);
            back.raycastTarget = false;
            _note = UiKit.Label(_win, "", 16f, H - 22f, W - 32f, 14f, 12, TextAnchor.UpperRight, UiKit.Dim);

            // the worn pieces (blacksmith and merchant pick a spot here)
            _tip = new ItemTooltip(ui, "Camp Tooltip");
            for (int i = 0; i < 9; i++)
            {
                int spot = i;
                var sv = _spots[i] = new SlotView(ui, _detail, 12f + i * 40f, 26f, 36f, 36f, SlotStyle.Cell, "ui/ui2_cell", "ui/ui2_cell_hover");
                _spotMark[i] = UiKit.Fill(_detail, "picked", 14f + i * 40f, 64f, 32f, 2f, UiKit.Gold);
                sv.Pointer.LeftClick += () => { _spot = spot; _line = 0; _stamp = -1; };
                sv.Pointer.Enter += () => { if (sv.Item != null) { _tip.Show(sv.Item, ItemStyle.SpotName((EquipSpot)spot)); _tip.PlaceBeside(sv.Root); } };
                sv.Pointer.Exit += () => _tip.Hide();
            }
            SetVisible(false);
        }

        bool _everOpened;

        public void Toggle() => SetVisible(!Visible);

        void SetVisible(bool v)
        {
            bool opening = v && !Visible;
            if (opening)
            {
                // D3: opened for its dot, the window turns to the station that has something to do (gold), else a new line.
                // Critique 15: the very first opening is not led by a new line (it landed on the altar, the busiest card): the
                // smith, unless a place has real work (a gold dot).
                int pick = -1;
                for (int want = 2; want >= (_everOpened ? 1 : 2) && pick < 0; want--)
                    for (int i = 0; i < Workshops && pick < 0; i++) // the three link tabs open their own windows
                        if (_world.TownDot((TownSpot)i) == want) pick = i;
                if (pick >= 0) _station = pick;
                else if (!_everOpened) _station = 0;
                _everOpened = true;
            }
            Visible = v;
            _win.gameObject.SetActive(v);
            if (!v) { _tip.Hide(); foreach (var s in _spots) s.ClearHover(); }
            else _win.SetAsLastSibling();
            _stamp = -1;
            if (opening) Pick(_station);
        }

        public void NextSpot(int step)
        {
            int n = _world.Hero.Gear.Spots.Length;
            _spot = ((_spot + step) % n + n) % n;
            _line = 0;
            _stamp = -1;
        }

        /// <summary>A/D: which affix line of the chosen item to reroll.</summary>
        public void NextLine(int step)
        {
            var item = _world.Hero.Gear.Spots[_spot];
            int n = item?.Affixes.Count ?? 0;
            _line = n == 0 ? 0 : ((_line + step) % n + n) % n;
            _stamp = -1;
        }

        /// <summary>
        /// A number key in the window: the picked station's own buttons from 1 (critique 11 2.N3: the merchant's first
        /// button read "[7]" because one row of keys ran over all six stations).
        /// </summary>
        public bool Key(int n)
        {
            int which = _station == 0 ? (n >= 1 && n <= 3 ? n - 1 : -1)
                : n != 1 ? -1
                : _station == 1 ? 3 : _station == 2 ? 4 : _station == 3 ? 7 : _station == 4 ? 5 : _station == 5 ? 6 : -1;
            return which >= 0 && Buy(which);
        }

        /// <summary>0 강화 · 1 재굴림 · 2 재련 · 3 저장고 · 4 지도 제작자 · 5 변환 제단 · 6 상인 · 7 환생 (<see cref="Key"/> maps the number keys).</summary>
        public bool Buy(int which)
        {
            // 11-25 강화: the two runs start (or stop) here; a mythic made from shards asks first (30 shards cannot come back).
            if (which == EnhAuto || which == EnhSure) { ToggleAuto(which); return true; }
            if (which == AltarMythic && PickedMythic() is MythicDef pm && _world.CanCraftMythic(pm))
            {
                _ui.Confirm($"<color={ItemStyle.Hex(Rarity.Mythic)}>신화 제작</color>  {pm.Name}\n신화 조각 {SimWorld.MythicCraftShards}개와 잿 파편 {SimWorld.MythicCraftAsh}을 씁니다. ★ 줄은 최고 정복 단계의 확률로 정해집니다.", "제작", () => Do(which));
                return false;
            }
            // P0 (gap audit #1): 환생 sends the hero back to Lv 1 — it asks first, in the one shared confirm box (E3).
            if (which == 7 && _world.CanRebirth)
            {
                _station = 3;
                _stamp = -1;
                _ui.Confirm($"<color=#ffb060>환생</color>  잔불 +{_world.PendingEmber}\nLv 1 + 잔불 {_world.Hero.EmberLevel + _world.PendingEmber} = 통합 레벨 {1 + _world.Hero.EmberLevel + _world.PendingEmber}에서 다시 시작합니다. 장비는 그대로입니다.", "환생", () => Do(7));
                return false;
            }
            // P2-27: the two altar recipes that cannot be taken back ask first in the same box.
            if (which == AltarLegendary && _world.LegendaryRecipeFrom is Slot from)
            {
                _ui.Confirm($"<color=#ffb060>전설 3 → 1</color>\n가방의 {ItemTooltip.SlotName(from)} 전설 3개(레벨 낮은 순)가 사라지고\n{ItemStyle.SpotName((EquipSpot)_spot)} 전설 1개가 가방에 들어옵니다.", "변환", () => Do(which));
                return false;
            }
            if (which == AltarUnique && SimWorld.CanRerollUnique(_world.Hero.Gear.Spots[_spot]))
            {
                _ui.Confirm($"<color=#ffb060>고유 수치 재굴림</color>\n{_world.Hero.Gear.Spots[_spot].Name}의 수치가 {UniqueRange} 사이에서 다시 정해집니다.\n지금 수치로 되돌릴 수 없습니다.", "재굴림", () => Do(which));
                return false;
            }
            return Do(which);
        }

        /// <summary>P2-27 altar actions (no number key: 1–8 are taken), after the eight keyed ones; 11-25 강화 runs and 신화 제작.</summary>
        const int AltarLegendary = 8, AltarUnique = 9, AltarSocket = 10, AltarUnsocket = 11, EnhAuto = 12, EnhSure = 13, AltarMythic = 14;

        MythicDef PickedMythic()
        {
            var all = _world.CraftableMythics;
            if (all.Length == 0) return null;
            _mythicPick = ((_mythicPick % all.Length) + all.Length) % all.Length;
            return all[_mythicPick];
        }

        /// <summary>The [목표까지 자동] goal: the picked target, else two levels above the piece (at most +10).</summary>
        int EnhGoal(Item item) => Mathf.Clamp(_enhTarget > 0 ? _enhTarget : (item?.Enhance ?? 0) + 2, (item?.Enhance ?? 0) + 1, SimWorld.MaxEnhance);

        /// <summary>Starts [목표까지 자동] / [확정까지] on the picked spot, or stops the run in progress.</summary>
        void ToggleAuto(int which)
        {
            if (_autoGoal >= 0) { FinishAuto("멈췄습니다"); return; }
            var item = _world.Hero.Gear.Spots[_spot];
            if (!SimWorld.CanEnhance(item)) return;
            _autoSpot = _spot;
            _autoGoal = which == EnhSure ? item.Enhance + 1 : EnhGoal(item);
            _autoWhich = which;
            _autoSum = new SimWorld.EnhanceResult { From = item.Enhance, To = item.Enhance };
            _autoNext = Time.unscaledTime;
            _stamp = -1;
        }

        /// <summary>One try of the run in progress when its moment comes (Render).</summary>
        void TickAuto(float t)
        {
            if (_autoGoal < 0 || t < _autoNext) return;
            var item = _world.Hero.Gear.Spots[_autoSpot];
            if (item == null || item.Enhance >= _autoGoal || !SimWorld.CanEnhance(item)) { FinishAuto(null); return; }
            var r = _world.Enhance((EquipSpot)_autoSpot);
            if (r.Tries == 0) { FinishAuto("<color=#d07a6a>재료가 떨어져 멈췄습니다</color>"); return; }
            _autoSum.Tries += r.Tries; _autoSum.Successes += r.Successes; _autoSum.Ash += r.Ash; _autoSum.Oil += r.Oil; _autoSum.To = r.To;
            Flash(r.Successes > 0);
            _noteText = $"<color=#ffcf5a>강화 중</color> +{_autoSum.From} → +{r.To} · 시도 {_autoSum.Tries} (실패 {_autoSum.Tries - _autoSum.Successes}) · 목표 +{_autoGoal}";
            _noteAt = t;
            _autoNext = t + (r.Successes > 0 ? 0.35f : 0.14f); // a success holds a beat longer
            if (item.Enhance >= _autoGoal) FinishAuto(null);
            OnChanged?.Invoke();
        }

        void FinishAuto(string why)
        {
            var s = _autoSum;
            _autoGoal = -1;
            _noteText = (why != null ? why + " · " : "<color=#9fd28a>완료</color> · ") + $"+{s.From} → +{s.To} · 시도 {s.Tries} (실패 {s.Tries - s.Successes}) · 잿 파편 −{s.Ash:N0}" + (s.Oil > 0 ? $" · 등불 기름 −{s.Oil}" : "");
            _noteAt = Time.unscaledTime;
            _stamp = -1;
        }

        void Flash(bool success)
        {
            _enhFlash = success ? 1 : -1;
            _enhFlashAt = Time.unscaledTime;
            _enhTries++;
            UiKit.Play(success ? UiKit.UiSound.Reward : UiKit.UiSound.Click);
        }
        static readonly string UniqueRange = Mathf.RoundToInt(ItemGen.UniqueRollMin * 100f) + "~" + Mathf.RoundToInt(ItemGen.UniqueRollMax * 100f) + "%";

        bool Do(int which)
        {
            var spot = (EquipSpot)_spot;
            Item made = null;
            bool ok;
            switch (which)
            {
                case 0:
                {
                    var r = _world.Enhance(spot);
                    ok = r.Tries > 0;
                    if (ok) Flash(r.Successes > 0);
                    if (ok) { _noteText = r.Successes > 0 ? $"<color=#ffcf5a>성공!</color> 강화 +{r.To}" : "<color=#b4ac98>실패</color> · 장비는 그대로 · 장인의 기운이 찼습니다"; _noteAt = Time.unscaledTime; _stamp = -1; OnChanged?.Invoke(); return true; }
                    break;
                }
                case AltarMythic: ok = PickedMythic() is MythicDef md && (made = _world.CraftMythic(md.Id)) != null; break;
                case 1: ok = _world.Reroll(spot, _line); break;
                case 2: ok = _world.Temper(spot); break;
                case 3: ok = _world.UpgradeOilStore(); break;
                case 4: ok = _world.UpgradeCartographer(); break;
                case 5:
                    var upFrom = _world.TransmuteFrom;
                    ok = _world.TransmuteRune();
                    if (ok && Runes.Grade(upFrom + 1) > Runes.Grade(upFrom)) GradeUp(upFrom); // 천둥→부패, 등불→맹세, 별→바람
                    break;
                case 6: ok = (made = _world.BuyStock(_shelf)) != null; break; // 11-25: the peddler's shelves (보스 세 마리마다 입고)
                case AltarLegendary: ok = (made = _world.TransmuteLegendaries(Equipment.SlotOf(spot))) != null; break;
                case AltarUnique: ok = _world.RerollUnique(spot); break;
                case AltarSocket: ok = _world.AddSocket(spot); break;
                case AltarUnsocket: ok = _world.RemoveRunes(spot); break;
                default: ok = _world.Rebirth(); break;
            }
            _noteText = !ok ? (which == 6 && _world.PeddlerStock[_shelf].Sold ? "<color=#d07a6a>팔린 물건입니다 · 다음 입고를 기다리세요</color>" : "<color=#d07a6a>재료가 부족하거나 최대 단계에 도달했습니다</color>")
                : made != null ? $"<color={ItemStyle.Hex(made.Rarity)}>{made.Name}</color> 가방에 넣었습니다"
                : which == AltarUnsocket ? "<color=#9fd28a>완료</color> · 룬 보관함으로 룬을 돌려보냈습니다"
                : "<color=#9fd28a>완료</color>";
            _noteAt = Time.unscaledTime;
            // The key's station comes forward so the result is in view.
            _station = which <= 2 ? 0 : which == 3 ? 1 : which == 4 ? 2 : which == 5 || which >= AltarLegendary ? 4 : which == 6 ? 5 : 3;
            if (which == EnhAuto || which == EnhSure) _station = 0;
            _stamp = -1;
            if (ok)
            {
                if (which != 7) UiKit.Play(UiKit.UiSound.Reward); // a bought upgrade chimes; 환생 has its own sound
                OnChanged?.Invoke();
            }
            return ok;
        }

        /// <summary>The picked station full bright, the others dimmed (lit a little under the pointer); all dark while locked.</summary>
        Color PropColor(int i, bool hover)
        {
            if (!_world.CampUnlocked) return i == _station ? new Color(0.42f, 0.4f, 0.4f) : new Color(0.22f, 0.21f, 0.23f);
            return i == _station ? Color.white : hover ? new Color(0.85f, 0.83f, 0.8f) : new Color(0.45f, 0.43f, 0.41f);
        }

        static string Cost((int ash, int oil) c) => $"잿 파편 {c.ash:N0} · 등불 기름 {c.oil:N0}";

        /// <summary>The purse holds this much (the price turns red on a button where it does not, critique 8 §2.7).</summary>
        bool Afford((int ash, int oil) c) => _world.Bag.AshShards >= c.ash && _world.Bag.LanternOil >= c.oil;

        public void Render()
        {
            if (!Visible) return;
            float t = Time.unscaledTime;
            // The picked station breathes in the firelight.
            for (int i = 0; i < Stations.Length; i++)
                _stationGlow[i].color = new Color(1f, 0.8f, 0.45f, i == _station ? 0.32f + 0.08f * Mathf.Sin(t * 2.5f) : 0f);
            if (_noteText.Length > 0 && t - _noteAt > 4f && _autoGoal < 0) { _noteText = ""; _stamp = -1; }
            TickGradeUp(t);
            TickAuto(t);

            var w = _world;
            int stamp = 17;
            unchecked
            {
                // Everything the card reads: the hunt goes on while the camp is open (auto-equip, runes, area level).
                foreach (int x in new[] { w.Bag.AshShards, w.Bag.LanternOil, w.OilStoreLevel, w.CartographerLevel, _spot, _line, _station,
                    w.CampUnlocked ? 1 : 0, _noteText.Length, w.Hero.Level, (int)w.TransmuteFrom, w.PendingEmber, w.GambleCost, w.CanRebirth ? 1 : 0, w.FloorIndex,
                    w.PeddlerRestocks, w.PeddlerBosses, _shelf, (_townLine ?? "").Length,
                    w.Bag.MythicShards, _enhTarget, _autoGoal, _enhTries, _mythicPick, t - _enhFlashAt < 0.6f ? 1 : 0 })
                    stamp = stamp * 31 + x;
                foreach (var it in w.Hero.Gear.Spots)
                    stamp = stamp * 31 + (it == null ? 0 : it.Uid * 7 + it.Enhance * 3 + it.EnhanceMeter * 5 + it.Rerolls + it.Affixes.Count * 11 + it.StabilityLeft
                        + it.Sockets * 13 + (it.RuneSlots?.Count ?? 0) * 17);
                foreach (int n in w.Bag.RuneCounts) stamp = stamp * 31 + n;
                foreach (int n in AltarFodder()) stamp = stamp * 31 + n; // the bag's legendaries (전설 3 → 1)
                foreach (var o in w.PeddlerStock) stamp = stamp * 31 + (int)o.Slot * 4 + (o.Sold ? 1 : 0);
            }
            if (stamp == _stamp) return;
            _stamp = stamp;
            Rebuild();
        }

        /// <param name="terms">P2-34: a description (not a name or a stat row): its glossary words are underlined and explained on a hover.</param>
        Text CardText(string text, float x, float y, float w, float h, Color? c = null, bool terms = false)
        {
            var l = UiKit.Label(_detail, terms ? GlossaryMarks.Mark(text) : text, x, y, w, h, 12, TextAnchor.UpperLeft, c);
            if (terms) GlossaryHint.Attach(_ui, l);
            _cardBits.Add(l.gameObject);
            return l;
        }

        /// <param name="afford">False when the purse is short: the price shows red (critique 8 §2.7).</param>
        /// <param name="why">11-26 critique 12: a refused button keeps its short name; why it is refused stands at its right in
        /// small grey (a sentence in the button read as a description, not an action).</param>
        void CardButton(string text, float x, float y, float w, int which, bool enabled, bool afford = true, string why = null)
        {
            const float h = 22f;
            // Critique 6 #8: "name · effect" on the left, the price on the right (one run-on line read as a sentence).
            int at = text.IndexOf(" · 잿 파편", StringComparison.Ordinal);
            string left = at >= 0 ? text.Substring(0, at) : text, price = at >= 0 ? text.Substring(at + 3) : null;
            var b = _ui.Button(_detail, left, x, y, w, h, () => Buy(which));
            b.interactable = enabled;
            // A refused button reads as a dark bar with light text (grey on grey was unreadable) and says why in its words.
            var cb = b.colors;
            cb.disabledColor = new Color(0.102f, 0.102f, 0.102f, 1f);
            if (enabled)
            {
                // Critique 8 §2.7: a thin outline read as a box, not a button. A raised face: warmer body, a full bronze
                // edge, a lit top line.
                cb.normalColor = new Color(0.17f, 0.13f, 0.09f, 1f);
                cb.highlightedColor = new Color(0.27f, 0.2f, 0.12f, 1f);
                cb.selectedColor = cb.normalColor;
                foreach (var edge in b.GetComponentsInChildren<Image>()) if (edge.gameObject.name == "edge") edge.color = new Color(0.78f, 0.6f, 0.36f, 1f);
                UiKit.Fill(b.transform, "lit", 1f, 1f, w - 2f, 1f, new Color(1f, 0.88f, 0.62f, 0.35f));
            }
            b.colors = cb;
            var label = b.GetComponentInChildren<Text>();
            label.color = enabled ? UiKit.Gold : new Color(0.69f, 0.69f, 0.69f);
            if (price != null)
            {
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.offsetMin = new Vector2(10f, label.rectTransform.offsetMin.y);
                var cost = UiKit.Label(b.transform, price, 0f, 0f, w - 10f, h, 12, TextAnchor.MiddleRight, // centred in its row
                    !enabled ? new Color(0.55f, 0.55f, 0.55f) : afford ? new Color(0.86f, 0.8f, 0.66f) : UiKit.Bad);
                cost.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            else if (why != null)
            {
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.offsetMin = new Vector2(10f, label.rectTransform.offsetMin.y);
                var note = UiKit.Label(b.transform, why, 0f, 0f, w - 10f, h, 11, TextAnchor.MiddleRight, new Color(0.6f, 0.58f, 0.55f));
                note.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            _cardBits.Add(b.gameObject);
        }

        void Rebuild()
        {
            foreach (var g in _cardBits) UnityEngine.Object.Destroy(g);
            _cardBits.Clear();
            var w = _world;
            var h = w.Hero;
            _purse.text = $"잿 파편 <color=#ffcf5a>{w.Bag.AshShards:N0}</color>";
            _oil.text = $"등불 기름 <color=#ffcf5a>{w.Bag.LanternOil}</color>"
                + (w.Bag.MythicShards > 0 || w.NightmareUnlocked ? $"   <color={ItemStyle.Hex(Rarity.Mythic)}>신화 조각</color> <color=#ffcf5a>{w.Bag.MythicShards}</color>" : "");
            int up = w.CampUpgradeAffordable;
            _todoLine.text = !w.CampUnlocked ? "" : w.CanRebirth ? "● 모닥불에서 환생할 수 있습니다"
                : up == 1 ? "● 기름 저장고를 확장할 수 있습니다" : up == 2 ? "● 지도 제작자의 다음 기능을 열 수 있습니다" : "";
            bool open = w.CampUnlocked;
            _quoteText.text = open ? QuoteFor(_station) : "";
            _note.text = _noteText;
            // D6: before the act I boss the camp is dark — the fire unlit, the stations in shadow; a click still says what each will do.
            _firelight.enabled = open;
            for (int i = 0; i < Stations.Length; i++)
            {
                _stationProp[i].color = PropColor(i, false);
                _stationName[i].color = i == _station ? UiKit.Gold : UiKit.Dim;
                _stationBase[i].enabled = i == _station;
            }

            bool spots = w.CampUnlocked && (_station == 0 || _station == 4); // the peddler sells off his own shelves now
            if (!spots) { _tip.Hide(); foreach (var sv in _spots) sv.ClearHover(); } // a hidden cell never gets its pointer exit
            for (int i = 0; i < 9; i++)
            {
                _spots[i].Root.gameObject.SetActive(spots);
                _spotMark[i].enabled = spots && i == _spot;
                if (!spots) continue;
                var was = _spots[i].Item;
                _spots[i].Show(h.Gear.Spots[i], null);
                if (_spots[i].Hovering && was != _spots[i].Item) // the piece under the pointer changed (auto-equip)
                {
                    if (_spots[i].Item != null) { _tip.Show(_spots[i].Item, ItemStyle.SpotName((EquipSpot)i)); _tip.PlaceBeside(_spots[i].Root); }
                    else _tip.Hide();
                }
            }
            var st = Stations[_station];
            CardText("<b>" + StationName(_station) + "</b>", 12f, 6f, 300f, 16f, UiKit.Gold);
            if (!w.CampUnlocked)
            {
                LockedPreview(st.what);
                return;
            }
            float cx = spots ? 384f : 12f; // the card's text column, right of the spot row when it shows
            float cw = W - 32f - cx - 12f;
            CardText(st.what, spots ? cx : 120f, 6f, spots ? cw : 600f, 16f, UiKit.Dim, terms: true);
            var item = h.Gear.Spots[_spot];
            switch (_station)
            {
                case 0: Blacksmith(item, cx, cw); break;
                case 1:
                    // The real cap (SimWorld.OfflineCapSeconds: 12 h + 3 h a level); the next level adds the same step.
                    int capH = (int)(w.OfflineCapSeconds / 3600.0), stepH = 3;
                    CardText($"Lv {w.OilStoreLevel}   오프라인 상한 {capH}시간"
                        + (w.OilStoreLevel >= SimWorld.MaxOilStore ? "  <color=#8a8178>(최대)</color>" : $"  →  {capH + stepH}시간"), 12f, 34f, 600f, 14f);
                    if (w.OilStoreLevel < SimWorld.MaxOilStore)
                        CardButton($"[1] 저장고 확장 · {Cost(SimWorld.OilStoreCost(w.OilStoreLevel))}", 12f, 60f, 300f, 3, true, Afford(SimWorld.OilStoreCost(w.OilStoreLevel)));
                    OilGauge(capH);
                    break;
                case 2:
                    CardText($"Lv {w.CartographerLevel}   " + (w.CartographerLevel == 0 ? "다음: 원정 지령 [O]" : w.CartographerLevel == 1 ? "원정 지령 활성 · 다음: 층 고정 [L]"
                        : w.CartographerLevel == 2 ? "원정 지령 · 층 고정 활성 · 다음: 도감 우선 [L]" : "원정 지령 · 층 고정 · 도감 우선 활성"), 12f, 34f, 700f, 14f);
                    if (w.CartographerLevel < SimWorld.MaxCartographer)
                        CardButton($"[1] 다음 기능 · {Cost(SimWorld.CartographerCost(w.CartographerLevel))}", 12f, 60f, 300f, 4, true, Afford(SimWorld.CartographerCost(w.CartographerLevel)));
                    break;
                case 3:
                    CardText($"잔불 {h.EmberLevel} · 환생 {h.Rebirths}회", 12f, 34f, 600f, 14f);
                    if (!w.CanRebirth) CardText(Edition.Demo ? $"환생 · {Edition.LockedLine}"
                        : h.EmberLevel >= SimWorld.EmberCap ? "잔불이 모두 켜졌습니다 · 이제 경험치는 심지 레벨로 쌓입니다."
                        : $"Lv {SimWorld.LevelCap}에서 개방됩니다.", 12f, 52f, 600f, 14f, UiKit.Dim);
                    else
                    {
                        CardText($"<color=#ffb060>잔불 +{w.PendingEmber}</color>  Lv 1로 · 장비 유지 · 돌파한 막은 고속 진행 (방 절반, 처치 ×2~5)", 12f, 52f, 800f, 14f);
                        CardButton("[1] 환생", 12f, 76f, 220f, 7, true);
                    }
                    break;
                case 4: Altar(item, cx, cw); break;
                case 5: Peddler(); break;
            }
            StationNotes();
        }

        /// <summary>
        /// critique 14 13: the cartographer's and the campfire's cards held two lines and a button over a half-empty box. They say
        /// what the station gives (what is open reads bright, what is not yet reads dim).
        /// </summary>
        void StationNotes()
        {
            var w = _world;
            if (_station == 2)
            {
                int lv = w.CartographerLevel;
                CardText("지도 제작자가 열어 주는 것", 12f, 104f, 600f, 14f, UiKit.Dim);
                var rows = new (string text, int need)[]
                {
                    ("[O] 원정 명령 · 방을 도는 순서를 고릅니다", 1),
                    ("[L] 층 고정 · 보스를 잡은 뒤에도 같은 층에서 계속 사냥합니다", 2),
                    ("[L] 도감 우선 · 도감이 덜 찬 층에서 머뭅니다", 3),
                    ("[L] 최상층 반복 · 닿은 구역을 계속 돕니다", 3),
                };
                for (int i = 0; i < rows.Length; i++)
                    CardText((lv >= rows[i].need ? "● " : "○ ") + rows[i].text + (lv >= rows[i].need ? "" : "  (Lv " + rows[i].need + ")"), 12f, 124f + i * 20f, W - 56f, 14f, lv >= rows[i].need ? UiKit.Ink : UiKit.Dim);
            }
            else if (_station == 3)
            {
                CardText("환생하면", 12f, 118f, 600f, 14f, UiKit.Dim);
                CardText($"· 레벨은 1로 돌아가고, 쌓인 경험치는 영구 잔불 레벨로 남습니다 (최대 {SimWorld.EmberCap})", 12f, 138f, W - 56f, 14f);
                CardText($"· 통합 레벨은 현재 레벨 + 잔불 레벨입니다 (최대 {SimWorld.IntegratedCap})", 12f, 158f, W - 56f, 14f, terms: true);
            }
        }

        /// <summary>
        /// D6 잠긴 야영지: what the picked station will do once open, the six at a glance, and how far the act I boss is —
        /// a bar that fills floor by floor (`석관 군주까지 N층`).
        /// </summary>
        void LockedPreview(string what)
        {
            var w = _world;
            CardText($"<color=#8a8178>잠김</color>  {GameText.MenuOpensWhen(MenuId.Camp)}", 120f, 6f, 600f, 16f, UiKit.Dim);
            CardText($"열리면: {what}", 12f, 30f, W - 56f, 14f, UiKit.Ink, terms: true);
            // The other five in one line each would crowd the card: their short captions already stand under the props.
            CardText("건물을 누르면 할 수 있는 일이 나옵니다. 사냥은 그대로 이어집니다.", 12f, 52f, W - 56f, 14f, UiKit.Dim);

            var boss = EnemyRoster.Acts[0].Boss;
            string bossName = boss != null ? boss.Name : "막 I 보스";
            int total = SimWorld.ActBossFloorInAct;
            int done = w.ActLoop > 0 ? total : Mathf.Clamp(w.FloorInAct, 0, total);
            int left = total - done;
            float bw = W - 56f, by = 104f;
            CardText(left > 0 ? $"{bossName}까지 <color=#ffcf5a>{left}층</color>" : $"{bossName}의 층입니다 · 처치하면 마을이 열립니다", 12f, by - 20f, bw, 14f, UiKit.Ink);
            var back = UiKit.Fill(_detail, "boss progress back", 12f, by, bw, 10f, new Color(0f, 0f, 0f, 0.6f));
            _cardBits.Add(back.gameObject);
            var fill = UiKit.Fill(_detail, "boss progress", 13f, by + 1f, Mathf.Round((bw - 2f) * done / Mathf.Max(1f, total)), 8f, new Color(1f, 0.62f, 0.25f, 0.95f));
            _cardBits.Add(fill.gameObject);
            for (int f = 1; f < total; f++) // one notch per floor
                _cardBits.Add(UiKit.Fill(_detail, "notch", 12f + Mathf.Round(bw * f / total), by, 1f, 10f, new Color(0f, 0f, 0f, 0.7f)).gameObject);
            CardText("1층", 12f, by + 14f, 60f, 12f, UiKit.Dim);
            CardText($"{bossName} ({total + 1}층)", 12f + bw - 200f, by + 14f, 200f, 12f, UiKit.Dim).alignment = TextAnchor.UpperRight;
        }

        /// <summary>How many bag legendaries the altar may take, per slot (SimWorld.IsAltarFodder).</summary>
        int[] AltarFodder()
        {
            var n = new int[(int)Slot.Amulet + 1];
            foreach (var it in _world.Bag.Items) if (SimWorld.IsAltarFodder(it) && !_world.InOtherLoadout(it)) n[(int)it.Slot]++;
            return n;
        }

        /// <summary>
        /// P2-27 변환 제단: five action rows on the right (룬 승급, 전설 3 → 1, 고유 수치 재굴림, 소켓 추가, 룬 빼기); the left
        /// column under the worn pieces shows the picked piece's sockets and runes and the bag's legendaries per slot.
        /// </summary>
        void Altar(Item item, float cx, float cw)
        {
            var w = _world;
            string spotName = ItemStyle.SpotName((EquipSpot)_spot);

            var rune = w.TransmuteFrom;
            CardButton(rune == Rune.None ? "[1] 룬 승급"
                : $"[1] 룬 승급 · {ItemStyle.RuneName(rune)} ×3 → {ItemStyle.RuneName(rune + 1)}"
                    + (Runes.Grade(rune + 1) > Runes.Grade(rune) ? $" ({ItemStyle.RuneGradeTag(Runes.Grade(rune + 1))} 등급으로)" : "") + $" · 잿 파편 {SimWorld.TransmuteAsh:N0}",
                cx, 30f, cw, 5, rune != Rune.None, w.Bag.AshShards >= SimWorld.TransmuteAsh, rune == Rune.None ? "같은 룬 3개 필요" : null);

            var fodder = AltarFodder();
            int most = 0;
            foreach (int k in fodder) most = Mathf.Max(most, k);
            var from = w.LegendaryRecipeFrom;
            CardButton(from is Slot f ? $"전설 3 → 1 · {ItemTooltip.SlotName(f)} 3개 → {spotName} · {Cost(SimWorld.LegendaryRecipeCost)}" : "전설 3 → 1",
                cx, 54f, cw, AltarLegendary, from != null, Afford(SimWorld.LegendaryRecipeCost), from == null ? $"같은 부위 전설 3개 필요 (지금 최대 {most}개)" : null);

            bool unique = SimWorld.CanRerollUnique(item);
            CardButton(unique ? $"고유 수치 재굴림 · {UniqueRange} · {Cost(SimWorld.UniqueRerollCost(item))}" : "고유 수치 재굴림",
                cx, 78f, cw, AltarUnique, unique, unique && Afford(SimWorld.UniqueRerollCost(item)), unique ? null : $"{spotName}에 고유 장비 없음");

            bool socket = SimWorld.CanAddSocket(item);
            int cap = item == null ? 0 : SimWorld.MaxSockets(item.Slot);
            CardButton(socket ? $"소켓 추가 · {item.Sockets} → {item.Sockets + 1}칸 · {Cost(SimWorld.SocketCost(item))}" : "소켓 추가",
                cx, 102f, cw, AltarSocket, socket, socket && Afford(SimWorld.SocketCost(item)),
                socket ? null : item == null ? "고른 부위가 비어 있음" : cap == 0 ? "무기·갑옷·투구만" : $"이미 최대 ({cap}칸)");

            int runes = item?.RuneSlots?.Count ?? 0;
            CardButton(runes > 0 ? $"룬 빼기 · {RuneList(item)} → 룬 보관함 · 잿 파편 {SimWorld.UnsocketAsh:N0}" : "룬 빼기",
                cx, 126f, cw, AltarUnsocket, runes > 0, w.Bag.AshShards >= SimWorld.UnsocketAsh, runes > 0 ? null : "꽂힌 룬 없음");

            // 11-25 신화 제작 (1125_endgame_gear.md §2): ◀ ▶ picks one of this class's mythics, 30 shards make it.
            var pm = PickedMythic();
            if (pm != null)
            {
                bool can = w.CanCraftMythic(pm);
                string mh = ItemStyle.Hex(Rarity.Mythic);
                CardButton($"신화 제작 · <color={mh}>{pm.Name}</color> · 잿 파편 {SimWorld.MythicCraftAsh:N0} · 신화 조각 {w.Bag.MythicShards} / {SimWorld.MythicCraftShards}",
                    cx, 150f, cw - 52f, AltarMythic, w.Bag.MythicShards >= SimWorld.MythicCraftShards, can);
                SmallButton("◀", cx + cw - 48f, 150f, () => { _mythicPick--; _stamp = -1; });
                SmallButton("▶", cx + cw - 24f, 150f, () => { _mythicPick++; _stamp = -1; });
                var ess = ItemData.Essence(pm.MythicEssenceId);
                // the pick's 신화 효과 (two lines at most; where shards come from is in the left column)
                CardText($"<color=#8a8178>신화 효과:</color> {(ess != null ? ess.Text : "")}", cx, 176f, cw, 30f, UiKit.Ink, terms: true);
            }

            // The left column: the picked piece, then the bag's legendaries.
            if (item == null) CardText($"{spotName} · 비어 있음", 12f, 76f, 360f, 14f, UiKit.Dim);
            else
            {
                CardText($"<color={ItemStyle.Hex(item.Rarity)}>{item.Name}</color>", 12f, 76f, 360f, 14f);
                string rw = item.Runeword != null ? $"  <color=#a8c4ff>룬어 {item.Runeword.Name}</color>" : "";
                CardText(cap == 0 ? "소켓 없음 (무기·갑옷·투구만)" : $"소켓 {item.Sockets} / {cap}칸 · 룬 {(runes > 0 ? RuneList(item) : "없음")}{rw}",
                    12f, 94f, 360f, 14f, UiKit.Dim, terms: true);
            }
            var sb = new System.Text.StringBuilder();
            for (int s = 0; s < fodder.Length; s++)
                if (fodder[s] > 0) sb.Append(sb.Length > 0 ? " · " : "").Append(ItemTooltip.SlotName((Slot)s)).Append(' ').Append(fodder[s]);
            RuneHoard(12f, 113f);
            CardText($"가방의 전설 <color=#8a8178>(잠금·★ 제외)</color>  {(sb.Length > 0 ? sb.ToString() : "없음")}", 12f, 166f, 360f, 14f);
            CardText("3 → 1: 가장 많은 부위의 낮은 3개 → 고른 부위 1개", 12f, 180f, 360f, 14f, UiKit.Dim, terms: true);
            CardText("분해 시 신화 조각: 유물 1(★ 3) · 신화 5", 12f, 194f, 360f, 14f, UiKit.Dim, terms: true);
        }

        /// <summary>
        /// 11-25 룬 보관함 by grade (docs/design/1125_sockets_runes.md §3): four rows of 13 px, each the grade's dot and name,
        /// then its three runes as small filled sockets with the count and how far the next upgrade is (3 → 1).
        /// </summary>
        void RuneHoard(float x, float y)
        {
            var counts = _world.Bag.RuneCounts;
            for (int g = 1; g <= Runes.Grades; g++)
            {
                float ry = y + (g - 1) * 13f;
                _cardBits.Add(_ui.Sprite(_detail, "ui/rune_dot_g" + g, x, ry + 3f, 7f, 7f).gameObject);
                _cardBits.Add(UiKit.Label(_detail, ItemStyle.RuneGradeTag(g), x + 10f, ry, 52f, 13f, 11).gameObject);
                for (int k = 0; k < 3; k++)
                {
                    var r = (Rune)((g - 1) * 3 + k + 1);
                    int n = counts[(int)r];
                    float ex = x + 64f + k * 98f;
                    var hole = _ui.Sprite(_detail, "ui/rune_socket_s", ex, ry + 1f, 11f, 11f);
                    var gl = _ui.Sprite(_detail, ItemStyle.RuneGlyph(r), ex + 2f, ry + 3f, 7f, 7f);
                    var ring = _ui.Sprite(_detail, "ui/rune_ring_s_g" + g, ex, ry + 1f, 11f, 11f);
                    if (n == 0) gl.color = ring.color = new Color(1f, 1f, 1f, 0.3f); // none in the hoard: the empty hole shows through
                    _cardBits.Add(hole.gameObject); _cardBits.Add(gl.gameObject); _cardBits.Add(ring.gameObject);
                    // "잿 2/3" (one short of an upgrade), "천둥 4 승급", "등불 0" dim; 문 is the last rune: its count alone
                    string line = n == 0 ? "<color=#5f5850>" + Runes.Name(r) + " 0</color>"
                        : ItemStyle.RuneName(r) + " " + n + (r == Rune.Gate ? "" : n >= 3 ? " <color=#9fd28a>승급</color>" : "<color=#8a8178>/3</color>");
                    _cardBits.Add(UiKit.Label(_detail, line,
                        ex + 14f, ry, 84f, 13f, 11).gameObject);
                }
            }
        }

        // ---------- 11-25 등급 경계 승급: the ring turns from the old grade's colour to the new one, big, over the card ----------

        RectTransform _up;
        Image _upGlyph, _upRing, _upFlash;
        Text _upText;
        float _upAt = -10f;
        Rune _upFrom;

        void GradeUp(Rune from)
        {
            if (_up == null)
            {
                const float s = 68f, bw = 320f; // the large socket (17 px) at ×4
                _up = UiKit.Rect(_detail, "grade up", (W - 32f - bw) / 2f, 36f, bw, 134f);
                UiKit.Fill(_up, "back", 0f, 0f, bw, 134f, new Color(0.03f, 0.02f, 0.02f, 0.97f));
                _upFlash = UiKit.Fill(_up, "flash", bw / 2f - 60f, -16f, 120f, 120f, Color.clear);
                _upFlash.sprite = UiKit.Glow(_ui, 64);
                _ui.Sprite(_up, "ui/rune_socket_l", bw / 2f - s / 2f, 8f, s, s);
                _upGlyph = _ui.Sprite(_up, ItemStyle.RuneGlyph(from), bw / 2f - s / 2f + 20f, 28f, 28f, 28f);
                _upRing = _ui.Sprite(_up, "ui/rune_ring_l_g1", bw / 2f - s / 2f, 8f, s, s);
                _upText = UiKit.Label(_up, "", 0f, 82f, bw, 48f, 16, TextAnchor.UpperCenter, UiKit.Ink, title: true);
            }
            _upFrom = from;
            _upAt = Time.unscaledTime;
            _up.gameObject.SetActive(true);
            _up.SetAsLastSibling();
            var to = from + 1;
            _upText.text = $"{ItemStyle.RuneGradeTag(Runes.Grade(to))} 등급 룬!\n<size=12>{ItemStyle.RuneName(from)} ×3 → {ItemStyle.RuneName(to)}</size>";
        }

        /// <summary>The old grade's ring for 0.45 s, then the new one in a flash of its colour; gone after 2.4 s.</summary>
        void TickGradeUp(float t)
        {
            if (_up == null || !_up.gameObject.activeSelf) return;
            _up.SetAsLastSibling(); // over the card, which rebuilds its rows after the upgrade
            float a = t - _upAt;
            if (a > 2.4f) { _up.gameObject.SetActive(false); return; }
            bool turned = a >= 0.45f;
            var r = turned ? _upFrom + 1 : _upFrom;
            _upGlyph.sprite = _ui.Catalog.Get(ItemStyle.RuneGlyph(r));
            _upRing.sprite = _ui.Catalog.Get("ui/rune_ring_l_g" + Runes.Grade(r));
            var c = ItemStyle.RuneGradeColor(Runes.Grade(_upFrom + 1));
            float flash = turned ? Mathf.Clamp01(1f - (a - 0.45f) / 0.6f) : 0f;
            _upFlash.color = turned ? new Color(Mathf.Lerp(c.r, 1f, flash * 0.5f), Mathf.Lerp(c.g, 1f, flash * 0.5f), Mathf.Lerp(c.b, 1f, flash * 0.5f), 0.25f + 0.6f * flash) : Color.clear;
            float fade = Mathf.Clamp01((2.4f - a) / 0.4f);
            foreach (var g in _up.GetComponentsInChildren<Graphic>()) g.canvasRenderer.SetAlpha(fade);
            _upText.enabled = turned;
        }

        static string RuneList(Item item)
        {
            var sb = new System.Text.StringBuilder();
            foreach (int r in item.RuneSlots) sb.Append(sb.Length > 0 ? "·" : "").Append(ItemStyle.RuneName((Rune)r));
            return sb.ToString();
        }

        /// <summary>
        /// 11-25 P0-3 기름 저장고 눈금: the offline cap as the height of a barrel — 12 h at the bottom notch, 24 h full.
        /// Full reads as plenty (넉넉함), never as a warning.
        /// </summary>
        void OilGauge(int capH)
        {
            float gx = 640f, gy = 30f, gw = 44f, gh = 120f;
            int max = 12 + 3 * SimWorld.MaxOilStore;
            _cardBits.Add(UiKit.Fill(_detail, "barrel", gx, gy, gw, gh, new Color(0.16f, 0.11f, 0.07f, 1f)).gameObject);
            float fill = Mathf.Round((gh - 4f) * capH / (float)max);
            _cardBits.Add(UiKit.Fill(_detail, "oil", gx + 2f, gy + gh - 2f - fill, gw - 4f, fill, new Color(1f, 0.68f, 0.24f, 0.9f)).gameObject);
            _cardBits.Add(UiKit.Fill(_detail, "shine", gx + 6f, gy + gh - 2f - fill, 3f, fill, new Color(1f, 0.9f, 0.6f, 0.5f)).gameObject);
            for (int h = 12; h <= max; h += 3)
            {
                float y = gy + gh - 2f - Mathf.Round((gh - 4f) * h / (float)max);
                _cardBits.Add(UiKit.Fill(_detail, "hoop", gx - 4f, y, gw + 8f, 1f, new Color(0.55f, 0.42f, 0.28f, 1f)).gameObject);
                CardText($"{h}시간", gx + gw + 8f, y - 7f, 60f, 14f, h <= capH ? UiKit.Ink : UiKit.Dim);
            }
            CardText(capH >= max ? "<color=#ffcf5a>넉넉함</color>" : "오프라인 상한", gx - 30f, gy + gh + 6f, gw + 60f, 14f, UiKit.Dim).alignment = TextAnchor.UpperCenter;
            CardText("자리를 비운 동안 이만큼 사냥이 이어집니다.\n통이 가득 차면 하루를 비워도 넉넉합니다.", 12f, 96f, 560f, 30f, UiKit.Dim, terms: true);
        }

        /// <summary>
        /// 11-25 P1-1 행상인 입고: four shelves, the last one rare or better. New shelves every three bosses (floor bosses
        /// too) — never by the clock; what is not bought stays until the next stock.
        /// </summary>
        void Peddler()
        {
            var w = _world;
            float sw = (W - 32f - 24f - 3f * 12f) / 4f, sy = 30f;
            for (int i = 0; i < SimWorld.PeddlerShelves; i++)
            {
                int shelf = i;
                var o = w.PeddlerStock[i];
                float sx = 12f + i * (sw + 12f);
                bool picked = i == _shelf;
                var box = UiKit.Rect(_detail, "shelf", sx, sy, sw, 92f);
                _cardBits.Add(box.gameObject);
                var bg = box.gameObject.AddComponent<Image>();
                bg.color = o.Sold ? new Color(0f, 0f, 0f, 0.35f) : picked ? new Color(0.22f, 0.15f, 0.08f, 1f) : new Color(0.12f, 0.09f, 0.06f, 1f);
                bg.raycastTarget = true;
                var rare = ItemStyle.Color(Rarity.Rare);
                UiKit.Edge(box, sw, 92f, picked ? UiKit.Gold : o.Premium ? new Color(rare.r, rare.g, rare.b, 0.45f) : new Color(1f, 0.85f, 0.6f, 0.2f));
                box.gameObject.AddComponent<UiPointer>().LeftClick = () => { _shelf = shelf; _stamp = -1; UiKit.Play(UiKit.UiSound.Tab); };
                string tier = o.Premium ? $"<color={ItemStyle.Hex(Rarity.Rare)}>희귀 이상</color> · 특별 진열" : $"<color={ItemStyle.Hex(Rarity.Magic)}>마법 이상</color>";
                UiKit.Label(box, ItemTooltip.SlotName(o.Slot), 10f, 8f, sw - 20f, 18f, 15, TextAnchor.UpperLeft, o.Sold ? UiKit.Dim : UiKit.Ink, title: true);
                UiKit.Label(box, o.Sold ? "팔림" : $"미확인 · {tier}", 10f, 32f, sw - 20f, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim);
                UiKit.Label(box, o.Sold ? "다음 입고까지 비어 있음" : "아이템 발견 +150%", 10f, 50f, sw - 20f, 14f, 11, TextAnchor.UpperLeft, new Color(0.55f, 0.52f, 0.47f));
                if (!o.Sold)
                    UiKit.Label(box, $"잿 파편 {w.PeddlerCost(i):N0}", 10f, 70f, sw - 20f, 14f, 12, TextAnchor.UpperRight,
                        w.Bag.AshShards >= w.PeddlerCost(i) ? new Color(0.86f, 0.8f, 0.66f) : UiKit.Bad);
            }
            var pick = w.PeddlerStock[_shelf];
            CardButton(pick.Sold ? "팔린 물건입니다 — 다른 칸을 고르세요" : $"[1] {ItemTooltip.SlotName(pick.Slot)} 사기 · 잿 파편 {w.PeddlerCost(_shelf):N0}",
                12f, 132f, 300f, 6, !pick.Sold, w.Bag.AshShards >= w.PeddlerCost(_shelf));
            // The next stock: three pips, one per boss.
            float px = 340f;
            CardText("다음 입고", px, 136f, 70f, 14f, UiKit.Dim);
            for (int k = 0; k < SimWorld.PeddlerEvery; k++)
                _cardBits.Add(UiKit.Fill(_detail, "pip", px + 70f + k * 18f, 138f, 12f, 10f,
                    k < w.PeddlerBosses ? new Color(1f, 0.7f, 0.3f, 1f) : new Color(1f, 1f, 1f, 0.12f)).gameObject);
            CardText($"보스 {w.PeddlerBossesLeft}마리 더 · 시계가 아니라 사냥으로 갱신됩니다. 구매하지 않은 물건은 남습니다.",
                px + 70f + SimWorld.PeddlerEvery * 18f + 8f, 136f, 420f, 14f, UiKit.Dim, terms: true);
        }

        void Blacksmith(Item item, float cx, float cw)
        {
            if (item == null) { CardText($"{ItemStyle.SpotName((EquipSpot)_spot)} · 비어 있음", cx, 30f, cw, 14f, UiKit.Dim); return; }
            EnhanceRows(item, cx, cw);
            // Affix lines: click one to pick it for the reroll.
            int budget = Item.StabilityBudget(item.Rarity);
            // 안정도 is the crafting budget of the piece (the costs are on the buttons); it never breaks the item.
            CardText($"옵션  <color=#8a8178>안정도 {item.StabilityLeft} / {budget} (재굴림·재련에 쓰는 횟수)</color>",
                12f, 76f, 360f, 14f, UiKit.Dim, terms: true);
            if (_line >= item.Affixes.Count) _line = 0;
            for (int a = 0; a < item.Affixes.Count; a++)
            {
                int line = a;
                bool sel = a == _line, locked = item.RerollLine >= 0 && item.RerollLine != a;
                var t = CardText((sel ? "▶ " : "   ") + ItemStyle.Line(item.Affixes[a], false)
                    + (item.Affixes[a].Tier > 0 ? $"  <color=#8a8178>{item.Affixes[a].Tier}단계</color>" : ""), 12f, 94f + a * 16f, 360f, 14f,
                    locked ? new Color(0.4f, 0.38f, 0.35f) : sel ? UiKit.Gold : UiKit.Ink);
                t.raycastTarget = true;
                var p = t.gameObject.AddComponent<UiPointer>();
                p.LeftClick = () => { _line = line; _stamp = -1; };
            }
            // One bar per action, so two identical sentences no longer leave it unclear which one is 재굴림 and which 재련.
            // 11-26 critique 12: a refused [2] / [3] keeps its short name; the reason stands at its right in small grey.
            string fixedWhy = item.Rarity == Rarity.Unique || item.Rarity == Rarity.Mythic ? $"{ItemStyle.RarityName(item.Rarity)}는 옵션이 고정되어 있습니다" : "일반 등급은 안 됩니다 (마법 이상)";
            string why = budget == 0 ? fixedWhy
                : item.Affixes.Count == 0 ? "옵션이 없습니다"
                : item.StabilityLeft < SimWorld.RerollStability ? $"안정도 {SimWorld.RerollStability} 미만"
                : $"처음 고른 {item.RerollLine + 1}번 줄만 됩니다";
            bool canReroll = item.Affixes.Count > 0 && SimWorld.CanReroll(item, _line);
            CardButton(canReroll ? $"[2] {_line + 1}번 줄 재굴림 · 잿 파편 {SimWorld.RerollCost(item.Rerolls).ash:N0} · 안정도 {SimWorld.RerollStability}" : "[2] 재굴림",
                cx, 158f, cw, 1, canReroll, Afford(SimWorld.RerollCost(item.Rerolls)), canReroll ? null : why);
            bool canTemper = SimWorld.CanTemper(item);
            CardButton(canTemper ? $"[3] 재련 · 옵션 줄 추가 · 잿 파편 {SimWorld.TemperCost(item).ash:N0} · 기름 1 · 안정도 {SimWorld.TemperStability}" : "[3] 재련",
                cx, 184f, cw, 2, canTemper, Afford(SimWorld.TemperCost(item)),
                canTemper ? null : SimWorld.MaxAffixes(item.Rarity) == 0 ? fixedWhy
                : item.Affixes.Count >= SimWorld.MaxAffixes(item.Rarity) ? $"옵션 줄이 가득 참 (최대 {SimWorld.MaxAffixes(item.Rarity)}줄)"
                : item.StabilityLeft >= SimWorld.TemperStability ? "더할 옵션이 없습니다"
                : $"안정도 {SimWorld.TemperStability} 미만");
        }

        /// <summary>
        /// 11-25 대장간 강화 (1125_endgame_gear.md §4): the piece and its +N, the next step's chance and what it adds, 장인의
        /// 기운 as a bar (it flashes gold on a success, grey on a failure), then [1] 강화, [목표까지 자동 +T] with ◀ ▶ and
        /// [확정까지]; a price the purse cannot pay is red. A run in progress turns its button into [멈춤].
        /// </summary>
        void EnhanceRows(Item item, float cx, float cw)
        {
            var w = _world;
            int lv = item.Enhance;
            bool max = !SimWorld.CanEnhance(item);
            CardText($"<color={ItemStyle.Hex(item.Rarity)}>{item.Name}</color>  <color=#ffcf5a><b>강화 +{lv}</b></color>  <color=#8a8178>모든 옵션 +{SimWorld.EnhancePct(lv)}%</color>", cx, 28f, cw, 16f);
            int chance = SimWorld.EnhanceChance(lv);
            bool sure = !max && SimWorld.EnhanceSure(item);
            CardText(max ? "<color=#ffcf5a>최대 강화입니다</color>"
                : $"다음 +{lv + 1}  성공 <color=#ffcf5a>{(sure ? "100" : (chance / 10f).ToString("0.#"))}%</color>" + (sure && chance < 1000 ? " <color=#9fd28a>(기운 가득 · 확정)</color>" : "")
                    + $"  ·  모든 옵션 +{SimWorld.EnhancePct(lv)}% → <color=#9fd28a>+{SimWorld.EnhancePct(lv + 1)}%</color>"
                    + (lv + 1 == 5 || lv + 1 == 10 ? " <color=#8a8178>(보너스 단계)</color>" : ""),
                cx, 46f, cw, 14f, UiKit.Ink, terms: true);

            // 장인의 기운: the bar, its share, and the try's flash.
            float bw = cw - 150f, by = 66f;
            float f = Mathf.Clamp01(item.EnhanceMeter / (float)SimWorld.EnhanceMeterFull);
            bool flashing = Time.unscaledTime - _enhFlashAt < 0.6f && _enhFlash != 0;
            var back = UiKit.Fill(_detail, "meter back", cx, by, bw, 10f, new Color(0f, 0f, 0f, 0.6f));
            _cardBits.Add(back.gameObject);
            var fillC = flashing ? (_enhFlash > 0 ? new Color(1f, 0.85f, 0.35f, 1f) : new Color(0.6f, 0.58f, 0.55f, 1f)) : new Color(0.62f, 0.78f, 1f, 0.95f);
            float shown = flashing && _enhFlash > 0 ? 1f : f; // a success lights the whole bar gold a moment, then it starts again
            if (shown > 0f) _cardBits.Add(UiKit.Fill(_detail, "meter", cx + 1f, by + 1f, Mathf.Round((bw - 2f) * shown), 8f, fillC).gameObject);
            CardText(flashing && _enhFlash > 0 ? "<color=#ffcf5a><b>성공!</b></color> 장인의 기운 0%" : $"장인의 기운 <color=#cfe6ff>{Mathf.RoundToInt(f * 100f)}%</color>" + (f >= 1f ? " · 다음 확정" : ""), cx + bw + 8f, by - 2f, 142f, 14f, UiKit.Ink, terms: true);

            if (max) return;
            var cost = SimWorld.EnhanceCost(item);
            bool running = _autoGoal >= 0;
            // row 1: one try, and [확정까지] (tries until the next level; the meter caps them); row 2: the run to a target.
            CardButton($"[1] 강화 +{lv + 1} · {Cost(cost)}", cx, 84f, cw - 150f, 0, !running, Afford(cost));
            // While a run goes on, only the button that started it reads [멈춤]; the other keeps its words, switched off.
            bool stopSure = running && _autoWhich == EnhSure, stopAuto = running && _autoWhich == EnhAuto;
            CardButton(stopSure ? "멈춤" : $"확정까지 (최대 {SimWorld.EnhanceMaxTries(lv)}회)", cx + cw - 146f, 84f, 146f, EnhSure, !running || stopSure, stopSure || Afford(cost));
            int goal = EnhGoal(item);
            var worst = WorstCost(item, goal);
            CardButton(stopAuto ? $"멈춤 · 목표 +{_autoGoal}" : $"목표까지 자동 +{goal} · 잿 파편 최대 {worst.ash:N0} · 등불 기름 최대 {worst.oil}",
                cx, 110f, cw - 52f, EnhAuto, !running || stopAuto, stopAuto || Afford(cost));
            SmallButton("◀", cx + cw - 48f, 110f, () => { _enhTarget = Mathf.Max(lv + 1, goal - 1); _stamp = -1; });
            SmallButton("▶", cx + cw - 24f, 110f, () => { _enhTarget = Mathf.Min(SimWorld.MaxEnhance, goal + 1); _stamp = -1; });
            CardText("<color=#8a8178>실패해도 단계는 그대로 · 실패할 때마다 장인의 기운이 쌓입니다</color>", cx, 136f, cw, 14f, UiKit.Dim, terms: true);
        }

        /// <summary>The most a run from the piece's level to <paramref name="goal"/> can cost (every step to a full meter).</summary>
        static (int ash, int oil) WorstCost(Item item, int goal)
        {
            int ash = 0, oil = 0;
            var probe = new Item { Rarity = item.Rarity };
            for (int lv = item.Enhance; lv < goal && lv < SimWorld.MaxEnhance; lv++)
            {
                probe.Enhance = lv;
                var c = SimWorld.EnhanceCost(probe);
                int n = SimWorld.EnhanceMaxTries(lv);
                ash += c.ash * n;
                oil += c.oil * n;
            }
            return (ash, oil);
        }

        void SmallButton(string glyph, float x, float y, Action click)
        {
            var b = _ui.Button(_detail, glyph, x, y, 22f, 22f, click);
            _cardBits.Add(b.gameObject);
        }
    }
}
