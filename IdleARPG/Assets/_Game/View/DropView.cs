using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Item drops on the diorama: the item pops out in an arc, lands under a light shaft in its rarity colour
    /// (taller and pulsing for legendary and up), rare+ show their name, then it flies into the hero's lantern.
    /// The Sim has already put it in the bag or on the hero; this is the moment, not the logic.
    /// 재기획 §6: a soft pool of the rarity's colour on the floor under it, the rarity told 0.2 s after it lands (the shaft
    /// lands white, then takes its colour), a thin bright core shaft for jackpots, and names on a dark band.
    /// </summary>
    public sealed class DropView
    {
        sealed class Drop
        {
            public SpriteRenderer Icon, Beam, Core, Pool, Plate, Halo;
            public Sprite Flat;
            public string IconKey;
            public TextMesh Name;
            public MeshRenderer NameMr;
            public Vec2 From, Land;
            public float T;
            /// <summary>How long it lies before flying in: longer the rarer (1122_numbers_loot.md: 공개 지연).</summary>
            public float Lie;
            public Rarity Rarity;
            public bool Active, Jackpot;
            /// <summary>Legendary or better: it leaps up spinning on its shaft once it lands.</summary>
            public bool Spins;
            /// <summary>Seconds after landing before the spin starts (several at once spin one after another).</summary>
            public float SpinDelay;
        }

        const float Arc = 0.35f, Fly = 0.35f;

        /// <summary>
        /// 12-02 희승 "전설아이템 먹었을때 완전 빙글빙글 돌게 해줘": a legendary (unique, relic, mythic) leaps off the floor
        /// on its shaft, turning about its upright axis fast and slowing (ease-out, Turns turns in SpinTime), growing as it rises,
        /// in front of a ring of turning rays of its colour; it lands with a small bounce and rocks as before. Finds of the
        /// same moment take their turn SpinStagger apart, and lie that much longer.
        /// </summary>
        const float SpinTime = 1.6f, Turns = 4f, SpinStagger = 0.55f, HopHeight = 0.6f;
        int _spawnFrame = -1, _spinBatch;

        static float LieFor(Rarity r, bool jackpot) => jackpot ? 2.6f : r >= Rarity.Rare ? 1.4f : r == Rarity.Magic ? 0.8f : 0.5f;
        const int Order = 30500;
        readonly Transform _root;
        readonly SpriteCatalog _catalog;
        readonly Material _material;
        readonly Font _font;
        readonly List<Drop> _pool = new List<Drop>();
        readonly System.Random _jitter = new System.Random(7);
        readonly List<Vector3> _placed = new List<Vector3>(); // this frame's name labels: x, y, width
        /// <summary>
        /// 11-26 (3500_gear_mythic_beam: a boss's shower of eight, its runes and the last blow's number in one slab): the world
        /// boxes of the drop names up this frame, with their band. FxView's words (룬 · 천둥) step past them and DamageNumbers
        /// keeps its numbers off them, as both already do for FxView.LabelBounds. One way only: a name stays where it fell
        /// (two lists dodging each other would climb a step each frame).
        /// </summary>
        public static readonly List<Bounds> NameBounds = new List<Bounds>();

        public DropView(Transform root, SpriteCatalog catalog, Material material)
        {
            _root = root;
            _catalog = catalog;
            _material = material;
            _font = UiFont.Body;
        }

        public void Spawn(Item item, Vec2 at)
        {
            var d = _pool.Find(x => !x.Active);
            if (d == null)
            {
                d = new Drop();
                d.Pool = NewSprite("pool", _catalog.Get("fx/disc"), Order - 1);
                d.Beam = NewSprite("beam", _catalog.Get("fx/beam"), Order);
                d.Core = NewSprite("core", _catalog.Get("fx/beam"), Order);
                d.Plate = NewSprite("plate", _catalog.Get("ui/dot"), Order + 1);
                d.Plate.gameObject.layer = FxView.TextLayer; // 12-01: the name's backing hides with the name (F2 left empty dark boxes)
                d.Halo = NewSprite("halo", UiKit.Rays(null, 64, 10), Order);
                d.Icon = NewSprite("drop", null, Order + 1);
                var go = new GameObject("drop name") { layer = FxView.TextLayer }; // world text: hidden under a modal card
                go.transform.SetParent(_root, false);
                d.Name = go.AddComponent<TextMesh>();
                d.Name.font = _font;
                d.Name.fontSize = 48;
                d.Name.characterSize = 0.045f;
                d.Name.anchor = TextAnchor.LowerCenter;
                d.NameMr = go.GetComponent<MeshRenderer>();
                d.NameMr.sharedMaterial = _font.material;
                d.NameMr.sortingOrder = Order + 2;
                _pool.Add(d);
            }
            float a = (float)(_jitter.NextDouble() * Mathf.PI * 2.0), r = 0.4f + (float)_jitter.NextDouble() * 0.6f;
            d.From = at;
            d.Land = at + new Vec2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            d.T = 0f;
            d.Rarity = item.Rarity;
            d.Jackpot = ItemStyle.IsJackpot(item);
            d.Lie = LieFor(item.Rarity, d.Jackpot);
            d.Spins = item.Rarity >= Rarity.Legendary;
            d.SpinDelay = 0f;
            if (d.Spins)
            {
                // A boss's shower: each legendary of this frame waits for the one before it.
                _spinBatch = Time.frameCount == _spawnFrame ? _spinBatch + 1 : 0;
                _spawnFrame = Time.frameCount;
                d.SpinDelay = _spinBatch * SpinStagger;
                d.Lie += d.SpinDelay;
            }
            d.Halo.enabled = d.Spins;
            d.Active = true;
            d.IconKey = ItemStyle.Icon(item);
            d.Icon.sprite = d.Flat = _catalog.Get(d.IconKey);
            d.Icon.enabled = d.Beam.enabled = d.Pool.enabled = true;
            d.Core.enabled = d.Jackpot;
            int stars = item.GreaterCount;
            // 11-25: the socket count at the end, grey (D2R's "[2]"; docs/design/1125_sockets_runes.md §2)
            d.Name.text = item.Rarity >= Rarity.Rare ? $"{(stars > 0 ? new string('★', stars) + " " : "")}{Loc.T(item.Name)}{(item.Sockets > 0 ? $" <color=#8A8178>[{item.Sockets}]</color>" : "")}" : "";
            d.Name.color = ItemStyle.Color(item.Rarity);
            d.NameMr.enabled = d.Plate.enabled = item.Rarity >= Rarity.Rare;
            d.NameMr.ResetBounds(); // the band is sized from these bounds
        }

        /// <summary>A name's world box with its dark band (the name stands on its foot: TextAnchor.LowerCenter).</summary>
        Bounds BandBox(Vector3 namePos, Vector3 size) =>
            new Bounds(_root.TransformPoint(namePos + new Vector3(0f, size.y / 2f, 0f)), new Vector3(size.x + 0.16f, size.y + 0.06f, 1f));

        /// <summary>Swing period: one rock left, right and back.</summary>
        public const float SwingPeriod = 2.4f;

        /// <summary>
        /// The icon's swing frame <paramref name="t"/> seconds into the rock (docs/design/1124_sprite_stacking_plan.md): the
        /// icon baked by tools/sprite_stack/bake.py as a 4 px plate at our iso angle, one frame per 5° from −30° to +30°
        /// ("vfx/relic_&lt;icon&gt;/whole"). Null when the icon was not baked.
        /// </summary>
        public static Sprite SwingFrame(SpriteCatalog catalog, string iconKey, float t)
        {
            if (string.IsNullOrEmpty(iconKey) || !iconKey.StartsWith("icon/", System.StringComparison.Ordinal)) return null;
            if (!catalog.TryGetClip("vfx/relic_" + iconKey.Substring(5) + "/whole", out var frames, out _, out _) || frames.Length == 0) return null;
            float angle = 30f * Mathf.Sin(t * Mathf.PI * 2f / SwingPeriod);
            int i = Mathf.Clamp(Mathf.RoundToInt((angle + 30f) / 60f * (frames.Length - 1)), 0, frames.Length - 1);
            return frames[i];
        }

        /// <summary>The leap of a spinning find, <paramref name="t"/> seconds into its spin: up and down over the spin, then a small bounce.</summary>
        static float Hop(float t)
        {
            if (t < 0f) return 0f;
            if (t < SpinTime) return HopHeight * Mathf.Sin(Mathf.PI * t / SpinTime);
            const float Bounce = 0.3f;
            return t < SpinTime + Bounce ? 0.08f * Mathf.Sin(Mathf.PI * (t - SpinTime) / Bounce) : 0f;
        }

        SpriteRenderer NewSprite(string name, Sprite s, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(_root, false);
            sr.sharedMaterial = _material;
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        public void Clear()
        {
            foreach (var d in _pool) Hide(d);
        }

        static void Hide(Drop d)
        {
            d.Active = false;
            d.Icon.enabled = d.Beam.enabled = d.Core.enabled = d.Pool.enabled = d.Plate.enabled = d.Halo.enabled = false;
            d.Icon.transform.localScale = Vector3.one;
            d.NameMr.enabled = false;
        }

        public void Render(float dt, Vec2 heroPos)
        {
            var heroWorld = IsoProjection.ToWorld(heroPos) + new Vector3(0f, 0.45f, 0f);
            _placed.Clear();
            NameBounds.Clear();
            foreach (var d in _pool)
            {
                if (!d.Active) continue;
                d.T += dt;
                var col = ItemStyle.Color(d.Rarity);
                bool big = d.Jackpot;
                Vector3 p;
                float iconAlpha = 1f;
                if (d.T < Arc)
                {
                    float k = d.T / Arc;
                    var g = new Vec2(d.From.X + (d.Land.X - d.From.X) * k, d.From.Y + (d.Land.Y - d.From.Y) * k);
                    p = IsoProjection.ToWorld(g) + new Vector3(0f, Mathf.Sin(k * Mathf.PI) * 0.45f, 0f);
                }
                else if (d.T < Arc + d.Lie)
                {
                    p = IsoProjection.ToWorld(d.Land) + new Vector3(0f, 0.04f * Mathf.Sin(d.T * 4f) + (d.Spins ? Hop(d.T - Arc - d.SpinDelay) : 0f), 0f);
                }
                else if (d.T < Arc + d.Lie + Fly)
                {
                    float k = (d.T - Arc - d.Lie) / Fly;
                    p = Vector3.Lerp(IsoProjection.ToWorld(d.Land), heroWorld, k * k);
                    iconAlpha = 1f - k;
                }
                else { Hide(d); continue; }

                const float px = 1f / 64f;
                p = new Vector3(Mathf.Round(p.x / px) * px, Mathf.Round(p.y / px) * px, 0f);
                d.Icon.transform.localPosition = p;
                // A jackpot lying on the floor rocks as a plate with thickness (sprite stacking, SS-3); flat in the air.
                bool lies = d.T >= Arc && d.T < Arc + d.Lie;
                float spinT = d.T - Arc - d.SpinDelay; // seconds into its spin (negative: still waiting its turn)
                if (d.Spins && lies && spinT >= 0f && spinT < SpinTime)
                {
                    float k = spinT / SpinTime;
                    float face = Mathf.Cos(Turns * 360f * (1f - (1f - k) * (1f - k) * (1f - k)) * Mathf.Deg2Rad);
                    float grow = 1f + 0.7f * Mathf.Sin(Mathf.PI * k);
                    d.Icon.sprite = SwingFrame(_catalog, d.IconKey, 0f) ?? d.Flat; // the rock's middle frame: the size it settles at
                    d.Icon.transform.localScale = new Vector3(face * grow, grow, 1f);
                    float lit = face < 0f ? 0.55f : 1f; // its back turned to us reads darker
                    d.Icon.color = new Color(lit, lit, lit, iconAlpha);
                }
                else
                {
                    // Afterwards it rocks from the middle, as a jackpot always did.
                    float rock = d.Spins ? Mathf.Max(0f, spinT - SpinTime) : d.T - Arc;
                    d.Icon.sprite = (lies && d.Jackpot ? SwingFrame(_catalog, d.IconKey, rock) : null) ?? d.Flat;
                    d.Icon.transform.localScale = Vector3.one;
                    d.Icon.color = new Color(1f, 1f, 1f, iconAlpha);
                }

                float lying = d.T < Arc ? d.T / Arc : d.T < Arc + d.Lie ? 1f : 1f - (d.T - Arc - d.Lie) / Fly;
                // P2-19: a unique's shaft stands clearly taller, wider and brighter than a legendary's. 11-25: a relic's (violet)
                // is a unique's width with a double white core, a mythic's (crimson) the widest, beating twice as fast.
                bool mythic = d.Rarity == Rarity.Mythic, relic = d.Rarity == Rarity.Relic;
                bool unique = d.Rarity >= Rarity.Unique;
                float breath = mythic ? 0.75f : 1.5f;
                float pulse = big ? 0.7f + 0.3f * Mathf.Sin(d.T * Mathf.PI * 2f / breath) : 1f; // a slow 1.5 s breath (신화 0.75 s)
                d.Beam.transform.localPosition = IsoProjection.ToWorld(d.Land);
                // A legendary's shaft reaches for the top of the screen, a unique's through it; a rare's is shorter; the rest barely rise.
                float bw = mythic ? 4.4f : relic ? 3.4f : unique ? 3.2f : big ? 2.4f : 1f;
                d.Beam.transform.localScale = new Vector3(bw, (unique ? 10.5f : big ? 6.5f : d.Rarity >= Rarity.Rare ? 2.2f : 1.1f) * lying, 1f);
                // The rarity is told a beat after landing: the shaft lands white and takes its colour 0.2 s later.
                float tell = Mathf.Clamp01((d.T - Arc - 0.2f) / 0.12f);
                var shown = Color.Lerp(new Color(1f, 0.97f, 0.9f), col, tell);
                var bc = shown; bc.a = (d.Rarity == Rarity.Common ? 0.25f : unique ? 0.85f : 0.6f) * lying * pulse;
                d.Beam.color = bc;
                if (d.Core.enabled)
                {
                    d.Core.transform.localPosition = d.Beam.transform.localPosition;
                    d.Core.transform.localScale = new Vector3(mythic ? 1.2f : relic ? 1.0f : unique ? 0.8f : 0.5f, (unique ? 11f : 7f) * lying, 1f);
                    d.Core.color = new Color(1f, 1f, 1f, (unique ? 0.85f : 0.55f) * lying * tell * pulse);
                }
                // A soft pool of the rarity's colour on the floor (flat 2:1), bigger and brighter for jackpots.
                d.Pool.transform.localPosition = IsoProjection.ToWorld(d.Land);
                d.Pool.transform.localScale = new Vector3(mythic ? 2.8f : unique ? 2.2f : big ? 1.6f : 1f, mythic ? 1.4f : unique ? 1.1f : big ? 0.8f : 0.5f, 1f);
                var pc = shown; pc.a = (d.Rarity == Rarity.Common ? 0.12f : big ? 0.5f : 0.3f) * lying;
                d.Pool.color = pc;
                if (d.Halo.enabled)
                {
                    // The rays turn behind the item: wide and bright through the spin, a quiet glow while it lies after.
                    float k = Mathf.Clamp01(spinT / SpinTime);
                    float during = spinT >= 0f && spinT < SpinTime ? Mathf.Sin(Mathf.PI * k) : 0f;
                    float s = 1.4f + 1.4f * during;
                    d.Halo.transform.localPosition = p;
                    d.Halo.transform.localScale = new Vector3(s, s, 1f);
                    d.Halo.transform.localRotation = Quaternion.Euler(0f, 0f, -d.T * (40f + 160f * during));
                    var hc = shown; hc.a = (spinT < 0f ? 0f : 0.25f + 0.6f * during) * iconAlpha * tell;
                    d.Halo.color = hc;
                }

                var namePos = IsoProjection.ToWorld(d.Land) + new Vector3(0f, (big ? 1.4f : 1f) * Mathf.Max(0.3f, lying), 0f);
                if (d.NameMr.enabled)
                {
                    // 재기획 §6.3: names that would overlap stack upward, 2 px apart.
                    var size = d.NameMr.bounds.size;
                    bool moved = true;
                    for (int guard = 0; moved && guard < 8; guard++)
                    {
                        moved = false;
                        foreach (var r in _placed)
                            if (Mathf.Abs(r.x - namePos.x) < (r.z + size.x) / 2f && Mathf.Abs(r.y - namePos.y) < size.y + 2f / 64f)
                            { namePos.y = r.y + size.y + 2f / 64f; moved = true; }
                    }
                    _placed.Add(new Vector3(namePos.x, namePos.y, size.x));
                    NameBounds.Add(BandBox(namePos, size));
                }
                d.Name.transform.localPosition = namePos;
                var nc = col; nc.a = lying * tell;
                d.Name.color = nc;
                if (d.Plate.enabled)
                {
                    // A dark band under the name, a pixel wider each side (ui/dot is 2 px at PPU 64).
                    var b = d.NameMr.bounds;
                    d.Plate.transform.localPosition = new Vector3(d.Name.transform.localPosition.x, d.Name.transform.localPosition.y + b.size.y / 2f, 0f);
                    d.Plate.transform.localScale = new Vector3((b.size.x + 0.16f) / 0.03125f, (b.size.y + 0.06f) / 0.03125f, 1f);
                    d.Plate.color = new Color(0.02f, 0.015f, 0.025f, 0.9f * lying * tell); // 11-26 critique 12: 0.7 let a white beam wash the name out
                }
            }
        }
    }
}
