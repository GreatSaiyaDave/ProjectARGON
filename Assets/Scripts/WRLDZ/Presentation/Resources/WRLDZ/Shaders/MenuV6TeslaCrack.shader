// Q3 (owner, 2026-11-01): "Change the cracks to be more like Tesla coil shaped and there should not be stars in the
// cracks, the cracks should have only swirling blacks and greys inside." The main menu's cracks in the universe
// (TeslaCracks.cs builds the branches once; nothing is rebuilt per frame): forked discharge paths, each drawn as three
// ribbons in one mesh, in this order: a soft dark halo, a thin grey lip, then the opening itself, opaque, filled with
// slowly swirling black and grey (domain-warped noise in hard cel steps, so no star shows through).
// Vertex data: position = the path point (canvas units); uv0 = (side -1..1 across, ribbon 0 halo / 1 lip / 2 opening);
// uv1 = (the miter normal x, y in canvas orientation, the miter length, 0); uv2 = (half width px, arrival s, along px,
// branch seed). The opening grows along each branch from its arrival time and breathes; _Rect.z is the stage's scale in
// canvas units (the vertices arrive in canvas units), so widths are worked in stage px. Time: the global
// _WrldzCosmosT = MenuV6Clock.Now (frozen in captures, held in Battery Saver). Colours are sRGB constants converted to
// linear (the project is Linear); output is premultiplied.
Shader "WRLDZ/UI/TeslaCrack"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Rect ("Stage size px (W, H), stage scale in canvas units", Vector) = (1920, 1080, 1, 0)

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

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 c : TEXCOORD0;      // side, ribbon, half width px (all of this ribbon), alpha
                float2 sp : TEXCOORD1;     // stage px (the swirl's frame)
                float4 worldPosition : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 _Rect;
            float _WrldzCosmosT;
            float4 _ClipRect;

            float3 ToLin(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 1e-5), 2.4), c / 12.92, step(c, 0.04045)); }
            // Q7c: the lattice point's value from an exact integer hash (pcg2d, Jarzynski & Olano 2020). The float hash it
            // replaces (frac of products near 1e5) gave one shared corner two values on Vulkan, where the compiler re-orders
            // the float maths, so the noise broke into straight-edged slabs along its cells; integer maths is the same on
            // every API. p is always a lattice point (floor(p), + 0 / 1).
            float H21(float2 p)
            {
                uint2 v = (uint2)(int2)p;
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
                [unroll] for (int k = 0; k < 4; k++) { s += a * VN(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + float2(3.1, 7.7); a *= 0.5; }
                return s;
            }

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float T = _WrldzCosmosT;
                float K = _Rect.z > 0.0 ? _Rect.z : 1.0;
                float side = v.uv0.x, rib = v.uv0.y;
                float hw = v.uv2.x, arrive = v.uv2.y, along = v.uv2.z, seed = v.uv2.w;
                float grow = smoothstep(arrive, arrive + 0.22, T);
                float breathe = 1.0 + 0.10 * sin(T * 0.85 + seed * 6.2832 + along * 0.011);
                float open = hw * grow * breathe;
                float extra = rib < 0.5 ? 7.0 : (rib < 1.5 ? 1.4 : 0.0);
                float halfPx = open + extra * step(0.001, grow);
                float4 pos = v.vertex;
                pos.xy += v.uv1.xy * side * halfPx * v.uv1.z * K;
                o.worldPosition = pos;
                o.vertex = UnityObjectToClipPos(pos);
                o.c = float4(side, rib, halfPx, saturate((T - arrive) * 6.0) * v.color.a);
                o.sp = pos.xy / K;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float side = i.c.x, rib = i.c.y, halfPx = max(i.c.z, 1e-3), alpha = i.c.w;
                float edgePx = (1.0 - abs(side)) * halfPx;     // px to this ribbon's outer edge
                float aa = saturate(edgePx * 1.2);
                half4 o;
                if (rib < 0.5)
                {
                    // the halo: a soft dark shadow that lifts the crack off the stars
                    float a = 0.65 * pow(saturate(1.0 - abs(side)), 1.5) * alpha;
                    o = half4(0, 0, 0, a);
                }
                else if (rib < 1.5)
                {
                    // the lip: a thin cold grey edge
                    float a = 0.92 * aa * alpha;
                    o = half4(ToLin(float3(0.40, 0.41, 0.43)) * a, a);
                }
                else
                {
                    // the opening: swirling blacks and greys (no stars), darker under the lips
                    float T = _WrldzCosmosT;
                    float2 p = i.sp / 62.0;
                    float2 q = float2(Fbm(p + float2(0.0, T * 0.15)), Fbm(p + float2(5.2, 1.3) - T * 0.13));
                    float ang = 1.9 * (q.x - 0.5) + T * 0.10;
                    float2 pr = mul(float2x2(cos(ang), -sin(ang), sin(ang), cos(ang)), p);
                    float2 r = float2(Fbm(pr + 3.0 * q + float2(1.7, 9.2) + T * 0.20), Fbm(pr + 3.0 * q + float2(8.3, 2.8) - T * 0.17));
                    float f = Fbm(p + 3.2 * r);
                    float v = saturate(f * 1.35 + 0.30 * length(q - 0.5) - 0.30);
                    // hard cel steps (1-px risers): black, coal, smoke, ash, a pale grey crest
                    float lv = v * 4.0;
                    float w = max(fwidth(lv), 1e-4);
                    float st = (floor(lv) + saturate((frac(lv) - 1.0) / w + 1.0)) / 4.0;
                    float g = lerp(0.012, 0.40, pow(st, 1.6));   // Q3c: a near-black void, the grey swirls its highlights
                    float shade = lerp(1.0, 0.45, smoothstep(0.55, 1.0, abs(side)));
                    float3 col = ToLin(float3(g, g, g * 1.04) * shade);
                    float a = aa * alpha;
                    o = half4(col * a, a);
                }
                #ifdef UNITY_UI_CLIP_RECT
                o *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return o;
            }
        ENDCG
        }
    }
}
