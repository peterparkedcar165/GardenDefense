// the Leaf Assassin's cuts: his Double Strike, his strike on a flyer and his Thousand Cuts with the shadow of smoke (Tommy's Double strike 1,
// Blink strike 1 and Thousand cuts 1, all violet, 2027-01-02, GD - Leaf Assassin Cuts Prompt). every game pixel is worked out on its own,
// so all of it is on the 64 px grid. only maths in here, nothing of Unity's. px: how far this pixel is from the effect's middle pixel, in
// whole game pixels, y up. all of them come back for Blend One OneMinusSrcAlpha, in linear colour

#ifndef LEAF_ASSASSIN_CUTS
#define LEAF_ASSASSIN_CUTS

#define LA_TAU 6.28318531
#define LA_STEPS 5.0
#define LA_GLOW 4.0

float3 LaToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float LaStep(float z) { return floor(clamp(z, 0.0, 1.0) * LA_STEPS + 0.5) / LA_STEPS; }
float LaEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float LaHalo(float s, float k) { float z = 1.0 - s / LA_GLOW; return z > 0.0 ? z * z * k : 0.0; }
float LaHash(float2 p) { float3 q = frac(float3(p.x, p.y, p.x) * 0.1031); q += dot(q, float3(q.y, q.z, q.x) + 33.33); return frac((q.x + q.y) * q.z); }
float LaNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(LaHash(i), LaHash(i + float2(1.0, 0.0)), f.x), lerp(LaHash(i + float2(0.0, 1.0)), LaHash(i + float2(1.0, 1.0)), f.x), f.y);
}

// his violet, screen colours: white, light, middle, deep, and the light it adds
#define LA_W (float3(255.0, 250.0, 255.0) / 255.0)
#define LA_L (float3(226.0, 196.0, 255.0) / 255.0)
#define LA_M (float3(172.0, 112.0, 246.0) / 255.0)
#define LA_D (float3(104.0, 52.0, 186.0) / 255.0)
#define LA_G (float3(182.0, 116.0, 255.0) / 255.0)
float3 LaColour(float hot) { return hot > 0.72 ? LA_W : hot > 0.45 ? LA_L : hot > 0.25 ? LA_M : LA_D; }
// the violet in his smoke, 1 bright
#define LA_SMOKE (float3(0.925, 0.5764, 1.4985) / 255.0)

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale, grass first
float4 LaMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 grassL = LaToLinear(grass), brownL = LaToLinear(brown), paleL = LaToLinear(pale);
    float3 middleL = grassL * 0.6 + brownL * 0.3 + paleL * 0.1;
    float3 overGrass = LaToLinear(min(drawn + (1.0 - a) * grass, 1.0)), overBrown = LaToLinear(min(drawn + (1.0 - a) * brown, 1.0)), overPale = LaToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middle = overGrass * 0.6 + overBrown * 0.3 + overPale * 0.1;
    float3 g = grassL - middleL, b = brownL - middleL, p = paleL - middleL;
    float keep = clamp((dot(g, overGrass - middle) * 0.6 + dot(b, overBrown - middle) * 0.3 + dot(p, overPale - middle) * 0.1)
        / (dot(g, g) * 0.6 + dot(b, b) * 0.3 + dot(p, p) * 0.1), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// one layer more over what is drawn already. body: how solid. glow: the light round it. hot: how white
float4 LaOver(float4 under, float body, float glow, float hot)
{
    float k = LaStep(body), l = LaStep(glow);
    float a = k > 0.0 ? k : l * 120.0 / 255.0, light = max(l, k * 0.25);
    return float4(min(under.rgb * (1.0 - a) + (k > 0.0 ? LaColour(hot) : LA_G) * a + LA_G * (light * 55.0 / 255.0), 1.0), 1.0 - (1.0 - under.a) * (1.0 - a));
}
float4 LaLight(float body, float glow, float hot)
{
    if (LaStep(body) <= 0.0 && LaStep(glow) <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float4 c = LaOver(float4(0.0, 0.0, 0.0, 0.0), body, glow, hot);
    return LaMix(c.rgb, c.a);
}

// how far p is from the line a to b
float LaLine(float2 p, float2 a, float2 b)
{
    float2 from = p - a, way = b - a;
    return length(from - way * clamp(dot(from, way) / max(0.000001, dot(way, way)), 0.0, 1.0));
}

// ---------- where they land ----------

// a star of light: how solid, glow, how white
float3 LaStar(float2 px, float radius, float points, float turn, float t)
{
    if (t < 0.0 || t >= 1.0) return float3(0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float n = floor((a - turn) / LA_TAU * points + 0.5), way = n / points * LA_TAU + turn;
    float along = p.x * cos(way) + p.y * sin(way), across = abs(p.y * cos(way) - p.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    float from = reach * LaEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    if (s <= 0.0) return float3(1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t);
    float glow = LaHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    return float3(0.0, glow, 0.0);
}
// radius: how far its points reach. points: how many. turn: which way the first one points, in radians, clockwise from the right.
// t: 0 to 1 over its life. quad: radius + 6 to every side
float4 LeafStar(float2 px, float radius, float points, float turn, float t) { float3 s = LaStar(px, radius, points, turn, t); return LaLight(s.x, s.y, s.z); }

// a ring that breaks up. radius, wide: now. t: 0 to 1, how far it has broken up. quad: radius + wide + 6 to every side
float4 LeafRing(float2 px, float radius, float wide, float t)
{
    float r = length(px), a = r > 0.0 ? atan2(-px.y, px.x) : 0.0;
    float whole = 0.5 + 0.3 * sin(a * 5.0 + 1.0) + 0.2 * sin(a * 11.0 + 3.0);
    if (whole < (t - 0.3) * 1.5) return float4(0.0, 0.0, 0.0, 0.0);
    float off = abs(r - radius), half1 = wide * 0.5 * (0.35 + 1.1 * whole);
    if (off <= half1 && half1 > 0.3) return LaLight(1.0 - t * 0.6, 0.0, off < half1 * 0.45 ? 0.9 - 0.5 * t : 0.45 - 0.3 * t);
    return LaLight(0.0, LaHalo(max(0.0, off - half1), 0.7 * (t < 0.7 ? 1.0 : 1.0 - (t - 0.7) / 0.3) * (1.0 - t * 0.5)), 0.0);
}

// ---------- his cuts ----------

// a straight cut, thin at both ends, from a to b: it shoots through, then thins out. here, a, b: in game pixels, y up, here whole.
// thick: in px. t: 0 to 1 over its life. quad: both ends and thick / 2 + 5 px more to every side. it may be turned along the cut
float4 LeafCut(float2 here, float2 a, float2 b, float thick, float t)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float u = 1.0 - clamp(t / 0.25, 0.0, 1.0), head = 1.0 - u * u, w = thick * (1.0 - LaEase((t - 0.2) / 0.8)), s = 99.0, across = 1.0;
    if (w < 0.4) return float4(0.0, 0.0, 0.0, 0.0);
    for (int q = 0; q < 10; q++)
    {
        float from = float(q) / 10.0, to = float(q + 1) / 10.0;
        if (from >= head) break;
        float l = max(1.0, w * pow(sin(LA_TAU * 0.25 * (from + to)), 0.7)), d = LaLine(here, lerp(a, b, from), lerp(a, b, min(to, head))) - l * 0.5;
        if (d < s) { s = d; across = l; }
    }
    float strong = 1.0 - 0.5 * LaEase((t - 0.5) / 0.5);
    return s <= 0.0 ? LaLight(strong, 0.0, s < -across * 0.22 ? 1.0 : 0.55) : LaLight(0.0, LaHalo(s, 0.85 * strong), 0.0);
}

// one shard that flies out of a backstab. here, tail, head: in game pixels, y up, here whole. thick: in px. strong: 0 to 1
// quad: both ends and 7 px more to every side
float4 LeafShard(float2 here, float2 tail, float2 head, float thick, float strong)
{
    float s = LaLine(here, tail, head) - thick * 0.5;
    return s <= 0.0 ? LaLight(strong, 0.0, s < -thick * 0.22 ? 1.0 : 0.55) : LaLight(0.0, LaHalo(s, 0.85 * strong), 0.0);
}

// leaf_bits.png: bit: the sheet here, its plain numbers
float4 LeafBit(float4 bit)
{
    if (bit.a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(bit.a, 0.85);
    return LaMix(min(bit.rgb * a + LA_G * (a * 0.15), 1.0), a);
}

// ---------- the shadow of smoke ----------

// leaf_smoke_noise.png, 256 x 256, its plain red, 0 to 1. Point and Repeat, and no mip maps
#ifndef LEAF_NOISE
#define LEAF_NOISE(at) tex2Dlod(_LeafNoise, float4((floor(at) + 0.5) / 256.0, 0.0, 0.0)).r
#endif

// the shadow on the ground. px: from the middle of his tile. radius: his Attack Range in game pixels. grow: how far it has rolled out,
// left: how much of it is left as it tears, both 0 to 1 (LeafSmoke.Grow and Left). t: seconds, running on. quad: radius + 11 to every side
float4 SmokeShadow(float2 px, float radius, float grow, float left, float t)
{
    float2 p = float2(px.x, -px.y);
    float front = radius * grow, r = length(p), k = t * 2.0, c = cos(k * 0.22), s = sin(k * 0.22);
    if (front < 2.0 || left <= 0.0 || r > front + 11.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 drift = p + float2(k * 9.0, k * 5.0);
    float one = LEAF_NOISE(float2(p.x * c - p.y * s, p.x * s + p.y * c)), two = LEAF_NOISE(drift), under = LEAF_NOISE(drift + float2(0.0, 6.0));
    float n = clamp(((one + two) * 0.5 - 0.28) / 0.44, 0.0, 1.0), edge = front + (n - 0.5) * 18.0 - r;
    if (edge < 0.0 || (left < 1.0 && n > left * 1.25 - 0.05)) return float4(0.0, 0.0, 0.0, 0.0);
    float wall = clamp(1.0 - edge / 50.0, 0.0, 1.0);
    // half as dark since 2027-01-02 (Tommy), 0.8 before
    float a = 0.4 * LaStep((0.5 + 0.4 * n + 0.35 * wall * (0.4 + 0.6 * n)) * min(1.0, 0.2 + edge / 14.0));
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float lit = (two - under) * 4.5 + n * 0.7 + wall * 0.25;
    return LaMix(LA_SMOKE * ((lit > 1.02 ? 66.0 : lit > 0.72 ? 42.0 : lit > 0.42 ? 28.0 : 18.0) * a), a);
}

// one puff of its smoke. here: this pixel, in whole game pixels of the world, y up. puff: x, y (counted the same way), radius, strength, from
// LeafSmoke. solid: 0.4, and 0.385 for the wisps in it. quad: its radius to every side
float4 SmokePuff(float2 here, float4 puff, float t, float solid)
{
    float2 d = here + 0.5 - puff.xy;
    float f = (1.0 - dot(d, d) / (puff.z * puff.z)) * puff.w;
    if (f <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float v = f * (0.62 + 0.76 * LaNoise(float2(here.x * 0.19, -here.y * 0.19 - t * 2.2))), a = LaStep(v * 1.5) * solid;
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float lit = (d.y + 0.5) / puff.z + v * 0.3;
    return LaMix(LA_SMOKE * ((lit > 0.34 ? 84.0 : lit > -0.05 ? 42.0 : 16.0) * a), a);
}

#endif
