// the Aloe Vera's gel: her droplet, its burst, her puddles and her Hydrating Tsunami (Tommy's Droplet 1, Puddles 1 and Hydrating Tsunami 1,
// 2027-01-02, GD - Aloe Vera Gel Prompt). every game pixel is worked out on its own, so all of it is on the 64 px grid at every size. only
// maths in here, nothing of Unity's. px: how far this pixel is from the effect's middle pixel, in whole game pixels, y up. t: seconds, running
// on, if it says nothing else. all of them come back for Blend One OneMinusSrcAlpha, in linear colour

#ifndef ALOE_GEL
#define ALOE_GEL

#define AG_TAU 6.28318531
#define AG_STEPS 6.0
#define AG_GLOW 3.0
#define AG_RIPPLES 4

// gel_noise.png, 128 x 128, its plain red, 0 to 1. Point and Repeat, and no mip maps
#ifndef GEL_NOISE
#define GEL_NOISE(at) tex2Dlod(_GelNoise, float4((floor(at) + 0.5) / 128.0, 0.0, 0.0)).r
#endif
float AgN(float x, float y) { return GEL_NOISE(float2(x, y)); }

float3 AgToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float AgStep(float z) { return floor(clamp(z, 0.0, 1.0) * AG_STEPS + 0.5) / AG_STEPS; }
float AgEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float AgHalo(float s, float k) { float z = 1.0 - s / AG_GLOW; return z > 0.0 ? z * z * k : 0.0; }
float AgHash(float2 p) { float3 q = frac(float3(p.x, p.y, p.x) * 0.1031); q += dot(q, float3(q.y, q.z, q.x) + 33.33); return frac((q.x + q.y) * q.z); }
float AgNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(AgHash(i), AgHash(i + float2(1.0, 0.0)), f.x), lerp(AgHash(i + float2(0.0, 1.0)), AgHash(i + float2(1.0, 1.0)), f.x), f.y);
}

// her gel, screen colours: white, light, middle, deep, outline, and the light it adds
#define AG_W (float3(239.8, 252.3, 241.3) / 255.0)
#define AG_L (float3(207.3, 241.5, 211.2) / 255.0)
#define AG_M (float3(140.2, 216.8, 149.2) / 255.0)
#define AG_D (float3(71.9, 167.8, 83.1) / 255.0)
#define AG_O (float3(25.5, 76.5, 31.5) / 255.0)
#define AG_G (float3(112.2, 234.6, 126.5) / 255.0)
float3 AgColour(float hot) { return hot > 0.72 ? AG_W : hot > 0.45 ? AG_L : hot > 0.25 ? AG_M : AG_D; }

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale, grass first
float4 AgMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 grassL = AgToLinear(grass), brownL = AgToLinear(brown), paleL = AgToLinear(pale);
    float3 middleL = grassL * 0.6 + brownL * 0.3 + paleL * 0.1;
    float3 overGrass = AgToLinear(min(drawn + (1.0 - a) * grass, 1.0)), overBrown = AgToLinear(min(drawn + (1.0 - a) * brown, 1.0)), overPale = AgToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middle = overGrass * 0.6 + overBrown * 0.3 + overPale * 0.1;
    float3 g = grassL - middleL, b = brownL - middleL, p = paleL - middleL;
    float keep = clamp((dot(g, overGrass - middle) * 0.6 + dot(b, overBrown - middle) * 0.3 + dot(p, overPale - middle) * 0.1)
        / (dot(g, g) * 0.6 + dot(b, b) * 0.3 + dot(p, p) * 0.1), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// one layer more over what is drawn already. body: how solid. glow: the light round it. hot: how white
float4 AgOver(float4 under, float body, float glow, float hot)
{
    float k = AgStep(body), l = AgStep(glow);
    float a = k > 0.0 ? k : l * 120.0 / 255.0, light = max(l, k * 0.25);
    return float4(min(under.rgb * (1.0 - a) + (k > 0.0 ? AgColour(hot) : AG_G) * a + AG_G * (light * 55.0 / 255.0), 1.0), 1.0 - (1.0 - under.a) * (1.0 - a));
}
float4 AgLight(float body, float glow, float hot)
{
    if (AgStep(body) <= 0.0 && AgStep(glow) <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float4 c = AgOver(float4(0.0, 0.0, 0.0, 0.0), body, glow, hot);
    return AgMix(c.rgb, c.a);
}

// a star of light: how solid, glow, how white
float3 AgStar(float2 px, float radius, float points, float turn, float t)
{
    if (t < 0.0 || t >= 1.0) return float3(0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float n = floor((a - turn) / AG_TAU * points + 0.5), way = n / points * AG_TAU + turn;
    float along = p.x * cos(way) + p.y * sin(way), across = abs(p.y * cos(way) - p.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    float from = reach * AgEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    if (s <= 0.0) return float3(1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t);
    float glow = AgHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    return float3(0.0, glow, 0.0);
}
// radius: how far its points reach. points: how many. turn: which way the first one points, in radians, clockwise from the right.
// t: 0 to 1 over its life. quad: radius + 6 to every side
float4 GelStar(float2 px, float radius, float points, float turn, float t) { float3 s = AgStar(px, radius, points, turn, t); return AgLight(s.x, s.y, s.z); }

// gel_bits.png: bit: the sheet here, its plain numbers. solid: 0 to 1. glow: how much light it adds. heal: 1 for the crosses, else 0
float4 GelBit(float4 bit, float solid, float glow, float heal)
{
    if (bit.a <= 0.0 || solid <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(min(1.0, bit.a * solid), 0.85);
    return AgMix(min(bit.rgb * a + lerp(AG_G, float3(150.0, 255.0, 120.0) / 255.0, heal) * (a * glow), 1.0), a);
}

// ---------- her droplet ----------

// a round spot of light: is pixel p in it
bool AgDot(float2 p, float2 at, float r)
{
    return p.x >= floor(at.x - r) && p.x <= at.x + r && p.y >= floor(at.y - r) && p.y <= at.y + r && length(p - at) <= r + 0.15;
}
// the bubble of gel she lobs, 32 px across. turn: 9 * t. quad: 20 px to every side
float4 GelBubble(float2 px, float turn)
{
    float2 p = float2(px.x, -px.y);
    float q = length(p), a = q > 0.0 ? atan2(p.y, p.x) : 0.0;
    float edge = 16.0 * (1.0 + 0.08 * (0.6 * sin(2.0 * a + turn) + 0.4 * sin(3.0 * a - turn * 1.3))), within = edge - q;
    if (within < 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float d = q / edge, lit = -(p.x * 0.64 + p.y * 0.77) / edge, k;
    float3 colour;
    if (within < 1.0) { colour = AG_O; k = 0.9; }
    else if (within < 2.1) { colour = lit > 0.25 || lit < -0.55 ? AG_L : AG_M; k = 0.6 + 0.4 * abs(lit); }
    else
    {
        float z = 0.42 + 0.2 * sin(p.x * 0.15 + turn * 0.9 + 1.6 * sin(p.y * 0.1 + turn * 0.3))
            + 0.2 * sin(p.y * 0.17 - turn * 0.7 + 1.5 * sin(p.x * 0.12 - turn * 0.4)) + 0.3 * d * d - lit * 0.2;
        colour = z > 0.8 ? AG_L : z > 0.44 ? AG_M : AG_D;
        k = 0.935;
    }
    k = floor(k * 12.0 + 0.5) / 12.0;
    if (q <= edge - 1.0)
    {
        // little bubbles rise in it
        for (int i = 0; i < 4; i++)
        {
            float4 one = i == 0 ? float4(0.74134, 0.09574, 0.33214, 0.0) : i == 1 ? float4(0.66115, 0.03185, 0.84786, 1.0) : i == 2 ? float4(0.51008, 0.24375, 0.69762, 2.0) : float4(0.09574, 0.43316, 0.72558, 3.0);
            float up = frac(one.y + turn * 0.05 * (1.0 + one.x));
            if (AgDot(p, float2((one.z - 0.5) * 20.8 + sin(turn + one.w) * 2.0, 16.0 * (0.75 - 1.5 * up)), max(0.4, 0.32 + one.x * 1.12))) { colour = AG_L; k = 0.9; }
        }
        // the light it catches: a round spot above, a small one next to it, a thin curve below on the other side
        float sway = sin(turn) * 0.02, from = clamp(a, 0.25, 1.15);
        if (AgDot(p, float2(-16.0 * (0.38 + sway), -6.72), 2.72)) { colour = AG_W; k = 1.0; }
        if (AgDot(p, float2(-1.28, -16.0 * (0.66 + sway)), 1.0336)) { colour = AG_W; k = 0.95; }
        if (length(p - float2(cos(from), sin(from)) * 12.48) <= 0.3) { colour = AG_W; k = 0.65; }
    }
    return AgMix(colour * k, k);
}

// the wave of its burst over the ground, which opens to the edge of its area. area: her burst's radius in px. v: 0 to 1 over 0.4 s
// quad: area + 12 to every side
float4 GelRing(float2 px, float area, float v)
{
    if (v <= 0.0 || v >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float r = area * (1.0 - pow(1.0 - v, 1.9)), thick = 9.0 * (1.15 - 0.45 * v), solid = v < 0.6 ? 1.0 : 1.0 - (v - 0.6) / 0.4, q = length(p);
    if (r < 2.0 || solid < 0.04) return float4(0.0, 0.0, 0.0, 0.0);
    float e = (r - q + AgN((q > 0.0 ? atan2(p.y, p.x) : 0.0) * 20.4 + 64.0, r * 0.25) * thick * 0.45) / thick;
    if (e < 0.0 || e > 1.0 || (solid < 0.7 && AgN((p.x + 200.0) * 1.7, (p.y + 200.0) * 1.7) + 0.1 < 1.0 - solid + e * 0.2)) return float4(0.0, 0.0, 0.0, 0.0);
    float a = AgStep(solid * (e < 0.36 ? 1.0 : e < 0.72 ? 0.85 : 0.5));
    return AgMix((e < 0.16 ? AG_W : e < 0.36 ? AG_L : e < 0.72 ? AG_M : AG_D) * a, a);
}

// ---------- a crown of gel that jumps up ----------

// one half of it: how it covers, and its colour already times that. near: its half in front
float4 AgCrown(float2 p, float rr, float high, float v, bool near1)
{
    float wide = rr * 1.22;
    if (abs(p.x) <= wide)
    {
        float a = acos(clamp(p.x / wide, -1.0, 1.0)) * (near1 ? 1.0 : -1.0), q = frac(a / AG_TAU + 1.0), peak = pow(abs(sin(q * 28.2743339 + 1.0)), 2.4);
        float h = high * (0.3 + 0.3 * AgNoise(float2(q * 11.0 + 3.0, 7.0)) + 0.62 * peak), from = abs(p.x) <= rr ? 0.0 : min(h, (abs(p.x) - rr) * 2.4);
        float k = floor(sin(a) * rr * 0.42 + 0.5) - p.y;
        if (k >= floor(from + 0.5) && k < h)
        {
            float u = k / h, tip = h - k, s = near1 ? (tip < 3.2 ? 1.0 : 0.82) : 0.8;
            float3 c = tip < 1.5 ? AG_W : tip < 3.2 ? AG_L : near1 ? (u > 0.55 ? AG_L : u > 0.2 ? AG_M : AG_D) : (u > 0.5 ? AG_M : AG_D);
            return float4(c * s, s);
        }
    }
    // the drops that leave its tips
    float i = floor(p.x / 1.06 + 0.5);
    if (v > 0.25 && v < 0.9 && abs(i) <= wide && floor(i * 1.06 + 0.5) == p.x)
    {
        float a = acos(clamp(i / wide, -1.0, 1.0)) * (near1 ? 1.0 : -1.0), q = frac(a / AG_TAU + 1.0), peak = pow(abs(sin(q * 28.2743339 + 1.0)), 2.4);
        float h = high * (0.3 + 0.3 * AgNoise(float2(q * 11.0 + 3.0, 7.0)) + 0.62 * peak);
        float y = floor(sin(a) * rr * 0.42 - h - 3.0 - 9.0 * v * AgHash(float2(floor(q * 9.0 + 0.5), 5.0)) + 0.5) - 1.0;
        if (peak > 0.93 && (p.y == y || p.y == y + 1.0)) return float4(AG_L, 1.0);
    }
    return float4(0.0, 0.0, 0.0, 0.0);
}
// px: from where it jumps up, on the ground. radius, high: in px. v: 0 to 1 over its life. quad: radius * 1.3 + 2 to the sides, radius / 2 + 2
// down, high * 1.25 + 14 up
float4 GelCrown(float2 px, float radius, float high, float v)
{
    if (v <= 0.0 || v >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float rr = radius * (0.35 + 0.65 * (1.0 - pow(1.0 - v, 2.2))), h = high * sin(AG_TAU * 0.5 * pow(min(1.0, v * 1.04), 0.62));
    if (h < 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float4 far1 = AgCrown(float2(px.x, -px.y), rr, h, v, false), near1 = AgCrown(float2(px.x, -px.y), rr, h, v, true);
    float a = near1.a + far1.a * (1.0 - near1.a);
    return a > 0.0 ? AgMix(near1.rgb + far1.rgb * (1.0 - near1.a), a) : float4(0.0, 0.0, 0.0, 0.0);
}

// ---------- her puddles ----------

// px: from its middle. at: where its middle is in the world, in whole game pixels. radius: in px. seed: any number, its own shape.
// solid: 0 to 1, as it fades. ripples: x, y from its middle with y toward the screen's top and not flattened, its age 0 to 1, 1
// quad: radius + 2 to the sides, radius * 0.8 + 2 up and down
float4 GelPuddle(float2 px, float2 at, float radius, float seed, float solid, float4 ripples[AG_RIPPLES], int count)
{
    if (radius < 2.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y / 0.8);
    float q = length(p), t = q > 0.0 ? atan2(p.y, p.x) : 0.0;
    float whole = radius * (0.9725 + 0.05 * (0.3 * sin(3.0 * t + seed) + 0.4 * sin(5.0 * t - seed * 2.0) + 0.3 * sin(7.0 * t + seed * 3.0)));
    float e = (whole - q) * lerp(1.0, 0.8, abs(p.y) / (q + 0.01));
    if (e < 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float d = q / whole, lit = -(p.x * 0.5 + p.y * 0.86) / whole, k = 0.92;
    float3 colour;
    if (e < 1.1) { colour = AG_D; k = 0.75; }
    else if (e < 2.6) { colour = lit > 0.1 ? AG_W : AG_L; k = 1.0; }
    else if (e < 4.2) colour = lit > -0.3 ? AG_L : AG_M;
    else
    {
        float i = px.x + 66.0, j = 54.0 - px.y, z = AgN(i + at.x + AgN(j * 1.3, i * 0.7) * 22.0, j * 1.35 - at.y);
        colour = z > 0.68 ? AG_W : z > 0.57 ? AG_L : z < 0.3 && d < 0.7 ? lerp(AG_M, AG_D, 0.28) : d > 0.72 ? AG_L : AG_M;
        if (abs(d - 0.62) < 2.2 / radius && lit > 0.35 && sin(t * 9.0 + seed) > -0.3) colour = AG_W;
    }
    for (int n = 0; n < count; n++)
    {
        float age = ripples[n].z, z = 1.0 - abs(length(p - float2(ripples[n].x, -ripples[n].y)) - age * radius * 0.95) / 1.3;
        if (z > 0.0 && (1.0 - age) * z > 0.2) colour = age < 0.6 ? AG_W : AG_L;
    }
    k = floor(k * solid * 12.0 + 0.5) / 12.0;
    return AgMix(colour * k, k);
}

// ---------- Hydrating Tsunami ----------

#define AG_HIGH 70.0
#define AG_LONG 130.0

// how high the wave stands over this spot on the ground. s: along its way from her, v: across it. behind: how far behind its front that is
float AgWave(float s, float v, float2 reach, float stands, float t, out float behind)
{
    float side = abs(v) / reach.y;
    behind = -1.0;
    if (side > 1.0 || s < -6.0 || s > reach.x + 4.0 || s < reach.x - AG_LONG - 27.0) return 0.0;
    float u = reach.x - 22.0 * side * side + (AgN(v * 0.5 + 300.0, t * 26.0) - 0.5) * 7.0 - s;
    if (u < 0.0 || u > AG_LONG) return 0.0;
    behind = u;
    return AG_HIGH * stands * (u < 9.0 ? pow(AgEase(u / 9.0), 0.8) : pow(1.0 - (u - 9.0) / (AG_LONG - 9.0), 1.7)) * AgEase((1.0 - side) / 0.16) * (1.0 - 0.3 * AgN(v * 0.9 + 40.0, t * 30.0 + 7.0));
}

// the wave. px: from her tile's middle. way: where it rolls, 1 long, y up. reach: how far it has rolled and half its width, in px.
// stands: 0 to 1, as it rises and sinks. quad: the ground from reach.x - 160 to reach.x + 8 along its way and its whole width, and 72 px more up
float4 GelWave(float2 px, float2 way, float2 reach, float stands, float t)
{
    if (stands < 0.03) return float4(0.0, 0.0, 0.0, 0.0);
    float2 w = float2(way.x, -way.y), p = float2(px.x, -px.y);
    float u = -1.0, unused, top = ceil(AG_HIGH * stands) + 1.0, z = 0.0;
    for (int n = 0; n < 72; n++)
    {
        float up = top - float(n);
        if (up < 0.0) break;
        float2 g = float2(p.x, p.y + up);
        z = AgWave(dot(g, w), g.y * w.x - g.x * w.y, reach, stands, t, u);
        if (u >= 0.0 && z >= up) { p = g; break; }
        u = -1.0;
    }
    if (u < 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float s = dot(p, w), v = p.y * w.x - p.x * w.y;
    float gx = AgWave(s + w.x, v - w.y, reach, stands, t, unused) - AgWave(s - w.x, v + w.y, reach, stands, t, unused);
    float gy = AgWave(s + w.y, v + w.x, reach, stands, t, unused) - AgWave(s - w.y, v - w.x, reach, stands, t, unused);
    float q = u / AG_LONG, lit = 0.3 + z / AG_HIGH * 0.5 - max(0.0, -(gx * w.x + gy * w.y)) * 0.05 + gy * 0.03 - (u < 7.0 ? 0.3 : 0.0) - (q > 0.5 ? 0.06 : 0.0);
    float3 colour = lit > 0.86 ? AG_W : lit > 0.62 ? AG_L : lit > 0.36 ? AG_M : AG_D;
    // lines of light run down its back, and foam on its crest
    float run = AgN(v * 1.1 + 60.0, u * 0.55 - t * 46.0), foam = AgN(v * 1.5, u * 1.5 + t * 40.0);
    if (u > 10.0 && run > 0.55) colour = run > 0.64 ? AG_W : AG_L;
    if (u > 4.0 && u < 12.0 + 8.0 * foam && z > 1.0) colour = foam > 0.34 ? AG_W : AG_L;
    if ((u < 2.2 && foam > 0.3) || (u > 14.0 && u < 34.0 && foam > 0.74)) colour = AG_W;
    if (abs(v) > reach.y - 3.0) colour = AG_L;
    float a = AgStep(0.9 * (q < 0.55 ? 1.0 : lerp(1.0, 0.25, (q - 0.55) / 0.45)) * lerp(0.5, 1.0, stands));
    return AgMix(colour * a, a);
}

// the water it leaves on the ground, which breaks up as it sinks in. px, way, reach: as above. at: her tile's middle in the world, in whole
// game pixels. since: seconds since it set out. speed: in px a second. quad: all the ground it has rolled over
float4 GelWake(float2 px, float2 at, float2 way, float2 reach, float since, float speed, float t)
{
    float2 w = float2(way.x, -way.y), p = float2(px.x, -px.y);
    float s = dot(p, w), side = abs(p.y * w.x - p.x * w.y), age = (since - s / speed) / 0.8;
    if (side > reach.y || s < 0.0 || s > reach.x - 8.0 || age < 0.0 || age >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float left = AgN(p.x + at.x, p.y * 1.3 - at.y) * min(1.0, min((reach.y - side) / 10.0, s / 14.0 + 0.2)) - age * 0.95 - 0.06;
    if (left < 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = AgStep(lerp(0.62, 0.3, age) * (left < 0.05 ? 1.2 : 1.0));
    return AgMix((left < 0.05 || AgN(p.x * 0.9 + t * 6.0, p.y * 1.2 - t * 4.0) > 0.64 ? AG_L : AG_M) * a, a);
}

#endif
