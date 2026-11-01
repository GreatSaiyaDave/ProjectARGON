// Q3 (owner, 2026-11-01): "give the highlighted pieces a subtle gold aura and shine". The aura behind a highlighted
// puzzle piece (PuzzleRig.cs: one quad per slot, rebuilt only while some piece is lit, on its own nested canvas): a soft
// gold halo, slow turning rays and a few glints that wink in turn. uv0.xy = the quad corner (-1..1); uv1 = (intensity
// 0..1, seed, 0, 0). Time: the global _WrldzCosmosT (frozen in captures). Additive (premultiplied with alpha 0); colours
// are sRGB constants converted to linear.
Shader "WRLDZ/UI/PuzzleAura"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}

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
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float2 c : TEXCOORD0; float2 k : TEXCOORD1; float4 worldPosition : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            float _WrldzCosmosT;
            float4 _ClipRect;

            float3 ToLin(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 1e-5), 2.4), c / 12.92, step(c, 0.04045)); }

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.c = v.uv0.xy;
                o.k = v.uv1.xy;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float T = _WrldzCosmosT;
                float I = i.k.x;
                float seed = i.k.y * 6.2832;
                float r = length(i.c);
                float th = atan2(i.c.y, i.c.x);
                // the halo: a warm core falling off softly to the quad's edge
                float halo = exp(-r * r * 4.2) * (1.0 - smoothstep(0.82, 1.0, r));
                // slow rays: two sets turning against each other, thin and soft
                float ra = pow(abs(cos(th * 4.0 + T * 0.35 + seed)), 18.0);
                float rb = pow(abs(cos(th * 7.0 - T * 0.22 + seed * 1.7)), 30.0);
                float rays = (ra * 0.55 + rb * 0.35) * smoothstep(0.18, 0.40, r) * (1.0 - smoothstep(0.55, 0.98, r));
                // glints: four points on a ring, winking in turn
                float gl = 0.0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float a = seed + k * 1.5708 + T * 0.18;
                    float2 p = float2(cos(a), sin(a)) * (0.50 + 0.08 * sin(T * 0.7 + k));
                    float2 d = i.c - p;
                    float wink = pow(saturate(sin(T * 1.6 + k * 1.9 + seed)), 6.0);
                    float star = exp(-dot(d, d) * 900.0) + (exp(-abs(d.x) * 90.0 - abs(d.y) * 18.0) + exp(-abs(d.y) * 90.0 - abs(d.x) * 18.0)) * 0.35;
                    gl += star * wink;
                }
                float3 gold = ToLin(float3(1.00, 0.80, 0.38));
                float3 pale = ToLin(float3(1.00, 0.95, 0.78));
                float3 rgb = gold * (halo * 0.32 + rays * 0.22) + pale * gl * 0.75;
                half4 o = half4(rgb * I, 0);
                #ifdef UNITY_UI_CLIP_RECT
                o *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return o;
            }
        ENDCG
        }
    }
}
