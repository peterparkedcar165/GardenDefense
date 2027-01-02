// the acid of the Wood Ant and the fire of the Bombardier Beetle, and Scorch on a plant (Tommy's seven saves, 2027-01-02, GD - Wood Ant and
// Bombardier Effects Prompt). every game pixel is worked out on its own, so all of it is on the 64 px grid. only maths in here, nothing of
// Unity's. px: how far this pixel is from the effect's middle pixel, in whole game pixels (64 a tile), y up. here: this pixel in whole game
// pixels of the world, y up. t: 0 to 1 over a piece's life, if it says nothing else. what comes back is for Blend One OneMinusSrcAlpha, in
// linear colour. ScorchBody gives back a screen colour

#ifndef SHOOTER_INSECTS
#define SHOOTER_INSECTS

#define SI_TAU 6.28318531
#define SI_PIECES 64
#define SI_PUFFS 32
#define SI_STEPS 5.0
#define SI_GLOW 4.0
// the two colours
#define SI_ACID 0.0
#define SI_FIRE 1.0
// clouds
#define SI_FUMES 0.0
#define SI_STEAM 1.0
#define SI_SMOKE 2.0
#define SI_DUST 3.0
// tones: white, light, middle, deep, outline, and the light it adds
float3 SiPick(float tone, float3 w, float3 l, float3 m, float3 d, float3 o, float3 g) { return (tone < 0.5 ? w : tone < 1.5 ? l : tone < 2.5 ? m : tone < 3.5 ? d : tone < 4.5 ? o : g) / 255.0; }
float3 SiTone(float el, float tone)
{
    return el < 0.5 ? SiPick(tone, float3(252.0, 230.0, 255.0), float3(214.0, 128.0, 250.0), float3(140.0, 52.0, 204.0), float3(78.0, 20.0, 138.0), float3(32.0, 6.0, 60.0), float3(176.0, 72.0, 240.0))
        : SiPick(tone, float3(255.0, 250.0, 214.0), float3(255.0, 210.0, 92.0), float3(252.0, 132.0, 34.0), float3(200.0, 58.0, 22.0), float3(74.0, 18.0, 16.0), float3(255.0, 130.0, 40.0));
}
float3 SiColour(float el, float hot) { return SiTone(el, hot > 0.72 ? 0.0 : hot > 0.45 ? 1.0 : hot > 0.25 ? 2.0 : 3.0); }

float3 SiToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float SiStep(float z) { return floor(clamp(z, 0.0, 1.0) * SI_STEPS + 0.5) / SI_STEPS; }
float SiEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float SiHalo(float s, float k) { float z = 1.0 - s / SI_GLOW; return z > 0.0 ? z * z * k : 0.0; }
float SiHash(float2 p) { float3 q = frac(float3(p.x, p.y, p.x) * 0.1031); q += dot(q, float3(q.y, q.z, q.x) + 33.33); return frac((q.x + q.y) * q.z); }
float SiNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(SiHash(i), SiHash(i + float2(1.0, 0.0)), f.x), lerp(SiHash(i + float2(0.0, 1.0)), SiHash(i + float2(1.0, 1.0)), f.x), f.y);
}
// how far p is from the line a to b
float SiLine(float2 p, float2 a, float2 b)
{
    float2 from = p - a, way = b - a;
    return length(from - way * clamp(dot(from, way) / max(0.000001, dot(way, way)), 0.0, 1.0));
}

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale, grass first
float4 SiMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 grassL = SiToLinear(grass), brownL = SiToLinear(brown), paleL = SiToLinear(pale);
    float3 middleL = grassL * 0.6 + brownL * 0.3 + paleL * 0.1;
    float3 overGrass = SiToLinear(min(drawn + (1.0 - a) * grass, 1.0)), overBrown = SiToLinear(min(drawn + (1.0 - a) * brown, 1.0)), overPale = SiToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middle = overGrass * 0.6 + overBrown * 0.3 + overPale * 0.1;
    float3 g = grassL - middleL, b = brownL - middleL, p = paleL - middleL;
    float keep = clamp((dot(g, overGrass - middle) * 0.6 + dot(b, overBrown - middle) * 0.3 + dot(p, overPale - middle) * 0.1)
        / (dot(g, g) * 0.6 + dot(b, b) * 0.3 + dot(p, p) * 0.1), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}
// body: how solid. glow: the light round it. hot: how white
float4 SiLight(float el, float body, float glow, float hot)
{
    float k = SiStep(body), l = SiStep(glow);
    if (k <= 0.0 && l <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = k > 0.0 ? k : l * 120.0 / 255.0;
    float3 added = SiTone(el, 5.0);
    return SiMix(min((k > 0.0 ? SiColour(el, hot) : added) * a + added * (max(l, k * 0.25) * 55.0 / 255.0), 1.0), a);
}

// ---------- light ----------

// a star. radius: how far its points reach. points: how many. turn: which way the first one points, in radians, counter clockwise from the
// right. lean: 1 if the points that look away from 'turn' are shorter, else 0. quad: radius + 6 to every side
float4 ShooterStar(float2 px, float radius, float points, float turn, float t, float lean, float el)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(px), a = r > 0.0 ? atan2(px.y, px.x) : 0.0;
    // not wrapped round on purpose: with an odd number of points it makes one long one next to the first
    float n = floor((a - turn) / SI_TAU * points + 0.5), way = n / points * SI_TAU + turn;
    float along = px.x * cos(way) + px.y * sin(way), across = abs(px.y * cos(way) - px.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    if (lean > 0.5) reach *= 0.45 + 0.55 * clamp(cos(way - turn) * 0.8 + 0.55, 0.0, 1.0);
    float from = reach * SiEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    if (s <= 0.0) return SiLight(el, 1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t);
    float glow = SiHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    return SiLight(el, 0.0, glow, 0.0);
}

// a ring that breaks up as t goes on. radius, wide: now. quad: radius + wide + 6 to every side
float4 ShooterRing(float2 px, float radius, float wide, float t, float el)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float r = length(px), a = r > 0.0 ? atan2(-px.y, px.x) : 0.0;
    float whole = 0.5 + 0.3 * sin(a * 5.0 + 1.0) + 0.2 * sin(a * 11.0 + 3.0);
    if (whole < (t - 0.3) * 1.5) return float4(0.0, 0.0, 0.0, 0.0);
    float off = abs(r - radius), half1 = wide * 0.5 * (0.35 + 1.1 * whole);
    if (off <= half1 && half1 > 0.3) return SiLight(el, 1.0 - t * 0.6, 0.0, off < half1 * 0.45 ? 0.9 - 0.5 * t : 0.45 - 0.3 * t);
    return SiLight(el, 0.0, SiHalo(max(0.0, off - half1), 0.7 * (t < 0.7 ? 1.0 : 1.0 - (t - 0.7) / 0.3) * (1.0 - t * 0.5)), 0.0);
}

// the ball of light at the beetle's tail. radius: now. strong: 0 to 1, of the light round it. quad: 2.4 * radius, and at least radius + 4
float4 ShooterBall(float2 px, float radius, float strong)
{
    float r = length(px);
    if (r <= radius) return SiLight(SI_FIRE, 1.0, 0.0, r < radius * 0.5 ? 0.95 : r < radius * 0.8 ? 0.6 : 0.3);
    float z = r / max(0.01, radius * 2.4);
    return SiLight(SI_FIRE, 0.0, max(SiHalo(r - radius, 0.8), z < 1.0 ? strong * pow(1.0 - z, 1.2) : 0.0), 0.0);
}

// the dots that run from the Wood Ant to what it aims at. from, to: in world game pixels, y up. run: 0.35 * seconds. near: 0 to 1, how far it
// has charged. quad: holds both, and 6 more to every side
float4 AimDots(float2 here, float2 from, float2 to, float run, float near1)
{
    float s = 99.0, k = 0.0;
    for (int i = 0; i < 13; i++)
    {
        float q = frac(float(i) / 13.0 + run), d = SiLine(here, lerp(from, to, q), lerp(from, to, q + 0.03)) - 1.0;
        if (d < s) { s = d; k = 0.25 + 0.65 * near1 * sin(3.14159265 * q); }
    }
    if (s > SI_GLOW) return float4(0.0, 0.0, 0.0, 0.0);
    return s <= 0.0 ? SiLight(SI_ACID, k, 0.0, s < -0.44 ? 0.7 : 0.385) : SiLight(SI_ACID, 0.0, SiHalo(s, 0.85 * k), 0.0);
}

// the circle on the ground where the bomb will hit. radius: as far as it hurts, 64. turn: 0.5 * seconds. strong: 0 to 1. quad: radius + 6
float4 BombCircle(float2 px, float radius, float turn, float strong)
{
    float s = 99.0;
    for (int i = 0; i < 24; i++)
    {
        float a = float(i) / 24.0 * SI_TAU + turn, b = a + SI_TAU / 24.0 * 0.52;
        s = min(s, SiLine(px, float2(cos(a), -sin(a)) * radius, float2(cos(b), -sin(b)) * radius) - 0.9);
    }
    if (s > SI_GLOW) return float4(0.0, 0.0, 0.0, 0.0);
    return s <= 0.0 ? SiLight(SI_FIRE, 0.75 * strong, 0.0, s < -0.396 ? 0.8 : 0.44) : SiLight(SI_FIRE, 0.0, SiHalo(s, 0.85 * 0.75 * strong), 0.0);
}

// one spark of fire, a white head with a tail of a few pixels against its way. quad: 17 x 17, its middle pixel the one the spark is in (floor
// of its place in game pixels). inside: how far into that pixel it is, 0 to 1. speed: where it goes, pixels a second, y up. light: 0 to 1
float4 FireSpark(float2 px, float2 inside, float2 speed, float light)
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
        float2 d = 1.0 - min(abs(px - floor(0.5 - way * k) - f), 1.0);
        float w = d.x * d.y * (j == 0 ? 1.0 : 1.0 - k / (n + 2.0));
        colour += w * SiTone(SI_FIRE, j == 0 ? 0.0 : k < n * 0.5 ? 1.0 : 2.0);
        sum += w;
    }
    if (sum < 0.01) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(min(1.0, sum) * light, 0.85);
    return SiMix(min(colour / sum * a + SiTone(SI_FIRE, 5.0) * (a * 0.25), 1.0), a);
}

// ---------- acid ----------

// how deep in the acid p is (x), and its slope there (yz)
float3 SiDepth(float2 p, float4 pieces[SI_PIECES], int count)
{
    float3 f = float3(0.0, 0.0, 0.0);
    for (int i = 0; i < count; i++)
    {
        float r0 = pieces[i].z, rr = r0 * r0 * 1.6384;
        float2 d = p - pieces[i].xy;
        float q = 1.0 - dot(d, d) / rr;
        if (q <= 0.0) continue;
        f += float3(q * q, d * (4.0 * q / rr * r0));
    }
    return f;
}
// acid: round pieces that melt into each other, with an outline. pieces: x, y in world game pixels, y up, and radius; none under 0.7
// quad: holds every piece, 1.3 of its radius and 2 more
float4 AcidSlime(float2 here, float4 pieces[SI_PIECES], int count)
{
    const float edge = 0.152;
    float3 f = SiDepth(here, pieces, count);
    float tone = -1.0;
    if (f.x >= edge)
    {
        float l = (f.z * 0.83 - f.y * 0.55) / (0.4 + min(1.0, f.x));
        bool rim = f.x < edge * 1.9;
        tone = l > 1.5 && !rim ? 0.0 : l > 0.62 ? 1.0 : l > -0.55 ? (rim && l < 0.0 ? 3.0 : 2.0) : rim && l < -1.0 ? 1.0 : 3.0;
    }
    else if (SiDepth(here + float2(-1.0, 0.0), pieces, count).x >= edge || SiDepth(here + float2(1.0, 0.0), pieces, count).x >= edge
        || SiDepth(here + float2(0.0, 1.0), pieces, count).x >= edge || SiDepth(here + float2(0.0, -1.0), pieces, count).x >= edge) tone = 4.0;
    return tone < 0.0 ? float4(0.0, 0.0, 0.0, 0.0) : float4(SiToLinear(SiTone(SI_ACID, tone)), 1.0);
}

// a splat of acid on the ground. radius: now, 3 and more. strong: 0 to 1. t: seconds, running on. quad: radius + 2 to both sides, half up and down
float4 AcidSplat(float2 px, float radius, float strong, float t)
{
    float2 p = float2(px.x, -px.y / 0.42);
    float q = length(p), a = q > 0.0 ? atan2(p.y, p.x) : 0.0;
    float e = (radius * (0.9 + 0.06 * sin(3.0 * a + 1.0) + 0.05 * sin(5.0 * a + 2.0) + 0.03 * sin(8.0 * a)) - q) * lerp(1.0, 0.42, abs(p.y) / (q + 0.01));
    if (e < 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float z = SiNoise(float2(p.x * 0.13 + t * 0.5, p.y * 0.16 + 30.0 - t * 0.3)), k = SiStep(strong * (e < 1.0 ? 0.9 : 0.94));
    return SiMix(SiTone(SI_ACID, e < 1.0 ? 4.0 : e < 2.1 ? (p.y < 0.0 ? 1.0 : 3.0) : z > 0.68 ? 1.0 : z < 0.34 ? 3.0 : 2.0) * k, k);
}

// ---------- fire ----------

// fire: round pieces of heat that run together and lick upwards. pieces: x, y in world game pixels, y up, radius (over 1), heat (over 0.04)
// t: seconds, running on. quad: holds every piece
float4 FireBlaze(float2 here, float4 pieces[SI_PIECES], int count, float t)
{
    float f = 0.0;
    for (int i = 0; i < count; i++)
    {
        float2 d = here - pieces[i].xy;
        float q = 1.0 - dot(d, d) / (pieces[i].z * pieces[i].z);
        if (q > 0.0) f += q * pieces[i].w * (1.0 - f);
    }
    if (f <= 0.02) return float4(0.0, 0.0, 0.0, 0.0);
    float v = f * (0.55 + 0.9 * SiNoise(float2(here.x * 0.2, -here.y * 0.2 + t * 3.4)));
    if (v > 0.2) return SiLight(SI_FIRE, 1.0, 0.0, v > 1.0 ? 0.95 : v > 0.74 ? 0.6 : v > 0.46 ? 0.35 : 0.1);
    return f > 0.06 ? SiLight(SI_FIRE, 0.0, 0.7 * min(1.0, f * 3.2), 0.0) : float4(0.0, 0.0, 0.0, 0.0);
}

// ---------- clouds and small things ----------

// round puffs that run into each other, torn at the edge. puffs: x, y in world game pixels, y up, radius, strength, from IcePuffs or
// ReactionPuffs. t: seconds, running on. kind: SI_FUMES, SI_STEAM, SI_SMOKE, SI_DUST. quad: holds every puff
float4 ShooterCloud(float2 here, float4 puffs[SI_PUFFS], int count, float t, float kind)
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
    float v = f * (0.62 + 0.76 * SiNoise(float2(here.x * 0.19, -here.y * 0.19 - t * 2.2))), a = SiStep(v * 1.5) * (kind < 0.5 ? 0.62 : kind < 1.5 ? 0.8 : kind < 2.5 ? 0.72 : 0.9);
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float lit = u / f + v * 0.3, which = lit > 0.34 ? 0.0 : lit > -0.05 ? 1.0 : 2.0;
    float3 c = kind < 0.5 ? SiTone(SI_ACID, which + 1.0) : (kind < 1.5 ? (which < 0.5 ? float3(255.0, 255.0, 255.0) : which < 1.5 ? float3(232.0, 232.0, 238.0) : float3(190.0, 184.0, 200.0))
        : kind < 2.5 ? (which < 0.5 ? float3(132.0, 118.0, 120.0) : which < 1.5 ? float3(92.0, 78.0, 86.0) : float3(56.0, 46.0, 58.0))
        : (which < 0.5 ? float3(222.0, 206.0, 170.0) : which < 1.5 ? float3(186.0, 164.0, 126.0) : float3(140.0, 118.0, 90.0))) / 255.0;
    return SiMix(c * a, a);
}

// shooter_bits.png: bit: the sheet here, its plain numbers. solid: 0 to 1. glow: how much light it adds, in the colour of el
float4 ShooterBit(float4 bit, float solid, float glow, float el)
{
    if (bit.a <= 0.0 || solid <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(min(1.0, bit.a * solid), 0.85);
    return SiMix(min(bit.rgb * a + SiTone(el, 5.0) * (a * glow), 1.0), a);
}

// ---------- on a plant that has Scorch ----------
// define this before the file is included, for the shader that draws the body:
// SI_ALPHA(p): the alpha of the body's picture, p game pixels from its middle, y up
#ifdef SI_ALPHA
// it chars from its edges, with a glowing rim. own: its screen colour here (red of a hit and all). p: whole game pixels from its middle, y up
// age: seconds since it caught fire. strong: 0 to 1. t: seconds, running on. seed: a whole number of the plant's own
float3 ScorchBody(float3 own, float2 p, float age, float strong, float t, float seed)
{
    if (strong <= 0.0) return own;
    float e = 5.0;
    for (int i = 4; i >= 1; i--)
    {
        float r = float(i);
        if (SI_ALPHA(p + float2(-r, 0.0)) <= 0.0 || SI_ALPHA(p + float2(r, 0.0)) <= 0.0 || SI_ALPHA(p + float2(0.0, r)) <= 0.0 || SI_ALPHA(p + float2(0.0, -r)) <= 0.0) e = r;
    }
    float2 at = float2(p.x + 64.0, 64.0 - p.y);
    float v = (e - 1.0) * 0.25 + SiNoise(float2(at.x * 0.3 + seed * 20.0, at.y * 0.3)) * 0.75 - 0.55 * SiEase(age / 2.0) * strong - 0.12;
    if (v < 0.28) return lerp(own, float3(30.0, 20.0, 24.0) / 255.0, 0.72 * strong);
    if (v < 0.4) return lerp(own, SiTone(SI_FIRE, sin(7.0 * t + at.x * 0.4 + at.y * 0.3) > 0.1 ? 1.0 : 2.0), 0.85 * strong);
    return own;
}
#endif

#endif
