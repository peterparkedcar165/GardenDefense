// the psychic light of the Poison Shroom (Tommy's Confusion, 2027-01-01, GD - Poison Shroom Confusion Prompt): rings, the burst as
// it hits, and a body held by his mind: warped, turned purple, with a glow that follows its shape. every game pixel is worked out on
// its own, so all of it is on the 64 px grid. only maths in here, nothing of Unity's.
//
// t: seconds since he attacks. px: how far the middle of the pixel being drawn is from the effect's middle pixel, in whole game
// pixels (64 a tile), y up; (0, 0) is that pixel
// MindRing, MindBurst and MindGlow come back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays

#ifndef MIND_LIGHT
#define MIND_LIGHT

#define MD_TAU 6.28318531
#define MD_STEPS 5.0
#define MD_GLOW 5.0
#define MD_BURST_HALF 43.0
#define MD_SPIKES 10.0
// how far the glow round a body reaches, in pixels
#define MD_REACH 6

float3 MdToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float MdEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }

// his purples, from deep to nearly white
float3 MdPurple(float hot)
{
    return (hot > 0.72 ? float3(255.0, 248.0, 255.0) : hot > 0.45 ? float3(236.0, 189.0, 250.0) : hot > 0.25 ? float3(198.0, 93.0, 245.0) : float3(141.0, 43.0, 204.0)) / 255.0;
}

// c: how strong the line is here. l: how strong the glow is. hot: 0 deep purple to 1 white
float4 MdPaint(float c, float l, float hot)
{
    c = floor(min(1.0, c) * MD_STEPS + 0.5) / MD_STEPS;
    l = floor(min(1.0, l) * MD_STEPS + 0.5) / MD_STEPS;
    if (c <= 0.0 && l <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float3 col = float3(155.0, 40.0, 223.0) / 255.0;
    float a = 150.0 / 255.0 * l;
    if (c > 0.0) { col = MdPurple(hot); a = c; l = max(l, c * 0.35); }
    float3 drawn = col * a + float3(155.0, 34.0, 243.0) / 255.0 * (120.0 / 255.0 * l);

    // the page mixes its light in screen colours, the game in linear ones: the same result over grass, and close over the rest
    float3 grass = float3(0.17380, 0.46947, 0.14642);
    float3 pale = float3(0.99, 0.93, 0.62);
    float3 grassL = float3(0.02552, 0.18686, 0.01880);
    float3 apart = float3(0.97740, 0.84809, 0.34239) - grassL;
    float3 overGrass = MdToLinear(min(drawn + (1.0 - a) * grass, 1.0));
    float3 overPale = MdToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float keep = clamp(dot(overPale - overGrass, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(overGrass - keep * grassL, 0.0, 1.0), 1.0 - keep);
}

// ---------- rings and the burst ----------

// radius: of the ring. thick: its thickness. k: how strong, 0 to 1. wavy: how far it is off a circle. spin: turns it. inside: light in it
float4 MindRing(float2 px, float radius, float thick, float k, float wavy, float spin, float inside)
{
    if (k <= 0.02 || radius < 0.5) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float r = length(p);
    float a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float edge = radius * (1.0 + wavy * (0.6 * sin(4.0 * a + spin) + 0.4 * sin(7.0 * a - spin * 1.3)));
    float s = abs(r - edge);
    float lit = 0.5 + 0.5 * cos(2.0 * a - spin * 0.8);
    float h = max(0.5, thick * 0.5 * (0.6 + 0.4 * lit));
    float c = 0.0, l = 0.0, hot = 0.0;
    if (s <= h) { c = k * (0.55 + 0.45 * lit); hot = (s < h - 0.7 || h < 1.1 ? 0.4 + 0.6 * lit : 0.3) * min(1.0, 0.45 + 0.75 * k); }
    else if (s < h + MD_GLOW) { float q = 1.0 - (s - h) / MD_GLOW; l = q * q * k * 0.8; }
    if (r < edge) l = max(l, inside * k * (0.25 + 0.75 * (r / edge) * (r / edge)));
    return MdPaint(c, l, hot);
}

// one of the two that close on the insect. which: 0 or 1. hit: seconds until the hit lands (0.4). size: 1, or 0.6 on an insect of Crowd
// Control. quad: 93 x 93
float4 MindRingClosing(float2 px, float which, float t, float hit, float size)
{
    float from = which * hit * 0.25;
    if (t < from || t >= hit) return float4(0.0, 0.0, 0.0, 0.0);
    float q = (t - from) / (hit - from);
    return MindRing(px, 35.0 * size * (1.0 - (0.35 * q + 0.65 * q * q)), lerp(2.1, 3.9, q) * (0.5 + 0.5 * size), min(1.0, q * 5.0) * (0.55 + 0.45 * q), 0.08, t * 16.0 + which * 2.0, 0.25 * q);
}

// one of the two that open on him. which: 0 or 1. quad: 107 x 107
float4 MindRingOpening(float2 px, float which, float t)
{
    float q = (t - which * 0.12) / 0.5;
    if (q <= 0.0 || q >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float r = 1.0 - q;
    return MindRing(px, 42.0 * (0.1 + 0.9 * (1.0 - r * r)), lerp(3.4, 1.0, q), (which < 0.5 ? 1.0 : 0.55) * pow(r, 0.8), 0.056, t * 12.0, 0.12 * r);
}

// since: seconds since the hit. it lasts 0.38. size: as above. quad: 101 x 101
float4 MindBurst(float2 px, float since, float size)
{
    float t = since / 0.38;
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float r = length(p);
    float a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float u = 1.0 - t;
    float e = 1.0 - u * u * u;
    float whole = MD_BURST_HALF * size;
    float ring = whole * (0.18 + 0.62 * e);
    float k = pow(u, 0.8);
    float s = abs(r - ring);
    float h = lerp(2.4, 0.7, t) * (0.5 + 0.5 * size);
    float c = 0.0, l = 0.0, hot = 0.0;
    if (s <= h) { c = k; hot = s < h * 0.5 ? 0.95 - 0.75 * t : 0.5 - 0.25 * t; }
    else if (s < h + MD_GLOW) { float q = 1.0 - (s - h) / MD_GLOW; l = q * q * k * 0.8; }

    // the spikes, every other one shorter
    float n = floor((a + 0.3) / MD_TAU * MD_SPIKES + 0.5);
    float at = n / MD_SPIKES * MD_TAU - 0.3;
    float al = p.x * cos(at) + p.y * sin(at);
    float ac = abs(p.y * cos(at) - p.x * sin(at));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5);
    float reach = (odd > 0.5 ? 0.7 : 1.0) * whole * (0.35 + 0.65 * e);
    float from = ring * 0.55 + reach * 0.5 * t;
    float w = 1.7 * (1.0 - (al - from) / max(1.0, reach - from));
    if (al > from && al < reach && ac <= w) { c = max(c, k * 0.95); hot = max(hot, ac < w * 0.45 ? 0.9 : 0.42); }

    // the flash in it
    if (r < ring)
    {
        float f = max(0.0, 1.0 - t * 2.6);
        float z = f * (1.0 - 0.5 * r / ring);
        if (z > 0.55) { c = max(c, z); hot = max(hot, 0.8); }
        l = max(l, max(z, k * 0.25));
    }
    return MdPaint(c, l, hot);
}

// ---------- a body his mind holds ----------

// how strong his hold is, 0 to 1. hit: seconds until the hit lands. after: seconds it takes to let go (0.45)
float MindGrip(float t, float hit, float after) { return t < 0.0 ? 0.0 : t < hit ? MdEase(t / hit) : 1.0 - MdEase((t - hit) / after); }

// how many whole pixels a row of the picture is pushed to the right. row: of the pixel, counted down from 64 rows over the body's middle
float MindWarp(float row, float t, float grip)
{
    float ph = t * 4.0 * MD_TAU;
    return floor(3.0 * grip * (0.75 * sin(row * 0.34 + ph) + 0.25 * sin(row * 0.9 - ph * 1.7)) + 0.5);
}

// the picture's colour as a screen colour (sRGB, not linear), turned purple. much: 0.8 * max(grip * 0.85, after the hit 1 - MdEase(since / 0.45))
float3 MindTint(float3 own, float much)
{
    float light = own.r * 0.3 + own.g * 0.5 + own.b * 0.2;
    float3 purple = light > 0.62 ? MdPurple(0.5) : light > 0.34 ? MdPurple(0.3) : light > 0.12 ? MdPurple(0.0) : float3(44.0, 10.0, 84.0) / 255.0;
    return lerp(own, purple, much);
}

// how far a pixel this much to the side and up is, as the glow counts it
float MindStep(float2 d) { d = abs(d); return max(d.x, d.y) + 0.4 * min(d.x, d.y); }

// the glow round a shape. away: the smallest MindStep to a pixel of it (alpha over 0.157), looking MD_REACH pixels round; only drawn
// where the shape itself isn't. cell: whole pixels, x from 64 left of the body's middle, y down from 64 over it
float4 MindGlow(float away, float2 cell, float t, float k)
{
    if (away > 7.0 || k <= 0.02) return float4(0.0, 0.0, 0.0, 0.0);
    float w = 0.75 + 0.25 * sin(cell.y * 0.5 - t * 16.0 + cell.x * 0.2);
    if (away < 1.2) return MdPaint(k * 0.95, 0.0, 0.35 + 0.3 * w);
    float z = 1.0 - (away - 1.0) / 6.0;
    return z > 0.0 ? MdPaint(0.0, min(1.0, z * 1.15) * k * w, 0.0) : float4(0.0, 0.0, 0.0, 0.0);
}

#endif
