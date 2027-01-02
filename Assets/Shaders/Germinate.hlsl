// what Germinate looks like (Tommy's save Germinate 1, 2027-01-02, GD - Germinate Prompt). every game pixel is worked out on its own, so
// all of it is on the 64 px grid. only maths in here, nothing of Unity's. px: how far this pixel is from the effect's middle pixel, in whole
// game pixels, y up. t: 0 to 1 over a piece's life. what comes back is for Blend One OneMinusSrcAlpha, in linear colour. GerminateBody
// gives back a screen colour

#ifndef GERMINATE_LOOK
#define GERMINATE_LOOK

#define GM_TAU 6.28318531
#define GM_STEPS 5.0
#define GM_GLOW 4.0

// his greens, from white to deep, and the light they add
float3 GmColour(float hot)
{
    return (hot > 0.72 ? float3(236.0, 255.0, 232.0) : hot > 0.45 ? float3(166.0, 250.0, 170.0) : hot > 0.25 ? float3(92.0, 192.0, 128.0) : float3(32.0, 122.0, 92.0)) / 255.0;
}
float3 GmAdded() { return float3(140.0, 255.0, 160.0) / 255.0; }

float3 GmToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float GmStep(float z) { return floor(clamp(z, 0.0, 1.0) * GM_STEPS + 0.5) / GM_STEPS; }
float GmEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float GmHalo(float s, float k) { float z = 1.0 - s / GM_GLOW; return z > 0.0 ? z * z * k : 0.0; }

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale, grass first
float4 GmMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 grassL = GmToLinear(grass), brownL = GmToLinear(brown), paleL = GmToLinear(pale);
    float3 middleL = grassL * 0.6 + brownL * 0.3 + paleL * 0.1;
    float3 overGrass = GmToLinear(min(drawn + (1.0 - a) * grass, 1.0)), overBrown = GmToLinear(min(drawn + (1.0 - a) * brown, 1.0)), overPale = GmToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middle = overGrass * 0.6 + overBrown * 0.3 + overPale * 0.1;
    float3 g = grassL - middleL, b = brownL - middleL, p = paleL - middleL;
    float keep = clamp((dot(g, overGrass - middle) * 0.6 + dot(b, overBrown - middle) * 0.3 + dot(p, overPale - middle) * 0.1)
        / (dot(g, g) * 0.6 + dot(b, b) * 0.3 + dot(p, p) * 0.1), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}
// body: how solid. glow: the light round it. hot: how white
float4 GmLight(float body, float glow, float hot)
{
    float k = GmStep(body), l = GmStep(glow);
    if (k <= 0.0 && l <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = k > 0.0 ? k : l * 120.0 / 255.0;
    return GmMix(min((k > 0.0 ? GmColour(hot) : GmAdded()) * a + GmAdded() * (max(l, k * 0.25) * 55.0 / 255.0), 1.0), a);
}

// a star of light. radius: how far its points reach. points: how many. turn: which way the first one points, in radians, clockwise from
// the right. quad: radius + 6 to every side
float4 GerminateStar(float2 px, float radius, float points, float turn, float t)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float n = floor((a - turn) / GM_TAU * points + 0.5), way = n / points * GM_TAU + turn;
    float along = p.x * cos(way) + p.y * sin(way), across = abs(p.y * cos(way) - p.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    float from = reach * GmEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    if (s <= 0.0) return GmLight(1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t);
    float glow = GmHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    return GmLight(0.0, glow, 0.0);
}

// a ring that breaks up: the rings of its beat, and the waves. radius, wide: now. quad: radius + wide + 6 to every side
float4 GerminateRing(float2 px, float radius, float wide, float t)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float r = length(px), a = r > 0.0 ? atan2(-px.y, px.x) : 0.0;
    float whole = 0.5 + 0.3 * sin(a * 5.0 + 1.0) + 0.2 * sin(a * 11.0 + 3.0);
    if (whole < (t - 0.3) * 1.5) return float4(0.0, 0.0, 0.0, 0.0);
    float off = abs(r - radius), half1 = wide * 0.5 * (0.35 + 1.1 * whole);
    if (off <= half1 && half1 > 0.3) return GmLight(1.0 - t * 0.6, 0.0, off < half1 * 0.45 ? 0.9 - 0.5 * t : 0.45 - 0.3 * t);
    return GmLight(0.0, GmHalo(max(0.0, off - half1), 0.7 * (t < 0.7 ? 1.0 : 1.0 - (t - 0.7) / 0.3) * (1.0 - t * 0.5)), 0.0);
}

// the big flower of light. radius: its full reach, 82. open: how far it has opened, 0 to 1. strong: 0 to 1. turn: how far it has turned, in
// radians, clockwise. quad: 88 to every side
float4 GerminateFlower(float2 px, float radius, float open, float strong, float turn)
{
    if (open <= 0.02 || strong < 0.04) return float4(0.0, 0.0, 0.0, 0.0);
    float r = length(px), a = (r > 0.0 ? atan2(-px.y, px.x) : 0.0) - turn, c = cos(a * 3.0);
    float heart = radius * open * 0.2, s = r - radius * open * (0.34 + 0.66 * pow(c * c, 0.45));
    if (r < heart) return GmLight(strong, 0.0, r < radius * open * 0.13 ? 0.95 : 0.5);
    if (s <= 0.0)
    {
        float q = r / (r - s);
        bool vein = abs(sin(a * 3.0)) * r < 1.2;
        return GmLight(strong * (q > 0.9 ? 0.95 : vein ? 0.7 : 0.42), 0.0, q > 0.9 ? 0.95 : vein ? 0.6 : 0.38);
    }
    return GmLight(0.0, GmHalo(s, 0.8 * strong), 0.0);
}

// germinate_bits.png: bit: the sheet here, its plain numbers. solid: 0 to 1. glow: how much light it adds
float4 GerminateBit(float4 bit, float solid, float glow)
{
    if (bit.a <= 0.0 || solid <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(min(1.0, bit.a * solid), 0.85);
    return GmMix(min(bit.rgb * a + float3(150.0, 220.0, 80.0) / 255.0 * (a * glow), 1.0), a);
}

// on the insect itself, as it beats. own: its screen colour here (red of a hit and all). green: 0 to 1. a screen colour comes back
float3 GerminateBody(float3 own, float green)
{
    if (green <= 0.0) return own;
    float e = min(1.0, dot(own, float3(0.3, 0.5, 0.2)) * 1.1 + 0.1);
    return lerp(own, e > 0.66 ? GmColour(1.0) : e > 0.47 ? GmColour(0.5) : e > 0.24 ? GmColour(0.3) : e > 0.09 ? GmColour(0.0) : float3(8.0, 32.0, 26.0) / 255.0, green);
}

#endif
