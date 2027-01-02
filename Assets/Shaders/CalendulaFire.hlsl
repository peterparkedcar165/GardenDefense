// draws the Calendula's golden fire from a list of round pieces (Tommy's Golden breath, 2027-01-01, GD - Calendula Fire Prompt).
// CalendulaFire.cs makes the lists. every game pixel is worked out on its own, so all of it is on the 64 px grid. only maths in here,
// nothing of Unity's.

#ifndef CALENDULA_FIRE
#define CALENDULA_FIRE

#define CF_MOST 128
#define CF_GLOW 2.0
#define CF_STEPS 5.0

float3 CfToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float CfHash(float2 p)
{
    float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
    q += dot(q, float3(q.y, q.z, q.x) + 33.33);
    return frac((q.x + q.y) * q.z);
}
float CfNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(CfHash(i), CfHash(i + float2(1.0, 0.0)), f.x), lerp(CfHash(i + float2(0.0, 1.0)), CfHash(i + float2(1.0, 1.0)), f.x), f.y);
}

// from the heart of the fire to its edge (screen colours)
float3 CfGold(float hot)
{
    return (hot > 0.9 ? float3(255.0, 251.0, 214.0) : hot > 0.68 ? float3(255.0, 232.0, 122.0) : hot > 0.42 ? float3(253.0, 203.0, 52.0) : hot > 0.24 ? float3(240.0, 166.0, 28.0) : float3(190.0, 112.0, 18.0)) / 255.0;
}

// here: the middle of this pixel, in game pixels, in the same place the pieces are counted from. pieces: x, y, radius, heat. count: how
// many. flow: which way the ragged edges run, pixels a second. ragged: how ragged. t: seconds since the attack started
// comes back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays
float4 CalendulaFire(float2 here, float4 pieces[CF_MOST], int count, float2 flow, float ragged, float t)
{
    float cold = 1.0, glow = 0.0;
    for (int i = 0; i < count; i++)
    {
        float4 p = pieces[i];
        if (p.z <= 0.5 || p.w <= 0.05) continue;
        float d2 = dot(here - p.xy, here - p.xy);
        float q = 1.0 - d2 / (p.z * p.z);
        if (q > 0.0) cold *= 1.0 - min(0.97, p.w * q * q * 0.78);
        glow = max(glow, (1.0 - sqrt(d2) / (p.z + CF_GLOW)) * min(1.0, p.w));
    }
    float hot = 1.0 - cold;
    if (hot > 0.04)
    {
        float2 u = here - flow * t;
        hot -= 0.4 * ragged * (0.75 * CfNoise(u * 0.2) + 0.35 * CfNoise(u * 0.47 + float2(9.0, 0.0)) - 0.12) * (1.25 - hot * 0.55);
    }
    if (hot > 0.12) return float4(CfToLinear(CfGold(hot)), 1.0);

    float a = floor(min(1.0, glow * 1.5) * CF_STEPS + 0.5) / CF_STEPS * 0.21;
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    // the page mixes in screen colours, the game in linear ones: this comes closest over grass, over dark and over pale
    float3 drawn = float3(255.0, 196.0, 64.0) / 255.0 * a;
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 middleL = (CfToLinear(grass) + CfToLinear(brown)) * 0.5;
    float3 middle = (CfToLinear(drawn + (1.0 - a) * grass) + CfToLinear(drawn + (1.0 - a) * brown)) * 0.5;
    float3 apart = CfToLinear(pale) - middleL;
    float keep = clamp(dot(CfToLinear(min(drawn + (1.0 - a) * pale, 1.0)) - middle, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// the fire's light on her, drawn over her own picture where it reaches. own: her picture here, a screen colour (sRGB) with its alpha.
// lights: two of them, x, y, how far they reach, how strong. comes back as a screen colour and its alpha, for a plain alpha blend
float4 CalendulaLit(float4 own, float2 here, float4 hand, float4 lantern)
{
    float k = max((1.0 - length(here - hand.xy) / max(0.01, hand.z)) * hand.w, (1.0 - length(here - lantern.xy) / max(0.01, lantern.z)) * lantern.w);
    k = floor(clamp(k, 0.0, 1.0) * CF_STEPS + 0.5) / CF_STEPS;
    if (own.a <= 0.0 || k <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    return float4(min(own.r * (1.0 + 0.3 * k) + 22.0 / 255.0 * k, 1.0), min(own.g * (1.0 + 0.14 * k) + 7.0 / 255.0 * k, 1.0), own.b * (1.0 - 0.1 * k), own.a);
}

#endif
