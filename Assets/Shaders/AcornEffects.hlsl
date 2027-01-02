// the Acorn Knight's light: his sword, Buckler Bash, Guard Stance, the throw and his buckler (Tommy's five saves, 2027-01-02, GD - Acorn
// Knight Effects Prompt), and the stars of every Stun. it takes the place of AcornHits.hlsl: AcornStar and AcornSpark are asked for as
// before. every game pixel is worked out on its own, so all of it is on the 64 px grid. only maths in here, nothing of Unity's
//
// px: how far the middle of the pixel being drawn is from the effect's middle pixel, in whole game pixels (64 a tile), y up. t: 0 to 1 over
// a piece's life, if it says nothing else. what comes back is for Blend One OneMinusSrcAlpha, in linear colour. AcornBody is the one that
// gives back a screen colour

#ifndef ACORN_EFFECTS
#define ACORN_EFFECTS

#define AK_TAU 6.28318531
#define AK_PUFFS 32
#define AK_STEPS 5.0
#define AK_GLOW 4.0

// the golds of his slash, from white to brown, and the light they add
float3 AkGold(float hot)
{
    return (hot > 0.72 ? float3(255.0, 249.0, 232.0) : hot > 0.45 ? float3(255.0, 228.0, 152.0) : hot > 0.25 ? float3(239.0, 192.0, 104.0) : float3(207.0, 133.0, 66.0)) / 255.0;
}
float3 AkAdded() { return float3(232.0, 140.0, 50.0) / 255.0; }

float3 AkToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float AkStep(float z) { return floor(clamp(z, 0.0, 1.0) * AK_STEPS + 0.5) / AK_STEPS; }
float AkEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float AkHalo(float s, float k) { float z = 1.0 - s / AK_GLOW; return z > 0.0 ? z * z * k : 0.0; }
float AkHash(float2 p) { float3 q = frac(float3(p.x, p.y, p.x) * 0.1031); q += dot(q, float3(q.y, q.z, q.x) + 33.33); return frac((q.x + q.y) * q.z); }
float AkNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(AkHash(i), AkHash(i + float2(1.0, 0.0)), f.x), lerp(AkHash(i + float2(0.0, 1.0)), AkHash(i + float2(1.0, 1.0)), f.x), f.y);
}
// how far p is from the line a to b
float AkLine(float2 p, float2 a, float2 b)
{
    float2 from = p - a, way = b - a;
    return length(from - way * clamp(dot(from, way) / max(0.000001, dot(way, way)), 0.0, 1.0));
}

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, over his brown and the insects, and over pale
float4 AkMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 grassL = AkToLinear(grass), brownL = AkToLinear(brown), paleL = AkToLinear(pale);
    float3 middleL = grassL * 0.5 + brownL * 0.4 + paleL * 0.1;
    float3 overGrass = AkToLinear(min(drawn + (1.0 - a) * grass, 1.0)), overBrown = AkToLinear(min(drawn + (1.0 - a) * brown, 1.0)), overPale = AkToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middle = overGrass * 0.5 + overBrown * 0.4 + overPale * 0.1;
    float3 g = grassL - middleL, b = brownL - middleL, p = paleL - middleL;
    float keep = clamp((dot(g, overGrass - middle) * 0.5 + dot(b, overBrown - middle) * 0.4 + dot(p, overPale - middle) * 0.1)
        / (dot(g, g) * 0.5 + dot(b, b) * 0.4 + dot(p, p) * 0.1), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}
// body: how solid. glow: the light round it. hot: how white
float4 AkLight(float body, float glow, float hot)
{
    float k = AkStep(body), l = AkStep(glow);
    if (k <= 0.0 && l <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = k > 0.0 ? k : l * 120.0 / 255.0;
    return AkMix(min((k > 0.0 ? AkGold(hot) : AkAdded()) * a + AkAdded() * (max(l, k * 0.25) * 55.0 / 255.0), 1.0), a);
}

// ---------- stars, rings and sparks ----------

// a star of light. radius: how far its points reach, in pixels. points: how many. turn: which way the first one points, in radians, counter
// clockwise from the right. lean: 0 for an even star; 1 if the points that look away from 'turn' are shorter. quad: radius + 6 to every side
float4 AcornStar(float2 px, float radius, float points, float turn, float t, float lean)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(px), a = r > 0.0 ? atan2(px.y, px.x) : 0.0;
    float n = floor((a - turn) / AK_TAU * points + 0.5), way = n / points * AK_TAU + turn;
    float along = px.x * cos(way) + px.y * sin(way), across = abs(px.y * cos(way) - px.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    if (lean > 0.5) reach *= 0.45 + 0.55 * clamp(cos(way - turn) * 0.8 + 0.55, 0.0, 1.0);
    float from = reach * AkEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    if (s <= 0.0) return AkLight(1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t);
    float glow = AkHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    return AkLight(0.0, glow, 0.0);
}

// a ring that breaks up. radius, wide: now. flat: how high it is for its width, 1 for a round one, less for one that lies on the ground
// quad: radius + wide + 6 to both sides, that times flat up and down
float4 AcornRing(float2 px, float radius, float wide, float t, float flat1)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y / flat1);
    float r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0, lies = abs(p.y) / max(1.0, r);
    float whole = 0.5 + 0.3 * sin(a * 5.0 + 1.0) + 0.2 * sin(a * 11.0 + 3.0);
    if (whole < (t - 0.3) * 1.5) return float4(0.0, 0.0, 0.0, 0.0);
    float off = abs(r - radius), half1 = wide * 0.5 * (flat1 < 1.0 ? 0.55 + 0.54 * lies : 1.0) * (0.35 + 1.1 * whole);
    float s = (off - half1) * (flat1 < 1.0 ? lerp(1.0, flat1, lies) : 1.0);
    if (s <= 0.0 && half1 > 0.3) return AkLight(1.0 - t * 0.6, 0.0, off < half1 * 0.45 ? 0.9 - 0.5 * t : 0.45 - 0.3 * t);
    return AkLight(0.0, AkHalo(max(0.0, s), 0.7 * (t < 0.7 ? 1.0 : 1.0 - (t - 0.7) / 0.3) * (1.0 - t * 0.5)), 0.0);
}

// one spark, a white head with a tail of a few pixels against its way. quad: 17 x 17, its middle pixel the one the spark is in
// (floor of its place in game pixels). inside: how far into that pixel it is, 0 to 1, rounded in here to quarters, so it glides
// speed: where it goes, pixels a second, y up. light: 0 to 1
float4 AcornSpark(float2 px, float2 inside, float2 speed, float light)
{
    float v = length(speed);
    if (light <= 0.0 || v <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 way = speed / v, f = floor(inside * 4.0 + 0.5) / 4.0;
    float n = min(6.0, ceil(v * 0.022)), sum = 0.0;
    float3 colour = float3(0.0, 0.0, 0.0);
    for (int j = 0; j <= 6; j++)
    {
        float k = float(j);
        if (k > n) break;
        // shared over the four pixels it touches
        float2 d = 1.0 - min(abs(px - floor(0.5 - way * k) - f), 1.0);
        float w = d.x * d.y * (j == 0 ? 1.0 : 1.0 - k / (n + 2.0));
        colour += w * (j == 0 ? AkGold(1.0) : AkGold(k < n * 0.5 ? 0.5 : 0.1));
        sum += w;
    }
    if (sum < 0.01) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(min(1.0, sum) * light, 0.85);
    return AkMix(min(colour / sum * a + AkAdded() * (a * 0.25), 1.0), a);
}

// soft light round a middle. quad: radius to every side
float4 AcornSpot(float2 px, float radius, float strong)
{
    float z = length(px) / radius;
    return z < 1.0 ? AkLight(0.0, strong * pow(1.0 - z, 1.2), 0.0) : float4(0.0, 0.0, 0.0, 0.0);
}

// ---------- behind and round the flying buckler ----------

// its trail. px: from the buckler's middle pixel. way: where it flies, 1 long, y up. far: how long the trail is now, up to 100 px
// quad: far + 20 to every side
float4 AcornTrail(float2 px, float2 way, float far1)
{
    if (far1 < 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float s = 99.0, k = 0.0, w = 1.0, hot = 1.0;
    for (int j = 0; j < 12; j++)
    {
        float z = float(j) / 12.0, wide = max(1.0, 12.0 * (1.0 - z)), d = AkLine(px, -way * (8.0 + far1 * z), -way * (8.0 + far1 * (z + 1.0 / 12.0))) - wide * 0.5;
        if (d < s) { s = d; w = wide; k = 0.85 * (1.0 - z) + 0.1; hot = z < 0.4 ? 1.0 : 0.6; }
    }
    if (s > AK_GLOW) return float4(0.0, 0.0, 0.0, 0.0);
    return s <= 0.0 ? AkLight(k, 0.0, s < -w * 0.22 ? hot : hot * 0.55) : AkLight(0.0, AkHalo(s, 0.85 * k), 0.0);
}

// the two arcs that spin round it. turn: radians, 22 a second. front: 1 for the half that is before it, 0 for the half behind it
// quad: 34 px to both sides, 26 up and down
float4 AcornArcs(float2 px, float turn, float front)
{
    float s = 99.0;
    for (int j = 0; j < 24; j++)
    {
        float which = j < 12 ? 0.0 : 1.0, a = turn + which * 3.14159265 + (float(j) - which * 12.0) / 12.0 * 1.9, b = a + 1.9 / 12.0;
        if ((sin(a) >= 0.0) != (front > 0.5) || (sin(b) >= 0.0) != (front > 0.5)) continue;
        s = min(s, AkLine(px, float2(cos(a) * 27.0, -sin(a) * 11.0 - cos(a) * 8.1), float2(cos(b) * 27.0, -sin(b) * 11.0 - cos(b) * 8.1)) - 1.0);
    }
    if (s > AK_GLOW) return float4(0.0, 0.0, 0.0, 0.0);
    return s <= 0.0 ? AkLight(1.0, 0.0, s < -0.44 ? 0.9 : 0.495) : AkLight(0.0, AkHalo(s, 0.85), 0.0);
}

// ---------- dust and small things ----------

// dust: round puffs that run into each other, torn at the edge. here: this pixel, in whole game pixels of the world, y up. puffs: x, y
// (counted the same way), radius, strength, from IcePuffs. t: seconds, running on. quad: holds every puff
float4 AcornDust(float2 here, float4 puffs[AK_PUFFS], int count, float t)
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
    float v = f * (0.62 + 0.76 * AkNoise(float2(here.x * 0.19, -here.y * 0.19 - t * 2.2))), a = AkStep(v * 1.5) * 0.9, lit = u / f + v * 0.3;
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    return AkMix((lit > 0.34 ? float3(246.0, 234.0, 208.0) : lit > -0.05 ? float3(222.0, 198.0, 156.0) : float3(182.0, 150.0, 108.0)) / 255.0 * a, a);
}

// acorn_bits.png. bit: the sheet here, its plain numbers. solid: 0 to 1. glow: how much light it adds
float4 AcornBit(float4 bit, float solid, float glow)
{
    if (bit.a <= 0.0 || solid <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(min(1.0, bit.a * solid), 0.85);
    return AkMix(min(bit.rgb * a + AkAdded() * (a * glow), 1.0), a);
}

// ---------- on a picture of his, or of the buckler ----------

// own: its screen colour here. golden: 0 to 1, how golden it is. at: x - 0.7 * y of this pixel, x from its middle and y up from the line its
// feet are on, in whole game pixels. shine: where the shine is on that line, 9999 for none. a screen colour comes back
float3 AcornBody(float3 own, float golden, float at, float shine)
{
    float3 c = own;
    float u = at - shine;
    if (u >= 0.0 && u < 5.0) c = lerp(c, AkGold(1.0), 0.8);
    else if (u >= 7.0 && u < 9.0) c = lerp(c, AkGold(0.5), 0.6);
    if (golden > 0.0)
    {
        float e = min(1.0, dot(c, float3(0.3, 0.5, 0.2)) * 1.15 + 0.05);
        c = lerp(c, e > 0.66 ? AkGold(1.0) : e > 0.47 ? AkGold(0.5) : e > 0.24 ? AkGold(0.3) : e > 0.09 ? AkGold(0.0) : float3(46.0, 15.0, 21.0) / 255.0, golden);
    }
    return c;
}
// a shadow of light: a picture of the buckler, all golden and see through. picture: its plain screen colour and alpha
float4 AcornGhost(float4 picture, float golden, float strong)
{
    float a = picture.a * strong;
    return a > 0.0 ? AkMix(AcornBody(picture.rgb, golden, 0.0, 9999.0) * a, a) : float4(0.0, 0.0, 0.0, 0.0);
}

#endif
