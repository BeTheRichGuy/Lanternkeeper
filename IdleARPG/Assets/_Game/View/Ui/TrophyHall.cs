using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 11-25 P1-3 전시관: what the hunt has brought home, on shelves — each act boss's first fall, each unique's first find,
    /// the first ★ legendary of every slot and the codex's gold medals. What came in since the last look wears NEW. The
    /// two newest finds also float over the hall's pedestals in the town itself (TownView).
    /// </summary>
    public sealed class TrophyHall
    {
        // 11-25 capture: the full window height left a third of it empty under the medals.
        const float W = UiKit.LargeW, H = 520f; // 11-25: +80 for the 신화 shelf
        const float Cell = 40f;
        readonly UiKit _ui;
        readonly SimWorld _world;
        readonly RectTransform _win;
        readonly List<GameObject> _bits = new List<GameObject>();
        readonly ItemTooltip _tip;
        readonly Text _hint;
        int _stamp = -1, _seenBefore;
        public bool Visible { get; private set; }

        public TrophyHall(UiKit ui, SimWorld world)
        {
            _ui = ui;
            _world = world;
            _win = ui.Window("Trophy Hall", UiKit.WindowSize.Large, "전시관", Toggle, out _,
                help: "사냥에서 처음 얻은 것을 진열합니다: 막 보스 첫 처치, 고유 장비 첫 획득, 신화 첫 획득, 부위별 첫 ★ 전설, 도감 금메달. 능력치는 없고 기록만 남습니다.",
                height: H);
            _tip = new ItemTooltip(ui, "Trophy Tooltip");
            _hint = UiKit.Label(_win, "", 16f, H - 24f, W - 32f, 14f, 12, TextAnchor.UpperCenter, UiKit.Ink);
            _win.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            Visible = !Visible;
            _win.gameObject.SetActive(Visible);
            if (Visible)
            {
                _win.SetAsLastSibling();
                _seenBefore = _world.TrophiesSeen;
                _world.MarkTrophiesSeen();
            }
            else _tip.Hide();
            _stamp = -1;
        }

        /// <summary>The picture of a trophy: the unique's or the base's icon; null for a boss or a medal.</summary>
        public static string IconKey(TrophyEntry t)
        {
            if (t == null || string.IsNullOrEmpty(t.BaseId) || !ItemData.HasBase(t.BaseId)) return null;
            if (t.Rarity == (int)Rarity.Mythic) return ItemStyle.Icon(new Item { BaseId = t.BaseId, Rarity = Rarity.Mythic, MythicId = t.UniqueId ?? "" });
            return ItemStyle.Icon(new Item { BaseId = t.BaseId, UniqueId = t.UniqueId ?? "" });
        }

        public void Render()
        {
            if (!Visible) return;
            int stamp = _world.Trophies.Count * 31 + _seenBefore;
            if (stamp == _stamp) return;
            _stamp = stamp;
            Rebuild();
        }

        Text Text(string s, float x, float y, float w, float h, int size = 12, TextAnchor a = TextAnchor.UpperLeft, Color? c = null)
        {
            var t = UiKit.Label(_win, s, x, y, w, h, size, a, c);
            _bits.Add(t.gameObject);
            return t;
        }

        void Head(string s, string count, float y)
        {
            Text("<b>" + s + "</b>  <color=#8a8178>" + count + "</color>", 16f, y, 500f, 16f, 13, TextAnchor.UpperLeft, UiKit.Gold);
            _bits.Add(UiKit.Fill(_win, "rule", 16f, y + 19f, W - 32f, 1f, UiKit.Line).gameObject);
        }

        /// <summary>One shelf cell: a dark socket, the piece (or a numeral), a rarity edge, NEW, and a hover line.</summary>
        /// <param name="ghost">For a shelf still empty: the piece's own picture, as a dark shadow of what to look for.</param>
        void Shelf(float x, float y, TrophyEntry t, string fallback, string empty, bool isNew, string ghost = null)
        {
            var cell = UiKit.Rect(_win, "shelf", x, y, Cell, Cell);
            _bits.Add(cell.gameObject);
            var bg = cell.gameObject.AddComponent<Image>();
            bg.color = t != null ? new Color(0.12f, 0.09f, 0.06f, 1f) : new Color(0f, 0f, 0f, 0.45f);
            bg.raycastTarget = true;
            var edge = t == null ? new Color(1f, 1f, 1f, 0.08f) : t.Rarity >= 0 ? ItemStyle.Color((Rarity)t.Rarity) : new Color(1f, 0.78f, 0.42f);
            UiKit.Edge(cell, Cell, Cell, edge);
            string icon = IconKey(t);
            if (icon != null && _ui.Catalog.Has(icon)) _ui.Sprite(cell, icon, 4f, 4f, Cell - 8f, Cell - 8f);
            else if (t == null && ghost != null && _ui.Catalog.Has(ghost)) _ui.Sprite(cell, ghost, 4f, 4f, Cell - 8f, Cell - 8f).color = new Color(0.16f, 0.14f, 0.13f, 1f);
            else UiKit.Label(cell, t != null ? fallback : "?", 0f, 12f, Cell, 16f, 13, TextAnchor.UpperCenter, t != null ? UiKit.Gold : new Color(0.4f, 0.38f, 0.35f));
            if (isNew) // the HUD menu's dot, top-left (critique 11: NEW said three ways)
            {
                var dot = UiKit.Fill(cell, "new", -3f, -3f, 9f, 9f, UiKit.Dot);
                dot.sprite = UiKit.Disc(_ui, 9, 0);
                dot.raycastTarget = false;
            }
            var p = cell.gameObject.AddComponent<UiPointer>();
            string line = t != null ? (t.Rarity >= 0 ? "<color=" + ItemStyle.Hex((Rarity)t.Rarity) + ">" + t.Name + "</color>" : t.Name) : empty;
            p.Enter = () => _hint.text = line;
            p.Exit = () => _hint.text = "";
        }

        void Rebuild()
        {
            foreach (var g in _bits) Object.Destroy(g);
            _bits.Clear();
            var all = _world.Trophies;
            bool IsNew(TrophyEntry t) => all.IndexOf(t) >= _seenBefore;
            TrophyEntry Find(TrophyKind k, string id)
            {
                foreach (var t in all) if (t.Kind == (int)k && t.Id == id) return t;
                return null;
            }
            int fresh = Mathf.Max(0, all.Count - _seenBefore);
            Text(fresh > 0 ? $"진열 {all.Count}점  ·  <color=#ffd66a>새로 들어온 것 {fresh}</color>" : $"진열 {all.Count}점", W - 360f, 9f, 300f, 14f, 12, TextAnchor.UpperRight, UiKit.Dim);

            // 막 보스 첫 처치: one shelf per act, the act's numeral until its boss falls.
            float y = 40f;
            int acts = EnemyRoster.Acts.Length;
            Head("막 보스 첫 처치", _world.TrophyCount(TrophyKind.ActBoss) + " / " + acts, y);
            for (int a = 0; a < acts; a++)
            {
                var t = Find(TrophyKind.ActBoss, "act" + a);
                var act = EnemyRoster.ForAct(a);
                float x = 16f + a * 132f;
                Shelf(x, y + 26f, t, act.Numeral, $"막 {act.Numeral} 보스 · 아직", t != null && IsNew(t));
                Text(t != null ? t.Name : $"막 {act.Numeral}", x + Cell + 6f, y + 32f, 84f, 28f, 11, TextAnchor.UpperLeft, t != null ? UiKit.Ink : UiKit.Dim);
            }

            // 고유 첫 획득: every unique of the game, lit when found.
            y = 116f;
            int uniques = ItemData.Uniques.Length;
            Head("고유 장비 첫 획득", _world.TrophyCount(TrophyKind.Unique) + " / " + uniques, y);
            int perRow = (int)((W - 32f) / (Cell + 4f));
            for (int i = 0; i < uniques; i++)
            {
                var u = ItemData.Uniques[i];
                var t = Find(TrophyKind.Unique, u.Id);
                Shelf(16f + (i % perRow) * (Cell + 4f), y + 26f + (i / perRow) * (Cell + 4f), t, "U", "고유 · 아직 찾지 못함", t != null && IsNew(t),
                    IconKey(new TrophyEntry { BaseId = u.BaseId ?? "", UniqueId = u.Id }));
            }
            int rows = (uniques + perRow - 1) / perRow;

            // 11-25 신화 첫 획득: the twelve mythics (악몽 던전 clear chests and the altar only).
            y += 34f + rows * (Cell + 4f);
            int mythics = ItemData.Mythics.Length;
            Head("신화 첫 획득", _world.TrophyCount(TrophyKind.Mythic) + " / " + mythics, y);
            for (int i = 0; i < mythics; i++)
            {
                var m = ItemData.Mythics[i];
                var t = Find(TrophyKind.Mythic, m.Id);
                Shelf(16f + (i % perRow) * (Cell + 4f), y + 26f + (i / perRow) * (Cell + 4f), t, "M", "신화 · 악몽 던전 클리어 상자에서만", t != null && IsNew(t),
                    IconKey(new TrophyEntry { BaseId = m.BaseId, UniqueId = m.Id, Rarity = (int)Rarity.Mythic }));
            }
            y += 34f + ((mythics + perRow - 1) / perRow) * (Cell + 4f);

            // ★ 전설: the first legendary with a ★ line in each slot.
            int slots = (int)Slot.Amulet + 1;
            Head("부위별 첫 ★ 전설", _world.TrophyCount(TrophyKind.StarLegend) + " / " + slots, y);
            for (int s = 0; s < slots; s++)
            {
                var slot = (Slot)s;
                var t = Find(TrophyKind.StarLegend, slot.ToString());
                float x = 16f + s * 104f;
                Shelf(x, y + 26f, t, "★", $"{ItemTooltip.SlotName(slot)} · ★ 전설 아직", t != null && IsNew(t));
                Text(ItemTooltip.SlotName(slot), x + Cell + 5f, y + 38f, 56f, 14f, 11, TextAnchor.UpperLeft, t != null ? UiKit.Ink : UiKit.Dim);
            }

            // 도감 금메달: names, newest last.
            y += 80f;
            var golds = new List<string>();
            foreach (var t in all) if (t.Kind == (int)TrophyKind.GoldMedal) golds.Add(IsNew(t) ? "<color=#ffd66a>" + t.Name + "</color>" : t.Name);
            Head("도감 금메달 (만 번 처치)", golds.Count.ToString(), y);
            Text(golds.Count > 0 ? string.Join(" · ", golds) : "아직 없습니다. 한 종류를 만 번 쓰러뜨리면 걸립니다.", 16f, y + 26f, W - 32f, 30f, 12, TextAnchor.UpperLeft, golds.Count > 0 ? UiKit.Ink : UiKit.Dim);
            _hint.transform.SetAsLastSibling();
        }
    }
}
