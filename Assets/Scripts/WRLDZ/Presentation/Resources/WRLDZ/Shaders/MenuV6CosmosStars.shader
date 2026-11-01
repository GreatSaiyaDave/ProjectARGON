// Q1: the stars of the main menu's universe, in one UI shader (CosmosSky.cs builds the quads once; nothing is
// rebuilt per frame: every motion is a function of the global _WrldzCosmosT = MenuV6Clock.Now, frozen in captures).
//   kind 0  background star: drifts (uv2.xy px/s) and wraps round the stage (_Rect), twinkles (uv1.z phase, uv1.w rate);
//           big ones carry the anime four-point glint (uv2.z).
//   kind 1  shooting star: one streak per period (uv1.w s), its start hashed per cycle (uv2.y seed), 1.1 s of flight.
//   kind 2  constellation star (the owner's ask: the stars light up according to the card's original artwork):
//           ignites at uv1.z with a flare, fades out by uv1.w; colour = the art under it.
//   kind 3  constellation line: drawn from its later star once both are lit (uv1.z / uv2.x), fades with the figure.
// Vertex data: uv0.xy = the quad corner (lines: x = along 0..1, y = across -1..1); uv1 / uv2 as above (the canvas
// passes TexCoord1/2: CosmosSky sets additionalShaderChannels). Colours arrive in the vertex colour already linear (a
// Linear-space canvas converts UI vertex colours before the shader; vertexColorAlwaysGammaSpace is off). Additive
// (premultiplied with alpha 0). The vertices arrive in canvas units: _Rect.z is the stage's scale in them (CosmosSky
// sends it), so the wrap, the drift and the sizes are worked in stage px and scaled back.
Shader "WRLDZ/UI/CosmosStars"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Rect ("Stage size px (W, H), stage scale in canvas units", Vector) = (1920, 1080, 1, 0)
        _Gain ("Gain", Float) = 1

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
                half4 color : COLOR;
                float2 c : TEXCOORD0;      // corner / (along, across)
                float4 k : TEXCOORD1;      // kind, intensity, spike or progress, length px
                float4 worldPosition : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 _Rect;
            float _Gain;
            float _WrldzCosmosT;
            float4 _ClipRect;

            float3 ToLin(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 1e-5), 2.4), c / 12.92, step(c, 0.04045)); }
            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float T = _WrldzCosmosT;
                float kind = v.uv1.x;
                float K = _Rect.z > 0.0 ? _Rect.z : 1.0;
                float4 pos = v.vertex;
                float2 cr = v.uv0.xy;
                float inten = 0, extra = 0, len = 0;
                if (kind < 0.5)
                {
                    float2 R = _Rect.xy;
                    float2 c = pos.xy / K + v.uv2.xy * T;
                    c = (frac((c + R * 0.5) / R) - 0.5) * R;
                    pos.xy = (c + cr * v.uv1.y * 0.5) * K;
                    inten = v.color.a * (0.62 + 0.38 * sin(T * v.uv1.w + v.uv1.z));
                    extra = v.uv2.z;
                }
                else if (kind < 1.5)
                {
                    float period = max(v.uv1.w, 1.0);
                    float tt = T + v.uv1.z;
                    float cyc = floor(tt / period);
                    float u = (tt - cyc * period) / 1.1;
                    float h1 = Hash(cyc * 12.9898 + v.uv2.y * 78.233);
                    float h2 = Hash(cyc * 39.3460 + v.uv2.y * 11.135);
                    float2 start = float2((h1 * 0.9 - 0.2) * _Rect.x, (0.48 - h2 * 0.30) * _Rect.y);
                    float2 dir = normalize(float2(-0.86, -0.50 + 0.25 * h2));
                    float2 head = start + dir * 1100.0 * saturate(u);
                    float2 nrm = float2(-dir.y, dir.x);
                    float L = v.uv1.y;
                    pos.xy = (head - dir * L * (0.5 - cr.x * 0.5) + nrm * cr.y * v.uv2.x) * K;
                    inten = step(u, 1.0) * smoothstep(0.0, 0.12, u) * (1.0 - smoothstep(0.65, 1.0, u)) * v.color.a;
                }
                else if (kind < 2.5)
                {
                    float ig = v.uv1.z, end = v.uv1.w;
                    float lit = smoothstep(ig, ig + 0.35, T) * (1.0 - smoothstep(end - 1.6, end, T));
                    float flare = step(ig, T) * exp(-max(T - ig, 0.0) * 4.5) * v.uv2.x;
                    pos.xy += cr * v.uv1.y * 0.5 * (1.0 + 0.9 * flare) * K;
                    inten = lit * (1.0 + flare) * v.color.a;
                    extra = 0.35 + 0.65 * flare;
                }
                else
                {
                    float igL = max(v.uv1.z, v.uv2.x), end = v.uv1.w;
                    extra = saturate((T - igL - 0.15) / 0.55);
                    inten = (1.0 - smoothstep(end - 1.6, end, T)) * v.color.a;
                    len = v.uv2.y;
                }
                o.worldPosition = pos;
                o.vertex = UnityObjectToClipPos(pos);
                o.c = cr;
                o.k = float4(kind, inten * _Gain, extra, len);
                o.color = half4(v.color.rgb, 1);   // already linear (the canvas converted it)
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float kind = i.k.x;
                float I = i.k.y;
                float2 c = i.c;
                float3 rgb;
                if (kind < 0.5 || (kind > 1.5 && kind < 2.5))
                {
                    float d2 = dot(c, c);
                    float core = exp(-d2 * 9.0);
                    float halo = exp(-d2 * 2.2) * 0.22;
                    float sp = i.k.z * (exp(-abs(c.y) * 22.0) * saturate(1.0 - abs(c.x)) + exp(-abs(c.x) * 22.0) * saturate(1.0 - abs(c.y)));
                    rgb = i.color.rgb * (core + halo + sp) * I + core * core * I * 0.55;
                }
                else if (kind < 1.5)
                {
                    float along = c.x * 0.5 + 0.5;
                    float body = pow(along, 3.0) * exp(-c.y * c.y * 5.0);
                    float head = exp(-((1.0 - along) * (1.0 - along) * 900.0 + c.y * c.y * 3.0));
                    rgb = (i.color.rgb * body + head) * I;
                }
                else
                {
                    float along = c.x;
                    float draw = saturate((i.k.z - along) * max(i.k.w, 1.0) / 6.0);
                    rgb = i.color.rgb * exp(-c.y * c.y * 4.0) * 0.55 * I * draw;
                }
                half4 o = half4(rgb, 0);
                #ifdef UNITY_UI_CLIP_RECT
                o *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return o;
            }
        ENDCG
        }
    }
}
