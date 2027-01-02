// the Waterlily's water: her bubbles of any size, the rings they leave, and the ripples in her pond (Tommy's Attack 1 and Skill bubble 1,
// 2027-01-01, GD - Waterlily Water Prompt). every game pixel is worked out on its own, so a bubble that grows is drawn at each size and
// never scaled. only maths in here, nothing of Unity's.

#ifndef WATERLILY_WATER
#define WATERLILY_WATER

#define WL_STEPS 5.0
#define WL_GLOW 3.0

// screen colours (sRGB): nearly white, light, middle, deep, outline, and the light it adds
static const float3 WL_WHITE = float3(1.0, 1.0, 1.0);
static const float3 WL_LIGHT = float3(0.59608, 0.93294, 0.99255);
static const float3 WL_MIDDLE = float3(0.17804, 0.74353, 0.96314);
static const float3 WL_DEEP = float3(0.08471, 0.45098, 0.82510);
static const float3 WL_LINE = float3(0.03843, 0.14980, 0.41020);
static const float3 WL_ADDED = float3(0.28235, 0.79176, 0.98863);

float3 WlToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float WlStep(float z, float steps) { return floor(clamp(z, 0.0, 1.0) * steps + 0.5) / steps; }

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale.
// comes back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays
float4 WlMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 middleL = (WlToLinear(grass) + WlToLinear(brown)) * 0.5;
    float3 middle = (WlToLinear(min(drawn + (1.0 - a) * grass, 1.0)) + WlToLinear(min(drawn + (1.0 - a) * brown, 1.0))) * 0.5;
    float3 apart = WlToLinear(pale) - middleL;
    float keep = clamp(dot(WlToLinear(min(drawn + (1.0 - a) * pale, 1.0)) - middle, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// a round spot of light: is pixel p in it
bool WlSpot(float2 p, float2 at, float r)
{
    return p.x >= floor(at.x - r) && p.x <= at.x + r && p.y >= floor(at.y - r) && p.y <= at.y + r && length(p - at) <= r + 0.15;
}

// px: how far this pixel is from the bubble's middle pixel, in whole game pixels, y up. radius: in game pixels, any number.
// wobble: 0.01 for her attack, 0.02 for her skill. turn: runs on, 5 a second. solid: how little you see through it, 0 to 1.
// quad: radius * (1 + wobble) + 2 to every side
float4 WaterlilyBubble(float2 px, float radius, float wobble, float turn, float solid)
{
    if (radius < 1.2) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float q = length(p), a = q > 0.0 ? atan2(p.y, p.x) : 0.0;
    float edge = radius * (1.0 + wobble * (0.6 * sin(2.0 * a + turn) + 0.4 * sin(3.0 * a - turn * 1.3)));
    float within = edge - q;
    if (within < 0.0) return float4(0.0, 0.0, 0.0, 0.0);

    float d = q / edge, lit = -(p.x * 0.64 + p.y * 0.77) / edge, k;
    float3 colour;
    if (within < 1.0) { colour = WL_LINE; k = 0.9; }
    else if (within < 2.1) { colour = lit > 0.25 || lit < -0.55 ? WL_LIGHT : WL_MIDDLE; k = 0.6 + 0.4 * abs(lit); }
    else
    {
        float z = d * d * 0.8 - lit * 0.15;
        colour = z > 0.8 ? WL_LIGHT : z > 0.34 ? WL_MIDDLE : WL_DEEP;
        k = solid * (0.45 + d * d);
    }
    k = WlStep(k, WL_STEPS * 2.0);

    // the light it catches: a round spot above, a small one next to it, a thin curve below on the other side
    if (q <= edge - 1.0)
    {
        float big = max(0.6, radius * 0.17), sway = sin(turn) * 0.02, from = clamp(a, 0.25, 1.15);
        if (WlSpot(p, float2(-radius * (0.38 + sway), -radius * 0.42), big)) { colour = WL_WHITE; k = 1.0; }
        if (radius > 5.0 && WlSpot(p, float2(-radius * 0.08, -radius * (0.66 + sway)), big * 0.38)) { colour = WL_WHITE; k = 0.95; }
        if (radius > 7.0 && length(p - float2(cos(from), sin(from)) * radius * 0.78) <= 0.3) { colour = WL_WHITE; k = 0.65; }
    }
    return k > 0.0 ? WlMix(colour * k, k) : float4(0.0, 0.0, 0.0, 0.0);
}

// a ring that breaks up as it opens. px: as above. radius, thick: in game pixels. t: 0 to 1 over its life. flat: how high it is against
// its width. quad: radius + thick + 5 to every side, times flat up and down
float4 WaterlilyRing(float2 px, float radius, float thick, float t, float flat)
{
    if (t <= 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y / flat);
    float r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0, up = abs(p.y) / max(1.0, r), off = abs(r - radius);
    float whole = 0.5 + 0.3 * sin(a * 5.0 + 1.0) + 0.2 * sin(a * 11.0 + 3.0);
    if (whole < (t - 0.3) * 1.5) return float4(0.0, 0.0, 0.0, 0.0);
    float wide = thick * 0.5 * (flat < 1.0 ? 0.55 + 0.54 * up : 1.0) * (0.35 + 1.1 * whole);
    float s = (off - wide) * (flat < 1.0 ? lerp(1.0, flat, up) : 1.0);
    float3 colour = WL_ADDED;
    float k = 0.0, light;
    if (s <= 0.0 && wide > 0.3)
    {
        k = WlStep(1.0 - t * 0.6, WL_STEPS);
        light = k * 0.25;
        float hot = off < wide * 0.45 ? 0.9 - 0.5 * t : 0.45 - 0.3 * t;
        colour = hot > 0.72 ? WL_WHITE : hot > 0.45 ? WL_LIGHT : hot > 0.25 ? WL_MIDDLE : WL_DEEP;
    }
    else
    {
        float z = max(0.0, 1.0 - max(0.0, s) / WL_GLOW), fade = t < 0.7 ? 1.0 : 1.0 - (t - 0.7) / 0.3;
        light = WlStep(z * z * 0.7 * fade * (1.0 - t * 0.5), WL_STEPS);
        k = light * 120.0 / 255.0;
    }
    if (light <= 0.0 && k <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    return WlMix(colour * k + WL_ADDED * (light * 55.0 / 255.0), k);
}

// the three rings. since: seconds since it started

// where a bubble bursts. size: that bubble's radius (21 for her attack). life: 0.34 for her attack, 0.3 for the big one, 0.32 round an insect
// quad: 1.25 * size + 11 to every side
float4 WaterlilyPop(float2 px, float size, float since, float life)
{
    float t = since / life;
    return WaterlilyRing(px, size * lerp(0.75, 1.25, 1.0 - (1.0 - t) * (1.0 - t)), lerp(max(2.0, size * 0.16), 1.0, t), t, 1.0);
}

// along the ground as the big bubble lands. size: how far it opens
float4 WaterlilySplash(float2 px, float size, float since)
{
    float t = since / 0.55;
    if (t <= 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    return WaterlilyRing(px, lerp(size * 0.15, size, 1.0 - pow(1.0 - t, 2.4)), lerp(5.0, 1.2, t), t, 0.5);
}

// a ripple in the water she floats in. only where the water marked itself (stencil bit 64). size: 42 or 44
float4 WaterlilyRipple(float2 px, float size, float since)
{
    float t = since / 0.7;
    return WaterlilyRing(px, lerp(10.0, size, 1.0 - (1.0 - t) * (1.0 - t)), lerp(2.4, 1.0, t), t, 0.45);
}

#endif
