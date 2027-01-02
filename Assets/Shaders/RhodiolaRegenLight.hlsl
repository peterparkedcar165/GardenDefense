// the blossom of light flat on the ground under a plant with Rejuvenating Burgeon (Tommy's Save 2 (D), 2027-01-01,
// GD - Rhodiola Regeneration Prompt). every game pixel is worked out on its own, so all of it is on the 64 px grid.
// only maths in here, nothing of Unity's.
//
// all places are in game pixels (64 a tile) from the bottom left corner of the quad it is drawn on, y up. px is the middle of
// the pixel being drawn: floor(uv * size) + 0.5
// what comes back is for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays

#ifndef RHODIOLA_REGEN_LIGHT
#define RHODIOLA_REGEN_LIGHT

#define RG_TAU 6.28318531
#define RG_STEPS 5.0
#define RG_GLOW 4.0
#define RG_HALF_WIDTH 25.0
#define RG_FLAT 0.42
#define RG_PETALS 6.0
#define RG_CUT 0.4
#define RG_TURNS_A_SECOND 0.08
#define RG_STRENGTH 0.85
#define RG_LIGHTS_UP 0.45
#define RG_WAVE 0.4

float3 RgToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }

// c: how strong the line is here. l: how strong the glow is. hot: 0 green to 1 white
float4 RgPaint(float c, float l, float hot)
{
    c = floor(min(1.0, c) * RG_STEPS + 0.5) / RG_STEPS;
    l = floor(min(1.0, l) * RG_STEPS + 0.5) / RG_STEPS;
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
    float3 overGrass = RgToLinear(min(drawn + (1.0 - a) * grass, 1.0));
    float3 overPale = RgToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float keep = clamp(dot(overPale - overGrass, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(overGrass - keep * grassL, 0.0, 1.0), 1.0 - keep);
}

// where a point on the ground is against the edge of a blossom: 1 on it, less inside, more outside
float RgEdge(float2 p, float radius, float turn)
{
    float y = p.y / RG_FLAT;
    float r = length(float2(p.x, y));
    float a = r > 0.0 ? atan2(y, p.x) : 0.0;
    float c = cos(RG_PETALS * 0.5 * (a - turn));
    float petal = pow((c * c + 0.03) / 1.03, 0.38);
    return r / (radius * (1.0 - RG_CUT * (1.0 - petal)));
}

// one blossom's outline. strong: 0 to 1. h: half its thickness. lit: the light going round. beat: 1 as a heal lands. into best: x line, y glow, z white
void RgLine(float2 p, float radius, float turn, float strong, float h, float lit, float beat, inout float3 best)
{
    float f = RgEdge(p, radius, turn);
    float2 slope = float2(
        RgEdge(p + float2(1.0, 0.0), radius, turn) - RgEdge(p - float2(1.0, 0.0), radius, turn),
        RgEdge(p + float2(0.0, 1.0), radius, turn) - RgEdge(p - float2(0.0, 1.0), radius, turn));
    float s = abs(f - 1.0) / max(0.35 / radius, length(slope) * 0.5);
    if (s <= h)
    {
        float b = strong * (0.5 + 0.35 * lit + 0.5 * beat);
        if (b > best.x) { best.x = b; best.z = min(1.0, 0.28 + 0.5 * lit + 0.5 * beat); }
    }
    else if (s < h + RG_GLOW)
    {
        float q = 1.0 - (s - h) / RG_GLOW;
        best.y = max(best.y, q * q * strong * (0.45 + 0.25 * lit + 0.5 * beat));
    }
}

// one of the rings that open: z is how far it is through its life
void RgRing(float2 p, float wide, float turn, float z, float strength, float lit, float beat, inout float3 best)
{
    if (z < 0.0 || z >= 1.0) return;
    float strong = pow(1.0 - z, 0.8) * (1.0 + 0.5 * max(0.0, 1.0 - z * 6.0)) * strength;
    float radius = max(1.0, wide * lerp(0.4, 1.0, 1.0 - pow(1.0 - z, 7.0)));
    RgLine(p, radius, turn, strong, lerp(1.4, 0.6, z), lit, beat, best);
}

// middle: the middle of a pixel. t: seconds since the regeneration began. left: 1, going down to 0 once it is over.
// heals: how many heals have landed. age: seconds since the last one, or since it began while there is none yet.
// every: seconds between two heals
float4 RhodiolaRegenBlossom(float2 px, float2 middle, float t, float left, float heals, float age, float every)
{
    if (t < 0.0 || left <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x - middle.x, middle.y - px.y);
    float shut = 1.0 - clamp(t / 0.45, 0.0, 1.0);
    float wide = max(1.5, RG_HALF_WIDTH * (1.0 - shut * shut * shut));
    float turn = t * RG_TURNS_A_SECOND * RG_TAU;
    float strength = RG_STRENGTH * left;
    float since = min(1.0, age / every);
    float fade = 1.0 - min(1.0, since / 0.85);
    float beat = heals < 0.5 ? 0.0 : fade * fade * RG_LIGHTS_UP;
    float round = length(p) > 0.0 ? atan2(p.y / RG_FLAT, p.x) : 0.0;
    float lit = 0.45 + 0.55 * (0.5 + 0.5 * cos(round * 2.0 - t * RG_TAU * 0.5));

    float3 best = float3(0.0, 0.0, 0.0);
    RgRing(p, wide, turn + heals * 0.5, age / every * 0.5, strength, lit, beat, best);
    if (heals > 0.5) RgRing(p, wide, turn + (heals - 1.0) * 0.5, (age / every + 1.0) * 0.5, strength, lit, beat, best);

    // the thin ring that runs outwards with each heal
    if (heals > 0.5 && since < 1.0)
    {
        float w = 1.0 - since;
        RgLine(p, wide * lerp(0.75, 1.4, 1.0 - w * w), turn, RG_WAVE * pow(w, 1.2) * strength, 0.5, lit, beat, best);
    }
    return RgPaint(best.x, best.y, best.z);
}

#endif
