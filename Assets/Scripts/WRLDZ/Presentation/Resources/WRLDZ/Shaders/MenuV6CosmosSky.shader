// Lives in Presentation/Resources/WRLDZ/Shaders/ (the project's runtime-loaded shaders): a Resources shader ships in a player
// build with its multi_compile variants, so Shader.Find needs no Always Included entry (memory: unity-shader-stripping).
// Q1 "the sprawling universe" (owner 2026-11-01: "black styled space with stars ... a sprawling active universe in
// the background, the stars moving"). The deep-space ground under the main menu. One full-stage quad (CosmosNebula,
// CosmosSky.cs); uv = stage uv (y up). Time: the global _WrldzCosmosT = MenuV6Clock.Now (frozen in captures), so a still
// is a pure function of the menu clock. Output is linear (the project is Linear), premultiplied and opaque, scaled by
// the vertex alpha (the entrance's fades).
// Q9k (owner 2026-11-11: "add a more realistic depth and quality to the space background"): the 4-step cel nebula
// becomes soft, volumetric deep space in the approved Q7e mood (dark, mostly violet, brightest cloud upper left):
//   - the galaxy band along the window's diagonal, its unresolved starlight brightest toward the upper left;
//   - a far haze: billowy emission clouds lit by a slow light field, drifting slowest (0.45 x the far stars);
//   - nearer streamers, finer and stretched along the band, drifting faster (0.75 x): parallax inside the quad;
//   - dark dust lanes in front of both (0.9 x), reddening what they let through (magenta rims), the same lanes the
//     stars dim behind (MenuV6CosmosDust.hlsl, CosmosDustOcclusion);
//   - a few soft bright cores where the light field peaks; colour by density and depth (indigo far, lilac crests,
//     faint teal veins); an IGN dither against 8-bit banding.
// Everything drifts left and a little down, with the stars. 42 integer hashes per pixel (Q7e: 80; about the same ALU);
// octaves finer than ~4 px fade out (small windows such as the map dock's band do not shimmer).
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
            #pragma target 3.5   // Q7c: integer maths (the lattice hash)
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "MenuV6CosmosDust.hlsl"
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

            half4 frag(v2f i) : SV_Target
            {
                // the Q7e palette (sRGB in the comments), in linear
                float3 cBase = float3(0.00077, 0.00093, 0.00271);     // (.010, .012, .035) near-black
                float3 cViolet = float3(0.00657, 0.00271, 0.01961);   // (.075, .035, .150)
                float3 cIndigo = float3(0.00854, 0.01165, 0.07324);   // (.090, .110, .300)
                float3 cLilac = float3(0.03631, 0.01961, 0.14732);    // (.210, .150, .420) crests
                float3 cTeal = float3(0.00490, 0.05088, 0.08354);     // (.060, .250, .320) veins
                float3 cMagenta = float3(0.05497, 0.00490, 0.04323);  // (.260, .060, .230) rims

                float tn = _WrldzCosmosT * _Speed;
                float aspect = max(_Aspect, 1e-3);
                float m = min(aspect, 1.0);
                float2 c = CosmosStageC(i.uv, aspect);
                float2 dir, nrm;
                float hd;
                CosmosBandFrame(aspect, dir, nrm, hd);
                float al = dot(c, dir) / hd;
                float ac = CosmosBandAcross(c, nrm);
                // half the pixels per stage unit (fades the octaves finer than ~4 px)
                float lod = 0.5 * m / max(fwidth(i.uv.y), 1e-7);

                // the galaxy band (the sky's layout, still): its glow leans to the upper left, where a broad bright
                // cloud sits a little below the centre line
                float band = exp(-ac * ac * 5.0);
                float lean = saturate(0.5 - al * 0.6);
                float hx = -0.28 * aspect / m;
                float2 hdl = c - float2(hx, (0.06 - nrm.x * hx) / nrm.y - 0.05);
                float hero = exp(-dot(hdl, hdl) * 6.0);
                float env = band * (0.55 + 0.45 * lean) + 0.35 * hero;

                // far haze: billowy, 5 octaves (the warp bends the coarse two), drifting slowest
                float2 p = (c + COSMOS_DRIFT * (COSMOS_V_FAR * 0.45 * tn)) * 2.3 + float2(3.3, 1.2);
                float2 w1 = CosmosSimplex2(p * 0.5 + float2(3.1, 7.7 + tn * 0.0015));   // the warp, and the light field (y)
                float2 wp = w1 * 0.3;
                float2 ha0 = CosmosSimplex2(p + wp);
                p = CosmosOct(p, 2.07, float2(17.1, 9.7));
                wp = CosmosOct(wp, 2.07, float2(0.0, 0.0));
                float2 ha1 = CosmosSimplex2(p + wp);
                p = CosmosOct(p, 2.07, float2(17.1, 9.7));
                float ha2 = CosmosSimplex2(p).x;
                p = CosmosOct(p, 2.07, float2(17.1, 9.7));
                float ha3 = CosmosSimplex2(p).x;
                p = CosmosOct(p, 2.07, float2(17.1, 9.7));
                float ha4 = CosmosSimplex2(p).x;
                float hn = 0.5 * ha0.x + 0.275 * ha1.x + 0.15125 * ha2 * CosmosFade(lod, 9.86)
                         + 0.0831875 * ha3 * CosmosFade(lod, 20.4) + 0.0457531 * ha4 * CosmosFade(lod, 42.2);
                float hue = 0.7 * ha0.y + 0.3 * ha1.y;
                float il = saturate((w1.y - 0.3) * 1.6);
                float illum = il * il;
                float cover = smoothstep(-0.2, 0.38, hn + 0.45 * (env - 0.35));
                float soft = saturate(hn * 1.4 + 0.45);
                float dens = cover * cover * (0.45 + 0.55 * soft);
                float haze = dens * (0.25 + 0.75 * env + illum);

                // nearer streamers: finer, stretched along the band, soft (no flat body, no outline), drifting faster
                float2 f = c + COSMOS_DRIFT * (COSMOS_V_FAR * 0.75 * tn);
                float2 r = float2(dot(f, dir) * 2.4 + 31.9, dot(f, nrm) * 3.9 + 4.4);
                float sb0 = CosmosSimplex2(r).x;
                r = CosmosOct(r, 2.11, float2(5.3, 1.7));
                float2 sb1 = CosmosSimplex2(r);
                float vn = 0.55 * sb0 + 0.3 * sb1.x * CosmosFade(lod, 8.23);
                float ws = saturate(vn * 1.8 + 0.35 * (env - 0.4) - 0.1);
                float fil = ws * ws * (0.5 + 0.5 * ws) * (0.25 + 0.75 * env + illum);
                float tealSel = smoothstep(0.2, 0.7, sb1.y * 0.5 + 0.5 * illum);

                // the dust lanes in front of both, reddening what they let through (blue is absorbed most)
                float grain;
                float tau = CosmosDustTau(c, aspect, tn, lod, grain);
                float3 trans = exp(-tau * float3(0.78, 1.0, 1.06));

                // colour by density and depth: indigo-violet haze with lilac crests, lilac / teal streamers, the band's
                // unresolved starlight (mottled by the dust field's grain)
                float ht = saturate(hue * 1.7 + 0.85);
                float3 hazeCol = lerp(cViolet, cIndigo, ht * ht);
                hazeCol = lerp(hazeCol, cLilac, smoothstep(0.35, 1.1, haze) * 0.55);
                float3 filCol = lerp(cLilac * 0.8, cTeal, tealSel * 0.45);
                float3 glowCol = cViolet * 0.3 + cIndigo * 0.35 + cLilac * 0.12;
                float3 em = haze * 0.56 * hazeCol + fil * 0.5 * filCol + env * env * (1.0 + 0.15 * grain) * 0.38 * glowCol;
                em *= trans;

                // a few soft bright cores where the light field peaks (never flat-topped), partly behind the dust
                float kn = max(w1.y - 0.5, 0.0) * 2.0;
                float core = kn * kn * kn * (0.35 + 0.65 * soft) * (0.3 + 0.7 * saturate(env * 1.5)) * 2.6;
                em += (cLilac + cMagenta * 0.3) * core * (0.35 + 0.65 * trans);

                float3 col = cBase + em;
                // IGN dither of +-half an 8-bit sRGB step (the step's size in linear is ~1.9 sqrt(v), 1/12.92 at the toe)
                float ign = frac(52.9829189 * frac(dot(i.vertex.xy, float2(0.06711056, 0.00583715))));
                col += (ign - 0.5) * max(1.9 * sqrt(col), 0.0774) * (1.0 / 255.0);
                col = max(col, 0.0);

                half4 o = half4(col, 1.0) * i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                o *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return o;
            }
        ENDCG
        }
    }
}
