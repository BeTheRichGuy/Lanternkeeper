using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 사냥 성과 (docs/research/1122_idle_satisfaction.md P0 — "진행이 안 보인다"): under the minimap, what the hunt is making
    /// right now, measured over the last 60 s — kills a minute, experience and ash an hour, damage a second — each with
    /// an arrow against a minute ago; and right after a new piece or a card, the hero's damage change for a few seconds
    /// (a gain under ~20% is not felt, so the number says it).
    /// </summary>
    public sealed class HuntPanel
    {
        const float W = 268f, H = 74f;
        readonly RectTransform _root;
        readonly Text _left, _right;
        readonly Queue<(float t, int kills, long xp, int ash)> _samples = new Queue<(float, int, long, int)>();
        float _sampleAt, _deltaFor, _lastDps;
        bool _changed;
        float _prevKpm, _prevXph, _prevAph, _prevDps, _prevAt;
        public bool Visible = true;

        public HuntPanel(UiKit ui)
        {
            _root = UiKit.Rect(ui.Root, "Hunt Panel", 0f, 0f, W, H);
            _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(1f, 1f);
            _root.anchoredPosition = new Vector2(-24f, -204f);
            var plate = _root.gameObject.AddComponent<Image>();
            plate.color = new Color(0.03f, 0.02f, 0.03f, 0.62f);
            plate.raycastTarget = false;
            UiKit.Fill(_root, "edge", 0f, 0f, W, 1f, new Color(1f, 0.78f, 0.45f, 0.35f));
            UiKit.Fill(_root, "edge", 0f, H - 1f, W, 1f, new Color(1f, 0.78f, 0.45f, 0.2f));
            _left = UiKit.Label(_root, "", 8f, 6f, W / 2f - 8f, H - 12f, 11, TextAnchor.UpperLeft, UiKit.Dim);
            _right = UiKit.Label(_root, "", W / 2f, 6f, W / 2f - 8f, H - 12f, 11, TextAnchor.UpperRight, UiKit.Ink);
        }

        // Critique 10 P0: the floating green "초당 피해 +n" sank onto the 가방 label under the board. The change now rides on the board's own
        // 초당 피해 line for a few seconds.
        string _rightBase = "", _deltaTag = "", _tagShown = "";

        void ApplyRight() => _right.text = _rightBase + _tagShown;

        /// <summary>A new piece, a card or a level: the next frame says what it did to the damage (a buff's swing does not).</summary>
        public void OnTick(List<SimEvent> events)
        {
            foreach (var ev in events)
                if (ev.Type == SimEventType.Equip || ev.Type == SimEventType.AugmentChosen || ev.Type == SimEventType.LevelUp
                    || ev.Type == SimEventType.Runeword || ev.Type == SimEventType.Rebirth) _changed = true;
        }

        /// <summary>The board's own clock: it runs only while the hunt does (critique 11 P0-5: a window, the town or a frozen
        /// capture counted as minutes of no kills and the board fell to "0 ▼ / 1 ▼").</summary>
        float _huntClock;

        /// <param name="hunting">The hunt is running (<see cref="ModalOrder.Hunting"/> without the window term: the hunt goes on
        /// under a window). While it is not, the board keeps its last reading.</param>
        public void Update(SimWorld w, float dt, bool show, bool hunting = true)
        {
            _root.gameObject.SetActive(show && Visible);
            if (hunting) _huntClock += dt;
            float now = _huntClock;
            float dps = HeroStats.Dps(w.Hero);
            if (_changed && _lastDps > 0f && Mathf.Abs(dps - _lastDps) / _lastDps >= 0.02f)
            {
                float pct = (dps - _lastDps) / _lastDps * 100f;
                _deltaTag = (pct >= 0f ? "  <color=#9fd28a>+" : "  <color=#ff8a7a>") + pct.ToString("0") + "%</color>";
                _deltaFor = 3f;
            }
            if (_changed || _deltaFor <= 0f) _lastDps = dps;
            _changed = false;
            _deltaFor -= dt;
            string tag = _deltaFor > 0f ? _deltaTag : "";
            if (tag != _tagShown) { _tagShown = tag; ApplyRight(); }

            if (!hunting || now < _sampleAt) return;
            _sampleAt = now + 1f;
            _samples.Enqueue((now, w.Kills, w.TotalXp, w.Bag.AshShards));
            while (_samples.Count > 2 && now - _samples.Peek().t > 60f) _samples.Dequeue();
            var first = _samples.Peek();
            float span = Mathf.Max(1f, now - first.t);
            float kpm = (w.Kills - first.kills) / span * 60f;
            float xph = (w.TotalXp - first.xp) / span * 3600f;
            float aph = Mathf.Max(0f, (w.Bag.AshShards - first.ash) / span * 3600f);
            // Arrows against the reading a minute ago.
            if (_prevAt == 0f || now - _prevAt >= 60f) { _prevKpm = kpm; _prevXph = xph; _prevAph = aph; _prevDps = dps; _prevAt = now; }
            _left.text = "분당 처치\n시간당 경험치\n시간당 잿 파편\n초당 피해 (예상)";
            // Before the first kill there is nothing to measure: a dash, not "0 / 1 / 1" (critique 11 2.23).
            const string none = "<color=#8a8178>—</color>  ";
            _rightBase = w.Kills == 0 ? none + "\n" + none + "\n" + none + "\n" + Line(dps, _prevDps, DamageNumbers.Display(dps))
                : Line(kpm, _prevKpm, DamageNumbers.Display(kpm)) + "\n" + Line(xph, _prevXph, DamageNumbers.Display(xph))
                + "\n" + Line(aph, _prevAph, DamageNumbers.Display(aph)) + "\n" + Line(dps, _prevDps, DamageNumbers.Display(dps));
            ApplyRight();
        }

        static string Line(float v, float before, string text)
        {
            string arrow = before <= 0f || Mathf.Abs(v - before) / Mathf.Max(1f, before) < 0.05f ? "  " : v > before ? " <color=#9fd28a>▲</color>" : " <color=#ff8a7a>▼</color>";
            return "<color=#f2e6cf>" + text + "</color>" + arrow;
        }
    }

    /// <summary>
    /// The fixed slot at the top centre of the screen, one line at a time (1122_numbers_loot.md: 전설은 지속 빔 + 상단 배너;
    /// critique 10 P0-1/P0-5): a ★ find's name, the zone's title, a level-up with what it opened, a 대공명. Each pops in
    /// for about two seconds (a zone four) and the next waits its turn; while a window, the augment deal or a find card is
    /// up the line waits with its clock held. A repeat of the line on screen or waiting (levels, 대공명) counts on in place.
    /// </summary>
    public sealed class LootBanner
    {
        sealed class Entry { public string Key, Title, Sub, Name; public Color Glow; public float Hold; public int Count; }

        readonly RectTransform _root;
        readonly Text _title, _sub;
        readonly Image _plate;
        readonly Image _glow;
        readonly List<Entry> _queue = new List<Entry>();
        Entry _shown;
        float _t = -1f;
        bool _underBoss;
        const float In = 0.15f, Hold = 1.9f, Out = 0.45f, ZoneHold = 4f;
        const int MaxQueued = 4;

        /// <summary>
        /// A zone title or a level-up is on screen or waiting: the first tips (2 px above the slot) wait for those. A 대공명
        /// or a ★ find does not hold them (late in the run 대공명 comes every few seconds and would starve the tips).
        /// </summary>
        public bool Busy => (_t >= 0f && _shown != null && Moment(_shown)) || _queue.Exists(Moment);

        static bool Moment(Entry e) => e.Key == "zone" || e.Key == "level";

        /// <summary>
        /// The zone title is on screen or waiting. The opening notices (top left, not near the slot) wait only for this: early
        /// level-ups come every few seconds, and waiting on them too let the three lines slip out unseen (critique 11).
        /// </summary>
        public bool ZoneBusy => (_t >= 0f && _shown != null && _shown.Key == "zone") || _queue.Exists(x => x.Key == "zone");

        /// <summary>A line holds the slot (on screen, or held under a window): a find card waits for it (critique 11 P0-2).</summary>
        public bool Showing => _shown != null && _t >= 0f;

        /// <summary>
        /// Critique 11 P0-1: the town does not use the slot. Whatever waited (the boss floor's level-up, a zone the portal
        /// will name again) is dropped — the return card tells the level-ups — and a line on screen goes.
        /// </summary>
        public void Clear()
        {
            _queue.Clear();
            _shown = null;
            _t = -1f;
            if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false);
        }

        /// <summary>
        /// Critique 11 P0-4: a boss's entrance, phase and rage take the slot, which sits under the boss bar while one shows.
        /// One at a time: a new one replaces the one waiting or on screen, and any other line on screen fades out for it.
        /// </summary>
        public void Boss(string title, string sub, float hold = ZoneHold)
        {
            string t = "<color=#ffc2a8>" + title + "</color>";
            _queue.RemoveAll(x => x.Key == "boss");
            if (_shown != null && _t >= 0f && _shown.Key == "boss")
            {
                _shown.Title = t;
                _shown.Sub = sub ?? "";
                _shown.Hold = hold;
                _t = Mathf.Min(_t, In);
                Refresh(_shown);
                return;
            }
            if (_shown != null && _t >= 0f && _t < In + _shown.Hold) _t = In + _shown.Hold; // the line up now fades for it
            _queue.Insert(0, new Entry { Key = "boss", Title = t, Sub = sub ?? "", Hold = hold, Glow = new Color(0.95f, 0.4f, 0.32f) });
        }

        readonly UiKit _ui;
        readonly Vector3[] _corners = new Vector3[4];

        public LootBanner(UiKit ui)
        {
            _ui = ui;
            _root = UiKit.Rect(ui.Root, "Loot Banner", 0f, 0f, 560f, 54f);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 1f);
            _root.pivot = new Vector2(0.5f, 1f);
            _root.anchoredPosition = new Vector2(0f, -64f);
            _glow = UiKit.Fill(_root, "glow", -60f, -26f, 680f, 106f, Color.clear);
            _glow.sprite = UiKit.Glow(ui, 64);
            _plate = UiKit.Fill(_root, "plate", 40f, 4f, 480f, 46f, new Color(0.03f, 0.02f, 0.03f, 0.75f));
            _title = UiKit.Label(_root, "", 0f, 8f, 560f, 22f, 18, TextAnchor.UpperCenter, UiKit.Gold, title: true);
            _sub = UiKit.Label(_root, "", 0f, 31f, 560f, 14f, 11, TextAnchor.UpperCenter, UiKit.Dim);
            _root.gameObject.SetActive(false);
        }

        /// <param name="count">Only the first this many events: a dungeon's party members' come after the leader's and are not
        /// the leader's moments (11-25: their 대공명 ran the count to ×554).</param>
        public void OnTick(List<SimEvent> events, int count = int.MaxValue)
        {
            List<string> newSkills = null, otherUnlocks = null;
            int level = 0;
            for (int i = 0, n = Mathf.Min(count, events.Count); i < n; i++)
            {
                var ev = events[i];
                // 11-24: a legendary or unique has its own card (LootReveal); the banner keeps the ★ finds under them.
                if (ev.Type == SimEventType.Drop && ev.Item != null && ItemStyle.IsJackpot(ev.Item) && ev.Item.Rarity < Rarity.Legendary && _queue.Count < MaxQueued)
                {
                    var item = ev.Item;
                    int stars = item.GreaterCount;
                    _queue.Add(new Entry
                    {
                        Key = "drop", Hold = Hold, Glow = ItemStyle.Color(item.Rarity),
                        Title = $"<color={ItemStyle.Hex(item.Rarity)}>{(stars > 0 ? new string('★', stars) + " " : "")}{item.Name}</color>",
                        Sub = $"{ItemStyle.RarityName(item.Rarity)} 획득",
                    });
                }
                else if (ev.Type == SimEventType.LevelUp) level = Mathf.Max(level, (int)ev.Value);
                else if (ev.Type == SimEventType.Unlocked)
                {
                    // 11-26: "새 스킬: A · B" said once, not "새 스킬 · A · 새 스킬 · B" (critique 12 #5).
                    if (ev.SkillId.StartsWith(NewSkillPrefix, System.StringComparison.Ordinal)) (newSkills ?? (newSkills = new List<string>())).Add(ev.SkillId.Substring(NewSkillPrefix.Length));
                    else (otherUnlocks ?? (otherUnlocks = new List<string>())).Add(ev.SkillId);
                }
                // While a boss bar is up the fight is the boss's: a 대공명 every few seconds stood as a plate over it (11-25).
                else if (ev.Type == SimEventType.GrandResonance && !_underBoss)
                {
                    string name = $"대공명 · {FxView.ResonanceName(Elements.Forward(ev.Elem))}";
                    var e = Repeat("grand");
                    if (e != null) { e.Count++; e.Name = name; e.Glow = FxView.ElementColor(Elements.Next(ev.Elem)); e.Title = $"{name}  ×{e.Count}"; Refresh(e); }
                    else if (_queue.Count < MaxQueued) _queue.Add(new Entry { Key = "grand", Name = name, Title = name, Sub = "", Count = 1, Hold = Hold, Glow = FxView.ElementColor(Elements.Next(ev.Elem)) });
                }
            }
            if (level > 0)
            {
                var e = Repeat("level");
                if (e == null) { e = new Entry { Key = "level", Hold = Hold, Glow = new Color(1f, 0.8f, 0.4f), Sub = "" }; _queue.Add(e); }
                e.Title = $"<color=#ffd38a>Lv {level}</color>";
                string unlocks = UnlockLine(newSkills, otherUnlocks);
                if (unlocks != null) e.Sub = e.Sub.Length > 0 ? e.Sub + "\n" + unlocks : unlocks;
                Refresh(e);
            }
        }

        const string NewSkillPrefix = "새 스킬: ";

        /// <summary>One line, or two when three or more things opened at once (the skills, then the slots and the rest).</summary>
        static string UnlockLine(List<string> skills, List<string> others)
        {
            string a = skills != null ? $"새 스킬: {string.Join(" · ", skills)}" : null; // the same words as NewSkillPrefix, in one template
            string b = others != null ? string.Join(" · ", others) : null;
            if (a == null || b == null) return a ?? b;
            return skills.Count + others.Count >= 3 ? a + "\n" + b : a + "  ·  " + b;
        }

        /// <summary>The zone's title and its line of story (HudView.ZoneTitle), in the queue like the rest.</summary>
        public void Zone(string title, string line)
        {
            _queue.RemoveAll(x => x.Key == "zone"); // a zone left before its title showed is not told
            string t = $"<color=#f2e2b8>{title}</color>";
            // The same title already on screen is not queued again (critique 11 2.25: the start's title came back at Lv 2 —
            // the scene's own call and the first floor's ZoneEntered both queued it).
            if (_shown != null && _t >= 0f && _shown.Key == "zone" && _shown.Title == t) return;
            _queue.Insert(0, new Entry { Key = "zone", Title = t, Sub = line, Hold = ZoneHold, Glow = new Color(0.95f, 0.8f, 0.55f) });
        }

        /// <summary>
        /// The line of this kind to count on: the one waiting, else the one on screen. The one on screen keeps its place
        /// only while nothing waits behind it (a 대공명 every few seconds late in the run would hold the slot for good).
        /// </summary>
        Entry Repeat(string key)
        {
            var waiting = _queue.Find(x => x.Key == key);
            if (waiting != null) return waiting;
            if (_shown != null && _shown.Key == key && _t >= 0f && _t < In + _shown.Hold)
            {
                if (_queue.Count == 0) _t = Mathf.Min(_t, In); // holds again from now; no second pop
                return _shown;
            }
            return null;
        }

        void Refresh(Entry e)
        {
            if (e != _shown) return;
            _title.text = e.Title;
            _sub.text = e.Sub;
            bool two = e.Sub.IndexOf('\n') >= 0; // the plate grows by a line for a two-line sub (11-26)
            _sub.rectTransform.sizeDelta = new Vector2(_sub.rectTransform.sizeDelta.x, two ? 28f : 14f);
            _plate.rectTransform.sizeDelta = new Vector2(_plate.rectTransform.sizeDelta.x, two ? 60f : 46f);
            _glow.color = new Color(e.Glow.r, e.Glow.g, e.Glow.b, _glow.color.a);
        }

        /// <param name="covered">The augment deal, a find card, the return summary, the class screen, F2 or the big map is up.</param>
        /// <param name="under">A screen edge (pixels from the bottom) the slot must stay below — the boss bar's, −1 for none.</param>
        public void Update(float dt, bool covered = false, float under = -1f)
        {
            // 11-25 (nightmare 25 capture): the slot sat on the boss bar; while a bar shows the line steps down under it.
            _underBoss = under > 0f;
            float y = -64f;
            var parent = (RectTransform)_root.parent;
            if (under > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(Screen.width * 0.5f, under - 6f), null, out var local))
                y = Mathf.Min(-64f, local.y - parent.rect.yMax);
            if (!Mathf.Approximately(_root.anchoredPosition.y, y)) _root.anchoredPosition = new Vector2(0f, y);
            // Under every window, its top 4 px showed between the frame's spikes (critique 9 P0): it waits while one is open,
            // and behind the modal cards (critique 10 P0-1: the level-up ran over the augment deal's head line).
            if (_ui.AnyWindowOpen || covered) { if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false); return; }
            if (_t >= 0f && !_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            if (_t < 0f)
            {
                if (_queue.Count == 0) return;
                _shown = _queue[0];
                _queue.RemoveAt(0);
                _glow.color = new Color(_shown.Glow.r, _shown.Glow.g, _shown.Glow.b, 0f);
                Refresh(_shown);
                _t = 0f;
                _root.gameObject.SetActive(true);
                _root.SetSiblingIndex(0); // under every window (11-24: it printed over a window's title)
            }
            // One long frame (the scene's first, a load or GC hitch, the window coming back) must not eat a line that is read
            // once: capture 11-24 lost the zone title and a level-up to a single multi-second step.
            _t += Mathf.Min(dt, 0.1f);
            float hold = _shown.Hold;
            float a = _t < In ? _t / In : _t < In + hold ? 1f : 1f - (_t - In - hold) / Out;
            float pop = _t < In ? Mathf.Lerp(1.25f, 1f, _t / In) : 1f;
            _root.localScale = new Vector3(pop, pop, 1f);
            foreach (var g in _root.GetComponentsInChildren<Graphic>())
            {
                var c = g.color;
                c.a = g == _glow ? 0.45f * a : g is Text ? a : 0.75f * a;
                g.color = c;
            }
            if (_t >= In + hold + Out) { _t = -1f; _shown = null; _root.gameObject.SetActive(false); return; }
            // Critique 11 4: numbers and world words stay under the slot while a line is up (HudBar resets the room each frame).
            _root.GetWorldCorners(_corners); // overlay canvas: screen pixels
            DamageNumbers.Top = Mathf.Min(DamageNumbers.Top, _corners[0].y / Mathf.Max(1f, Screen.height) - 0.015f);
        }
    }
}
