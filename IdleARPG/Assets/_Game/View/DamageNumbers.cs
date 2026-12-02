using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Floating damage numbers, rationed for a screen with dozens of hits a second: big hits (3× the hero's base damage
    /// and up: crits, resonances, deep chains) in their element's colour, popping; of the ordinary hits only the
    /// largest per tick, small and grey; every hit on a boss; what the hero takes in red. V toggles them (saved).
    /// 재기획 §4: hits on one target within half a second add into the number already up (it counts up and pops again)
    /// instead of stacking new lines, and every number carries a dark drop outline so it reads on any floor.
    /// </summary>
    public sealed class DamageNumbers
    {
        // 1122_numbers_loot.md: a cap on what is up at once, with room kept for the big ones.
        // 11-23 (review: "후반 화면의 데미지 숫자와 글자 겹침"): late on nearly every hit is a big one and each enemy of a pack
        // raised its own, so a pack fight printed a slab of digits. Hits landing close together now add into one number
        // (a pack's blow reads as one total), and fewer are up at once.
        const int MaxLive = 72, OrdinaryCap = 48, BigCap = 18, OrderOnTop = 32150; // above the HUD, under the cut-in (32200), fades (32300) and panels
        sealed class Num { public TextMesh Text, Shadow; public MeshRenderer Mr, ShadowMr; public Vector3 Origin, Drift; public float T, Life, Size, Value, Pop; public Color Color; public bool Big, OnHero, Party; public int Target; public int Len; } // Len: the shown text's length (TextMesh.text's getter makes a new string each call)
        const float MergeWindow = 0.3f;
        /// <summary>
        /// 11-25 party (1125_endgame_readability.md §2): the other heroes' numbers are one quiet running total per monster —
        /// small, faint, under the leader's, never pushing the leader's out of their place — and few at once.
        /// </summary>
        const int PartyCap = 8;
        /// <summary>A dungeon's four heroes share one screen: fewer of the leader's up at once than on the idle hunt.</summary>
        const int DungeonOrdinaryCap = 16, DungeonBigCap = 8;
        bool _crowded;
        const float PartySize = 0.026f, PartyLife = 0.6f;
        static readonly Color PartyColor = new Color(0.72f, 0.7f, 0.66f, 0.55f);

        /// <summary>
        /// The highest a number may show (viewport y). HudBar lowers it under the boss bar while one is up (nightmare 25
        /// capture: totals and the phase line sat on the bar); 0.88 clears the top lines otherwise.
        /// </summary>
        public static float Top = 0.88f;

        /// <summary>
        /// The lowest a number's foot may sit (viewport y): HudBar puts it over the orbs' labels each frame (critique 11 4: a
        /// late fight's totals stacked over the 맹세 label and the skill bar). The top banner lowers <see cref="Top"/> under itself.
        /// </summary>
        public static float Bottom = 0.2f;
        static readonly Vector3 ShadowOffset = new Vector3(1f / 64f, -1f / 64f, 0f);

        readonly Transform _root;
        readonly Font _font;
        readonly List<Num> _nums = new List<Num>();
        /// <summary>0 all, 1 important only (big hits, bosses, hits on the hero), 2 off.</summary>
        public int Mode { get; private set; }
        public bool Enabled => Mode != 2;
        public string ModeName => Mode == 0 ? "전체" : Mode == 1 ? "주요 수치만" : "끄기";

        public DamageNumbers(Transform root)
        {
            _root = root;
            _font = UiFont.Title;
            // Old saves stored 1/0 under dmg_numbers; the mode lives under dmg_numbers_mode now.
            // A new player starts on 주요 수치만 (big hits, bosses, hits on the hero): every hit was a wall of digits.
            // 11-24: the owner wants a number over every monster hit, so everyone starts again on 전체 (a new key: the old
            // default 주요 수치만 was saved for most players); only 끄기 carries over.
            try { Mode = PlayerPrefs.HasKey("dmg_numbers_mode2") ? Mathf.Clamp(PlayerPrefs.GetInt("dmg_numbers_mode2"), 0, 2) : PlayerPrefs.GetInt("dmg_numbers_mode", 0) == 2 ? 2 : 0; }
            catch { Mode = 0; }
        }

        public void Toggle()
        {
            Mode = (Mode + 1) % 3;
            PlayerPrefs.SetInt("dmg_numbers_mode2", Mode);
            if (!Enabled) foreach (var n in _nums) { n.T = n.Life; n.Mr.enabled = false; n.ShadowMr.enabled = false; }
        }

        /// <summary>Korean units (만 · 억 · 조), three figures at most: 16,400 → 1.6만, 3,240,000 → 324만.</summary>
        public static string Short(float v)
        {
            if (v >= 1e12f) return $"{(v / 1e12f).ToString(v >= 1e13f ? "0" : "0.0")}조";
            if (v >= 1e8f) return $"{(v / 1e8f).ToString(v >= 1e9f ? "0" : "0.0")}억";
            if (v >= 1e4f) return $"{(v / 1e4f).ToString(v >= 1e5f ? "0" : "0.0")}만";
            return Mathf.Max(1, Mathf.RoundToInt(v)).ToString();
        }

        /// <summary>Numbers in panels (critique 12 #25): 1,000 to 99,999 with a comma, 100,000 and up in 만 · 억 · 조 as <see cref="Short"/> writes them.</summary>
        public static string Display(float v) => v >= 1e5f ? Short(v) : Mathf.Max(0, Mathf.RoundToInt(v)).ToString("N0");

        /// <param name="leaderEvents">How many of the events are the leader's own; the rest are the party's (WorldView).</param>
        public void OnTick(SimWorld world, System.Func<int, bool> isBoss, int leaderEvents = int.MaxValue)
        {
            if (!Enabled) return;
            int heroId = world.Hero.Id;
            _heroId = heroId;
            float big = world.Hero.Stats.Damage * 3f;
            _baseDamage = Mathf.Max(1f, world.Hero.Stats.Damage);
            SimEvent best = default;
            bool any = false;
            int bigShown = 0;
            var party = world.InNightmare ? world.PartyHeroes : null;
            _crowded = party != null;
            var events = world.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.Type != SimEventType.Hit || ev.Value <= 0f) continue;
                if (ev.TargetId == heroId) { Spawn(ev.Pos, ev.Value, new Color(1f, 0.35f, 0.3f), false, ev.TargetId); continue; }
                // 11-25 악몽 던전 (design §5): the other heroes' numbers stay small and quiet — never the big gold totals —
                // and the blows they take are left to their life bars in the HUD; 주요 수치만 shows none of theirs.
                // A follower's blasts and fields land with no source (SourceId 0): they are told by where they sit in the list.
                if (party != null && IsFollower(party, heroId, ev.TargetId)) continue;
                if (party != null && (IsFollower(party, heroId, ev.SourceId) || (i >= leaderEvents && ev.SourceId == 0)))
                {
                    if (Mode == 0) Spawn(ev.Pos, ev.Value, PartyColor, false, ev.TargetId, true);
                    continue;
                }
                bool boss = isBoss(ev.TargetId);
                if (ev.Value >= big && bigShown < 6)
                {
                    bigShown++;
                    Spawn(ev.Pos, ev.Value, ev.Elem == Element.None ? new Color(1f, 0.86f, 0.5f) : FxView.ElementColor(ev.Elem), true, ev.TargetId);
                }
                else if (boss || Mode == 0) Spawn(ev.Pos, ev.Value, new Color(0.96f, 0.94f, 0.9f), false, ev.TargetId);
                else if (!any || ev.Value > best.Value) { best = ev; any = true; }
            }
            // 11-24 (owner: "몬스터들 위에 바로 데미지 안뜨는게 오히려 타격감을 저하"): in 전체 every hit prints over the monster it
            // struck (above); 주요 수치만 keeps the old ration of one ordinary number a tick.
            if (any && best.Value < big) Spawn(best.Pos, best.Value, new Color(0.78f, 0.75f, 0.7f), false, best.TargetId);
        }

        int _heroId = -1;

        static bool IsFollower(IReadOnlyList<Hero> party, int leaderId, int id)
        {
            if (id == leaderId) return false;
            for (int i = 0; i < party.Count; i++) if (party[i].Id == id) return true;
            return false;
        }

        TextMesh NewText(string name, int order, out MeshRenderer mr)
        {
            var go = new GameObject(name) { layer = FxView.TextLayer }; // hidden with the world text under a modal card
            go.transform.SetParent(_root, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font;
            tm.fontSize = 48;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _font.material;
            mr.sortingOrder = order;
            return tm;
        }

        float _baseDamage = 1f;

        /// <summary>Where a new number may sit around its monster's head, nearest first (world units).</summary>
        static readonly Vector3[] Fan =
        {
            new Vector3(0f, 0f), new Vector3(-0.55f, 0.12f), new Vector3(0.55f, 0.12f), new Vector3(0f, 0.34f),
            new Vector3(-0.6f, 0.46f), new Vector3(0.6f, 0.46f), new Vector3(-1.1f, 0.2f), new Vector3(1.1f, 0.2f),
            new Vector3(0f, 0.68f), new Vector3(-1.1f, 0.62f), new Vector3(1.1f, 0.62f), new Vector3(0f, 1.0f),
        };

        /// <summary>재기획 §4.5: six size steps (0.8–1.6×) by the hit against the hero's base damage, so a number's size reads.</summary>
        float SizeFor(float value, bool big)
        {
            int band = Mathf.Clamp(Mathf.FloorToInt(Mathf.Log(Mathf.Max(1f, value / _baseDamage), 2f)), 0, 5);
            return (big ? 0.056f : 0.036f) * (0.8f + 0.16f * band); // ordinary ones smaller (11-24): one over every hit
        }

        void Spawn(Vec2 at, float value, Color color, bool big, int target, bool party = false)
        {
            // Critique 6 P0: numbers printed over the top HUD lines, the right-hand menu and the bottom bar. A hit whose spot
            // lies in those bands shows no number (the HUD's text wins there).
            var cam = Camera.main;
            if (cam != null)
            {
                var vp = cam.WorldToViewportPoint(_root.TransformPoint(IsoProjection.ToWorld(at) + new Vector3(0f, 0.85f, 0f)));
                if (vp.y > Top - 0.04f || vp.y < Bottom + 0.02f || vp.x > 0.92f || vp.x < 0.02f) return; // room for the rise under the top lines
                if (MapBox.Contains(new Vector2(vp.x, vp.y))) return; // 12-02: not on the minimap's frame
            }
            // Merge into the number already counting on this target (a quick flurry reads as one rising total).
            // What the hero takes never mixes with what it deals, nor the party's with the leader's.
            bool onHero = target == _heroId;
            foreach (var m in _nums)
            {
                if (m.T >= m.Life || m.OnHero != onHero || m.Party != party) continue;
                if (m.T > (party ? PartyLife * 0.6f : MergeWindow)) continue; // the party's: one total a monster while it reads
                if (m.Target != target) continue; // 11-24: each monster keeps its own number (a pack no longer sums into one)
                m.Value += value;
                var merged = Loc.T(Short(m.Value));
                m.Text.text = m.Shadow.text = merged;
                m.Len = merged.Length;
                if (party) return; // no pop, no growth, no restart: it stays in the background
                if (big && !m.Big) { m.Big = true; m.Color = color; m.Life = 0.95f; m.Drift.y = 0.9f; }
                m.Size = SizeFor(m.Value, m.Big); // the running total grows its number
                // Pop again and restart the rise from where it stands (stretching Life made it sink back).
                m.Origin = m.Text.transform.localPosition;
                m.Drift *= 0.5f;
                m.T = 0f;
                m.Pop = 0f;
                return;
            }
            int live = 0, liveBig = 0, liveParty = 0;
            foreach (var m in _nums) if (m.T < m.Life) { if (m.Party) liveParty++; else { live++; if (m.Big) liveBig++; } } // the quiet party totals never crowd out the leader's
            if (!big && live >= (_crowded ? DungeonOrdinaryCap : OrdinaryCap)) return; // a crowded screen keeps its room for the big ones
            if (big && !onHero && liveBig >= (_crowded ? DungeonBigCap : BigCap)) return; // the totals already up carry the fight
            if (party && liveParty >= PartyCap) return;
            var n = _nums.Find(x => x.T >= x.Life);
            if (n == null)
            {
                if (_nums.Count >= MaxLive) return;
                var shadow = NewText("dmg shadow", OrderOnTop, out var smr);
                var tm = NewText("dmg", OrderOnTop + 1, out var mr);
                n = new Num { Text = tm, Mr = mr, Shadow = shadow, ShadowMr = smr };
                _nums.Add(n);
            }
            n.Target = target;
            n.OnHero = onHero;
            n.Party = party;
            // The party's sit under the leader's (pooled renderers: the order is set on every spawn).
            n.ShadowMr.sortingOrder = party ? OrderOnTop - 2 : OrderOnTop;
            n.Mr.sortingOrder = party ? OrderOnTop - 1 : OrderOnTop + 1;
            n.Value = value;
            n.Pop = party ? 1f : 0f; // no punch
            var shown = Loc.T(Short(value));
            n.Text.text = n.Shadow.text = shown;
            n.Len = shown.Length;
            n.Big = big;
            n.Size = party ? PartySize : SizeFor(value, big);
            n.Color = color;
            n.T = 0f;
            n.Life = party ? PartyLife : big ? 0.95f : 0.7f;
            // Never print over a number already up (11-24 capture: a pack printed "1.9만1.9만" in one slab): try the spot over
            // the monster, then places fanning out around it; an ordinary hit with no clear place is left out (the
            // numbers around it already tell the fight), a big one takes the last place tried.
            var head = IsoProjection.ToWorld(at) + new Vector3(Random.Range(-0.12f, 0.12f), 0.75f + Random.Range(0f, 0.1f), 0f);
            float halfW = 0.16f + 0.11f * n.Len * (n.Size / 0.042f), halfH = 0.2f * (n.Size / 0.042f);
            bool placed = false;
            for (int tries = 0; tries < Fan.Length && !placed; tries++)
            {
                n.Origin = head + Fan[tries];
                placed = true;
                foreach (var m in _nums)
                {
                    if (m == n || m.T >= m.Life) continue;
                    if (m.Party && !party) continue; // the leader's number takes its place over a quiet party total
                    var d = m.Text.transform.localPosition - n.Origin;
                    float mw = 0.16f + 0.11f * m.Len * (m.Size / 0.042f);
                    if (Mathf.Abs(d.x) < halfW + mw && Mathf.Abs(d.y) < halfH + 0.2f * (m.Size / 0.042f)) { placed = false; break; }
                }
                // …nor through a word over the fight (a boss's cast name, 연쇄): where it starts and where it has risen to.
                // (11-26: the drop names on the floor count as words too.)
                for (int k = 0; k < FxView.LabelBounds.Count + DropView.NameBounds.Count && placed; k++)
                {
                    var lb = k < FxView.LabelBounds.Count ? FxView.LabelBounds[k] : DropView.NameBounds[k - FxView.LabelBounds.Count];
                    for (float up = 0f; up <= 0.4f && placed; up += 0.4f)
                    {
                        var c = _root.TransformPoint(n.Origin + new Vector3(0f, up, 0f));
                        if (Mathf.Abs(lb.center.x - c.x) < lb.extents.x + halfW && Mathf.Abs(lb.center.y - c.y) < lb.extents.y + halfH) placed = false;
                    }
                }
            }
            // 11-25 (nightmare 25: three big totals printed into one slab over the boss): a big one with no clear place is left
            // out too — its blow still adds into the next total on that monster. Only what the hero takes always shows.
            if (!placed && !onHero) { n.T = n.Life; n.Mr.enabled = n.ShadowMr.enabled = false; return; }
            // Stand on its place now: a second number this tick tests against where this one is, not where its pooled text
            // last stood (11-25: two "879" from one tick printed into each other).
            n.Text.transform.localPosition = n.Origin;
            n.Shadow.transform.localPosition = n.Origin + ShadowOffset;
            n.Drift = new Vector3(Random.Range(-0.35f, 0.35f), party ? 0.35f : big ? 0.9f : 0.6f, 0f);
            n.Mr.enabled = true;
            n.ShadowMr.enabled = true;
        }

        /// <summary>Two text boxes overlap on screen (x and y only: text meshes are flat).</summary>
        static bool Overlap(Bounds a, Bounds b) =>
            Mathf.Abs(a.center.x - b.center.x) < a.extents.x + b.extents.x && Mathf.Abs(a.center.y - b.center.y) < a.extents.y + b.extents.y;

        /// <summary>A viewport rect where no number shows (the find card while it is up; critique 7 P0).</summary>
        public static Rect Blocked;
        /// <summary>The small minimap's box in viewport space (MinimapView sets it each frame; zero while it is hidden or large).</summary>
        public static Rect MapBox;

        /// <summary>No number shows at all (the big map is open: its drawing sits at a lower sorting order than the numbers).</summary>
        public static bool Suppress;

        /// <summary>The world boxes of the numbers on screen now: a new word over the fight (연쇄) starts above them (FxView).</summary>
        public static readonly List<Bounds> NumberBounds = new List<Bounds>();

        public void Render(float dt)
        {
            var cam = Camera.main;
            NumberBounds.Clear();
            foreach (var n in _nums)
            {
                if (n.T >= n.Life) continue;
                n.T += dt;
                n.Pop += dt;
                if (n.T >= n.Life) { n.Mr.enabled = false; n.ShadowMr.enabled = false; continue; }
                float k = n.T / n.Life;
                // Rise fast then hang; big ones overshoot in size (a punch), then settle — again on every merged hit.
                float rise = 1f - (1f - k) * (1f - k);
                var pos = n.Origin + n.Drift * rise;
                n.Text.transform.localPosition = pos;
                n.Shadow.transform.localPosition = pos + ShadowOffset;
                float s = n.Pop < 0.12f ? Mathf.Lerp(n.Big ? 1.6f : 1.25f, 1f, n.Pop / 0.12f) : 1f;
                float size = n.Size * s;
                if (Mathf.Abs(n.Text.characterSize - size) > 1e-4f) n.Text.characterSize = n.Shadow.characterSize = size; // TextMesh rebuilds on set
                var c = n.Color;
                c.a = n.Color.a * (k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f); // the party's colour carries its faintness
                // A word over the fight (a boss's cast name) wins where a number has risen into it: the number goes faint there.
                var nb = n.Mr.bounds;
                foreach (var lb in FxView.LabelBounds) if (Overlap(lb, nb)) { c.a *= 0.2f; break; }
                foreach (var lb in DropView.NameBounds) if (Overlap(lb, nb)) { c.a *= 0.2f; break; } // 11-26: nor through a drop's name
                // A quiet party total under one of the leader's steps out of its way (the leader's takes its place over it).
                if (n.Party)
                    foreach (var m in _nums)
                        if (!m.Party && m.T < m.Life && m.Mr.enabled && Overlap(m.Mr.bounds, nb)) { c.a *= 0.15f; break; }
                if (n.Text.color != c) { n.Text.color = c; n.Shadow.color = new Color(0.03f, 0.02f, 0.03f, c.a * 0.85f); }
                // The HUD bands win wherever the number is now: the camera follows the hero, so a number born mid-screen
                // can slide under the top lines or the menu while it lives (capture 11-24 05:26).
                if (cam != null)
                {
                    // The whole number, not its middle: half its height above and below (it no longer pokes into the bands).
                    var p = n.Text.transform.position;
                    float half = 0.2f * (size / 0.042f);
                    var vp = cam.WorldToViewportPoint(p);
                    float vTop = cam.WorldToViewportPoint(p + new Vector3(0f, half, 0f)).y, vFoot = cam.WorldToViewportPoint(p - new Vector3(0f, half, 0f)).y;
                    bool show = !Suppress && vTop <= Top && vFoot >= Bottom && vp.x <= 0.92f && vp.x >= 0.02f && !Blocked.Contains(new Vector2(vp.x, vp.y)) && !MapBox.Contains(new Vector2(vp.x, vp.y));
                    if (n.Mr.enabled != show) n.Mr.enabled = n.ShadowMr.enabled = show;
                }
                if (n.Mr.enabled && c.a > 0.3f) NumberBounds.Add(nb);
            }
        }
    }
}
