using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 11-25 P0-1 귀환 정산 한 장: the trip that just ended, on one card at the top of the screen while the hero is home —
    /// why it ended, how long, kills, levels, floors, marks, the legendaries and uniques it brought back (hover for the
    /// piece), and what the town's maintenance did. Not modal: the town goes on round it; a click or × puts it away.
    /// </summary>
    public sealed class TownReturnCard
    {
        const float W = 460f;
        readonly UiKit _ui;
        readonly RectTransform _box;
        readonly Image _back;
        readonly Text _title, _line, _opened, _finds, _upkeep, _hint;
        /// <summary>Its screen box (TownView keeps the name plates off it).</summary>
        public RectTransform Box => _box;
        readonly List<GameObject> _icons = new List<GameObject>();
        readonly ItemTooltip _tip;
        float _shownAt = -10f;
        public bool Hovered { get; private set; }
        public bool Visible => _box.gameObject.activeSelf;

        public TownReturnCard(UiKit ui)
        {
            _ui = ui;
            _box = UiKit.Rect(ui.Root, "Town Return Card", 0f, 0f, W, 100f);
            // Top left, over the dark beyond the left cliff (11-25 capture: at the top centre it sat on the trophy hall and
            // under a legendary's reveal card).
            _box.anchorMin = _box.anchorMax = _box.pivot = new Vector2(0f, 1f);
            _box.anchoredPosition = new Vector2(16f, -64f);
            _back = _box.gameObject.AddComponent<Image>();
            _back.color = new Color(0.035f, 0.03f, 0.04f, 0.9f);
            _back.raycastTarget = true;
            UiKit.Fill(_box, "band", 0f, 0f, W, 2f, new Color(1f, 0.78f, 0.42f, 0.8f));
            _title = UiKit.Label(_box, "", 14f, 9f, W - 60f, 18f, 14, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            _line = UiKit.Label(_box, "", 14f, 32f, W - 28f, 14f, 12, TextAnchor.UpperLeft, UiKit.Ink);
            _opened = UiKit.Label(_box, "", 14f, 52f, W - 28f, 14f, 12, TextAnchor.UpperLeft, new Color(0.72f, 0.94f, 0.78f));
            _finds = UiKit.Label(_box, "", 14f, 54f, W - 28f, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            _upkeep = UiKit.Label(_box, "", 14f, 80f, W - 28f, 14f, 11, TextAnchor.UpperLeft, new Color(0.62f, 0.57f, 0.5f));
            _hint = UiKit.Label(_box, "", 14f, 100f, W - 28f, 14f, 11, TextAnchor.UpperLeft, new Color(0.95f, 0.85f, 0.6f));
            var close = ui.Button(_box, "×", W - 28f, 6f, 20f, 18f, Hide);
            close.GetComponentInChildren<Text>().fontSize = 12;
            var p = _box.gameObject.AddComponent<UiPointer>();
            p.Enter = () => Hovered = true;
            p.Exit = () => Hovered = false;
            p.LeftClick = Hide;
            _tip = new ItemTooltip(ui, "Town Card Tooltip");
            Hide();
        }

        public void Hide()
        {
            _box.gameObject.SetActive(false);
            _tip.Hide();
            Hovered = false;
        }

        static string Title(TownReport r, bool first) =>
            r.Reason == TownReason.ActBoss ? (r.BossName ?? "막 보스") + (first ? " 처치 · 잿빛 마을이 열렸습니다" : " 처치 · 마을로 돌아왔습니다")
            : r.Reason == TownReason.Death ? "쓰러졌다가 마을에서 깨어났습니다"
            : "포털을 열고 마을로 돌아왔습니다";

        public void Show(TownReport r, SimWorld w)
        {
            foreach (var g in _icons) Object.Destroy(g);
            _icons.Clear();
            bool first = r.Reason == TownReason.ActBoss && w.TownVisits <= 1; // the first arrival (critique 15: nothing said what this place is or that the hero walks down again)
            _title.text = Title(r, first);
            int min = Mathf.Max(0, Mathf.RoundToInt((float)(r.Seconds / 60.0)));
            var parts = new List<string> { min >= 60 ? (min % 60 > 0 ? $"원정 {min / 60}시간 {min % 60}분" : $"원정 {min / 60}시간") : $"원정 {min}분" };
            parts.Add($"처치 <color=#ffcf5a>{r.Kills.ToString("N0")}</color>");
            parts.Add(r.LevelTo > r.LevelFrom ? "Lv " + r.LevelFrom + " → <color=#9fd28a>" + r.LevelTo + "</color>" : "Lv " + r.LevelTo);
            if (r.Floors > 0) parts.Add($"층 {r.Floors}개 돌파");
            if (r.Milestones > 0) parts.Add($"이정표 {r.Milestones}");
            _line.text = string.Join("  ·  ", parts);

            // Critique 11 P0-1: the trip's level-ups and what they opened are told here, not by the top banner over the town.
            int skills = 0, slots = 0;
            var other = new List<string>();
            for (int lv = r.LevelFrom + 1; lv <= r.LevelTo; lv++)
                foreach (var u in w.UnlocksAt(lv))
                {
                    if (u.StartsWith("새 스킬", System.StringComparison.Ordinal)) skills++;
                    else if (u.StartsWith("스킬 칸", System.StringComparison.Ordinal)) slots = SkillBook.SlotsAt(lv);
                    else other.Add(u);
                }
            var opened = new List<string>();
            if (skills > 0) opened.Add($"새 스킬 {skills}개");
            if (slots > 0) opened.Add($"스킬 칸 {slots}개");
            opened.AddRange(other);
            _opened.text = opened.Count > 0 ? $"새로 열린 것  ·  {string.Join("  ·  ", opened)}" : "";
            float dy = opened.Count > 0 ? 20f : 0f; // the lines below step down under it
            _finds.rectTransform.anchoredPosition = new Vector2(14f, -(54f + dy));
            _upkeep.rectTransform.anchoredPosition = new Vector2(14f, -(80f + dy));
            _hint.text = first ? $"건물을 누르면 그곳의 일을 봅니다 · 손을 떼면 {Mathf.RoundToInt(SimWorld.FirstTownStayTicks * SimWorld.Dt)}초 뒤 포털로 내려갑니다" : "";
            _hint.rectTransform.anchoredPosition = new Vector2(14f, -(100f + dy));
            _box.sizeDelta = new Vector2(W, 100f + dy + (first ? 20f : 0f));

            int leg = 0, uni = 0;
            foreach (var it in r.Finds) if (it.Rarity == Rarity.Unique) uni++; else leg++;
            float x = 14f;
            if (r.Finds.Count == 0) _finds.text = "이번 원정에서는 전설·고유 장비를 얻지 못했습니다";
            else
            {
                string head = (leg > 0 ? $"<color={ItemStyle.Hex(Rarity.Legendary)}>전설 {leg}</color>" : "")
                    + (leg > 0 && uni > 0 ? " · " : "") + (uni > 0 ? $"<color={ItemStyle.Hex(Rarity.Unique)}>고유 {uni}</color>" : "");
                _finds.text = head;
                x = 14f + Mathf.Ceil(_finds.preferredWidth) + 10f;
                foreach (var it in r.Finds)
                {
                    var cell = UiKit.Rect(_box, "find", x, 49f + dy, 24f, 24f);
                    var bg = cell.gameObject.AddComponent<Image>();
                    bg.color = new Color(0f, 0f, 0f, 0.55f);
                    UiKit.Edge(cell, 24f, 24f, ItemStyle.Color(it.Rarity));
                    var icon = _ui.Sprite(cell, ItemStyle.Icon(it), 2f, 2f, 20f, 20f);
                    icon.raycastTarget = false;
                    bg.raycastTarget = true;
                    var item = it;
                    var ptr = cell.gameObject.AddComponent<UiPointer>();
                    ptr.Enter = () => { Hovered = true; _tip.Show(item, "이번 원정"); _tip.PlaceBeside(cell); };
                    ptr.Exit = () => _tip.Hide();
                    _icons.Add(cell.gameObject);
                    x += 28f;
                }
            }
            _upkeep.text = r.Salvaged > 0
                ? $"자동 정비 · 가방의 분해 대상 {r.Salvaged}개 → 잿 파편 +{r.SalvageAsh} · 더 나은 장비는 장착했습니다"
                : "자동 정비 · 가방 정리와 장착을 마쳤습니다 · 생명력 가득";
            _box.gameObject.SetActive(true);
            _box.SetAsLastSibling();
            _shownAt = Time.unscaledTime;
        }

        /// <summary>A gentle rise as it lands.</summary>
        public void Render(SimWorld w)
        {
            if (!Visible) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _shownAt) / 0.25f);
            _box.anchoredPosition = new Vector2(16f, -64f + Mathf.Round((1f - t) * 10f));
            if (!w.InTown) Hide();
        }

        /// <summary>Under an open window the card steps aside (it would sit on the window's title).</summary>
        public void Cover(bool covered)
        {
            if (!Visible) return;
            float a = covered ? 0f : 1f;
            var cg = _box.GetComponent<CanvasGroup>();
            if (cg == null) cg = _box.gameObject.AddComponent<CanvasGroup>();
            if (covered) Hovered = false;
            cg.alpha = a;
            cg.blocksRaycasts = !covered;
        }
    }
}
