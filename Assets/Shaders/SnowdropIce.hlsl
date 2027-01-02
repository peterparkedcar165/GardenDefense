// the Snowdrop's ice: his snowball, his Snow Mark, his Ice Beam and his Snow Bond (Tommy's Snowball 1, Snow Mark 2, Ice Beam 1 and Snow
// Bond 1, 2027-01-02, GD - Snowdrop Ice Prompt). every game pixel is worked out on its own, so all of it is on the 64 px grid. only maths
// in here, nothing of Unity's. px: how far this pixel is from the effect's middle pixel, in whole game pixels, y up. t: seconds, running on,
// if it says nothing else. all of them come back for Blend One OneMinusSrcAlpha, in linear colour

#ifndef SNOWDROP_ICE
#define SNOWDROP_ICE

#define SN_TAU 6.28318531
#define SN_PUFFS 32
#define SN_STEPS 5.0
#define SN_GLOW 4.0

float3 SnToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float SnStep(float z) { return floor(clamp(z, 0.0, 1.0) * SN_STEPS + 0.5) / SN_STEPS; }
float SnEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float SnHalo(float s, float k) { float z = 1.0 - s / SN_GLOW; return z > 0.0 ? z * z * k : 0.0; }
float SnHash(float2 p) { float3 q = frac(float3(p.x, p.y, p.x) * 0.1031); q += dot(q, float3(q.y, q.z, q.x) + 33.33); return frac((q.x + q.y) * q.z); }
float SnNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(SnHash(i), SnHash(i + float2(1.0, 0.0)), f.x), lerp(SnHash(i + float2(0.0, 1.0)), SnHash(i + float2(1.0, 1.0)), f.x), f.y);
}

// his ice, screen colours: white, light, middle, deep, outline, and the light it adds
#define SN_W (float3(255.0, 255.0, 255.0) / 255.0)
#define SN_L (float3(182.5, 231.8, 255.0) / 255.0)
#define SN_M (float3(89.3, 186.7, 249.9) / 255.0)
#define SN_D (float3(42.1, 115.2, 201.2) / 255.0)
#define SN_O (float3(14.5, 45.0, 92.0) / 255.0)
#define SN_G (float3(76.4, 194.8, 255.0) / 255.0)
float3 SnColour(float hot) { return hot > 0.72 ? SN_W : hot > 0.45 ? SN_L : hot > 0.25 ? SN_M : SN_D; }

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale, grass first
float4 SnMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 grassL = SnToLinear(grass), brownL = SnToLinear(brown), paleL = SnToLinear(pale);
    float3 middleL = grassL * 0.6 + brownL * 0.3 + paleL * 0.1;
    float3 overGrass = SnToLinear(min(drawn + (1.0 - a) * grass, 1.0)), overBrown = SnToLinear(min(drawn + (1.0 - a) * brown, 1.0)), overPale = SnToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middle = overGrass * 0.6 + overBrown * 0.3 + overPale * 0.1;
    float3 g = grassL - middleL, b = brownL - middleL, p = paleL - middleL;
    float keep = clamp((dot(g, overGrass - middle) * 0.6 + dot(b, overBrown - middle) * 0.3 + dot(p, overPale - middle) * 0.1)
        / (dot(g, g) * 0.6 + dot(b, b) * 0.3 + dot(p, p) * 0.1), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// one layer more over what is drawn already. body: how solid. glow: the light round it. hot: how white
float4 SnOver(float4 under, float body, float glow, float hot)
{
    float k = SnStep(body), l = SnStep(glow);
    float a = k > 0.0 ? k : l * 120.0 / 255.0, light = max(l, k * 0.25);
    return float4(min(under.rgb * (1.0 - a) + (k > 0.0 ? SnColour(hot) : SN_G) * a + SN_G * (light * 55.0 / 255.0), 1.0), 1.0 - (1.0 - under.a) * (1.0 - a));
}
float4 SnLight(float body, float glow, float hot)
{
    if (SnStep(body) <= 0.0 && SnStep(glow) <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float4 c = SnOver(float4(0.0, 0.0, 0.0, 0.0), body, glow, hot);
    return SnMix(c.rgb, c.a);
}

// how far p is from the line a to b
float SnLine(float2 p, float2 a, float2 b)
{
    float2 from = p - a, way = b - a;
    return length(from - way * clamp(dot(from, way) / max(0.000001, dot(way, way)), 0.0, 1.0));
}

// ---------- small pieces ----------

// light in a round spot
float SnSpot(float2 px, float radius, float strong) { float z = length(px) / radius; return z < 1.0 ? strong * pow(1.0 - z, 1.2) : 0.0; }
// quad: radius to every side
float4 IceSpot(float2 px, float radius, float strong) { return SnLight(0.0, SnSpot(px, radius, strong), 0.0); }

// a star of light: how solid, glow, how white
float3 SnStar(float2 px, float radius, float points, float turn, float t)
{
    if (t < 0.0 || t >= 1.0) return float3(0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float n = floor((a - turn) / SN_TAU * points + 0.5), way = n / points * SN_TAU + turn;
    float along = p.x * cos(way) + p.y * sin(way), across = abs(p.y * cos(way) - p.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    float from = reach * SnEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    if (s <= 0.0) return float3(1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t);
    float glow = SnHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    return float3(0.0, glow, 0.0);
}
// radius: how far its points reach. points: how many. turn: which way the first one points, in radians, clockwise from the right.
// t: 0 to 1 over its life. quad: radius + 6 to every side
float4 IceStar(float2 px, float radius, float points, float turn, float t) { float3 s = SnStar(px, radius, points, turn, t); return SnLight(s.x, s.y, s.z); }

// a ring that breaks up. radius, wide: now. t: 0 to 1, how far it has broken up. quad: radius + wide + 6 to every side
float4 IceRing(float2 px, float radius, float wide, float t)
{
    float r = length(px), a = r > 0.0 ? atan2(-px.y, px.x) : 0.0;
    float whole = 0.5 + 0.3 * sin(a * 5.0 + 1.0) + 0.2 * sin(a * 11.0 + 3.0);
    if (whole < (t - 0.3) * 1.5) return float4(0.0, 0.0, 0.0, 0.0);
    float off = abs(r - radius), half1 = wide * 0.5 * (0.35 + 1.1 * whole);
    if (off <= half1 && half1 > 0.3) return SnLight(1.0 - t * 0.6, 0.0, off < half1 * 0.45 ? 0.9 - 0.5 * t : 0.45 - 0.3 * t);
    return SnLight(0.0, SnHalo(max(0.0, off - half1), 0.7 * (t < 0.7 ? 1.0 : 1.0 - (t - 0.7) / 0.3) * (1.0 - t * 0.5)), 0.0);
}

// a snowflake of light: how solid, glow, how white
float3 SnFlake(float2 px, float radius, float turn, float thick, float strong, float flat1, float grown)
{
    if (strong <= 0.03 || grown <= 0.0) return float3(0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y), squash = float2(1.0, flat1);
    float s = 99.0, reach = radius * grown, w = thick, hot = 1.0, thin = max(1.0, thick * 0.8);
    for (int n = 0; n < 6; n++)
    {
        float a = turn + float(n) * SN_TAU / 6.0;
        float2 way = float2(cos(a), sin(a));
        float d = SnLine(p, way * min(1.5, reach) * squash, way * reach * squash) - thick * 0.5;
        if (d < s) { s = d; w = thick; hot = 1.0; }
        for (int q = 0; q < 2; q++)
        {
            float at = q == 0 ? 0.42 : 0.72, l = radius * (q == 0 ? 0.3 : 0.24) * min(1.0, (grown - at) * 4.0);
            if (l <= 0.0) continue;
            float2 b = way * radius * at * squash;
            for (int side = -1; side <= 1; side += 2)
            {
                float c = a + float(side) * 1.05;
                d = SnLine(p, b, b + float2(cos(c), sin(c)) * l * squash) - thin * 0.5;
                if (d < s) { s = d; w = thin; hot = 0.85; }
            }
        }
    }
    return s <= 0.0 ? float3(strong, 0.0, s < -w * 0.22 ? hot : hot * 0.55) : float3(0.0, SnHalo(s, 0.85 * strong), 0.0);
}
// turn: in radians. thick: of its arms. strong: 0 to 1. flat: 1 upright, 0.5 lying on the ground. grown: 0 to 1
// quad: radius + 6 to every side
float4 IceFlake(float2 px, float radius, float turn, float thick, float strong, float flat1, float grown)
{
    float3 s = SnFlake(px, radius, turn, thick, strong, flat1, grown);
    return SnLight(s.x, s.y, s.z);
}

// what he throws (Tommy's new Snowball 1, 2027-01-02): a shard of ice, 15 px long, that points where it flies, with a snowflake of light
// that spins on it, 14 px across, and cold light round both. way: where it flies, y up, of length 1. quad: 18 px to every side
float4 IceShot(float2 px, float2 way, float t)
{
    float4 c = SnOver(float4(0.0, 0.0, 0.0, 0.0), 0.0, SnSpot(px, 10.4, 0.45), 0.0);
    // the shard, lit from the top left. its back end is 7 px behind the middle
    float2 from = px + floor(way * 6.84 + 0.5) + float2(0.01, 0.0);
    float along = dot(from, way), across = (from.x * way.y - from.y * way.x) * (0.6 * way.y + 0.8 * way.x > 0.0 ? -1.0 : 1.0), u = clamp(along / 15.2, 0.0, 1.0);
    float half1 = 2.0 * (u < 0.3 ? lerp(0.75, 1.0, u / 0.3) : 1.0 - (u - 0.3) / 0.7);
    if (along >= -1.0 && along <= 15.8 && abs(across) <= half1 + 1.0)
    {
        bool in1 = abs(across) <= half1 && along >= 0.0 && along <= 15.2;
        c = float4(!in1 ? SN_O : across > half1 * 0.3 ? SN_W : across > half1 * -0.25 ? SN_L : across > half1 * -0.7 ? SN_M : SN_D, 1.0);
    }
    float3 flake = SnFlake(px, 7.0, t * 12.0, 1.6, 1.0, 1.0, 1.0);
    c = SnOver(c, flake.x, flake.y, flake.z);
    return c.a > 0.0 ? SnMix(c.rgb, c.a) : float4(0.0, 0.0, 0.0, 0.0);
}

// soft snow: round puffs that run into each other, torn at the edge. here: this pixel, in whole game pixels of the world, y up.
// puffs: x, y (counted the same way), radius, strength, from IcePuffs. solid: 0.8, and 0.6 for the mist at a marked insect's feet
// quad: holds every puff
float4 IceFog(float2 here, float4 puffs[SN_PUFFS], int count, float t, float solid)
{
    float f = 0.0, u = 0.0;
    for (int i = 0; i < count; i++)
    {
        float2 d = here + 0.5 - puffs[i].xy;
        float q = 1.0 - dot(d, d) / (puffs[i].z * puffs[i].z);
        if (q <= 0.0) continue;
        float e = q * puffs[i].w * (1.0 - f);
        f += e;
        u += e * (d.y + 0.5) / puffs[i].z;
    }
    if (f <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float v = f * (0.62 + 0.76 * SnNoise(float2(here.x * 0.19, -here.y * 0.19 - t * 2.2))), a = SnStep(v * 1.5) * solid;
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float lit = u / f + v * 0.3;
    return SnMix((lit > 0.34 ? SN_W : lit > -0.05 ? SN_L : SN_M) * a, a);
}

// snow_bits.png: bit: the sheet here, its plain numbers. solid: 0 to 1. glow: how much light it adds, 0.05 to 0.25
float4 IceBit(float4 bit, float solid, float glow)
{
    if (bit.a <= 0.0 || solid <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(min(1.0, bit.a * solid), 0.85);
    return SnMix(min(bit.rgb * a + SN_G * (a * glow), 1.0), a);
}

// ---------- the Ice Beam ----------

// the two threads that twist round it, those in front or those behind
float4 SnTwist(float4 c, float along, float across, float whole, float t, bool front)
{
    float s = 99.0, first = floor(along / 2.5) - 3.0;
    for (int z = 0; z < 2; z++)
        for (int i = 0; i < 7; i++)
        {
            float l0 = (first + float(i)) * 2.5, l1 = l0 + 2.5;
            if (l0 < 0.0 || l1 > whole) continue;
            float a0 = l0 * 0.085 - t * 14.4 + float(z) * 3.14159265, a1 = a0 + 0.2125;
            if ((cos(a0) > 0.0) != front || (cos(a1) > 0.0) != front) continue;
            s = min(s, SnLine(float2(along, across), float2(l0, sin(a0) * 6.9 * min(1.0, l0 / 14.0)), float2(l1, sin(a1) * 6.9 * min(1.0, l1 / 14.0))) - 0.85);
        }
    if (s > SN_GLOW) return c;
    float strong = front ? 1.0 : 0.55, hot = front ? 1.0 : 0.6;
    return s <= 0.0 ? SnOver(c, strong, 0.0, s < -0.374 ? hot : hot * 0.55) : SnOver(c, 0.0, SnHalo(s, 0.85 * strong), 0.0);
}

// here, from, to: this pixel, the ball in his hands and where it stops, in game pixels, y up. out01: how far it has shot out, 0 to 1
// quad: both ends and 28 px more to every side
float4 IceBeam(float2 here, float2 from, float2 to, float out01, float t)
{
    float2 way = to - from;
    float whole = max(1.0, length(way) * out01);
    way /= max(0.001, length(way));
    // across: to the right of its way, as the page counts it
    float2 p = here - from;
    float along = dot(p, way), across = p.x * way.y - p.y * way.x;
    float4 c = float4(0.0, 0.0, 0.0, 0.0);

    // cold light that opens
    float u = along / whole;
    if (u >= 0.0 && u <= 1.0)
    {
        float f = 1.0 - abs(across) / lerp(9.1, 26.0, u);
        if (f > 0.0) c = SnOver(c, 0.0, 0.3 * min(1.0, min(u * 8.0, (1.0 - u) * 9.0)) * (0.35 + 0.65 * f) * (0.85 + 0.15 * sin(along * 0.2 - t * 15.0)), 0.0);
    }
    c = SnTwist(c, along, across, whole, t, false);

    // the beam itself
    float l = clamp(along, 0.0, whole), d = length(p - way * l);
    float r = 6.0 * (0.96 + 0.04 * sin(t * 30.0)) * (1.0 + 0.15 * sin(l * 0.19 - t * 14.4));
    if (d <= r)
    {
        float run = max(0.0, sin(l * 0.11 - t * 17.6)), z = d / r - 0.2 * run * run * run;
        c = SnOver(c, 0.95, 0.0, z < 0.38 ? 0.95 : z < 0.64 ? 0.6 : z < 0.9 ? 0.35 : 0.1);
    }
    else c = SnOver(c, 0.0, SnHalo(d - r, 0.9), 0.0);
    c = SnTwist(c, along, across, whole, t, true);

    // the ball in his hands
    float ball = 8.0 * (1.0 + 0.06 * sin(t * 22.0)), e = length(p) / ball;
    c = SnOver(c, 0.0, SnSpot(p, ball + 9.0, 0.7), 0.0);
    float3 star = SnStar(floor(p + 0.5), ball * 1.5, 4.0, t * 1.5, 0.3);
    c = SnOver(c, star.x, star.y, star.z);
    if (e <= 1.0) c = SnOver(c, 1.0, 0.0, e < 0.7 ? 1.0 : e < 0.9 ? 0.6 : 0.35);
    return c.a > 0.0 ? SnMix(c.rgb, c.a) : float4(0.0, 0.0, 0.0, 0.0);
}

// ---------- the Snow Bond ----------

// how far it sways to its side, s px along a bond that is whole px long (SnowBond.Sway in SnowdropIce.cs)
float SnSway(float s, float whole, float t) { float u = s / whole; return sin(u * 7.0 - t * 2.2) * 24.0 * u * (1.0 - u); }

// two threads that twist, from a (his feet) to b (the other plant's). grown: 0 to 1, from his end. strong: 0 to 1
// quad: both ends and 18 px more to every side. it may be turned along the bond, here is rounded to whole game pixels either way
float4 IceThreads(float2 here, float2 a, float2 b, float grown, float strong, float t)
{
    float2 way = b - a;
    float whole = max(1.0, length(way));
    way /= whole;
    float along = dot(here - a, way), across = (here.x - a.x) * way.y - (here.y - a.y) * way.x;
    float s = 99.0, first = floor(along / 3.0) - 3.0, k = 0.0, hot = 0.0;
    for (int z = 0; z < 2; z++)
        for (int i = 0; i < 7; i++)
        {
            float l0 = (first + float(i)) * 3.0, l1 = l0 + 3.0;
            if (l0 < 0.0 || l1 > whole * grown) continue;
            float2 m = sin(float2(l0, l1) * 0.16 - t * 1.8 + float(z) * 3.14159265) * 4.0 * min(float2(1.0, 1.0), min(float2(l0, l1) / 12.0, (whole - float2(l0, l1)) / 12.0 + 0.05));
            float d = SnLine(float2(along, across), float2(l0, SnSway(l0, whole, t) + m.x), float2(l1, SnSway(l1, whole, t) + m.y)) - 0.7;
            if (d < s) { s = d; k = z == 0 ? 1.0 : 0.75; hot = z == 0 ? 1.0 : 0.7; }
        }
    k *= strong;
    if (s > SN_GLOW) return float4(0.0, 0.0, 0.0, 0.0);
    return s <= 0.0 ? SnLight(k, 0.0, s < -0.308 ? hot : hot * 0.55) : SnLight(0.0, SnHalo(s, 0.85 * k), 0.0);
}

#endif
