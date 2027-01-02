// draws the Sunflower's fireball from a list of round pieces (Tommy's Attack 1, 2027-01-01, GD - Sunflower Fireball Attack Prompt).
// SunflowerFire.cs makes the lists. every game pixel is worked out on its own, so all of it is on the 64 px grid. only maths in here,
// nothing of Unity's.

#ifndef SUNFLOWER_FIRE
#define SUNFLOWER_FIRE

#define SF_MOST 48
#define SF_GLOW 4.0
#define SF_STEPS 5.0

float3 SfToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float SfHash(float2 p)
{
    float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
    q += dot(q, float3(q.y, q.z, q.x) + 33.33);
    return frac((q.x + q.y) * q.z);
}
float SfNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(SfHash(i), SfHash(i + float2(1.0, 0.0)), f.x), lerp(SfHash(i + float2(0.0, 1.0)), SfHash(i + float2(1.0, 1.0)), f.x), f.y);
}

// from the heart of the fire to its edge (screen colours)
float3 SfColour(float hot)
{
    return (hot > 0.9 ? float3(255.0, 249.0, 195.0) : hot > 0.68 ? float3(255.0, 224.0, 93.0) : hot > 0.42 ? float3(254.0, 181.0, 41.0) : hot > 0.24 ? float3(238.0, 131.0, 16.0) : float3(183.0, 80.0, 15.0)) / 255.0;
}

// a screen colour with alpha a. the page mixes in screen colours, the game in linear ones: this comes closest over grass, dark and pale
float4 SfMix(float3 colour, float a)
{
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float3 drawn = colour * a;
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 middleL = (SfToLinear(grass) + SfToLinear(brown)) * 0.5;
    float3 middle = (SfToLinear(drawn + (1.0 - a) * grass) + SfToLinear(drawn + (1.0 - a) * brown)) * 0.5;
    float3 apart = SfToLinear(pale) - middleL;
    float keep = clamp(dot(SfToLinear(min(drawn + (1.0 - a) * pale, 1.0)) - middle, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// here: the middle of this pixel, in game pixels, in the same place the pieces are counted from. pieces: x, y, radius, heat. count: how
// many. flow: which way the ragged edges run, pixels a second. ragged: how ragged. t: seconds, running on (start it at 0 with every attack)
// comes back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays
float4 SunflowerFire(float2 here, float4 pieces[SF_MOST], int count, float2 flow, float ragged, float t)
{
    float cold = 1.0, glow = 0.0;
    for (int i = 0; i < count; i++)
    {
        float4 p = pieces[i];
        if (p.z <= 0.5 || p.w <= 0.05) continue;
        float d2 = dot(here - p.xy, here - p.xy);
        float q = 1.0 - d2 / (p.z * p.z);
        if (q > 0.0) cold *= 1.0 - min(0.97, p.w * q * q * 0.78);
        glow = max(glow, (1.0 - sqrt(d2) / (p.z + SF_GLOW)) * min(1.0, p.w));
    }
    float hot = 1.0 - cold;
    if (hot > 0.04)
    {
        float2 u = here - flow * t;
        hot -= 0.4 * ragged * (0.75 * SfNoise(u * 0.2) + 0.35 * SfNoise(u * 0.47 + float2(9.0, 0.0)) - 0.12) * (1.25 - hot * 0.55);
    }
    if (hot > 0.12) return float4(SfToLinear(SfColour(hot)), 1.0);

    float a = floor(min(1.0, glow * 1.5) * SF_STEPS + 0.5) / SF_STEPS * 0.27;
    return SfMix(float3(255.0, 155.0, 45.0) / 255.0, a);
}

// the ring that opens where it leaves, broken up as it goes. radius, thick: in pixels. k: how strong, 0 to 1. quad: 41 x 41, px: how far
// this pixel's middle is from the middle one
float4 SunflowerRing(float2 px, float since, float t)
{
    float z = since / 0.28;
    if (z < 0.0 || z >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float radius = lerp(8.0, 15.2, 1.0 - pow(1.0 - z, 2.2)), thick = lerp(3.4, 1.0, z), k = pow(1.0 - z, 0.8);
    float a = length(px) > 0.0 ? atan2(-px.y, px.x) : 0.0, off = abs(length(px) - radius);
    float g = 0.5 + 0.3 * sin(a * 5.0 + 1.0 + t * 3.0) + 0.2 * sin(a * 11.0 - t * 2.0);
    if (off > thick * 0.5 * (0.5 + g) || g <= (1.0 - k) * 0.9) return float4(0.0, 0.0, 0.0, 0.0);
    return SfMix(SfColour(off < thick * 0.22 ? 1.0 : 0.8), min(1.0, floor(k * 4.0 + 1.5) / 5.0));
}

// the ball's light on her, drawn over her own picture where it reaches. own: her picture here, a screen colour (sRGB) with its alpha.
// light: x, y, how far it reaches, how strong; of more balls the strongest here. comes back as a screen colour and its alpha, for a plain
// alpha blend
float4 SunflowerLit(float4 own, float2 here, float4 lights[4])
{
    float k = 0.0;
    for (int i = 0; i < 4; i++) k = max(k, (1.0 - length(here - lights[i].xy) / max(0.01, lights[i].z)) * lights[i].w);
    k = floor(clamp(k, 0.0, 1.0) * SF_STEPS + 0.5) / SF_STEPS;
    if (own.a <= 0.0 || k <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    return float4(min(own.r * (1.0 + 0.3 * k) + 22.0 / 255.0 * k, 1.0), min(own.g * (1.0 + 0.14 * k) + 7.0 / 255.0 * k, 1.0), own.b * (1.0 - 0.1 * k), own.a);
}

#endif
