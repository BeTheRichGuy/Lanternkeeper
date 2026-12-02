using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-02 메인 화면 (docs/specs/2026-12-02-main-menu.md): square specks of light that drift, sway and fade — the title's
    /// falling star ash and lantern sparks, the campfire's embers. Each speck is one plain Image in its parent's units (top-left
    /// origin, y down), so inside a parent scaled by whole art pixels a speck is one art pixel.
    /// </summary>
    public sealed class Motes
    {
        struct Mote { public Image Img; public Vector2 P, V; public float T, Life, Phase; public Color C; }

        readonly Mote[] _m;
        readonly System.Random _r;
        /// <summary>Where a speck is born (the parent's units).</summary>
        public Func<System.Random, Vector2> Spawn;
        public Vector2 Velocity, Jitter;
        public float LifeMin = 2f, LifeMax = 4f, Sway, Twinkle;
        public Color ColorA = Color.white, ColorB = Color.white;

        public Motes(Transform parent, int count, float size, int seed)
        {
            _r = new System.Random(seed);
            _m = new Mote[count];
            for (int i = 0; i < count; i++)
            {
                _m[i].Img = UiKit.Fill(parent, "mote", 0f, 0f, size, size, Color.clear);
                _m[i].T = _m[i].Life = 1f; // born on the first update unless prewarmed
            }
        }

        float R(float a, float b) => a + (float)_r.NextDouble() * (b - a);

        void Born(ref Mote m, bool spread)
        {
            m.P = Spawn != null ? Spawn(_r) : Vector2.zero;
            m.V = Velocity + new Vector2(R(-Jitter.x, Jitter.x), R(-Jitter.y, Jitter.y));
            m.Life = R(LifeMin, LifeMax);
            m.T = spread ? R(0f, m.Life) : 0f;
            m.P += m.V * m.T;
            m.Phase = R(0f, 6.283f);
            m.C = Color.Lerp(ColorA, ColorB, R(0f, 1f));
        }

        /// <summary>Every speck at a random point of its life, so the screen opens already full.</summary>
        public void Prewarm()
        {
            for (int i = 0; i < _m.Length; i++) Born(ref _m[i], true);
        }

        public void Update(float dt)
        {
            for (int i = 0; i < _m.Length; i++)
            {
                ref var m = ref _m[i];
                m.T += dt;
                if (m.T >= m.Life) Born(ref m, false);
                m.P += m.V * dt;
                float u = m.T / m.Life;
                float a = Mathf.Clamp01(u / 0.15f) * Mathf.Clamp01((1f - u) / 0.4f);
                if (Twinkle > 0f) a *= 1f - Twinkle + Twinkle * (0.5f + 0.5f * Mathf.Sin(m.T * 7f + m.Phase));
                float x = m.P.x + Sway * Mathf.Sin(m.T * 1.7f + m.Phase);
                m.Img.rectTransform.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(m.P.y)); // whole pixels
                var c = m.C;
                c.a *= a;
                m.Img.color = c;
            }
        }
    }
}
