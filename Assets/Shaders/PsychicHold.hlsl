// the Dandelion's psychic hold (Tommy's Psychic hold 2, 2027-01-01, GD - Dandelion Hold Prompt): a beam from his wand to a shot he
// caught, a glow that follows the shape of that shot, a ring and a star as he throws it. every game pixel is worked out on its own, so
// all of it is on the 64 px grid. only maths in here, nothing of Unity's.

#ifndef PSYCHIC_HOLD
#define PSYCHIC_HOLD

#define PS_TAU 6.28318531
#define PS_STEPS 5.0
#define PS_GLOW 4.0

float3 PsToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float PsStep(float z) { return floor(clamp(z, 0.0, 1.0) * PS_STEPS + 0.5) / PS_STEPS; }
float PsEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float PsHalo(float s, float k) { float z = 1.0 - s / PS_GLOW; return z > 0.0 ? z * z * k : 0.0; }

// the colours of his lightning (WindLightning.hlsl), from white to deep (screen colours), and the light it adds
float3 PsColour(float hot)
{
    return (hot > 0.72 ? float3(226.0, 252.0, 253.0) : hot > 0.45 ? float3(178.0, 235.0, 242.0) : hot > 0.25 ? float3(126.0, 208.0, 216.0) : float3(79.0, 148.0, 132.0)) / 255.0;
}
float3 PsAdded() { return float3(104.0, 206.0, 214.0) / 255.0; }

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale.
// comes back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays
float4 PsMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 middleL = (PsToLinear(grass) + PsToLinear(brown)) * 0.5;
    float3 middle = (PsToLinear(min(drawn + (1.0 - a) * grass, 1.0)) + PsToLinear(min(drawn + (1.0 - a) * brown, 1.0))) * 0.5;
    float3 apart = PsToLinear(pale) - middleL;
    float keep = clamp(dot(PsToLinear(min(drawn + (1.0 - a) * pale, 1.0)) - middle, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// one layer more over what is drawn already. body: how solid. glow: the light round it. hot: how white
float4 PsOver(float4 under, float body, float glow, float hot)
{
    float k = PsStep(body), l = PsStep(glow);
    float a = k > 0.0 ? k : l * 120.0 / 255.0, light = max(l, k * 0.25);
    return float4(min(under.rgb * (1.0 - a) + (k > 0.0 ? PsColour(hot) : PsAdded()) * a + PsAdded() * (light * 55.0 / 255.0), 1.0), 1.0 - (1.0 - under.a) * (1.0 - a));
}
float4 PsLight(float body, float glow, float hot)
{
    if (PsStep(body) <= 0.0 && PsStep(glow) <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float4 c = PsOver(float4(0.0, 0.0, 0.0, 0.0), body, glow, hot);
    return PsMix(c.rgb, c.a);
}

// ---------- the beam ----------

// here: the middle of this pixel, in game pixels. from: the tip of his wand. to: the middle of the shot. out: how far it has shot out,
// 0 to 1. strong: 1, and down to 0 as it fades. t: seconds, running on. quad: both ends and 14 px more
float4 PsychicBeam(float2 here, float2 from, float2 to, float out01, float strong, float t)
{
    float2 way = to - from;
    float whole = max(0.001, length(way));
    way /= whole;
    float2 p = here - from;
    float along = dot(p, way), across = abs(p.y * way.x - p.x * way.y);
    float4 c = float4(0.0, 0.0, 0.0, 0.0);

    // a soft beam of light that opens towards the shot
    float u = along / whole;
    if (u >= 0.0 && u <= out01)
    {
        float f = 1.0 - across / lerp(1.5, 12.6, pow(max(u, 0.0), 0.8));
        if (f > 0.0) c = PsOver(c, 0.0, 0.55 * strong * (0.5 + 0.5 * f) * (0.82 + 0.18 * sin(along * 0.22 - t * 16.0)), 0.0);
    }

    // the beam itself: its edge swells and light runs along it
    float l = clamp(along, 0.0, whole * out01), d = length(p - way * l);
    float r = 4.0 * (1.0 + 0.15 * sin(l * 0.19 - t * 14.4)) * min(1.0, 0.35 + l / 14.0);
    if (d <= r)
    {
        float run = max(0.0, sin(l * 0.11 - t * 17.6)), z = d / r - 0.2 * run * run * run;
        c = PsOver(c, strong * 0.9, 0.0, z < 0.34 ? 0.9 : z < 0.62 ? 0.55 : z < 0.9 ? 0.35 : 0.1);
    }
    else c = PsOver(c, 0.0, PsHalo(d - r, 0.9 * strong), 0.0);
    return c.a > 0.0 ? PsMix(c.rgb, c.a) : float4(0.0, 0.0, 0.0, 0.0);
}

// ---------- the glow on the shot ----------

// how bright it is now: it pulses
float PsPulse(float t) { return 1.0 - 0.3 * (0.5 - 0.5 * cos(t * 8.0)); }

// away: how far this pixel is from the nearest pixel of the shot, in game pixels (ShotGlow.cs), 0 on the shot itself. up: 0 to 1 as it
// comes up. quad: the shot and 15 px more to every side. drawn right under the shot
float4 PsychicGlow(float away, float up, float t)
{
    if (away <= 0.0 || up <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float strong = 0.9 * up * PsPulse(t);
    if (away < 1.5) return PsLight(0.8 * up, strong, 0.8);
    if (away < 2.3) return PsLight(0.64 * up, strong, 0.5);
    float z = 1.0 - (away - 1.0) / 13.0;
    return z > 0.0 ? PsLight(0.0, min(1.0, pow(z, 1.3) * 1.15) * strong, 0.0) : float4(0.0, 0.0, 0.0, 0.0);
}

// the light on the shot itself. own: its picture here, a screen colour (sRGB) with its alpha. comes back as a screen colour and its alpha,
// for a plain alpha blend over it
float4 PsychicLit(float4 own, float up, float t)
{
    float light = own.r * 0.3 + own.g * 0.5 + own.b * 0.2;
    return float4(PsColour(light > 0.7 ? 0.9 : light > 0.4 ? 0.5 : 0.3), own.a * 0.35 * up * (0.7 + 0.3 * PsPulse(t)));
}

// ---------- as he throws it ----------

// a ring that breaks up as it opens. px: how far this pixel is from its middle pixel, in whole game pixels, y up. since: seconds. quad: 65 x 65
float4 PsychicRing(float2 px, float since)
{
    float t = since / 0.3;
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float r = length(px), a = r > 0.0 ? atan2(-px.y, px.x) : 0.0;
    float whole = 0.5 + 0.3 * sin(a * 5.0 + 1.0) + 0.2 * sin(a * 11.0 + 3.0);
    if (whole < (t - 0.3) * 1.5) return float4(0.0, 0.0, 0.0, 0.0);
    float off = abs(r - lerp(7.2, 24.0, 1.0 - pow(1.0 - t, 2.2))), wide = lerp(4.0, 1.2, t) * 0.5 * (0.35 + 1.1 * whole);
    if (off <= wide && wide > 0.3) return PsLight(1.0 - t * 0.6, 0.0, off < wide * 0.45 ? 0.9 - 0.5 * t : 0.45 - 0.3 * t);
    return PsLight(0.0, PsHalo(max(0.0, off - wide), 0.7 * (t < 0.7 ? 1.0 : 1.0 - (t - 0.7) / 0.3) * (1.0 - t * 0.5)), 0.0);
}

// a star of light: at the tip of his wand while he holds the shot, and where he throws it. px: as above
// radius: how far its points reach, in pixels. points: how many. turn: which way the first one points, in radians, clockwise from the
// right. t: 0 to 1 over its life. quad: radius + 6 to every side
float4 PsychicStar(float2 px, float radius, float points, float turn, float t)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float n = floor((a - turn) / PS_TAU * points + 0.5), way = n / points * PS_TAU + turn;
    float along = p.x * cos(way) + p.y * sin(way), across = abs(p.y * cos(way) - p.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    float from = reach * PsEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    if (s <= 0.0) return PsLight(1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t);
    float glow = PsHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    return PsLight(0.0, glow, 0.0);
}

#endif
