// Q1: the owner's 3D-print Millennium Puzzle pieces as menu buttons (PuzzleRig.cs), drawn as cel gold: hard light
// bands (no smooth falloff), a hard specular band, a hard rim, and an inverted-hull ink outline pushed along the
// smooth normals (TEXCOORD1; the shading normals are creased at 40 degrees). Rendered only by the rig's own camera into
// its RenderTexture. Per-renderer (MaterialPropertyBlock): _Dim 0..1 = an inactive piece (darkened, a cool rim keeps
// its silhouette against the stars), _Hover 0..1 = the pointer is on it (rim + lift), _Glow 0..1 = the assembled
// puzzle's charge before the flash; Q3: _Shine 0..1 = a highlighted piece (the owner: "a subtle gold aura and shine"):
// a hard bright band sweeps across it every 2.4 s (on the menu clock _WrldzCosmosT), _Extent = its longest side in its
// own units. URP: the gold pass is UniversalForward and the outline SRPDefaultUnlit, so both
// draw. Colours are sRGB constants converted to linear in the shader (the project is Linear).
Shader "WRLDZ/MenuPuzzleGold"
{
    Properties
    {
        _Dim ("Dim", Range(0, 1)) = 0
        _Hover ("Hover", Range(0, 1)) = 0
        _Glow ("Glow", Range(0, 1)) = 0
        _Shine ("Shine", Range(0, 1)) = 0
        _Extent ("Extent (object units)", Float) = 1
        _OutlinePx ("Outline px", Float) = 2
        _KeyDir ("Key light (toward the light, world)", Vector) = (-0.45, 0.65, -0.62, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Gold"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; };

            float _Dim, _Hover, _Glow, _Shine, _Extent;
            float _WrldzCosmosT;
            float4 _KeyDir;

            float3 ToLin(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 1e-5), 2.4), c / 12.92, step(c, 0.04045)); }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.n);
                float3 V = normalize(_WorldSpaceCameraPos - i.w);
                float3 L = normalize(_KeyDir.xyz);
                float ndl = dot(N, L);
                float aa = max(fwidth(ndl) * 0.75, 1e-4);
                float bLit = smoothstep(0.30 - aa, 0.30 + aa, ndl);
                float bMid = smoothstep(-0.22 - aa, -0.22 + aa, ndl);

                float3 cShadow = float3(0.30, 0.18, 0.06);
                float3 cMid = float3(0.64, 0.43, 0.14);
                float3 cLit = float3(0.95, 0.76, 0.33);
                float3 col = lerp(lerp(cShadow, cMid, bMid), cLit, bLit);

                // the gold mirrors the universe: cool violet from below, warm starlight from above
                float3 R = reflect(-V, N);
                float3 env = lerp(float3(0.34, 0.24, 0.42), float3(1.00, 0.92, 0.72), saturate(R.y * 0.5 + 0.5));
                col *= lerp(float3(1, 1, 1), env, 0.28);

                float3 H = normalize(L + V);
                float sp = pow(saturate(dot(N, H)), 70.0);
                float sa = max(fwidth(sp), 1e-4);
                col = lerp(col, float3(1.00, 0.93, 0.74), smoothstep(0.62 - sa, 0.62 + sa, sp));   // Q3c: narrower, warmer

                float rim = 1.0 - saturate(dot(N, V));
                float ra = max(fwidth(rim), 1e-4);
                float rimB = smoothstep(0.64 - ra, 0.64 + ra, rim);
                col += float3(1.00, 0.84, 0.45) * rimB * (0.22 + 0.85 * _Hover);
                col += float3(1.00, 0.82, 0.40) * _Glow * (0.45 + 0.55 * rim);

                // Q3: the highlighted piece's shine: a hard pale band sweeping across it, and a faint warm lift
                float3 oc = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float sc = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                float across = dot(i.w - oc, normalize(float3(1.0, 0.7, 0.0))) / max(_Extent * sc, 1e-4);
                float ph = frac(_WrldzCosmosT / 2.4) * 2.4 - 1.2;
                float bw = max(fwidth(across), 1e-4);
                float band = 1.0 - smoothstep(0.02, 0.075 + bw, abs(across - ph));   // Q3c: feathered
                col = lerp(col, float3(1.00, 0.90, 0.62), band * _Shine * 0.5);
                col += float3(0.08, 0.055, 0.015) * _Shine;

                // darkened: the gold's own bands kept faintly, cooled toward the night, a cool rim on the silhouette
                float lum = dot(col, float3(0.30, 0.55, 0.15));
                float3 dimmed = lerp(float3(lum, lum, lum) * float3(0.55, 0.62, 0.95), col, 0.35) * 0.12 + float3(0.20, 0.28, 0.55) * rimB * 0.6;
                col = lerp(col, dimmed, _Dim);
                return half4(ToLin(col), 1);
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
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float3 smoothN : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; };

            float _Dim, _OutlinePx;

            float3 ToLin(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 1e-5), 2.4), c / 12.92, step(c, 0.04045)); }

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
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 ink = lerp(float3(0.11, 0.065, 0.02), float3(0.02, 0.025, 0.05), _Dim);
                return half4(ToLin(ink), 1);
            }
        ENDCG
        }
    }
}
