// Q9k (owner 2026-11-11: "add a more realistic depth and quality to the space background"): the universe sky's shared
// noise, its galaxy band and its dark dust lanes, used by the nebula (MenuV6CosmosSky.shader, which draws the lanes) and
// the star field (MenuV6CosmosStars.shader, whose far and mid stars dim behind them), so the dust reads as lying in front
// of the stars. Integer maths only for the lattice (the Vulkan slab rule, Q7c): an includer needs #pragma target 3.5.
// No derivatives here, so every function also runs in a vertex shader. All names start with Cosmos / COSMOS_.
#ifndef WRLDZ_COSMOS_DUST_INCLUDED
#define WRLDZ_COSMOS_DUST_INCLUDED

// The nebula's clock runs at CosmosNebula.NebulaSpeed (2.4) x _WrldzCosmosT.
#define COSMOS_NEB_SPEED 2.4
// The far stars' drift (6.5 px/s on a 1080 px stage) in stage units per nebula-clock unit.
#define COSMOS_V_FAR 0.00251
// Sample offset per unit of drift: the pattern moves left and a little down on screen, the way the stars drift.
#define COSMOS_DRIFT float2(0.981, 0.196)

// The lattice point's two hashes (pcg2d, Jarzynski & Olano 2020, exact integer maths on every API). cell is always a
// lattice point (a floor). The seed is Q7e's (78429, 223450).
uint2 CosmosHash22(float2 cell)
{
    uint2 v = (uint2)(int2)cell + uint2(78429u, 223450u);
    v = v * 1664525u + 1013904223u;
    v.x += v.y * 1664525u; v.y += v.x * 1664525u;
    v ^= v >> 16u;
    v.x += v.y * 1664525u; v.y += v.x * 1664525u;
    v ^= v >> 16u;
    return v;
}

// A gradient in [-1, 1]^2 from one 32-bit hash (its two 16-bit halves).
float2 CosmosGrad(uint h)
{
    return float2((float)(h & 0xFFFFu), (float)(h >> 16u)) * (2.0 / 65535.0) - 1.0;
}

// Two independent 2D simplex noises (x and y), each about -1..1 (std 0.4), for 3 hashes: isotropic and smooth, no
// value-noise grid. A caller that reads only .x lets the compiler drop the second channel's maths.
float2 CosmosSimplex2(float2 p)
{
    float2 i = floor(p + (p.x + p.y) * 0.36602540378);
    float2 x0 = p - i + (i.x + i.y) * 0.21132486540;
    float ox = step(x0.y, x0.x);
    float2 o = float2(ox, 1.0 - ox);
    float2 x1 = x0 - o + 0.21132486540;
    float2 x2 = x0 - 1.0 + 0.42264973081;
    float3 w = max(0.5 - float3(dot(x0, x0), dot(x1, x1), dot(x2, x2)), 0.0);
    w = w * w;
    w = w * w;
    uint2 h0 = CosmosHash22(i);
    uint2 h1 = CosmosHash22(i + o);
    uint2 h2 = CosmosHash22(i + 1.0);
    float3 na = float3(dot(CosmosGrad(h0.x), x0), dot(CosmosGrad(h1.x), x1), dot(CosmosGrad(h2.x), x2));
    float3 nb = float3(dot(CosmosGrad(h0.y), x0), dot(CosmosGrad(h1.y), x1), dot(CosmosGrad(h2.y), x2));
    return float2(dot(w, na), dot(w, nb)) * 90.0;
}

// The next octave's lattice: turned 36.9 degrees, scaled by lac, offset by o.
float2 CosmosOct(float2 p, float lac, float2 o)
{
    return float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * lac + o;
}

// An octave of frequency freq (cycles per stage unit) fades out below ~4 px cells (gone at 2 px), so a small window
// (the map dock's band) does not shimmer. lod = half the pixels per stage unit; a huge lod keeps every octave.
float CosmosFade(float lod, float freq)
{
    return saturate(lod / freq - 1.0);
}

// Centred coordinates in units of the stage's shorter side (x right, y up): features and drift keep one size on
// screen in landscape and portrait.
float2 CosmosStageC(float2 uv, float aspect)
{
    float m = max(min(aspect, 1.0), 1e-3);
    return float2((uv.x - 0.5) * aspect, uv.y - 0.5) / m;
}

// The galaxy band runs along the window's diagonal, upper left to lower right (landscape: the Q7e band, normal
// ~(0.47, 0.88)). dir points to the lower right, nrm across it (up-right), halfDiag in stage units.
void CosmosBandFrame(float aspect, out float2 dir, out float2 nrm, out float halfDiag)
{
    float m = max(min(aspect, 1.0), 1e-3);
    float2 e = float2(aspect, 1.0) / m;
    float l = length(e);
    dir = float2(e.x, -e.y) / l;
    nrm = float2(e.y, e.x) / l;
    halfDiag = 0.5 * l;
}

// Signed distance across the band's centre line, in stage units (c from CosmosStageC).
float CosmosBandAcross(float2 c, float2 nrm)
{
    return dot(c, nrm) - 0.06;
}

// The dust's optical depth at c (0 clear .. ~2.5 opaque) and a fine mottle for the band's glow (grain, about -1..1).
// The lanes hug the band, stretched along it, sharp-edged and thicker at their spine, with tendrils off them; they
// drift with the far stars (0.9 x their speed, in front of both nebula layers). tn = _WrldzCosmosT * COSMOS_NEB_SPEED.
// 18 hashes.
float CosmosDustTau(float2 c, float aspect, float tn, float lod, out float grain)
{
    float2 dir, nrm;
    float hd;
    CosmosBandFrame(aspect, dir, nrm, hd);
    float2 q = c + COSMOS_DRIFT * (COSMOS_V_FAR * 0.90 * tn);
    float2 p = float2(dot(q, dir) * 2.6 + 41.7, dot(q, nrm) * 3.4 + 13.3);
    float2 w = CosmosSimplex2(p * 0.45 + float2(7.3, 1.9));
    // the warp bends the two coarse octaves only (warping the fine ones combs them into streaks)
    float2 wp = w * 0.3;
    float2 dn0 = CosmosSimplex2(p + wp);
    p = CosmosOct(p, 2.03, float2(5.1, 3.7));
    wp = CosmosOct(wp, 2.03, float2(0.0, 0.0));
    float2 dn1 = CosmosSimplex2(p + wp);
    p = CosmosOct(p, 2.03, float2(5.1, 3.7));
    float dn2 = CosmosSimplex2(p).x;
    p = CosmosOct(p, 2.03, float2(5.1, 3.7));
    float2 dn3 = CosmosSimplex2(p);
    p = CosmosOct(p, 2.03, float2(5.1, 3.7));
    float dn4 = CosmosSimplex2(p).x;
    float f3 = CosmosFade(lod, 28.44);
    float d = 0.5 * dn0.x + 0.275 * dn1.x + 0.15125 * dn2 * CosmosFade(lod, 14.01)
            + 0.0831875 * dn3.x * f3 + 0.0457531 * dn4 * CosmosFade(lod, 57.74);
    grain = dn3.y * f3;
    float broad = smoothstep(0.06, 0.26, d);
    float spine = saturate(d * 2.5 + 0.2);
    float tend = exp(-abs(dn0.y + 0.4 * dn1.y) * 4.0) * smoothstep(-0.25, 0.15, d);
    float acw = CosmosBandAcross(c, nrm) + 0.06 * w.x + 0.03;
    float zone = exp(-acw * acw * 9.0);
    return (broad * (0.55 + 0.45 * spine) + 0.4 * tend) * (0.15 + 3.0 * zone);
}

// THE SHARED CONTRACT. uv: the stage's 0..1 coordinates (x right, y up, the nebula quad's uv); aspect: stage width /
// height; t: _WrldzCosmosT (seconds, the sky's own clock). Returns how much light the dust blocks at uv, 0 (clear)
// .. 1 (opaque): the same lanes the nebula draws (full detail).
float CosmosDustOcclusion(float2 uv, float aspect, float t)
{
    float grain;
    float tau = CosmosDustTau(CosmosStageC(uv, aspect), aspect, t * COSMOS_NEB_SPEED, 1e8, grain);
    return 1.0 - exp(-tau);
}

// The galaxy band as the nebula draws it, for anything that should follow it (e.g. star density): the signed
// distance across its centre line in stage units, and its glow weight 0..1 (1 on the centre line).
float CosmosBandAcrossUV(float2 uv, float aspect)
{
    float2 dir, nrm;
    float hd;
    CosmosBandFrame(aspect, dir, nrm, hd);
    return CosmosBandAcross(CosmosStageC(uv, aspect), nrm);
}

float CosmosBandWeight(float2 uv, float aspect)
{
    float a = CosmosBandAcrossUV(uv, aspect);
    return exp(-a * a * 5.0);
}

#endif
