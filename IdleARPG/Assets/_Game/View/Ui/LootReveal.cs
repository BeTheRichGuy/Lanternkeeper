using System;
using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 희승 11-24 "전설이나 고유 아이템들도, 디아블로에서 먹었을때는 되게 기분 좋았는데, 이건 그렇지 않아": the find of a
    /// legendary or unique gets its own moment (docs/research/1124_legendary_drop_feel.md): the shaft stands on the floor
    /// first (DropView), and as the piece flies into the bag a card rises at the top of the screen — the item at 2×
    /// in a pool of its rarity's light, "전설 발견" / "고유 발견" (and 처음 발견 for a unique never seen), the name in the
    /// rarity's colour, what it is, its power in one sentence and what it means for the hero (worn, ▲, ⇄ or kept).
    /// One at a time, the rest queue; a click opens the bag.
    /// </summary>
    public sealed class LootReveal
    {
        const float W = 440f, H = 168f, Hold = 4.2f, In = 0.18f, Out = 0.45f;
        /// <summary>When the card follows the drop: the shaft's arc and lie (DropView: 0.35 s + 2.6 s for a jackpot).</summary>
        const float Delay = 2.6f;
        readonly UiKit _ui;
        readonly RectTransform _card;
        readonly CanvasGroup _group;
        readonly Image _glow, _icon, _edgeTop, _edgeBottom, _frame;
        readonly Text _kind, _name, _base, _power, _verdict;
        readonly Queue<(Item item, float at)> _queue = new Queue<(Item, float)>();
        Item _shown;
        float _t = -1f;
        public Action OnOpenBag;

        public LootReveal(UiKit ui)
        {
            _ui = ui;
            _card = UiKit.Rect(ui.Root, "Loot Reveal", 0f, 0f, W, H);
            _card.anchorMin = _card.anchorMax = new Vector2(0.5f, 1f);
            _card.pivot = new Vector2(0.5f, 1f);
            _card.anchoredPosition = new Vector2(0f, -96f); // under the top-centre HUD lines
            _group = _card.gameObject.AddComponent<CanvasGroup>();
            var back = _card.gameObject.AddComponent<Image>();
            back.color = new Color(0.03f, 0.025f, 0.035f, 0.94f);
            back.raycastTarget = true;
            _frame = ui.Sprite(_card, ui.Catalog.Has("ui/ui_tooltip_frame") ? "ui/ui_tooltip_frame" : UiFrame.Window, -3f, -3f, W + 6f, H + 6f, sliced: true);
            _frame.preserveAspect = false;
            _edgeTop = UiKit.Fill(_card, "edge", 0f, 0f, W, 2f, Color.white);
            _edgeBottom = UiKit.Fill(_card, "edge", 0f, H - 2f, W, 2f, Color.white);
            _glow = UiKit.Fill(_card, "glow", -14f, -10f, 140f, 150f, Color.white);
            _glow.sprite = UiKit.Glow(ui, 64);
            var well = UiKit.Fill(_card, "well", 18f, 26f, 80f, 80f, new Color(0f, 0f, 0f, 0.55f));
            // 12-02: rays of the rarity's colour turning behind the item, wide while it spins in, quiet after.
            _rays = UiKit.Fill(_card, "rays", 0f, 0f, RaysSize, RaysSize, Color.clear);
            _rays.sprite = UiKit.Rays(ui, 64, 10);
            _rays.rectTransform.pivot = new Vector2(0.5f, 0.5f); // it turns about the well's middle, not its corner
            _rays.rectTransform.anchoredPosition = new Vector2(58f, -66f);
            _icon = ui.Sprite(_card, "ui/dot", 26f, 34f, 64f, 64f); // 32 px art at ×2
            // 11-25: the find's sockets over the bottom of its picture (SocketRow, the large holes)
            _sockets = new SocketRow(ui, _card, SocketRow.Size.Large);
            _sockets.Place(18f, 26f, 80f, 80f);
            _kind = UiKit.Label(_card, "", 112f, 10f, W - 124f, 16f, 14, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            _name = UiKit.Label(_card, "", 112f, 30f, W - 124f, 24f, 20, TextAnchor.UpperLeft, Color.white, title: true);
            _base = UiKit.Label(_card, "", 112f, 58f, W - 124f, 30f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            _power = UiKit.Label(_card, "", 112f, 76f, W - 124f, 32f, 12, TextAnchor.UpperLeft, new Color(0.85f, 0.66f, 0.36f));
            _verdict = UiKit.Label(_card, "", 112f, H - 56f, W - 124f, 14f, 12, TextAnchor.UpperLeft, UiKit.Ink); // its own line, clear of the power (critique 8 P0)
            _verdict.horizontalOverflow = HorizontalWrapMode.Overflow;
            // Critique 6: "정보는 맞지만 알림창처럼 보여 흥분이 없다" — a light sweeps across the card as it lands, the name
            // and the item pop, and the card offers the two things a player wants next: wear it, or look at it.
            var clip = UiKit.Rect(_card, "shine clip", 0f, 0f, W, H);
            clip.gameObject.AddComponent<RectMask2D>();
            _shine = UiKit.Fill(clip, "shine", -60f, 0f, 46f, H, new Color(1f, 0.95f, 0.8f, 0f));
            _shine.sprite = UiKit.Glow(ui, 64);
            _equip = ui.Button(_card, "장착", W - 176f, H - 28f, 76f, 22f, Equip);
            _look = ui.Button(_card, "가방에서 보기", W - 96f, H - 28f, 84f, 22f, () => { _t = Mathf.Max(_t, Hold + In); OnOpenBag?.Invoke(); });
            _look.GetComponentInChildren<Text>().fontSize = 11;
            var p = _card.gameObject.AddComponent<UiPointer>();
            p.LeftClick = () => { _t = Mathf.Max(_t, Hold + In); OnOpenBag?.Invoke(); };
            p.Enter = () => _hover = true; // the card stays while the pointer reads it
            p.Exit = () => _hover = false;
            // Critique 11 P0-2: a way to put it away, as the return card has (a click on the card still opens the bag).
            var close = ui.Button(_card, "×", W - 26f, 6f, 20f, 18f, End);
            close.GetComponentInChildren<Text>().fontSize = 12;
            _card.gameObject.SetActive(false);
            var flash = UiKit.Rect(ui.Root, "Loot Flash", 0f, 0f, 0f, 0f);
            flash.anchorMin = Vector2.zero; flash.anchorMax = Vector2.one;
            flash.offsetMin = flash.offsetMax = Vector2.zero;
            _flash = flash.gameObject.AddComponent<Image>();
            _flash.raycastTarget = false;
            _flash.enabled = false;
        }

        readonly Image _shine, _rays;
        const float RaysSize = 136f;
        /// <summary>12-02 희승 "빙글빙글": the item turns about its upright axis as the card lands, fast and slowing (ease-out).</summary>
        const float CardSpin = 1.3f, CardTurns = 3f;
        readonly SocketRow _sockets;
        readonly Button _equip, _look;
        SimWorld _world;
        bool _hover, _swing;
        string _iconKey;
        Sprite _flat;

        void Equip()
        {
            if (_world == null || _shown == null || !_world.EquipFromBag(_shown.Uid)) return;
            _verdict.text = "<color=#9fd28a>장착함</color>";
            _equip.gameObject.SetActive(false);
            OnEquipped?.Invoke();
        }

        /// <summary>Raised after the card's 장착 so the game saves soon.</summary>
        public Action OnEquipped;
        /// <summary>Raised as a card lands (its sting: GameBootstrap plays the sound).</summary>
        public Action<Item> OnShown;

        /// <summary>
        /// A full-screen wash of the rarity's colour, gone in 0.4 s (critique 7 #1: the find needed a flash, not only a card).
        /// Under the card, over the world and the HUD; it never takes a click.
        /// </summary>
        Image _flash;
        float _flashT = -1f;

        /// <summary>Takes this tick's drops; a legendary or unique gets a card once its shaft has stood a moment.</summary>
        /// <summary>A card is up (or just covered); the first tips wait for it.</summary>
        public bool Showing => _shown != null;

        public void OnTick(List<SimEvent> events)
        {
            foreach (var ev in events)
                if (ev.Type == SimEventType.Drop && ev.Item != null && ev.Item.Rarity >= Rarity.Legendary)
                    _queue.Enqueue((ev.Item, Time.unscaledTime + Delay));
        }

        /// <summary>Seconds this card has been on screen uncovered (<see cref="ModalOrder.RevealGivesWay"/>).</summary>
        float _seen;

        /// <summary>Gone at once and for good: the × , a read card under a window, the town.</summary>
        void End()
        {
            _shown = null;
            _hover = false;
            _card.gameObject.SetActive(false);
            _flashT = -1f;
            _flash.enabled = false;
            DamageNumbers.Blocked = Rect.zero;
        }

        /// <param name="hidden">A window, a screen or the augment deal covers the slot.</param>
        /// <param name="bannerShowing">The top banner's line holds the slot: a card not yet up waits its turn (critique 11 P0-2).</param>
        /// <param name="inTown">Critique 11 P0-1: the town has its return card, which lists the trip's finds: cards still to
        /// come fold into it, and one on screen goes.</param>
        /// <param name="bossBottom">Screen y (px from the bottom) of the boss bar's foot while one is up, else -1: the card starts under it (critique 14 14).</param>
        public void Render(SimWorld world, bool hidden, bool bannerShowing = false, bool inTown = false, float bossBottom = -1f)
        {
            float dt = Time.unscaledDeltaTime;
            if (inTown)
            {
                _queue.Clear();
                if (_shown != null || _card.gameObject.activeSelf) End();
                return;
            }
            if (_flashT >= 0f)
            {
                _flashT += dt;
                float f = 1f - _flashT / 0.4f;
                if (f <= 0f || hidden) { _flashT = -1f; _flash.enabled = false; }
                else if (_shown != null) { var fc = ItemStyle.Color(_shown.Rarity); _flash.color = new Color(fc.r, fc.g, fc.b, 0.2f * f * f); }
            }
            if (_shown == null)
            {
                // A card waits while a window is open (it would cover the window's head) and shows when the view is clear.
                if (ModalOrder.RevealWaits(hidden, bannerShowing) || _queue.Count == 0 || _queue.Peek().at > Time.unscaledTime) { _card.gameObject.SetActive(false); return; }
                Show(world, _queue.Dequeue().item);
                _seen = 0f;
            }
            // Read, then covered: done (critique 11 P0-2 — it came back with its flash every time a window closed).
            if (ModalOrder.RevealGivesWay(hidden, _seen)) { End(); return; }
            if (!hidden) _seen += dt;
            // Covered before it was read (a window, or the augment deal above it): it keeps its place and its time stands still.
            if (!(_hover && _t > In && _t < In + Hold)) _t = ModalOrder.Advance(_t, dt, hidden);
            // How long it stays, as a draining edge along its foot (it stops while the pointer reads the card).
            float left = _t < In ? 1f : Mathf.Clamp01(1f - (_t - In) / Hold);
            _edgeBottom.rectTransform.sizeDelta = new Vector2(Mathf.Round(W * left), 2f);
            float a = _t < In ? _t / In : _t < In + Hold ? 1f : 1f - (_t - In - Hold) / Out;
            // The sweep: once across, 0.15–0.75 s; the name and the item pop with it.
            float sweep = Mathf.Clamp01((_t - 0.15f) / 0.6f);
            _shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-60f, W + 20f, sweep), 0f);
            _shine.color = new Color(1f, 0.95f, 0.8f, sweep > 0f && sweep < 1f ? 0.35f : 0f);
            float pop = _t < 0.12f ? Mathf.Lerp(0.6f, 1.15f, _t / 0.12f) : _t < 0.3f ? Mathf.Lerp(1.15f, 1f, (_t - 0.12f) / 0.18f) : 1f;
            float during = _t < CardSpin ? Mathf.Sin(Mathf.PI * _t / CardSpin) : 0f;
            if (_t < CardSpin)
            {
                float k = _t / CardSpin;
                float face = Mathf.Cos(CardTurns * 360f * (1f - (1f - k) * (1f - k) * (1f - k)) * Mathf.Deg2Rad);
                float grow = pop * (1f + 0.25f * during);
                _icon.sprite = (_swing ? DropView.SwingFrame(_ui.Catalog, _iconKey, 0f) : null) ?? _flat; // the rock's middle frame: the same size it settles at
                _icon.rectTransform.localScale = new Vector3(face * grow, grow, 1f);
                float lit = face < 0f ? 0.55f : 1f; // its back reads darker
                _icon.color = new Color(lit, lit, lit, 1f);
            }
            else
            {
                _icon.rectTransform.localScale = new Vector3(pop, pop, 1f);
                _icon.color = Color.white;
                if (_swing) _icon.sprite = DropView.SwingFrame(_ui.Catalog, _iconKey, _t - CardSpin) ?? _icon.sprite; // SS-4: it rocks in the card too
            }
            var rc = ItemStyle.Color(_shown.Rarity);
            _rays.color = new Color(rc.r, rc.g, rc.b, 0.22f + 0.55f * during);
            _rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -_t * (25f + 140f * during));
            float rs = 0.85f + 0.35f * during;
            _rays.rectTransform.localScale = new Vector3(rs, rs, 1f);
            float namePop = _t < 0.25f ? Mathf.Lerp(1.2f, 1f, _t / 0.25f) : 1f;
            _name.rectTransform.localScale = new Vector3(namePop, namePop, 1f);
            if (a <= 0f && _t > In) { _shown = null; _card.gameObject.SetActive(false); DamageNumbers.Blocked = Rect.zero; return; }
            // Keep the numbers off the card: its screen area, from the top-centre anchor (W × card height in UI pixels).
            var size = _ui.Size;
            // The boss bar's label and bar sit at 96 px from the top on a wide screen: the card steps under its foot with a gap.
            float topY = bossBottom > 0f ? Mathf.Max(96f, Mathf.Ceil((Screen.height - bossBottom) / Mathf.Max(0.01f, _ui.Scale)) + 16f) : 96f;
            float hw = (W / 2f + 12f) / size.x, top = (topY - 8f) / size.y, bottom = (topY + _card.sizeDelta.y + 8f) / size.y;
            DamageNumbers.Blocked = hidden ? Rect.zero : new Rect(0.5f - hw, 1f - bottom, hw * 2f, bottom - top);
            _group.alpha = hidden ? 0f : Mathf.Clamp01(a);
            _group.blocksRaycasts = !hidden;
            // It rises a few pixels as it comes in, and the light behind the item breathes.
            float rise = _t < In ? (1f - _t / In) * 10f : 0f;
            _card.anchoredPosition = new Vector2(0f, -topY - rise);
            var c = ItemStyle.Color(_shown.Rarity);
            _glow.color = new Color(c.r, c.g, c.b, 0.35f + 0.12f * Mathf.Sin(_t * 3f));
        }

        void Show(SimWorld world, Item it)
        {
            _shown = it;
            _world = world;
            _t = 0f;
            _hover = false;
            _card.gameObject.SetActive(true);
            _flash.transform.SetAsLastSibling();
            _card.SetAsLastSibling(); // over the HUD; a window opened later rises over it
            _flashT = 0f;
            _flash.enabled = true;
            OnShown?.Invoke(it);
            var c = ItemStyle.Color(it.Rarity);
            _edgeTop.color = _edgeBottom.color = new Color(c.r, c.g, c.b, 0.9f);
            _iconKey = ItemStyle.Icon(it);
            _icon.sprite = _flat = _ui.Catalog.Get(_iconKey);
            // A baked swing frame is 40 px square (bake.py FRAME): ×2 fills the 80 px well; the flat icon keeps 32 px at ×2.
            _swing = DropView.SwingFrame(_ui.Catalog, _iconKey, 0f) != null;
            // 12-02: pivoted on the well's middle, so it pops and spins about its own centre.
            _icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _icon.rectTransform.anchoredPosition = new Vector2(58f, -66f);
            _icon.rectTransform.sizeDelta = _swing ? new Vector2(80f, 80f) : new Vector2(64f, 64f);
            _sockets.Show(it);
            bool unique = it.Rarity == Rarity.Unique || it.Rarity == Rarity.Mythic;
            bool first = unique && FirstFind(it.Name);
            _kind.text = $"<color={ItemStyle.Hex(it.Rarity)}>{ItemStyle.RarityName(it.Rarity)} 발견</color>"
                + (first ? "  <color=#ffe7a0>· 최초 발견!</color>" : "") + (it.GreaterCount > 0 ? $"  <color=#ffd24d>{new string('★', it.GreaterCount)} 대옵션</color>" : "");
            _name.text = it.Name;
            _name.color = c;
            var b = ItemData.Base(it.BaseId);
            _base.text = b != null ? $"{b.Name} · 아이템 레벨 {it.Ilvl}" : $"아이템 레벨 {it.Ilvl}";
            var ess = string.IsNullOrEmpty(it.EssenceId) ? null : ItemData.Essence(it.EssenceId);
            _power.text = ess == null ? "" : unique ? $"고유 효과: {ess.Text}" : it.Rarity == Rarity.Relic ? $"전설 효과: {ess.Text} (수치 ×1.5)" : $"전설 효과: {ess.Text}";
            var my = string.IsNullOrEmpty(it.MythicEssenceId) ? null : ItemData.Essence(it.MythicEssenceId);
            if (my != null) _power.text += $"\n<color={ItemStyle.Hex(Rarity.Mythic)}>신화 효과:</color> {my.Text}";
            // A unique's lore line under its name's facts, as D2 told it (11-24 UniqueDef.Flavor).
            var u = unique && !string.IsNullOrEmpty(it.UniqueId) ? ItemData.Unique(it.UniqueId) : null;
            bool lore = u != null && !string.IsNullOrEmpty(u.Flavor);
            if (lore) _base.text += $"\n<color=#9a8a6a>“{u.Flavor}”</color>";
            float extra = lore ? 17f : 0f; // the lore line pushes the power and the verdict down, the card grows
            _power.rectTransform.anchoredPosition = new Vector2(112f, -(76f + extra));
            _verdict.rectTransform.anchoredPosition = new Vector2(112f, -(H - 56f + extra));
            _card.sizeDelta = new Vector2(W, H + extra);
            _frame.rectTransform.sizeDelta = new Vector2(W + 6f, H + 6f + extra);
            _edgeBottom.rectTransform.anchoredPosition = new Vector2(0f, -(H - 2f + extra));
            _verdict.text = Verdict(world, it);
            // 장착 only where it can be worn now and is not worn yet; the bag button always.
            bool inBag = world.Bag.Items.Contains(it);
            _equip.gameObject.SetActive(inBag && HeroStats.Compare(world.Hero, it).Arrow != GearArrow.Locked);
            var lift = _card.sizeDelta.y - H; // a lore line pushed the foot down
            ((RectTransform)_equip.transform).anchoredPosition = new Vector2(W - 176f, -(H - 28f + lift));
            ((RectTransform)_look.transform).anchoredPosition = new Vector2(W - 96f, -(H - 28f + lift));
        }

        /// <summary>What the find means now: worn already (auto-equip took it), better, a trade, or kept for later.</summary>
        static string Verdict(SimWorld world, Item it)
        {
            var h = world.Hero;
            foreach (var worn in h.Gear.Spots) if (worn == it) return "<color=#9fd28a>즉시 장착함</color>";
            if (!world.Bag.Items.Contains(it)) return "<color=#8a8178>가방이 가득 차 잿 파편으로 변환됨</color>";
            var cmp = HeroStats.Compare(h, it);
            float pct = (cmp.Power - 1f) * 100f;
            switch (cmp.Arrow)
            {
                case GearArrow.BigUp: case GearArrow.Up: return $"<color=#5BD66B>▲ 전투력 +{pct.ToString("0")}%</color>  <color=#8a8178>공격 {Signed(cmp.Offence)} · 생존 {Signed(cmp.Survival)}</color>";
                // A find is never shown as a loss on its card (critique 8: "−23%" made the best find read as junk).
                case GearArrow.Trade: return "<color=#FFD24D>⇄ 현재 장비와 다른 성향</color>  <color=#8a8178>가방에서 비교해 보세요</color>";
                case GearArrow.Locked: return HeroStats.FitsClass(it, h.ClassId) ? $"<color=#8a8178>요구 레벨 {it.ReqLevel} · 가방에 보관함</color>" : "<color=#8a8178>다른 직업 전용 · 가방에 보관함</color>";
                default: return "<color=#8a8178>현재 장비가 더 우수함 · 가방에 보관함</color>";
            }
        }

        static string Signed(float ratio) { float v = (ratio - 1f) * 100f; return (v >= 0f ? "+" : "−") + Mathf.Abs(v).ToString("0") + "%"; }

        /// <summary>True the first time this unique is ever found on this machine (kept per player, not per character).</summary>
        static readonly HashSet<string> _freshSeen = new HashSet<string>();

        static bool FirstFind(string name)
        {
            if (GameBootstrap.FreshLaunch) return _freshSeen.Add(name); // -freshstart: this session's finds only
            try
            {
                string seen = PlayerPrefs.GetString("uniques_seen", "");
                string key = "|" + name + "|";
                if (seen.Contains(key)) return false;
                if (!GameBootstrap.NoSaves) PlayerPrefs.SetString("uniques_seen", (seen.Length == 0 ? "|" : seen) + name + "|"); // NoSaves writes nothing
                return true;
            }
            catch { return false; }
        }
    }
}
