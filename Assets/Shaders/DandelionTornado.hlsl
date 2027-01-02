// the Dandelion's tornado, all of it particles (Tommy's Tornado 1, 2027-01-01, GD - Dandelion Tornado Prompt). every particle is worked
// out from its number and the time alone, so nothing has to be kept or moved by the CPU: a mesh of TN_ALL small quads, TornadoBit in the
// vertex shader, TornadoPixel in the fragment shader. only maths in here, nothing of Unity's. places are in game pixels (64 a tile) from
// the tornado's own place on the ground, y up.

#ifndef DANDELION_TORNADO
#define DANDELION_TORNADO

#define TN_TAU 6.28318531

// the mesh: these many quads, in this order, and the order they are drawn in
#define TN_SPECKS 1100
#define TN_STREAKS 170
#define TN_STREAK 25
#define TN_DRAWN 220
#define TN_TAIL 14
#define TN_LEAVES 96
#define TN_SEEDS 44
#define TN_DUST 70
#define TN_ALL 8640

// the sheet: cells of 13 x 13, 16 columns (quarter pixel steps), these rows
#define TN_COLUMNS 16.0
#define TN_ROWS 43.0
#define TN_ROW_STREAK 20.0
#define TN_ROW_LEAF 24.0
#define TN_ROW_SEED 36.0
#define TN_ROW_DUST 39.0

struct TornadoBitOut
{
    float2 corner;  // the quad's bottom left corner, from the tornado's place
    float2 size;    // the quad, in game pixels. 0: nothing to draw
    float2 cell;    // the bottom left corner of the same piece of the sheet, in its pixels, from the sheet's bottom left
    float solid;    // how solid, 0 to 1
};

float TnHash(float n) { float p = frac(n * 0.1031); p *= p + 33.33; p *= p + p; return frac(p); }
float TnEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }

// where on the funnel: how high (0 to 1) and at what angle. out: from its foot, and in z the depth, under 0 on the far side; w: how wide
// it is there. grown: 0 to 1 as it forms. apart: 0 to 1 as it flies apart. wide: this particle's own place, about 1. size: 1, 1.35 with Hurricane
float4 TnFunnel(float high, float angle, float t, float grown, float apart, float wide, float size)
{
    float r = (32.0 + 68.0 * pow(max(high, 0.0), 1.2)) * wide * lerp(0.35, 1.0, grown) * (1.0 + apart * 1.1);
    float s = sin(angle);
    return float4((cos(angle) * r + sin(t * 1.9 + high * 2.6) * 14.0 * high) * size, (high * 160.0 * lerp(0.2, 1.0, grown) - s * r * 0.4 - apart * apart * 18.0) * size, s, r);
}
float TnEnds(float high) { return clamp(high / 0.06, 0.0, 1.0) * clamp((1.0 - high) / 0.12, 0.0, 1.0); }

// a particle on its way up: back come how high, its angle, and how far out its own place is
float3 TnRising(float i, float seed, float life, float t)
{
    float q = t / (life * (0.8 + 0.45 * TnHash(i * 1.7 + seed))) + TnHash(i * 2.3 + seed + 5.0), turn = floor(q);
    float high = pow(q - turn, 0.72), band = i - 10.0 * floor(i / 10.0);
    return float3(high, (band + (TnHash(i * 3.9 + seed + turn * 0.37) - 0.5) * 0.22) / 10.0 * TN_TAU + high * 4.4 + t * 5.0, 0.84 + 0.32 * TnHash(i * 5.1 + seed));
}

// the way of a particle that is drawn in from the edge of its area, w from 0 to 1. area: that radius in pixels, for size 1. z: the depth
float3 TnDrawnIn(float w, float start, float edge, float high, float size)
{
    float e = pow(max(w, 0.0), 1.7), r = lerp(edge, 32.0, e), a = start + 2.86 * w * w, s = sin(a);
    return float3(cos(a) * r, -s * r * lerp(1.0, 0.4, e) + high * (1.0 - e) + e * e * e * 12.0, s) * float3(size, size, 1.0);
}

// number: 0 to TN_ALL - 1. part: -1 for the far half (behind the insects), 1 for the near half (in front of them). t: seconds since it
// was cast. grown: s(t / 1). gone: 0, then 0 to 1 over 0.8 s once it ends. area: the radius that drags insects in, in pixels, without
// Hurricane (112). size: 1, or 1.35. seed: 0; for Hurricane draw the mesh a second time with seed 500 and share 0.35, so it is as thick
TornadoBitOut TornadoBit(int number, float part, float t, float grown, float gone, float area, float size, float seed, float share)
{
    TornadoBitOut o;
    o.corner = float2(0.0, 0.0);
    o.size = float2(0.0, 0.0);
    o.cell = float2(0.0, 0.0);
    o.solid = 0.0;
    float apart = TnEase(gone), all = pow(max(0.0, 1.0 - gone), 1.1), i, j = 0.0, row, solid, shape = 5.0;
    float3 at;

    if (number < TN_SPECKS)
    {
        i = float(number);
        if (i >= floor(1100.0 * lerp(0.3, 1.0, grown) * share + 0.5)) return o;
        float3 p = TnRising(i, seed, 1.25, t);
        at = TnFunnel(p.x, p.y, t, grown, apart, p.z, size).xyz;
        float e = TnHash(i * 7.7 + seed), z = max(1.0, 2.5 * (0.45 + 0.75 * TnHash(i * 9.1 + seed)) * (at.z < -0.2 ? 0.75 : 1.0));
        row = (z < 1.5 ? 0.0 : z < 1.875 ? 1.0 : z < 2.5 ? 2.0 : 3.0) * 5.0 + (e > 0.7 ? 0.0 : e > 0.5 ? 1.0 : e > 0.35 ? 2.0 : e > 0.12 ? 3.0 : 4.0);
        solid = all * TnEnds(p.x);
    }
    else if (number < TN_SPECKS + TN_STREAKS * TN_STREAK)
    {
        int k = number - TN_SPECKS;
        i = floor((float(k) + 0.5) / float(TN_STREAK));
        j = float(k) - i * float(TN_STREAK);
        float n = floor(18.0 * (0.6 + 0.8 * TnHash(i * 4.4 + seed)) + 0.5);
        if (j >= n || i >= floor(float(TN_STREAKS) * share + 0.5)) return o;
        float3 p = TnRising(i, 40.0 + seed, 1.5, t);
        float4 head = TnFunnel(p.x, p.y, t, grown, apart, p.z * 1.03, size);
        at = float3(TnFunnel(p.x, p.y - j / max(6.0, head.w), t, grown, apart, p.z * 1.03, size).xy, head.z);
        float pale = TnHash(i * 6.2 + seed) > 0.5 ? 0.0 : 1.0;
        row = TN_ROW_STREAK + (head.z > -0.1 && j < n * 0.55 ? pale : j < n * 0.4 ? 2.0 + pale : 3.0);
        solid = all * TnEnds(p.x) * (1.0 - j / n) * 0.9;
    }
    else if (number < TN_SPECKS + TN_STREAKS * TN_STREAK + TN_DRAWN * TN_TAIL)
    {
        int k = number - TN_SPECKS - TN_STREAKS * TN_STREAK;
        i = floor((float(k) + 0.5) / float(TN_TAIL));
        j = float(TN_TAIL) - 1.0 - (float(k) - i * float(TN_TAIL));
        if (i >= floor(220.0 * lerp(0.4, 1.0, grown) * share + 0.5)) return o;
        float q = t / (1.5 * (0.75 + 0.6 * TnHash(i * 1.3 + 400.0 + seed))) + TnHash(i * 2.9 + 410.0 + seed), turn = floor(q), u = q - turn;
        float start = TnHash(i * 3.7 + turn * 0.61 + 420.0 + seed) * TN_TAU, edge = area * (0.94 + 0.06 * TnHash(i * 4.3 + 430.0 + seed)), high = 140.0 * TnHash(i * 5.9 + 440.0 + seed);
        at = TnDrawnIn(u, start, edge, high, size);
        float kind = TnHash(i * 8.3 + 460.0 + seed), third = i - 3.0 * floor(i / 3.0);
        solid = all * grown * clamp(u / 0.16, 0.0, 1.0) * clamp((1.0 - u) / 0.1, 0.0, 1.0) * (1.0 - apart);
        if (kind < 0.45)
        {
            if (j > 0.5) return o;
            if (kind < 0.16) { row = TN_ROW_SEED + third; shape = 13.0; }
            else if (kind < 0.32) { float way = floor(t * 4.0 + i); row = TN_ROW_LEAF + third * 4.0 + way - 4.0 * floor(way / 4.0); shape = 13.0; }
            else row = TN_ROW_DUST + 3.0;
        }
        else if (j < 0.5) row = TnHash(i + 450.0 + seed) > 0.55 ? 10.0 : 11.0;
        else
        {
            // its tail: one pixel further back each time, along the way it came
            float n = floor(10.0 * (0.35 + u) + 0.5);
            if (j > n) return o;
            float fast = length(at.xy - TnDrawnIn(u - 0.01, start, edge, high, size).xy) / 0.01, w = u - j / max(1.0, fast);
            if (w <= 0.0) return o;
            at.xy = TnDrawnIn(w, start, edge, high, size).xy;
            row = TN_ROW_STREAK + 3.0;
            solid *= (1.0 - (j - 1.0) / n) * 0.75;
        }
    }
    else if (number < TN_ALL - TN_DUST - TN_SEEDS)
    {
        i = float(number - (TN_ALL - TN_DUST - TN_SEEDS - TN_LEAVES));
        if (i >= floor(float(TN_LEAVES) * share + 0.5)) return o;
        float3 p = TnRising(i, 80.0 + seed, 1.9, t);
        at = TnFunnel(p.x, p.y, t, grown, apart, p.z * 1.06, size).xyz;
        float way = floor(t * 5.0 + i);
        row = TN_ROW_LEAF + (i - 3.0 * floor(i / 3.0)) * 4.0 + way - 4.0 * floor(way / 4.0);
        shape = 13.0;
        solid = all * TnEnds(p.x);
    }
    else if (number < TN_ALL - TN_DUST)
    {
        i = float(number - (TN_ALL - TN_DUST - TN_SEEDS));
        if (i >= floor(float(TN_SEEDS) * share + 0.5)) return o;
        float3 p = TnRising(i, 120.0 + seed, 2.2, t);
        at = TnFunnel(p.x, p.y, t, grown, apart, p.z * 1.1, size).xyz;
        row = TN_ROW_SEED + (cos(p.y) > 0.3 ? 1.0 : cos(p.y) < -0.3 ? 2.0 : 0.0);
        shape = 13.0;
        solid = all * TnEnds(p.x);
    }
    else
    {
        // dust round its foot
        i = float(number - (TN_ALL - TN_DUST));
        if (i >= floor(float(TN_DUST) * share + 0.5)) return o;
        float q = t / (0.5 + 0.5 * TnHash(i + 300.0 + seed)) + TnHash(i + 310.0 + seed), h = q - floor(q), a = TnHash(i * 3.3 + floor(q) + seed) * TN_TAU + h * 3.0;
        float r = (32.0 + h * (16.0 + 26.0 * TnHash(i + 320.0 + seed))) * lerp(0.4, 1.0, grown), e = TnHash(i + 330.0 + seed);
        at = float3(cos(a) * r, -2.0 - sin(a) * r * 0.4 + h * (1.0 - h) * 22.0 * TnHash(i + 340.0 + seed), sin(a)) * float3(size, size, 1.0);
        row = TN_ROW_DUST + (e > 0.5 ? 0.0 : e > 0.25 ? 1.0 : 2.0);
        solid = all * (1.0 - h) * 0.85;
    }

    if ((at.z < 0.0 ? -1.0 : 1.0) * part < 0.0 || solid <= 0.02) return o;

    // in quarters of a pixel, so it glides, always on the 64 px grid
    float2 quarters = floor(at.xy * 4.0 + 0.5), whole = floor(quarters / 4.0), step = quarters - whole * 4.0;
    float2 inset = shape > 9.0 ? float2(0.0, 0.0) : float2(5.0, 3.0);
    o.size = shape > 9.0 ? float2(13.0, 13.0) : float2(6.0, 6.0);
    o.corner = whole - 6.0 + inset;
    o.cell = float2((step.x + 4.0 * step.y) * 13.0, (TN_ROWS - 1.0 - row) * 13.0) + inset;
    o.solid = solid;
    return o;
}

float3 TnToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }

// bit: the sheet here, its plain numbers (screen colour, and how much of the pixel it covers). solid: from TornadoBit. tint: white, or the
// element's colour with Elemental Vortex. comes back for Blend One OneMinusSrcAlpha, in linear colour
float4 TornadoPixel(float4 bit, float solid, float3 tint)
{
    if (bit.a <= 0.0 || solid <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = bit.a * pow(min(1.0, solid), 0.85);
    // the page mixes in screen colours, the game in linear ones: this comes closest over grass, dark and pale, grass first
    float3 drawn = bit.rgb * tint * a;
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 grassL = TnToLinear(grass), brownL = TnToLinear(brown), paleL = TnToLinear(pale);
    float3 middleL = grassL * 0.6 + brownL * 0.3 + paleL * 0.1;
    float3 overGrass = TnToLinear(drawn + (1.0 - a) * grass), overBrown = TnToLinear(drawn + (1.0 - a) * brown), overPale = TnToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middle = overGrass * 0.6 + overBrown * 0.3 + overPale * 0.1;
    float3 g = grassL - middleL, b = brownL - middleL, p = paleL - middleL;
    float keep = clamp((dot(g, overGrass - middle) * 0.6 + dot(b, overBrown - middle) * 0.3 + dot(p, overPale - middle) * 0.1)
        / (dot(g, g) * 0.6 + dot(b, b) * 0.3 + dot(p, p) * 0.1), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

#endif
