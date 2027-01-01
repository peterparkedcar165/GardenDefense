// the light of Rhodiola's heal: the beam from her staff to an ally, and the circle at each end (Tommy's Save 1 (B), 2027-01-01,
// GD - Rhodiola Healing Beam Prompt). every game pixel is worked out on its own, so at any angle and length all of it is
// on the 64 px grid. only maths in here, nothing of Unity's.
//
// all places are in game pixels (64 a tile) from the bottom left corner of the quad it is drawn on, y up. px is the middle of
// the pixel being drawn: floor(uv * size) + 0.5
// what comes back is for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays

#ifndef RHODIOLA_HEAL_LIGHT
#define RHODIOLA_HEAL_LIGHT

#define RH_TAU 6.28318531
#define RH_STEPS 5.0
#define RH_GLOW 5.0
#define RH_BEAM_HALF 1.5
#define RH_WIGGLE 4.0
#define RH_WAVE 44.0
#define RH_WAVES_A_SECOND 1.5
#define RH_FLOW 190.0
#define RH_PULSE 0.65
#define RH_CIRCLE_HALF 5.0

float3 RhToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }

// c: how strong the line is here. l: how strong the glow is. hot: 0 green to 1 white
float4 RhPaint(float c, float l, float hot)
{
    c = floor(min(1.0, c) * RH_STEPS + 0.5) / RH_STEPS;
    l = floor(min(1.0, l) * RH_STEPS + 0.5) / RH_STEPS;
    if (c <= 0.0 && l <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);

    hot *= 0.915;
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
    float3 overGrass = RhToLinear(min(drawn + (1.0 - a) * grass, 1.0));
    float3 overPale = RhToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float keep = clamp(dot(overPale - overGrass, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(overGrass - keep * grassL, 0.0, 1.0), 1.0 - keep);
}

// how far thread m is off the straight line, l pixels along it
float RhWave(float l, float len, float m, float t)
{
    float q = l / RH_WAVE * RH_TAU - t * RH_WAVES_A_SECOND * RH_TAU;
    float f = m * RH_TAU * 0.5;
    float held = min(1.0, l / 16.0) * min(1.0, max(0.0, len - l) / 16.0);
    return RH_WIGGLE * held * (0.78 * sin(q + f) + 0.22 * sin(q * 0.57 + t * 2.1 + f * 2.0 + 1.0));
}

// the beam, two threads round each other. tail and head: the part of the way that is lit, 0 her staff, 1 the ally. t: seconds
float4 RhodiolaHealBeam(float2 px, float2 from, float2 to, float tail, float head, float t)
{
    float2 d = float2(to.x - from.x, from.y - to.y);
    float len = length(d);
    if (len < 4.0 || head <= tail) return float4(0.0, 0.0, 0.0, 0.0);
    d /= len;
    float2 p = float2(px.x - from.x, from.y - px.y);
    float l = p.x * d.x + p.y * d.y;
    float n = p.y * d.x - p.x * d.y;
    if (l < tail * len - RH_GLOW || l > head * len + RH_GLOW) return float4(0.0, 0.0, 0.0, 0.0);

    float ll = clamp(l, tail * len, head * len);
    float past = abs(l - ll);
    float c = 0.0, g = 0.0, hot = 0.0;
    for (int i = 0; i < 2; i++)
    {
        float m = float(i);
        float y = RhWave(ll, len, m, t);
        float slope = (RhWave(ll + 1.0, len, m, t) - RhWave(ll - 1.0, len, m, t)) * 0.5;
        float s = length(float2(abs(n - y) / length(float2(1.0, slope)), past));
        float z = 0.5 + 0.5 * sin((ll - t * RH_FLOW) / 46.0 * RH_TAU + m * 2.1);
        float lit = 1.0 - RH_PULSE + RH_PULSE * z * z * (3.0 - 2.0 * z);
        float back = cos(ll / RH_WAVE * RH_TAU - t * RH_WAVES_A_SECOND * RH_TAU + m * RH_TAU * 0.5) < 0.0 ? 0.72 : 1.0;
        float h = max(0.5, RH_BEAM_HALF * (0.7 + 0.3 * lit));
        if (s <= h)
        {
            float b = (0.5 + 0.5 * lit) * back + 0.1;
            if (b > c) { c = b; hot = (h - s >= 0.9 || h < 1.1 ? 0.3 + 0.7 * lit : 0.32) * back; }
        }
        else if (s < h + RH_GLOW)
        {
            float q = 1.0 - (s - h) / RH_GLOW;
            g = max(g, q * q * 0.72 * (0.5 + 0.5 * lit) * back);
        }
    }
    return RhPaint(c, g, hot);
}

// a circle with petals that turns. middle: the middle of a pixel. wide: 0 shut to 1 open. side: 1 on her staff, -1 on the ally
float4 RhodiolaHealCircle(float2 px, float2 middle, float wide, float side, float t)
{
    if (wide <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x - middle.x, middle.y - px.y);
    float r = length(p);
    float a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float radius = RH_CIRCLE_HALF * wide * (1.0 + 0.08 * sin(t * RH_TAU * 1.1 + side));
    float turn = t * 0.5 * RH_TAU * side / 8.0 * 3.0;
    float lit = 0.55 + 0.45 * cos(2.0 * a - turn * 2.0 - t * 5.0 * side);
    float c = 0.0, l = 0.0, hot = 0.0;

    float s = abs(r - radius * (1.0 + 0.08 * cos(8.0 * (a - turn))));
    if (s <= 1.0) { c = wide * (0.45 + 0.55 * lit); hot = 0.35 + 0.65 * lit; }
    else if (s < 1.0 + RH_GLOW) { float q = 1.0 - (s - 1.0) / RH_GLOW; l = q * q * 0.75 * wide; }

    // the light inside it, and its bright middle
    float fill = side > 0.0 ? 0.4 : 0.1;
    if (r < radius) { float q = r / radius; l = max(l, fill * wide * (1.0 - 0.75 * q * q) * (0.85 + 0.15 * sin(t * 9.0))); }
    if (r < 1.5 + 0.6 * sin(t * 8.0)) { c = max(c, wide); hot = 1.0; }
    return RhPaint(c, l, hot);
}

#endif
