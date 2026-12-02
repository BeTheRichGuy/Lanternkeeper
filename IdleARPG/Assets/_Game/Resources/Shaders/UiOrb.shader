// 구슬 액체 (희승 12-02: "디아블로에 보면 마나통같은거 되게 영롱하게 안에서 빛나는데"; docs/research/1202_resource_orb.md):
// the life and class-resource orbs as glowing liquid in glass — three noise layers drifting apart (Diablo III's trick) plus
// slow spiral arms, a hot core low in the middle, dark edges, a wavy 1-texel meniscus, rising motes, a glass crescent.
// Pixel art: the UV snaps to the mask's texel grid, time steps 12 times a second, colour is five palette bands with a light
// ordered dither between them. The fill and the pulse are material values, so the canvas never rebuilds for them.
Shader "Lanternkeeper/UiOrb"
{
    Properties
    {
        [PerRendererData] _MainTex ("Mask", 2D) = "white" {}
        _Texels ("Mask size in texels (xy)", Vector) = (64, 64, 0, 0)
        _Fill ("Fill", Range(0, 1)) = 1
        _Pulse ("Pulse (full / alarm)", Range(0, 1)) = 0
        _C0 ("Abyss", Color) = (0.03, 0.01, 0.05, 1)
        _C1 ("Deep", Color) = (0.2, 0.05, 0.1, 1)
        _C2 ("Mid", Color) = (0.5, 0.1, 0.1, 1)
        _C3 ("Bright", Color) = (0.85, 0.1, 0.1, 1)
        _C4 ("Core", Color) = (1, 0.8, 0.7, 1)
        _CoreWhite ("Core whiteness (read by HudBar)", Range(0, 1)) = 0.65

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _Texels; // the mask's size, set by HudBar (a canvas renderer's texture may not fill _MainTex_TexelSize)
            float _Fill, _Pulse;
            fixed4 _C0, _C1, _C2, _C3, _C4;

            struct Attributes { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float H21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = p - i, u = f * f * (3.0 - 2.0 * f);
                float a = H21(i), b = H21(i + float2(1, 0)), c = H21(i + float2(0, 1)), d = H21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }
            // 4×4 ordered dither, 0..15/16, without an indexed array
            float Bayer4(float2 p)
            {
                float2 a = fmod(p, 2.0), b = fmod(floor(p / 2.0), 2.0);
                float l = a.x * 2.0 + a.y * 3.0 - 4.0 * a.x * a.y; // 2×2 Bayer: 0 2 / 3 1
                float h = b.x * 2.0 + b.y * 3.0 - 4.0 * b.x * b.y;
                return (l * 4.0 + h) / 16.0;
            }

            fixed4 Frag(Varyings i) : SV_Target
            {
                float2 size = _Texels.xy;
                float2 px = floor(i.uv * size);          // the texel this fragment is in
                float2 q = (px + 0.5) / size;            // snapped uv
                float mask = tex2D(_MainTex, q).a;
                float t = floor(_Time.y * 12.0) / 12.0;

                float2 c = (q - 0.5) * 2.0;
                c.x *= size.x / size.y;
                float r = length(c);
                float z = sqrt(saturate(1.0 - r * r));
                float2 s = c / (z + 0.55);               // bulge: the swirl wraps a sphere
                float ang = t * 0.35 + (1.0 - saturate(r)) * 1.2;
                float ca = cos(ang), sa = sin(ang);
                float2 rs = float2(s.x * ca - s.y * sa, s.x * sa + s.y * ca);
                float n1 = VNoise(s * 2.6 + float2(t * 0.20, -t * 0.55));
                float n2 = VNoise(s * 3.7 + float2(-t * 0.35 + 5.1, -t * 0.30 + 1.7));
                float n3 = VNoise(rs * 2.0 + float2(9.7, 3.3));
                float arm = 0.5 + 0.5 * sin(atan2(c.y, c.x) * 2.0 + r * 7.0 - t * 1.6 + n3 * 3.0);
                float n = n1 * n2 * n3 * 3.0 * 0.7 + arm * arm * 0.45;
                float core = saturate(1.0 - length(c - float2(0.0, -0.12)) / 0.8); // low, but clear of the cup's skull
                float rr = min(r, 1.2);
                float v = 0.22 + 0.55 * n + 0.65 * core * core * core - 0.6 * rr * rr * rr;
                v += 0.28 * _Pulse * (0.5 + 0.5 * sin(t * 6.0));

                // motes drifting up, one per 7×9 cell at most
                float2 cell = float2(7.0, 9.0);
                float2 mp = float2(px.x, px.y - floor(t * 9.0));
                float2 ci = floor(mp / cell);
                float2 at = floor(float2(H21(ci + float2(0.0, 1.3)), H21(ci + float2(2.2, 0.0))) * cell);
                float2 off = mp - ci * cell - at;
                if (H21(ci + float2(3.1, 7.7)) < 0.45 && abs(off.x) < 0.5 && abs(off.y) < 0.5) v += 0.45;

                // the surface: two waves, still when empty or full; a bright 1-texel line on it
                float amp = saturate(_Fill * 25.0) * saturate((1.0 - _Fill) * 25.0);
                float wave = amp * (0.03 * sin(q.x * 11.0 + t * 2.3) + 0.018 * sin(q.x * 23.0 - t * 3.4));
                float d = _Fill + wave - q.y;
                float liquid = d > 0.0 ? 1.0 : 0.0;
                if (liquid > 0.0 && d < 1.01 / size.y && _Fill < 0.999) v = 0.98;

                float band = clamp(floor(v * 4.0 + (Bayer4(px) - 0.5) * 0.6 + 0.5), 0.0, 4.0);
                fixed3 rgb = band < 0.5 ? _C0.rgb : band < 1.5 ? _C1.rgb : band < 2.5 ? _C2.rgb : band < 3.5 ? _C3.rgb : _C4.rgb;
                float a = liquid;

                // the glass: a crescent upper left and a glint upper right, over liquid or empty glass
                float d1 = length(c - float2(-0.30, 0.38)), d2 = length(c - float2(-0.20, 0.28));
                bool arc = d1 < 0.36 && d2 > 0.36 && c.x < -0.05 && c.y > 0.05;
                bool glint = abs(c.x - 0.42) < 2.0 / size.x && abs(c.y - 0.52) < 2.0 / size.y;
                if (arc || glint)
                {
                    rgb = liquid > 0.0 ? rgb * 0.4 + 0.6 : fixed3(0.9, 0.9, 0.95);
                    a = liquid > 0.0 ? 1.0 : 0.3;
                }

                return fixed4(rgb, a * mask) * i.color;
            }
            ENDCG
        }
    }
}
