// the Iris's light: her sigil on the floor, the star where her shield is hit, and the light on that shield (Tommy's saves, 2027-01-01,
// GD - Iris Light Prompt). every game pixel is worked out on its own, so all of it is on the 64 px grid. only maths in here, nothing
// of Unity's.
//
// px: how far this pixel is from the effect's middle pixel, in whole game pixels, y up

#ifndef IRIS_LIGHT
#define IRIS_LIGHT

#define IL_TAU 6.28318531
#define IL_STEPS 5.0
#define IL_GLOW 4.0

float3 IlToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float IlStep(float z) { return floor(clamp(z, 0.0, 1.0) * IL_STEPS + 0.5) / IL_STEPS; }
float IlEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }

// her colours (screen colours, sRGB) from white to deep. kind: 0 her violet, 1 gold, 2 water
float3 IlColour(float kind, float hot)
{
    float3 c;
    if (kind < 0.5) c = hot > 0.72 ? float3(255.0, 250.0, 255.0) : hot > 0.45 ? float3(222.0, 184.0, 255.0) : hot > 0.25 ? float3(160.0, 100.0, 236.0) : float3(96.0, 46.0, 170.0);
    else if (kind < 1.5) c = hot > 0.72 ? float3(255.0, 252.0, 224.0) : hot > 0.45 ? float3(255.0, 226.0, 120.0) : hot > 0.25 ? float3(246.0, 182.0, 48.0) : float3(178.0, 104.0, 22.0);
    else c = hot > 0.72 ? float3(255.0, 255.0, 255.0) : hot > 0.45 ? float3(152.0, 237.9, 253.1) : hot > 0.25 ? float3(45.4, 189.6, 245.6) : float3(21.6, 115.0, 210.4);
    return c / 255.0;
}
// the light it adds round it
float3 IlAdded(float kind) { return (kind < 0.5 ? float3(176.0, 110.0, 255.0) : kind < 1.5 ? float3(255.0, 200.0, 80.0) : float3(72.0, 201.9, 252.1)) / 255.0; }

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale.
// comes back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays
float4 IlMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 middleL = (IlToLinear(grass) + IlToLinear(brown)) * 0.5;
    float3 middle = (IlToLinear(min(drawn + (1.0 - a) * grass, 1.0)) + IlToLinear(min(drawn + (1.0 - a) * brown, 1.0))) * 0.5;
    float3 apart = IlToLinear(pale) - middleL;
    float keep = clamp(dot(IlToLinear(min(drawn + (1.0 - a) * pale, 1.0)) - middle, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// one layer more over what is drawn already. body: how solid, glow: the light round it, hot: how white
float4 IlOver(float4 under, float kind, float body, float glow, float hot)
{
    float k = IlStep(body), l = IlStep(glow);
    float3 colour = k > 0.0 ? IlColour(kind, hot) : IlAdded(kind);
    float a = k > 0.0 ? k : l * 120.0 / 255.0, light = max(l, k * 0.25);
    return float4(min(under.rgb * (1.0 - a) + colour * a + IlAdded(kind) * (light * 55.0 / 255.0), 1.0), 1.0 - (1.0 - under.a) * (1.0 - a));
}
float IlHalo(float s, float k) { float z = 1.0 - s / IL_GLOW; return z > 0.0 ? z * z * k : 0.0; }

// ---------- the sigil ----------

// six runes of three by three, read along the ring and then towards the middle
float IlRune(float which, float along, float down)
{
    float bits = which < 0.5 ? 341.0 : which < 1.5 ? 403.0 : which < 2.5 ? 378.0 : which < 3.5 ? 189.0 : which < 4.5 ? 398.0 : 313.0;
    return fmod(floor(bits / pow(2.0, floor(down * 3.0 + along + 0.5)) + 0.0001), 2.0);
}

// emblem: iris_emblem.png under this pixel, a screen colour (sRGB) with its alpha, 0 outside the picture; its pixel (32, 32) from the top
// left is the middle one. t: seconds. strong: 1, or less while it fades. quad: 69 x 69
float4 IrisSigil(float2 px, float4 emblem, float t, float strong)
{
    float r = length(px), a = r > 0.0 ? atan2(-px.y, px.x) : 0.0;
    float breath = 1.0 - 0.25 * (0.5 + 0.5 * sin(t / 2.5 * IL_TAU)), k = 0.5 * breath * strong;
    float4 c = float4(0.0, 0.0, 0.0, 0.0);

    // three ripples of water, one after the other
    float whole = 0.5 + 0.3 * sin(a * 5.0 + 1.0) + 0.2 * sin(a * 11.0 + 3.0);
    for (int i = 0; i < 3; i++)
    {
        float z = frac(t * 0.34 + float(i) / 3.0), life = z * 0.95;
        float off = abs(r - lerp(6.0, 29.0, z)), wide = lerp(2.4, 1.0, z) * 0.5 * (0.35 + 1.1 * whole);
        if (whole < (life - 0.3) * 1.5) continue;
        if (off <= wide && wide > 0.3) c = IlOver(c, 2.0, (1.0 - life * 0.6) * strong, 0.0, off < wide * 0.45 ? 0.9 - 0.5 * life : 0.45 - 0.3 * life);
        else c = IlOver(c, 2.0, 0.0, IlHalo(max(0.0, off - wide), 0.7 * (life < 0.7 ? 1.0 : 1.0 - (life - 0.7) / 0.3) * (1.0 - life * 0.5)) * strong, 0.0);
    }

    // it breathes light
    if (r < 29.0) c = IlOver(c, 0.0, 0.0, (1.0 - r / 29.0 * 0.7) * 0.385 * breath * strong, 0.0);

    // her emblem
    float own = emblem.a * min(1.0, k);
    c = float4(c.rgb * (1.0 - own) + emblem.rgb * own, 1.0 - (1.0 - c.a) * (1.0 - own));

    // the golden ring
    float gold = abs(r - 19.88) - 0.8;
    if (gold <= 0.0) c = IlOver(c, 1.0, k * 1.5, 0.0, gold < -0.4 ? 0.6 : 0.35);
    else c = IlOver(c, 1.0, 0.0, IlHalo(gold, 0.9 * k), 0.0);

    // two thin rings with six runes between them, that turn
    float lines = min(abs(r - 29.0), abs(r - 21.5) * 1.25), rune = 0.0;
    if (lines >= 0.62 && r < 27.5 && r > 22.5)
    {
        float part = IL_TAU / 6.0, at = (a - t * 0.1 * IL_TAU) / part, n = floor(at + 0.5);
        float along = floor((at - n) * part * 25.0 + 1.5), down = floor(27.0 - r);
        if (along >= 0.0 && along < 3.0 && down >= 0.0 && down < 3.0) rune = IlRune(n - 6.0 * floor(n / 6.0), along, down);
    }
    if (lines < 0.62) c = IlOver(c, 0.0, k * 1.6, 0.0, 0.5);
    else if (rune > 0.5) c = IlOver(c, 0.0, k * 1.6, 0.0, 0.8);
    else c = IlOver(c, 0.0, 0.0, IlHalo(lines, 0.88 * k), 0.0);

    return c.a > 0.0 || max(c.r, max(c.g, c.b)) > 0.0 ? IlMix(c.rgb, c.a) : float4(0.0, 0.0, 0.0, 0.0);
}

// ---------- a star of light ----------

// radius: how far its points reach, in pixels. points: how many. turn: which way the first one points, in radians, clockwise from the
// right. t: 0 to 1 over its life. kind: its colour, as above. strong: 0 to 1. quad: radius + 6 to every side
float4 IrisStar(float2 px, float radius, float points, float turn, float t, float kind, float strong)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float n = floor((a - turn) / IL_TAU * points + 0.5), way = n / points * IL_TAU + turn;
    float along = p.x * cos(way) + p.y * sin(way), across = abs(p.y * cos(way) - p.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    float from = reach * IlEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    float4 c;
    if (s <= 0.0) c = IlOver(float4(0.0, 0.0, 0.0, 0.0), kind, 1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t);
    else
    {
        float glow = IlHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
        if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
        if (IlStep(glow) <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
        c = IlOver(float4(0.0, 0.0, 0.0, 0.0), kind, 0.0, glow, 0.0);
    }
    // a fainter star covers a little more with its glow, as it does on the page
    if (strong < 1.0 && s > 0.0) c.a = min(1.0, c.a * 175.0 / 120.0);
    c *= strong;
    return IlMix(c.rgb, c.a);
}

// ---------- her shield lights up ----------

// over her own picture. own: her picture here, a screen colour (sRGB) with its alpha. cell: this pixel in her 128 x 128 frame, counted from
// its top left, as drawn (facing left). since: seconds since the hit; it takes 0.2
// comes back as a screen colour and its alpha, for a plain alpha blend
float4 IrisShieldLit(float4 own, float2 cell, float since)
{
    if (since < 0.0 || since >= 0.2 || own.a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    if (cell.x < 34.0 || cell.x >= 70.0 || cell.y < 44.0 || cell.y >= 102.0 || cell.x > 66.0 - (cell.y - 46.0) * 0.12) return float4(0.0, 0.0, 0.0, 0.0);
    float light = own.r * 0.3 + own.g * 0.5 + own.b * 0.2;
    float k = IlStep((1.0 - since / 0.2) * 0.95) * (light > 0.1 ? 1.0 : 0.35);
    return float4(light > 0.42 ? float3(1.0, 0.98039, 1.0) : float3(0.87059, 0.72157, 1.0), k * own.a);
}

#endif
