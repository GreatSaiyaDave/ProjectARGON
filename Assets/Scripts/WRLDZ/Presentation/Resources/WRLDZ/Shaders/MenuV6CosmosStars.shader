// Q1: the stars of the main menu's universe, in one UI shader (CosmosSky.cs builds the quads once; nothing is
// rebuilt per frame: every motion is a function of the global _WrldzCosmosT = MenuV6Clock.Now, frozen in captures).
//   kind 0  background star: drifts (uv2.xy px/s) and wraps round the stage (_Rect), twinkles (uv1.z phase, uv1.w rate);
//           big ones carry the anime four-point glint (uv2.z).
//   kind 1  shooting star: one streak per period (uv1.w s), its start hashed per cycle (uv2.y seed), 1.1 s of flight.
//   kind 2  constellation star (the owner's ask: the stars light up according to the card's original artwork):
//           ignites at uv1.z with a flare, fades out by uv1.w; colour = the art under it.
//   kind 3  constellation line: drawn from its later star once both are lit (uv1.z / uv2.x), fades with the figure.
//           Q3: kinds 2 and 3 turn about their figure's centre and drift with the sky: uv0.z = spin (deg / s), uv0.w = the
//           figure's mid-life (s), uv2.zw = the vertex's offset from the figure's centre (stage px, y up).
//   kind 4  Q3 spiral galaxy: a two-armed spiral on an inclined disc, turning (uv1.z tilt rad, uv1.w rad / s; uv2.x
//           inclination, uv2.y seed), cel-stepped, its tint the vertex colour.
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
                float4 g : TEXCOORD3;      // kind 4: tilt, turn angle, inclination, seed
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
                o.g = float4(0, 0, 1, 0);
                if (kind > 1.5 && kind < 3.5)
                {
                    // Q3: the figure turns about its centre and drifts with the stars (about its mid-life)
                    float dt = T - v.uv0.w;
                    float ang = radians(v.uv0.z) * dt;
                    float2 off = v.uv2.zw;
                    float sa = sin(ang), ca = cos(ang);
                    float2 ro = float2(ca * off.x - sa * off.y, sa * off.x + ca * off.y);
                    float2 dr = float2(-0.9806, -0.1961) * 5.0 * dt;
                    pos.xy += (ro - off + dr) * K;
                }
                if (kind < 0.5)
                {
                    float2 R = _Rect.xy;
                    float2 c = pos.xy / K + v.uv2.xy * T;
                    c = (frac((c + R * 0.5) / R) - 0.5) * R;
                    pos.xy = (c + cr * v.uv1.y * 0.5) * K;
                    inten = v.color.a * (0.55 + 0.45 * sin(T * v.uv1.w * 1.4 + v.uv1.z));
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
                else if (kind < 3.5)
                {
                    float igL = max(v.uv1.z, v.uv2.x), end = v.uv1.w;
                    extra = saturate((T - igL - 0.15) / 0.55);
                    inten = (1.0 - smoothstep(end - 1.6, end, T)) * v.color.a;
                    len = v.uv2.y;
                }
                else
                {
                    // Q3c: a slow orbit (radius 18 px, ~70 s), so the galaxies drift with the turning sky
                    float orb = T * 0.09 + v.uv2.y * 6.2832;
                    pos.xy += (float2(cos(orb), sin(orb)) * 18.0 + cr * v.uv1.y * 0.5) * K;
                    inten = v.color.a;
                    o.g = float4(v.uv1.z, v.uv1.w * T, v.uv2.x, v.uv2.y);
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
                else if (kind < 3.5)
                {
                    float along = c.x;
                    float draw = saturate((i.k.z - along) * max(i.k.w, 1.0) / 6.0);
                    rgb = i.color.rgb * exp(-c.y * c.y * 4.0) * 0.36 * I * draw;
                }
                else
                {
                    // the galaxy: tilt the quad's frame, squash it to the inclination, then a two-armed log spiral turning
                    float st = sin(i.g.x), ct = cos(i.g.x);
                    float2 q = float2(ct * c.x + st * c.y, -st * c.x + ct * c.y);
                    q.y /= max(i.g.z, 0.2);
                    float r = length(q);
                    float th = atan2(q.y, q.x);
                    float ph = 2.0 * th - 5.2 * log(r + 0.06) + i.g.y + i.g.w * 6.2832;
                    float arm = pow(0.5 + 0.5 * cos(ph), 5.0);
                    float disc = exp(-r * r * 5.0);
                    float core = exp(-r * r * 70.0);
                    float v = arm * disc * 0.75 + disc * 0.16 + core * 1.3;
                    v *= 1.0 - smoothstep(0.75, 1.0, r);
                    float lv = v * 4.0;
                    float w = max(fwidth(lv), 1e-4);
                    float stp = (floor(lv) + saturate((frac(lv) - 1.0) / w + 1.0)) / 4.0;
                    rgb = lerp(i.color.rgb, float3(1.0, 0.95, 0.85), saturate(core * 1.5)) * stp * 0.55 * I;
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
