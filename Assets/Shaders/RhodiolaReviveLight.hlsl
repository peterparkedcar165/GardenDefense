// the light of Rhodiola's revive (Tommy's Save 2, 2027-01-01, GD - Rhodiola Revive Prompt): the blossom on the ground, the ring as
// the plant is back, the light from the sky, and the plant forming out of light. every game pixel is worked out on its own, so all
// of it is on the 64 px grid. only maths in here, nothing of Unity's.
//
// t: seconds since the cast, for all of it. px: how far the middle of the pixel being drawn is from the middle pixel of the blossom,
// in whole game pixels (64 a tile), y up. (0, 0) is that pixel: 4 px over the feet, in the middle of the plant
// RhodiolaRevivePillar, Blossom and Ring come back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is
// behind stays. RhodiolaReviveForm comes back as a plain screen colour (sRGB) with its alpha, see there

#ifndef RHODIOLA_REVIVE_LIGHT
#define RHODIOLA_REVIVE_LIGHT

#define RV_TAU 6.28318531
#define RV_STEPS 8.0
#define RV_GLOW 10.0
#define RV_FLAT 0.42
#define RV_PETALS 8.0
#define RV_CUT 0.35
// Tommy's numbers below are for a revive of 1.6 s, his takes 1.2
#define RV_PACE 1.3333333
#define RV_SKY_HALF 22.0
#define RV_SKY_STRENGTH 0.75
#define RV_STREAKS 0.55
#define RV_BLOSSOM_HALF 42.0
#define RV_RING_HALF 62.0
// the plant: seconds until it begins, to grow out of the ground, and to take its own colours back
#define RV_FORM_WAITS 0.12
#define RV_FORM_GROWS 0.6
#define RV_FORM_STAYS_LIGHT 0.5

float3 RvToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float RvEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }

// c: how strong the line is here. l: how strong the glow is. hot: 0 green to 1 white
float4 RvPaint(float c, float l, float hot)
{
    c = floor(min(1.0, c) * RV_STEPS + 0.5) / RV_STEPS;
    l = floor(min(1.0, l) * RV_STEPS + 0.5) / RV_STEPS;
    if (c <= 0.0 && l <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);

    hot *= 0.775;
    float3 col = float3(70.0, 235.0, 130.0);
    float a = 120.0 / 255.0 * l;
    if (c > 0.0)
    {
        col = hot > 0.72 ? float3(255.0, 255.0, 250.0) : hot > 0.45 ? float3(212.0, 255.0, 205.0) : hot > 0.25 ? float3(126.0, 249.0, 120.0) : float3(62.0, 222.0, 122.0);
        a = c;
        l = max(l, c * 0.35);
    }
    float3 drawn = col / 255.0 * a + float3(40.0, 255.0, 110.0) / 255.0 * (125.0 / 255.0 * l);

    // the page mixes its light in screen colours, the game in linear ones: the same result over grass, and close over the rest
    float3 grass = float3(0.17380, 0.46947, 0.14642);
    float3 pale = float3(0.99, 0.93, 0.62);
    float3 grassL = float3(0.02552, 0.18686, 0.01880);
    float3 apart = float3(0.97740, 0.84809, 0.34239) - grassL;
    float3 overGrass = RvToLinear(min(drawn + (1.0 - a) * grass, 1.0));
    float3 overPale = RvToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float keep = clamp(dot(overPale - overGrass, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(overGrass - keep * grassL, 0.0, 1.0), 1.0 - keep);
}

// ---------- blossoms of light flat on the ground ----------

// where a point on the ground is against the edge of a blossom: 1 on it, less inside, more outside
float RvEdge(float2 p, float radius, float turn)
{
    float y = p.y / RV_FLAT;
    float r = length(float2(p.x, y));
    float a = r > 0.0 ? atan2(y, p.x) : 0.0;
    float c = cos(RV_PETALS * 0.5 * (a - turn));
    float petal = pow((c * c + 0.03) / 1.03, 0.38);
    return r / (radius * (1.0 - RV_CUT * (1.0 - petal)));
}

// one outline. strong: 0 to 1. h: half its thickness. fill: light inside it. into best: x line, y glow, z white
void RvLine(float2 p, float radius, float turn, float strong, float h, float fill, float lit, float white, inout float3 best)
{
    if (strong <= 0.02 || radius <= 1.0) return;
    float f = RvEdge(p, radius, turn);
    float2 slope = float2(
        RvEdge(p + float2(1.0, 0.0), radius, turn) - RvEdge(p - float2(1.0, 0.0), radius, turn),
        RvEdge(p + float2(0.0, 1.0), radius, turn) - RvEdge(p - float2(0.0, 1.0), radius, turn));
    float s = abs(f - 1.0) / max(0.35 / radius, length(slope) * 0.5);
    if (s <= h)
    {
        float b = strong * (0.5 + 0.5 * lit);
        if (b > best.x) { best.x = b; best.z = min(1.0, 0.3 + 0.45 * lit + white); }
    }
    else if (s < h + RV_GLOW)
    {
        float q = 1.0 - (s - h) / RV_GLOW;
        best.y = max(best.y, q * q * strong * 0.75);
    }
    if (f < 1.0) best.y = max(best.y, fill * (1.0 - 0.6 * f * f));
}

float RvShine(float2 p, float t) { return 0.72 + 0.28 * cos(2.0 * (length(p) > 0.0 ? atan2(p.y / RV_FLAT, p.x) : 0.0) - t * 5.0); }

// the blossom that opens under it. quad: 111 x 63, from t = 0 to 1.17
float4 RhodiolaReviveBlossom(float2 px, float t)
{
    float s = t * RV_PACE;
    if (s < 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float shut = 1.0 - clamp(s / 0.3, 0.0, 1.0);
    float radius = RV_BLOSSOM_HALF * (1.0 - shut * shut * shut);
    float left = 1.0 - RvEase((s - 1.05) / 0.5);
    float lit = RvShine(p, t);
    float white = s < 0.45 ? 0.25 : 0.0;
    float3 best = float3(0.0, 0.0, 0.0);
    RvLine(p, radius, t * 0.5, left, 1.2, 0.45 * left * (s < 0.2 ? 1.0 : 0.7), lit, white, best);
    RvLine(p, radius * 0.58, 0.4 - t * 0.7, left * 0.7, 0.8, 0.0, lit, white, best);
    return RvPaint(best.x, best.y, best.z);
}

// the ring that opens as the plant is back. quad: 153 x 79, from t = 0.315 to 0.69
float4 RhodiolaReviveRing(float2 px, float t)
{
    float z = (t * RV_PACE - 0.42) / 0.5;
    if (z <= 0.0 || z >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float r = 1.0 - z;
    float wide = 1.0 - r * r * r;
    float lit = RvShine(p, t);
    float3 best = float3(0.0, 0.0, 0.0);
    RvLine(p, RV_RING_HALF * (0.3 + 0.7 * wide), 0.3, pow(r, 0.9), lerp(2.2, 0.7, z), 0.0, lit, 0.3 * r, best);
    RvLine(p, RV_RING_HALF * (0.2 + 0.55 * wide), 0.0, r * 0.6, 0.7, 0.0, lit, 0.3 * r, best);
    return RvPaint(best.x, best.y, best.z);
}

// ---------- the light from the sky ----------

float RvHash(float n)
{
    float p = frac(n * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float RvNoise(float column, float v)
{
    float a = floor(v), f = v - a;
    float n = column * 57.0;
    return lerp(RvHash(abs(n + a * 131.0)), RvHash(abs(n + (a + 1.0) * 131.0)), f * f * (3.0 - 2.0 * f));
}

// it comes down, stays, and narrows away; its foot is round on the ground. top: how far over the middle pixel the top of the screen is.
// share: 1 for the one behind the plant, 0.35 for the one over it. quad: 67 wide, from 20 under the middle pixel to the top of the
// screen, from t = 0 to 1.17
float4 RhodiolaRevivePillar(float2 px, float t, float top, float share)
{
    float s = t * RV_PACE;
    if (s < 0.0 || s > 1.55) return float4(0.0, 0.0, 0.0, 0.0);
    float head = RvEase(s / 0.14);
    float open = (0.35 + 0.65 * RvEase((s - 0.08) / 0.2)) * (1.0 - RvEase((s - 0.85) / 0.6));
    float hw = max(0.6, RV_SKY_HALF * open);
    float k = RV_SKY_STRENGTH * share * min(1.0, open * 2.2);

    float down = -px.y;
    float across = abs(px.x);
    float r = across / hw;
    float foot = head < 1.0 ? floor(lerp(-10.0 - top, hw * RV_FLAT, head) + 0.5) : sqrt(max(0.0, 1.0 - min(1.0, r) * min(1.0, r))) * hw * RV_FLAT;
    float under = down - foot;
    if (under > RV_GLOW) return float4(0.0, 0.0, 0.0, 0.0);
    float q = under > 0.0 ? 1.0 - under / RV_GLOW : 1.0;
    if (r >= 1.0)
    {
        float z = 1.0 - (across - hw) / RV_GLOW;
        return z > 0.0 ? RvPaint(0.0, z * z * 0.7 * k * q * q, 0.0) : float4(0.0, 0.0, 0.0, 0.0);
    }
    if (under > 0.0) return RvPaint(0.0, q * q * 0.7 * k, 0.0);
    float streak = RvNoise(px.x, down / 26.0 - t * 7.0) * 0.65 + RvNoise(px.x + 91.0, down / 11.0 - t * 11.0) * 0.35;
    float body = (1.0 - r * r * 0.75) * (1.0 - RV_STREAKS * 0.75 + RV_STREAKS * 1.1 * (streak - 0.15));
    float hot = r < 0.3 ? 0.95 : r < 0.62 ? 0.4 + 0.4 * streak : 0.2 + 0.35 * streak;
    return RvPaint(k * clamp(body, 0.0, 1.0) * (r < 0.45 ? 1.0 : 0.8), k * 0.8, hot);
}

// ---------- the plant, out of the ground as light, then in its own colours ----------

// own: the plant's picture at this pixel, as a screen colour (sRGB, not linear) with its alpha.
// next: 1 if the picture is there one pixel left, right, up or down of this one. near: the same two pixels away.
// at: whole pixels from the bottom left pixel of its picture, which is (0, 0). high: how high the picture is.
// comes back as a screen colour (sRGB) and its alpha, for a plain alpha blend. from t = 0.12; at 1.07 it is the picture itself.
// it draws up to 2 px outside the picture, so its quad is 2 px wider on every side
float4 RhodiolaReviveForm(float4 own, float next, float near, float2 at, float high, float t)
{
    float since = t - RV_FORM_WAITS;
    if (since <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float full = high + 12.0;
    float grown = clamp(since / RV_FORM_GROWS, 0.0, 1.0) * full;
    float column = at.x + 2.0;
    float edge = grown + 4.0 * sin(column * 0.7) + 2.0 * sin(column * 1.9 + 2.0);
    float z = at.y + 1.0;
    if (z > edge) return float4(0.0, 0.0, 0.0, 0.0);
    float light = 1.0 - RvEase((since - RV_FORM_GROWS * 0.75) / RV_FORM_STAYS_LIGHT);

    if (own.a > 0.157)
    {
        bool tip = z > edge - 4.0 && grown < full - 2.0;
        float lum = (own.r + own.g + own.b) / 3.0;
        float much = tip ? 1.0 : light;
        float3 glow = much > 0.95 && tip ? float3(255.0, 255.0, 250.0) : lum > 0.42 ? float3(240.0, 255.0, 232.0) : lum > 0.16 ? float3(176.0, 255.0, 160.0) : float3(84.0, 232.0, 120.0);
        return float4(lerp(own.rgb, glow / 255.0, floor(much * 5.0 + 0.5) / 5.0), own.a);
    }
    float step5 = floor(light * 5.0 + 0.5) / 5.0;
    if (light > 0.05 && next > 0.5) return float4(float3(94.0, 255.0, 140.0) / 255.0, step5 * 200.0 / 255.0);
    if (light > 0.3 && near > 0.5) return float4(float3(60.0, 230.0, 120.0) / 255.0, step5 * 80.0 / 255.0);
    return float4(0.0, 0.0, 0.0, 0.0);
}

#endif
