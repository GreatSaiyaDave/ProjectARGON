// Lives in Presentation/Resources/WRLDZ/Shaders/ (the project's runtime-loaded shaders): a Resources shader ships in a player
// build with its multi_compile variants, so Shader.Find needs no Always Included entry (memory: unity-shader-stripping).
// Q1 "the sprawling universe" (owner 2026-11-01: "black styled space with stars ... a sprawling active universe in
// the background, the stars moving"). The deep-space ground under the main menu: near-black with a slow nebula and a
// galaxy band, posterized into hard cel steps (the menu's anime cel look; no soft airbrush). One full-stage quad
// (CosmosNebula, CosmosSky.cs); uv = stage uv (y up). Time: the global _WrldzCosmosT = MenuV6Clock.Now (frozen in
// captures), so a still is a pure function of the menu clock. Colours are sRGB constants converted once to linear
// (the project is Linear); output is premultiplied and opaque, scaled by the vertex alpha (the entrance's fades).
Shader "WRLDZ/UI/CosmosSky"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Aspect ("Stage aspect (W / H)", Float) = 1.7777778
        _Speed ("Drift speed", Float) = 1

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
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
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5   // Q7c: integer maths (H21)
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            float _Aspect, _Speed;
            float _WrldzCosmosT;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color;
                return o;
            }

            float3 ToLin(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 1e-5), 2.4), c / 12.92, step(c, 0.04045)); }
            // Q7c: the lattice point's value from an exact integer hash (pcg2d, Jarzynski & Olano 2020). The float hash it
            // replaces (frac of products near 1e5) gave one shared corner two values on Vulkan, where the compiler re-orders
            // the float maths, so the noise broke into straight-edged slabs along its cells; integer maths is the same on
            // every API. p is always a lattice point (floor(p), + 0 / 1).
            // Q7e: the seed picks which clouds the window shows. Of 6,000 seeds measured over the landscape and portrait windows
            // (0-180 s of drift), this one puts its clouds where the float hash had them, with the same weight: the brightest
            // cloud upper left, ~18 % of the sky on the lighter steps, mostly violet (the look approved through Q6; the
            // unseeded hash drew ~30-35 % there, bluer).
            float H21(float2 p)
            {
                uint2 v = (uint2)(int2)p + uint2(78429u, 223450u);
                v = v * 1664525u + 1013904223u;
                v.x += v.y * 1664525u; v.y += v.x * 1664525u;
                v ^= v >> 16u;
                v.x += v.y * 1664525u; v.y += v.x * 1664525u;
                v ^= v >> 16u;
                return (float)(v.x ^ v.y) * (1.0 / 4294967296.0);
            }
            float VN(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float a = H21(i), b = H21(i + float2(1, 0)), c = H21(i + float2(0, 1)), d = H21(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }
            float Fbm(float2 p)
            {
                float s = 0, a = 0.5;
                [unroll] for (int k = 0; k < 5; k++) { s += a * VN(p); p = p * 2.03 + float2(17.1, 9.7); a *= 0.5; }
                return s;
            }
            // hard cel steps with a 1-px anti-aliased riser
            float Cel(float x, float n)
            {
                float lv = x * n;
                float w = max(fwidth(lv), 1e-4);
                return (floor(lv) + saturate((frac(lv) - 1.0) / w + 1.0)) / n;
            }

            half4 frag(v2f i) : SV_Target
            {
                float t = _WrldzCosmosT * _Speed;
                float2 c = float2((i.uv.x - 0.5) * _Aspect, i.uv.y - 0.5);
                float2 p = c * 2.6;
                float2 drift = float2(t * 0.010, -t * 0.004);
                float2 q = float2(Fbm(p + drift), Fbm(p + float2(5.2, 1.3) - drift * 0.7));
                float n = Fbm(p + 2.4 * q + float2(1.7, 9.2) + drift * 0.5);
                // the galaxy band: a diagonal river rising left to right, its edge wandering with the warp
                float across = dot(c, float2(0.47, 0.88)) + 0.18 * (q.x - 0.5) - 0.06;
                float band = exp(-across * across * 7.0);
                float dens = saturate((n - 0.30) * 2.3) * (0.30 + 0.70 * band);
                float cel = Cel(dens, 4.0);

                float3 base = float3(0.010, 0.012, 0.035);
                float3 c1 = float3(0.075, 0.035, 0.150);   // violet
                float3 c2 = float3(0.090, 0.110, 0.300);   // indigo
                float3 c3 = float3(0.210, 0.150, 0.420);   // lilac crest
                float3 ct = float3(0.060, 0.250, 0.320);   // teal veins
                float3 cm = float3(0.260, 0.060, 0.230);   // magenta rims
                float3 neb = lerp(c1, c2, saturate(cel * 1.7));
                neb = lerp(neb, c3, saturate(cel * 2.4 - 1.2));
                neb = lerp(neb, ct, saturate(q.y * 1.6 - 0.75) * saturate(cel * 2.0));
                neb = lerp(neb, cm, saturate(q.x * 1.7 - 0.95) * saturate(cel * 2.0));
                float3 col = lerp(base, neb, saturate(cel * 1.5));
                // dust lanes along the band, and its faint core
                float lane = saturate((Fbm(p * 2.7 + q * 1.3 + 3.1) - 0.56) * 5.0);
                col *= 1.0 - 0.5 * band * Cel(lane, 3.0);
                col += float3(0.050, 0.040, 0.080) * Cel(band * band * saturate(n * 1.4), 3.0);

                half4 o = half4(ToLin(col), 1.0) * i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                o *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return o;
            }
        ENDCG
        }
    }
}
