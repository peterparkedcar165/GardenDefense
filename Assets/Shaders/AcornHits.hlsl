// the light where the Acorn Knight's sword and shield hit (Tommy's saves, 2027-01-01, GD - Acorn Knight Hits Prompt): a star of
// light, and sparks. every game pixel is worked out on its own, so all of it is on the 64 px grid. only maths in here, nothing of Unity's.
//
// px: how far the middle of the pixel being drawn is from the effect's middle pixel, in whole game pixels (64 a tile), y up
// both come back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays

#ifndef ACORN_HITS
#define ACORN_HITS

#define AK_TAU 6.28318531
#define AK_STEPS 5.0
#define AK_GLOW 4.0

float3 AkToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float AkEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }

// the golds of his slash, from white to brown
float3 AkGold(float hot)
{
    return (hot > 0.72 ? float3(255.0, 249.0, 232.0) : hot > 0.45 ? float3(255.0, 228.0, 152.0) : hot > 0.25 ? float3(239.0, 192.0, 104.0) : float3(207.0, 133.0, 66.0)) / 255.0;
}

// a colour drawn with alpha a, then light added on top. the page mixes in screen colours, the game in linear ones: this is the mix that
// comes closest over grass, over his brown and the insects, and over the pale of his slash
float4 AkMix(float3 colour, float a, float3 added)
{
    float3 drawn = colour * a + added;
    float3 grass = float3(0.17380, 0.46947, 0.14642);
    float3 brown = float3(0.48, 0.24, 0.12);
    float3 pale = float3(0.99, 0.93, 0.62);
    float3 grassL = AkToLinear(grass);
    float3 brownL = AkToLinear(brown);
    float3 paleL = AkToLinear(pale);
    float3 overGrass = AkToLinear(min(drawn + (1.0 - a) * grass, 1.0));
    float3 overBrown = AkToLinear(min(drawn + (1.0 - a) * brown, 1.0));
    float3 overPale = AkToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middleL = (grassL + brownL) * 0.5;
    float3 middle = (overGrass + overBrown) * 0.5;
    float3 apart = paleL - middleL;
    float keep = clamp(dot(overPale - middle, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// ---------- the star ----------

// radius: how far its points reach, in pixels. points: how many. turn: which way the first one points, in radians, counter clockwise
// from the right. t: 0 to 1 over its life. lean: 0 for an even star; 1 if the points that look away from 'turn' are shorter
float4 AcornStar(float2 px, float radius, float points, float turn, float t, float lean)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float u = 1.0 - t;
    float e = 1.0 - u * u * u;
    float heart = radius * 0.34 * pow(u, 1.3);
    float r = length(px);
    float th = r > 0.0 ? atan2(px.y, px.x) : 0.0;
    // not wrapped round on purpose: with an odd number of points it makes one long one next to the first
    float n = floor((th - turn) / AK_TAU * points + 0.5);
    float an = n / points * AK_TAU + turn;
    float along = px.x * cos(an) + px.y * sin(an);
    float across = abs(px.y * cos(an) - px.x * sin(an));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5);
    float reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    if (lean > 0.5) reach *= 0.45 + 0.55 * clamp(cos(an - turn) * 0.8 + 0.55, 0.0, 1.0);
    float from = reach * AkEase((t - 0.15) / 0.85) * 0.92;
    float w = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - w : 99.0;
    if (r < heart) s = min(s, r - heart);

    if (s <= 0.0)
        return AkMix(AkGold(r < heart * 0.75 || across < w * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t), 1.0, float3(232.0, 126.0, 38.0) / 255.0 * (90.0 / 255.0 * floor(0.25 * AK_STEPS + 0.5) / AK_STEPS));

    float z = 1.0 - min(s, max(0.0, r - radius * 0.5)) / AK_GLOW;
    float glow = z > 0.0 ? z * z * 0.7 * u : 0.0;
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    glow = floor(min(1.0, glow) * AK_STEPS + 0.5) / AK_STEPS;
    if (glow <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    return AkMix(float3(243.0, 163.0, 58.0) / 255.0, 120.0 / 255.0 * glow, float3(232.0, 126.0, 38.0) / 255.0 * (90.0 / 255.0 * glow));
}

// ---------- a spark ----------

// one spark, a white head with a tail of a few pixels against its way. quad: 17 x 17, its middle pixel the one the spark is in
// (floor of its place in game pixels). inside: how far into that pixel it is, 0 to 1, rounded in here to quarters, so it glides
// speed: where it goes, pixels a second, y up. light: 0 to 1
float4 AcornSpark(float2 px, float2 inside, float2 speed, float light)
{
    float v = length(speed);
    if (light <= 0.0 || v <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 way = speed / v;
    float2 f = floor(inside * 4.0 + 0.5) / 4.0;
    float n = min(6.0, ceil(v * 0.022));
    float sum = 0.0;
    float3 colour = float3(0.0, 0.0, 0.0);
    for (int j = 0; j <= 6; j++)
    {
        float k = float(j);
        if (k > n) break;
        float2 at = floor(-way * k + 0.5) + f;
        // shared over the four pixels it touches
        float2 d = 1.0 - min(abs(px - at), 1.0);
        float w = d.x * d.y * (j == 0 ? 1.0 : 1.0 - k / (n + 2.0));
        colour += w * (j == 0 ? float3(255.0, 252.0, 240.0) / 255.0 : AkGold(k < n * 0.5 ? 0.5 : 0.1));
        sum += w;
    }
    if (sum < 0.01) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(min(1.0, sum) * light, 0.85);
    return AkMix(colour / sum, a, float3(255.0, 140.0, 40.0) / 255.0 * (a * 0.25));
}

#endif
