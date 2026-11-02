// Lives in Presentation/Resources/WRLDZ/Shaders/ (the project's runtime-loaded shaders): a Resources shader ships in a player
// build with its multi_compile variants, so Shader.Find needs no Always Included entry (memory: unity-shader-stripping).
// Q2 (owner 2026-11-01: the backpack inventory): the props of the 3D bag (BagStage.cs) drawn by the bag's own camera into
// its RenderTexture: the owner's Meshy backpack with its own base colour, as it is (no repaint), the cardboard sleeve
// boxes, the deck boxes, the binder. Two tones with one hard terminator (the menu's cel look) over the albedo, a hard rim,
// and an inverted-hull ink outline along TEXCOORD1 (smooth normals). The vertex colour's alpha marks the bag's lining
// (0 = the dark cavity / the flap's underside, drawn _Lining). Per-renderer (MaterialPropertyBlock): _Color (tint),
// _Hover 0..1 (lift light), _Fade 0..1 (the dive into the bag: everything goes to black). URP: UniversalForward + the ink
// as SRPDefaultUnlit. Colours are sRGB constants converted to linear (the project is Linear); the texture is sRGB-imported.
Shader "WRLDZ/MenuPropLit"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Lining ("Lining (sRGB)", Vector) = (0.17, 0.105, 0.07, 1)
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
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float2 uv : TEXCOORD2; float lining : TEXCOORD3; float3 vc : TEXCOORD4; };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color, _Lining, _KeyDir;
            float _Hover, _Fade, _Shade;

            float3 ToLin(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 1e-5), 2.4), c / 12.92, step(c, 0.04045)); }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.lining = 1.0 - v.color.a;
                o.vc = ToLin(v.color.rgb);   // the props' own colours (sRGB vertex colours); white on the pack
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.n);
                float3 V = normalize(_WorldSpaceCameraPos - i.w);
                float3 L = normalize(_KeyDir.xyz);
                float ndl = dot(N, L);
                float aa = max(fwidth(ndl) * 0.75, 1e-4);
                float lit = smoothstep(-0.05 - aa, -0.05 + aa, ndl);
                float3 albedo = tex2D(_MainTex, i.uv).rgb * _Color.rgb * i.vc;     // linear (sRGB texture)
                float3 lining = ToLin(_Lining.rgb) * (0.6 + 0.4 * saturate(N.y));
                albedo = lerp(albedo, lining, saturate(i.lining));
                float3 col = albedo * lerp(_Shade, 1.0, lit);
                float rim = 1.0 - saturate(dot(N, V));
                float ra = max(fwidth(rim), 1e-4);
                float rimB = smoothstep(0.66 - ra, 0.66 + ra, rim) * (1.0 - saturate(i.lining));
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
                if (v.color.a < 0.5) o.pos = float4(0.0, 0.0, -2.0, 1.0);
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
