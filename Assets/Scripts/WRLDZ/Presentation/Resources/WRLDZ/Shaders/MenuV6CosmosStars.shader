// Q1: the stars of the main menu's universe, in one UI shader (CosmosSky.cs builds the quads once; nothing is
// rebuilt per frame: every motion is a function of the global _WrldzCosmosT = MenuV6Clock.Now, frozen in captures).
// Q9k (owner 2026-11-11: "Improve the quality of the constellations ... add a more realistic depth and quality to the
// space background"): real star optics and depth.
//   kind 0  background star. uv0.zw = peak intensity, core sigma (stage px); uv1 = (0, quad half-size px, scintillation
//           phase, rate); uv2 = (drift px/s (y up), layer code, spike strength); colour = temperature, alpha = 1 (the
//           canvas group's fade; the Moffat halo share is worked out from the peak).
//           Layer code: 0 far, 1 mid, 2 near, 3 far in the galaxy band (shown only inside the nebula's band,
//           CosmosBandWeight, so the band is denser wherever it is). Each layer drifts at its own speed and shifts with the pointer parallax
//           (_WrldzCosmosPx, near 1, mid 0.5, far 0.25); far and mid stars dim behind the nebula's dust
//           (CosmosDustOcclusion, per star). The stars wrap round the stage window centred on _Origin; a star whose quad
//           would reach the window's edge is faded out (Q9k3: none cut by a sheet's clip).
//           Fragment: a Gaussian core (never thinner than ~0.6 screen px, flux kept), a Moffat halo and, on the brightest
//           few, long thin diffraction spikes; all fall to zero inside the quad (no square-clipped halos). Only small
//           stars scintillate.
//   kind 1  shooting star: one per period (uv1.w s, offset uv1.z), shown on a share of cycles (uv2.w), its start and
//           heading from an integer hash per cycle (uv2.y seed); a soft round head and a fading, tapering tail
//           (uv1.y tail px, uv2.x half-width px, uv2.z speed px/s).
//   kind 2  constellation star (the owner's ask: the stars light up according to the card's original artwork):
//           uv0.zw = peak, key flag; uv1 = (2, quad half-size, ignition s, end s); uv2.xy = flare, core sigma px.
//           Key stars are brighter and carry tiny spikes; each flares as the drawing reaches it.
//   kind 3  constellation line: a thin luminous thread with a faint halo, gaps round its stars. uv0.xy = (px from star
//           u, across -1..1), uv0.zw = the gaps at u and v; uv1 = (3, draw speed px/s, u lit s, end s); uv2.xy = (v lit
//           s, length px). The drawing spreads from both stars at the speed; a bright tip runs ahead of it.
//           Kinds 2 and 3 turn about their figure's centre and drift with the sky (_FigSpin deg/s, _FigMid s, per lane
//           material; uv2.zw = the vertex's offset from the figure's centre, stage px, y up).
//   kind 4  galaxy: an inclined disc with a warm bulge and (uv2.z) two soft spiral arms with dust lanes, turning (uv1.z
//           tilt rad, uv1.w rad / s; uv2.x inclination, uv2.y seed, uv2.w intensity; uv0.z orbit px), dithered.
// The vertices arrive in canvas units: _Rect.z is the stage's scale in them and _Origin the stage centre in them
// (CosmosSky sends both), so the wrap, the drift and the sizes are worked in stage px and scaled back. Colours arrive in
// the vertex colour already linear (a Linear-space canvas converts UI vertex colours). Additive (premultiplied, alpha 0).
// Every kind fades with the vertex alpha (the canvas bakes a CanvasGroup's alpha into it), once and linearly: kinds 1, 3
// and 4 in their intensity, kinds 0 and 2 on StarLight's result (its white core is quadratic in the intensity).
Shader "WRLDZ/UI/CosmosStars"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Rect ("Stage size px (W, H), stage scale in canvas units", Vector) = (1920, 1080, 1, 0)
        _Origin ("Stage centre in canvas units", Vector) = (0, 0, 0, 0)
        _Gain ("Gain", Float) = 1
        _FigSpin ("Figure spin (deg / s)", Float) = 0
        _FigMid ("Figure mid-life (s)", Float) = 0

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
            #pragma target 3.5   // Q9k: integer hash (shooting stars) and the shared dust
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "MenuV6CosmosDust.hlsl"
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
                float2 c : TEXCOORD0;      // quad corner -1..1 (lines: px along, across; shooting star: px along, across)
                float4 k : TEXCOORD1;      // kind, intensity, then per kind
                float4 worldPosition : TEXCOORD2;
                float4 g : TEXCOORD3;      // per kind
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 _Rect;
            float4 _Origin;
            float _Gain;
            float _FigSpin;
            float _FigMid;
            float _WrldzCosmosT;
            float4 _WrldzCosmosPx;
            float4 _ClipRect;

            // Q9k: integer hash (pcg, Jarzynski & Olano 2020): the same bits on every graphics API
            uint StPcg(uint v)
            {
                uint s = v * 747796405u + 2891336453u;
                uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u;
                return (w >> 22u) ^ w;
            }

            float StU01(uint h)
            {
                return (float)(h >> 8u) * (1.0 / 16777216.0);
            }

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float T = _WrldzCosmosT;
                float kind = v.uv1.x;
                float K = _Rect.z > 0.0 ? _Rect.z : 1.0;
                float2 R = max(_Rect.xy, float2(1.0, 1.0));
                float2 O = _Origin.xy;
                float2 par = _WrldzCosmosPx.xy;
                float aspect = R.x / R.y;
                float4 pos = v.vertex;
                float2 cr = v.uv0.xy;
                float2 cOut = cr;
                float4 k = float4(kind, 0.0, 0.0, 0.0);
                float4 g = float4(0.0, 0.0, 0.0, 0.0);
                if (kind < 0.5)
                {
                    // Q9k: background star
                    float code = v.uv2.z;
                    float inBand = step(2.5, code);
                    float layer = code - 3.0 * inBand;
                    float pf = layer < 0.5 ? 0.25 : (layer < 1.5 ? 0.5 : 1.0);
                    float2 c = (pos.xy - O) / K + v.uv2.xy * T + par * pf;
                    c = (frac((c + R * 0.5) / R) - 0.5) * R;
                    float2 suv = c / R + 0.5;
                    float F = v.uv0.z;
                    float vis = 1.0;
                    if (inBand > 0.5)
                    {
                        // the nebula's galaxy band, as it draws it (the shared MenuV6CosmosDust.hlsl)
                        float bf = saturate((CosmosBandWeight(suv, aspect) - 0.28) / 0.55);
                        vis = bf * sqrt(bf);
                    }
                    if (layer < 1.5 && vis > 0.0)
                    {
                        vis *= 1.0 - saturate(CosmosDustOcclusion(suv, aspect, T)) * (layer < 0.5 ? 0.92 : 0.6);
                    }
                    // scintillation: small stars only, fast and irregular, mean kept
                    float amp = layer > 1.5 ? 0.0 : 0.42 * (1.0 - saturate((F - 0.04) / 0.26));
                    float tw = 1.0 + amp * sin(T * v.uv1.w + v.uv1.z) * sin(T * v.uv1.w * 1.73 + v.uv1.z * 2.1 + 1.3);
                    float rq = v.uv1.y;
                    // Q9k2: fade out as the glow reaches the window's edge (a sheet's clip would cut a glint in half).
                    // Q9k3: gone before the quad touches the edge (its spikes run to the quad's edge; a ramp that only
                    // reached zero at the edge left a long spike's tip cut 4-9 px from it, bright in sRGB), full from 1.3 rq
                    // (a short ramp keeps the few spiked stars of a thin band: the VS banner, the map dock)
                    float2 dE = R * 0.5 - abs(c);
                    float I = F * vis * tw * smoothstep(rq, 1.3 * rq + 1.0, min(dE.x, dE.y));
                    float live = step(0.0001, I * v.color.a);   // faded out: no fragments
                    pos.xy = O + (c + cr * rq * live) * K;
                    // the Moffat halo share from the peak (CosmosStarField.Shape's rule; the vertex alpha carries the fade)
                    float halo = F > 0.12 ? min(0.09, 0.03 + 0.03 * F) : 0.0;
                    k = float4(0.0, I, v.uv2.w, halo);
                    g = float4(v.uv0.w / max(rq, 0.001), 0.0, 0.0, 0.0);
                }
                else if (kind < 1.5)
                {
                    // Q9k: shooting star (integer hash per cycle; 1 s of flight)
                    float period = max(v.uv1.w, 1.0);
                    float tt = max(T + v.uv1.z, 0.0);
                    float cyc = floor(tt / period);
                    float u = tt - cyc * period;
                    uint hs = StPcg((uint)cyc ^ StPcg((uint)v.uv2.y));
                    float h1 = StU01(hs);
                    hs = StPcg(hs);
                    float h2 = StU01(hs);
                    hs = StPcg(hs);
                    float h3 = StU01(hs);
                    float show = step(h3, v.uv2.w);
                    float2 start = float2((h1 * 0.9 - 0.2) * R.x, (0.48 - h2 * 0.30) * R.y);
                    float2 dir = normalize(float2(-0.86, -0.50 + 0.25 * h2));
                    float2 nrm = float2(-dir.y, dir.x);
                    float2 head = start + dir * v.uv2.z * saturate(u) + par * 0.5;
                    float Lt = max(v.uv1.y * smoothstep(0.0, 0.35, u), 1.0);
                    float hw = v.uv2.x;
                    float E = 5.0;
                    float I = show * step(u, 1.0) * smoothstep(0.0, 0.12, u) * (1.0 - smoothstep(0.6, 1.0, u)) * v.color.a;
                    float live = step(0.0001, I);
                    float along = lerp(-Lt, E, cr.x * 0.5 + 0.5);
                    float acr = cr.y * hw;
                    pos.xy = O + (head + (dir * along + nrm * acr) * live) * K;
                    cOut = float2(along, acr);
                    k = float4(1.0, I, 0.0, 0.0);
                    g = float4(Lt, hw, E, 0.0);
                }
                else if (kind < 3.5)
                {
                    // the figure turns about its centre and drifts with the stars (about its mid-life)
                    float dt = T - _FigMid;
                    float ang = radians(_FigSpin) * dt;
                    float2 off = v.uv2.zw;
                    float sa = sin(ang);
                    float ca = cos(ang);
                    float2 ro = float2(ca * off.x - sa * off.y, sa * off.x + ca * off.y);
                    float2 dr = float2(-0.9806, -0.1961) * 5.0 * dt + par * 0.3;
                    pos.xy += (ro - off + dr) * K;
                    float end = v.uv1.w;
                    float fade = 1.0 - smoothstep(end - 1.6, end, T);
                    if (kind < 2.5)
                    {
                        float ig = v.uv1.z;
                        float lit = smoothstep(ig, ig + 0.25, T) * fade;
                        float flare = step(ig, T) * exp(-max(T - ig, 0.0) * 4.5) * v.uv2.x;
                        float key = v.uv0.w;
                        float rq = v.uv1.y * (1.0 + 0.7 * flare);
                        float I = lit * v.uv0.z * (1.0 + 1.3 * flare);
                        float live = step(0.0001, I * v.color.a);
                        pos.xy += cr * rq * live * K;
                        k = float4(2.0, I, key * (0.14 + 0.25 * flare), lerp(0.04, 0.10, key));
                        g = float4(v.uv2.y / max(rq, 0.001), 0.0, 0.0, 0.0);
                    }
                    else
                    {
                        float sp = v.uv1.y;
                        float tU = v.uv1.z;
                        float tV = v.uv2.x;
                        float L = v.uv2.y;
                        float fU = (T - tU) * sp;
                        float fV = L - (T - tV) * sp;
                        float m = clamp((L + (tV - tU) * sp) * 0.5, 0.0, L);
                        float I = fade * step(min(tU, tV), T) * v.color.a;
                        cOut = v.uv0.xy;
                        k = float4(3.0, I, v.uv0.z, v.uv0.w);
                        g = float4(fU, fV, L, m);
                    }
                }
                else
                {
                    // galaxy: farther than every star (no drift), a slow orbit, behind the dust
                    float rq = v.uv1.y;
                    float orb = T * 0.09 + v.uv2.y * 6.2832;
                    float2 ctr = (pos.xy - O) / K + float2(cos(orb), sin(orb)) * v.uv0.z + par * 0.12;
                    float occ = saturate(CosmosDustOcclusion(ctr / R + 0.5, aspect, T));
                    float2 gE = R * 0.5 - abs(ctr);   // Q9k2: a galaxy near the window's edge fades instead of being cut
                    float gEdge = saturate(min(gE.x, gE.y) / max(rq, 1.0));
                    pos.xy = O + (ctr + cr * rq) * K;
                    k = float4(4.0, v.uv2.w * (1.0 - 0.8 * occ) * v.color.a * gEdge, v.uv2.z, 0.0);
                    g = float4(v.uv1.z, v.uv1.w * T, v.uv2.x, v.uv2.y);
                }
                k.y *= _Gain;
                o.worldPosition = pos;
                o.vertex = UnityObjectToClipPos(pos);
                o.c = cOut;
                o.k = k;
                o.g = g;
                o.color = half4(v.color.rgb, v.color.a);   // rgb already linear (the canvas converted it); a: the fade
                return o;
            }

            // Q9k: a star's light. c: quad coords (-1..1), sn: core sigma in quad units, halo: Moffat halo share, spike:
            // diffraction spike strength, I: peak, ga: quad units per screen px. Everything is zero by the quad's edge.
            float3 StarLight(float2 c, float sn, float halo, float spike, float I, float3 col, float ga)
            {
                float se = max(sn, 0.6 * ga);
                float fl = (sn * sn) / (se * se);
                float r2 = dot(c, c);
                float win = saturate(1.0 - r2);
                win *= win;
                float core = exp(-r2 / (2.0 * se * se)) * fl;
                float hs = 2.6 * se;
                float q = 1.0 + r2 / (hs * hs);
                float hl = halo / (q * sqrt(q));
                float v = (core + hl) * win;
                float2 a = abs(c);
                float2 e = saturate(1.0 - a);
                float2 w = a / ga;
                float spx = exp(-w.y * w.y * 1.65) * e.x * e.x * e.x;
                float spy = exp(-w.x * w.x * 1.65) * e.y * e.y * e.y;
                v += spike * (spx + spy);
                float lum = v * I;
                return col * lum + lum * lum * 0.22;
            }

            half4 frag(v2f i) : SV_Target
            {
                float kind = i.k.x;
                float I = i.k.y;
                float2 c = i.c;
                // screen-space scale of the quad coords (outside the branches: gradients in uniform flow)
                float gx = max(length(float2(ddx(c.x), ddy(c.x))), 0.00001);
                float gy = max(length(float2(ddx(c.y), ddy(c.y))), 0.00001);
                float ign = frac(52.9829189 * frac(dot(i.vertex.xy, float2(0.06711056, 0.00583715))));
                float3 rgb = float3(0.0, 0.0, 0.0);
                if (kind < 0.5 || (kind > 1.5 && kind < 2.5))
                {
                    rgb = StarLight(c, i.g.x, i.k.w, i.k.z, I, i.color.rgb, gx) * i.color.a;   // the fade, linear
                }
                else if (kind < 1.5)
                {
                    // shooting star: c = (px along from the head, the tail negative; px across)
                    float x = c.x;
                    float y = c.y;
                    float Lt = max(i.g.x, 1.0);
                    float hw = max(i.g.y, 0.5);
                    float E = max(i.g.z, 0.5);
                    float sh = max(1.2, 0.6 * gy);
                    float head = exp(-(x * x + y * y) / (2.0 * sh * sh));
                    float f = saturate(1.0 + x / Lt);
                    float tw = max(0.35 + 0.55 * f, 0.55 * gy);
                    float tail = pow(f, 2.2) * exp(-y * y / (2.0 * tw * tw)) * saturate(0.5 - x * 0.5);
                    float yy = y / hw;
                    float win = saturate(1.0 - yy * yy);
                    win *= win;
                    win *= saturate(1.0 - max(x, 0.0) / E);
                    rgb = (i.color.rgb * tail * 0.55 + head * 1.6) * win * I;
                }
                else if (kind < 3.5)
                {
                    // constellation line: c = (px from star u, across -1..1); g = fronts from u and v, length, meeting point
                    float s = c.x;
                    float a = c.y;
                    float fU = i.g.x;
                    float fV = i.g.y;
                    float L = i.g.z;
                    float m = i.g.w;
                    float dU = saturate((min(fU, m) - s) / gx + 0.5);
                    float dV = saturate((s - max(fV, m)) / gx + 0.5);
                    float drawn = max(dU, dV);
                    float apx = abs(a) / gy;
                    float thread = exp(-apx * apx * 2.0);
                    float halo = 0.16 * exp(-a * a * 7.0);
                    float ends = saturate((s - i.k.z) * 0.5) * saturate((L - i.k.w - s) * 0.5);
                    float win = saturate(1.0 - a * a);
                    win *= win;
                    float tU = exp(-(s - fU) * (s - fU) / 25.0) * step(0.0, fU) * step(fU, m - 0.001);
                    float tV = exp(-(s - fV) * (s - fV) / 25.0) * step(m + 0.001, fV) * step(fV, L);
                    float tip = (tU + tV) * (exp(-apx * apx * 0.62) + 0.35 * exp(-a * a * 3.0));
                    float3 tipCol = lerp(i.color.rgb, float3(1.0, 1.0, 1.0), 0.5);
                    rgb = (i.color.rgb * (thread + halo) * drawn * 0.075 + tipCol * tip * 0.55) * win * ends * I;
                }
                else
                {
                    // galaxy: tilt the quad's frame, squash it to the inclination; exponential disc, warm bulge, two soft
                    // log-spiral arms with dust lanes on their inner edge
                    float st = sin(i.g.x);
                    float ct = cos(i.g.x);
                    float2 q = float2(ct * c.x + st * c.y, -st * c.x + ct * c.y);
                    q.y /= max(i.g.z, 0.2);
                    float r = length(q);
                    float th = atan2(q.y, q.x + 0.000001);
                    float ph = 2.0 * th - 4.6 * log(r + 0.05) + i.g.y + i.g.w * 6.2832;
                    float ca = 0.5 + 0.5 * cos(ph);
                    float arms = ca * ca * ca;
                    float cl = 0.5 + 0.5 * cos(ph + 0.85);
                    float lane = cl * cl;
                    lane = lane * lane * lane;
                    float disc = exp(-r / 0.20);
                    float bulge = exp(-r * r / 0.006) + 0.35 * exp(-r / 0.07);
                    float am = i.k.z;
                    float win = saturate(1.0 - dot(c, c));
                    win *= win;
                    float spv = disc * (1.0 - am + am * (0.30 + 1.1 * arms)) * (1.0 - 0.6 * am * lane * saturate(r * 4.0));
                    rgb = (i.color.rgb * spv * 0.30 + float3(1.0, 0.787, 0.479) * bulge * 0.55) * win * I;
                    // dither the soft glow (one 8-bit step at its level) so it does not band
                    float lum = max(rgb.r, max(rgb.g, rgb.b));
                    float stepL = max(0.0003, 2.275 * pow(max(lum, 0.000001), 0.5833) / 255.0);
                    rgb += (ign - 0.5) * stepL * saturate(lum * 2000.0);
                }
                half4 o = half4(rgb, 0.0);
                #ifdef UNITY_UI_CLIP_RECT
                o *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return o;
            }
        ENDCG
        }
    }
}
