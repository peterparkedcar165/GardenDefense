// the rest of the Poison Shroom's psychic light (Tommy's saves, 2027-01-01, GD - Poison Shroom Mind Effects Prompt): Neurotoxin on an
// insect, the cast of Mind Control, and an insect that is under it. goes with MindLight.hlsl (GD - Poison Shroom Confusion Prompt),
// whose rings, glow, warp and purple it uses. only maths in here, nothing of Unity's.
//
// px: how far the middle of the pixel being drawn is from the effect's middle pixel, in whole game pixels (64 a tile), y up
// everything that is light comes back for Blend One OneMinusSrcAlpha, in linear colour, as in MindLight.hlsl

#ifndef MIND_EFFECTS
#define MIND_EFFECTS

#include "MindLight.hlsl"

// ---------- a spiral of two arms ----------

// radius: of the spiral. k: how strong. turn: how far it has turned, in turns
float4 MindSpiral(float2 px, float radius, float k, float turn)
{
    if (k <= 0.02 || radius < 2.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float r = length(p);
    float glow = min(MD_GLOW, max(1.0, radius * 0.45));
    if (r > radius + glow) return float4(0.0, 0.0, 0.0, 0.0);
    float a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float q = cos(2.0 * a + r * max(0.5, 5.6 / radius) - turn * MD_TAU);
    if (r <= radius && q > 0.05) return MdPaint(k * min(1.0, (radius - r) / 2.0 + 0.5), 0.0, r < radius * 0.3 ? 0.9 : q > 0.7 ? 0.6 : 0.35);
    return MdPaint(0.0, k * 0.55 * (r <= radius ? 1.0 : 1.0 - (r - radius) / glow), 0.0);
}

// ---------- Neurotoxin ----------

// the poison's colours: his purple, or the green of his spots. light: 0 to 1
float3 NeurotoxinColour(float light, bool green)
{
    if (green) return (light > 0.75 ? float3(228.0, 255.0, 226.0) : light > 0.5 ? float3(120.0, 246.0, 140.0) : light > 0.25 ? float3(46.0, 190.0, 92.0) : float3(16.0, 92.0, 58.0)) / 255.0;
    return (light > 0.75 ? float3(246.0, 226.0, 255.0) : light > 0.5 ? float3(206.0, 130.0, 255.0) : light > 0.25 ? float3(150.0, 60.0, 226.0) : float3(84.0, 26.0, 140.0)) / 255.0;
}

// how strong the pulse of a tick is. since: seconds since the last tick
float NeurotoxinPulse(float since) { float z = 1.0 - clamp(since / 0.5, 0.0, 1.0); return since < 0.0 ? 0.0 : z * z * 0.6; }

// how strong the glow round the insect is (MindGlow's k). on: 0 to 1
float NeurotoxinGlow(float t, float on, float pulse) { return on * (0.42 + 0.12 * sin(t * 3.0) + pulse * 0.6); }

// the ring that runs out of it with a tick. quad: 79 x 79
float4 NeurotoxinRing(float2 px, float since, float t)
{
    float z = since / 0.45;
    if (z < 0.0 || z >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    return MindRing(px, lerp(6.0, 30.0, 1.0 - (1.0 - z) * (1.0 - z)), lerp(2.6, 0.8, z), (1.0 - z) * 0.6, 0.06, t * 6.0, 0.0);
}

// what lies over its skin: the veins, and a flash of purple with each tick. own: its picture here, a screen colour (sRGB) with its
// alpha. map: neurotoxin_veins.png here, as plain numbers. comes back as a screen colour and its alpha, for a plain alpha blend
float4 NeurotoxinSkin(float4 own, float3 map, float t, float on, float pulse)
{
    if (own.a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float much = pulse * 0.5;
    float light = own.r * 0.3 + own.g * 0.5 + own.b * 0.2;
    float3 purple = light > 0.62 ? MdPurple(0.5) : light > 0.34 ? MdPurple(0.3) : light > 0.12 ? MdPurple(0.0) : float3(44.0, 10.0, 84.0) / 255.0;

    float vein = 0.0;
    float3 colour = purple;
    float wide = 0.1466667 + pulse * 0.1;
    // not on its outline
    if (own.a > 0.78 && own.r + own.g + own.b >= 0.2745 && map.r < wide)
    {
        float beat = max(0.5 + 0.5 * sin(map.g * 9.0 - t * 4.0), 0.0);
        vein = floor(on * 0.5 * (0.6 + 0.4 * max(beat, pulse * 1.4)) * MD_STEPS + 0.5) / MD_STEPS;
        colour = NeurotoxinColour(map.r < wide * 0.45 ? 0.5 + 0.42 * max(beat, pulse) : 0.32, map.b > 0.5);
    }
    float a = 1.0 - (1.0 - much) * (1.0 - vein);
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    return float4((colour * vein + purple * much * (1.0 - vein)) / a, a * own.a);
}

// ---------- the cast of Mind Control. t: seconds since it; the insect is his at 0.9 ----------

#define MIND_HIS 0.9

// his hold on the insect (MindWarp's grip, MindGlow's k), and how purple it is (MindTint)
float MindCastGrip(float t) { return t < 0.0 ? 0.0 : t < MIND_HIS ? MdEase(t / 0.5) : 1.0 - MdEase((t - MIND_HIS) / 0.5); }
float MindCastTint(float t) { return t < MIND_HIS ? 0.75 * MindCastGrip(t) : 0.8 * MindCastGrip(t); }
// the glow round him, and how bright his eyes are
float MindCastHisGlow(float t) { return min(1.0, t / 0.12) * (1.0 - MdEase((t - 0.95) / 0.45)); }
float MindCastEyes(float t) { return min(1.0, t / 0.12) * (1.0 - MdEase((t - 0.8) / 0.3)); }

// the spiral behind the insect. quad: 57 x 57
float4 MindCastSpiral(float2 px, float t)
{
    if (t < 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float shut = 1.0 - clamp(t / 0.55, 0.0, 1.0);
    float radius = 21.0 * (t < MIND_HIS ? 1.0 - shut * shut * shut : 1.0 - MdEase((t - MIND_HIS) / 0.22));
    return MindSpiral(px, radius, 0.75 * (t < MIND_HIS ? 1.0 : 1.0 - MdEase((t - MIND_HIS) / 0.2)), t * (1.2 + t));
}

// the three rings that close on it, which: 0, 1 or 2, 0.25 s apart. quad: 93 x 93
float4 MindCastRingClosing(float2 px, float which, float t)
{
    float z = (t - which * 0.25) / 0.4;
    if (z < 0.0 || z >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    return MindRing(px, 35.0 * (1.0 - (0.35 * z + 0.65 * z * z)), lerp(2.4, 4.4, z) * (0.8 + 0.2 * which), min(1.0, z * 5.0) * (0.55 + 0.45 * z), 0.08, t * 16.0 + which * 2.0, 0.25 * z);
}

// the three that open on him. quad: 95 x 95
float4 MindCastRingOpening(float2 px, float which, float t)
{
    float z = (t - which * 0.25) / 0.6;
    if (z <= 0.0 || z >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float r = 1.0 - z;
    return MindRing(px, 37.0 * (0.1 + 0.9 * (1.0 - r * r)), lerp(3.6, 1.0, z), pow(r, 0.8), 0.056, t * 12.0 + which, 0.12 * r);
}

// the three threads from him to the insect. here, from, to: game pixels from the bottom left corner of the quad, y up; here is the
// middle of the pixel being drawn. it reaches out in 0.22 s, and lets go from his end in 0.22 s once the insect is his. quad: both
// ends and 16 px round them
float4 MindCastThread(float2 here, float2 from, float2 to, float t)
{
    float tail = t < MIND_HIS ? 0.0 : MdEase((t - MIND_HIS) / 0.22);
    float head = MdEase(t / 0.22);
    float k = min(1.0, t * 6.0);
    float2 d = float2(to.x - from.x, from.y - to.y);
    float len = length(d);
    if (t <= 0.0 || len < 4.0 || head <= tail || k <= 0.02) return float4(0.0, 0.0, 0.0, 0.0);
    d /= len;
    float2 p = float2(here.x - from.x, from.y - here.y);
    float l = p.x * d.x + p.y * d.y;
    float n = p.y * d.x - p.x * d.y;
    if (l < tail * len || l > head * len) return float4(0.0, 0.0, 0.0, 0.0);
    float held = max(0.0, min(1.0, min(l, len - l) / 14.0));
    float c = 0.0, g = 0.0, hot = 0.0;
    for (int i = 0; i < 3; i++)
    {
        float ph = l / 38.0 * MD_TAU - t * 9.0 + float(i) * MD_TAU / 3.0;
        float slope = 7.0 * held / 38.0 * MD_TAU * cos(ph);
        float s = abs(n - held * 7.0 * sin(ph)) / length(float2(1.0, slope));
        float z = 0.5 + 0.5 * sin(l / 24.0 * MD_TAU - t * 26.0 + float(i) * 2.0);
        if (s < 1.0) { float q = k * (0.55 + 0.45 * z); if (q > c) { c = q; hot = 0.3 + 0.65 * z; } }
        else if (s < 1.0 + MD_GLOW) { float q = 1.0 - (s - 1.0) / MD_GLOW; g = max(g, q * q * 0.6 * k * (0.5 + 0.5 * z)); }
    }
    return MdPaint(c, g, hot);
}

// ---------- an insect under Mind Control. t: seconds, running on ----------

float MindControlledGlow(float t) { return 0.8 * (0.72 + 0.28 * sin(t * 2.6)); }

// the spiral over its head, one turn a second. quad: 29 x 29
float4 MindControlledSpiral(float2 px, float t) { return MindSpiral(px, 8.0, 1.0, frac(t)); }
// how many whole pixels it is raised as it bobs
float MindControlledBob(float t) { return floor(1.2 + 1.2 * sin(t * 2.4) + 0.5); }

// the wave from its mind, one every 2 s. since: seconds since it began. quad: 51 x 51
float4 MindControlledWave(float2 px, float since, float t)
{
    float z = since / 0.8;
    if (z < 0.0 || z >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float r = 1.0 - z;
    return MindRing(px, lerp(4.0, 15.0, 1.0 - r * r), lerp(3.0, 0.8, z), r * 0.9, 0.07, t * 5.0, 0.0);
}

#endif
