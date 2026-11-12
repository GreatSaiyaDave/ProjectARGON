// Lives in Presentation/Resources/WRLDZ/Shaders/ (the project's runtime-loaded shaders): a Resources shader ships in a player
// build with its multi_compile variants, so Shader.Find needs no Always Included entry (memory: unity-shader-stripping).
// Q2 (owner 2026-11-01: the backpack inventory): the props of the 3D bag (BagStage.cs) drawn by the bag's own camera into
// its RenderTexture: the owner's Meshy backpack with its own base colour, as it is (no repaint), the cardboard sleeve
// boxes, the deck boxes, the binder. Two tones with one hard terminator (the menu's cel look) over the albedo, a hard rim,
// and an inverted-hull ink outline along TEXCOORD1 (smooth normals). The vertex colour's alpha marks the bag's lining
// (0 = the dark cavity / the flap's underside, drawn _Lining). Per-renderer (MaterialPropertyBlock): _Color (tint),
// _Hover 0..1 (lift light), _Fade 0..1 (the dive into the bag: everything goes to black). URP: UniversalForward + the ink
// as SRPDefaultUnlit. Colours are sRGB constants converted to linear (the project is Linear); the texture is sRGB-imported.
// Q9l (owner 2026-11-12: "Improve the UI of the backpack. It has visual glitches."): the vertex alpha now tells four
// kinds apart (BagModels.PackMesh.FlagColor): 1 a surface (rgb: its own sRGB colour, as before); 0 .. 0.3 the flat
// cavity lining (0 is the old lining, unchanged); 0.3 .. 0.6 the cloth's INSIDE face (a part's underside, the mouth's
// inner wall: the albedo soft, darker and mostly _InnerTone, one light level (_InnerLit), no rim, no ink) — Q5c drew those as one flat
// brown, the blobs over the open bag; 0.6 .. 0.95 a patch under an opened part (rgb x 2 = a LINEAR multiplier on its
// albedo, the tone matched to the cloth round it; drawn a little soft so the mirrored canvas shows no seams).
Shader "WRLDZ/MenuPropLit"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Lining ("Lining (sRGB)", Vector) = (0.17, 0.105, 0.07, 1)
        _InnerTone ("Inside face tone (sRGB) + its share (w)", Vector) = (0.27, 0.18, 0.12, 0.8)
        _InnerLit ("Inside face light (0 shadow .. 1 lit)", Range(0, 1)) = 0.45
        _Hover ("Hover", Range(0, 1)) = 0
        _Fade ("Fade to black", Range(0, 1)) = 0
        _Shade ("Shadow tone", Range(0, 1)) = 0.58
        _OutlinePx ("Outline px", Float) = 1.6
        _KeyDir ("Key light (toward the light, world)", Vector) = (-0.5, 0.75, -0.45, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Prop"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float2 uv : TEXCOORD2; float lining : TEXCOORD3; float3 vc : TEXCOORD4; float3 kind : TEXCOORD5; };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color, _Lining, _KeyDir, _InnerTone;
            float _Hover, _Fade, _Shade, _InnerLit;

            float3 ToLin(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 1e-5), 2.4), c / 12.92, step(c, 0.04045)); }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                float a = v.color.a;
                float inner = 1.0 - step(0.6, a);                    // under 0.6: a lining or an inside face (no rim, no ink)
                float tone = step(0.6, a) * (1.0 - step(0.95, a));    // 0.6 .. 0.95: a patch
                float inside = inner * step(0.3, a);                 // 0.3 .. 0.6: the cloth's inside face
                o.lining = saturate(1.0 - a / 0.3);                  // the flat lining's weight (alpha 0: as before)
                o.kind = float3(inner, inside, tone * 1.2 + inside * 3.0);   // z: the mip bias (a patch soft, an inside softer)
                // the props' own colours (sRGB vertex colours; white on the pack); a patch's rgb x 2 is a linear multiplier
                o.vc = tone > 0.5 ? v.color.rgb * 2.0 : ToLin(v.color.rgb);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                // an inside face keeps its surface's outer normals (the ink's hull needs them): it is lit from its own side
                float3 N = normalize(i.n) * (i.kind.y > 0.5 ? -1.0 : 1.0);
                float3 V = normalize(_WorldSpaceCameraPos - i.w);
                float3 L = normalize(_KeyDir.xyz);
                float ndl = dot(N, L);
                float aa = max(fwidth(ndl) * 0.75, 1e-4);
                float lit = smoothstep(-0.05 - aa, -0.05 + aa, ndl);
                // Q9l2: an inside face takes one light level (its bumpy cloth's cel terminator drew ragged two-tone blotches)
                lit = lerp(lit, _InnerLit, i.kind.y);
                float3 tex = tex2Dbias(_MainTex, float4(i.uv, 0.0, i.kind.z)).rgb;   // linear (sRGB texture)
                float lum = dot(tex, float3(0.2126, 0.7152, 0.0722));
                // the inside: duller and darker, mostly one even tone (the roll's painted spiral ends showed through as dark rags)
                float3 inTex = lerp(lerp(lum.xxx, tex, 0.55) * ToLin(float3(0.58, 0.53, 0.48)), ToLin(_InnerTone.rgb), _InnerTone.w);
                tex = lerp(tex, inTex, i.kind.y);
                float3 albedo = tex * _Color.rgb * i.vc;
                float3 lining = ToLin(_Lining.rgb) * (0.6 + 0.4 * saturate(normalize(i.n).y));
                albedo = lerp(albedo, lining, saturate(i.lining));
                float3 col = albedo * lerp(_Shade, 1.0, lit);
                float rim = 1.0 - saturate(dot(N, V));
                float ra = max(fwidth(rim), 1e-4);
                float rimB = smoothstep(0.66 - ra, 0.66 + ra, rim) * (1.0 - i.kind.x);
                col += ToLin(float3(1.0, 0.86, 0.55)) * rimB * (0.10 + 0.55 * _Hover);
                col += albedo * 0.35 * _Hover;
                col *= 1.0 - _Fade;
                return half4(col, 1);
            }
        ENDCG
        }

        Pass
        {
            Name "Ink"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual
            Offset 1, 1   // Q5c: where the ink's hull lies exactly on a surface (an open flap's underside seen from inside), the surface wins
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float3 smoothN : TEXCOORD1; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; };

            float _OutlinePx, _Fade;

            v2f vert(appdata v)
            {
                v2f o;
                float4 cp = UnityObjectToClipPos(v.vertex);
                float3 nW = UnityObjectToWorldNormal(v.smoothN);
                float3 nV = mul((float3x3)UNITY_MATRIX_V, nW);
                float2 nc = mul((float2x2)UNITY_MATRIX_P, nV.xy);
                float l = length(nc);
                nc = l > 1e-6 ? nc / l : float2(0, 0);
                cp.xy += nc * _OutlinePx * 2.0 / _ScreenParams.xy * cp.w;
                o.pos = cp;
                // Q5c: no ink on the lining (vertex alpha 0: the flaps' and the lid's undersides, the cavities). An underside
                // is its surface's own triangles reversed, so from outside it is a back face: this pass would draw it, nudged
                // out, as a dark shell over the canvas. Its vertices go behind the near plane (every API clips z < 0 here).
                if (v.color.a < 0.6) o.pos = float4(0.0, 0.0, -2.0, 1.0);   // Q9l: an inside face (0.3 .. 0.6) is lining too
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                return half4(float3(0.006, 0.004, 0.003) * (1.0 - _Fade), 1);   // alpha stays 1 (the texture is premultiplied)
            }
        ENDCG
        }
    }
}
