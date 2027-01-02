// the Dandelion's lightning in Wind's own colour (Tommy's Lightning 2, 2027-01-01, GD - Dandelion Lightning Prompt): WindLightning draws
// a list of short pieces from WindLightning.cs, WindStar a star of light. every game pixel is worked out on its own, so all of it is on
// the 64 px grid. only maths in here, nothing of Unity's.

#ifndef WIND_LIGHTNING
#define WIND_LIGHTNING

#define WI_TAU 6.28318531
#define WI_MOST 64
#define WI_STEPS 5.0
#define WI_GLOW 4.0

float3 WiToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float WiStep(float z) { return floor(clamp(z, 0.0, 1.0) * WI_STEPS + 0.5) / WI_STEPS; }
float WiEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float WiHalo(float s, float k) { float z = 1.0 - s / WI_GLOW; return z > 0.0 ? z * z * k : 0.0; }

// from its white heart to its edge (screen colours). the second is the game's Wind, #B2EBF2
float3 WiColour(float hot)
{
    return (hot > 0.72 ? float3(226.0, 252.0, 253.0) : hot > 0.45 ? float3(178.0, 235.0, 242.0) : hot > 0.25 ? float3(126.0, 208.0, 216.0) : float3(79.0, 148.0, 132.0)) / 255.0;
}

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale.
// comes back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays
float4 WiMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 middleL = (WiToLinear(grass) + WiToLinear(brown)) * 0.5;
    float3 middle = (WiToLinear(min(drawn + (1.0 - a) * grass, 1.0)) + WiToLinear(min(drawn + (1.0 - a) * brown, 1.0))) * 0.5;
    float3 apart = WiToLinear(pale) - middleL;
    float keep = clamp(dot(WiToLinear(min(drawn + (1.0 - a) * pale, 1.0)) - middle, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// body: how solid. glow: the light round it. hot: how white
float4 WiLight(float body, float glow, float hot)
{
    float3 added = float3(104.0, 206.0, 214.0) / 255.0;
    float k = WiStep(body), l = WiStep(glow);
    if (k <= 0.0 && l <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = k > 0.0 ? k : l * 120.0 / 255.0, light = max(l, k * 0.25);
    return WiMix(min((k > 0.0 ? WiColour(hot) : added) * a + added * (light * 55.0 / 255.0), 1.0), a);
}

// here: the middle of this pixel, in game pixels, in the same place the pieces are counted from. pieces: from x, y to x, y. looks: half
// its thickness, how strong, how white. count: how many. where pieces meet, the nearest one counts, so give one bolt in one list
// (the first and the second one together)
float4 WindLightning(float2 here, float4 pieces[WI_MOST], float4 looks[WI_MOST], int count)
{
    float s = 99.0;
    float2 look = float2(0.0, 0.0);
    for (int i = 0; i < count; i++)
    {
        float2 from = here - pieces[i].xy, way = pieces[i].zw - pieces[i].xy;
        float d = length(from - way * clamp(dot(from, way) / max(0.000001, dot(way, way)), 0.0, 1.0)), off = d - looks[i].x;
        if (off >= s) continue;
        s = off;
        look = float2(looks[i].y, off < -looks[i].x * 0.44 ? looks[i].z : looks[i].z * 0.55);
    }
    if (s > WI_GLOW + 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    return s <= 0.0 ? WiLight(look.x, 0.0, look.y) : WiLight(0.0, WiHalo(s, 0.85 * look.x), 0.0);
}

// a star of light: where the lightning hits, and at the tip of his wand as it gathers. px: how far this pixel is from its middle pixel,
// in whole game pixels, y up
// radius: how far its points reach, in pixels. points: how many. turn: which way the first one points, in radians, clockwise from the
// right. t: 0 to 1 over its life. quad: radius + 6 to every side
float4 WindStar(float2 px, float radius, float points, float turn, float t)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float n = floor((a - turn) / WI_TAU * points + 0.5), way = n / points * WI_TAU + turn;
    float along = p.x * cos(way) + p.y * sin(way), across = abs(p.y * cos(way) - p.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    float from = reach * WiEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    if (s <= 0.0) return WiLight(1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t);
    float glow = WiHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    return WiLight(0.0, glow, 0.0);
}

#endif
