// the dust where an insect falls to the ground, whatever brought it down (Tommy, 2027-01-02, GD - Leaf Assassin Cuts Prompt). every game pixel
// is worked out on its own, so it is on the 64 px grid. only maths in here, nothing of Unity's. it comes back for Blend One
// OneMinusSrcAlpha, in linear colour

#ifndef LANDING_DUST
#define LANDING_DUST

#define LD_PUFFS 18
#define LD_STEPS 5.0

float3 LdToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float LdStep(float z) { return floor(clamp(z, 0.0, 1.0) * LD_STEPS + 0.5) / LD_STEPS; }
float LdEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float LdHash(float2 p) { float3 q = frac(float3(p.x, p.y, p.x) * 0.1031); q += dot(q, float3(q.y, q.z, q.x) + 33.33); return frac((q.x + q.y) * q.z); }
float LdNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(LdHash(i), LdHash(i + float2(1.0, 0.0)), f.x), lerp(LdHash(i + float2(0.0, 1.0)), LdHash(i + float2(1.0, 1.0)), f.x), f.y);
}

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale, grass first
float4 LdMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 grassL = LdToLinear(grass), brownL = LdToLinear(brown), paleL = LdToLinear(pale);
    float3 middleL = grassL * 0.6 + brownL * 0.3 + paleL * 0.1;
    float3 overGrass = LdToLinear(min(drawn + (1.0 - a) * grass, 1.0)), overBrown = LdToLinear(min(drawn + (1.0 - a) * brown, 1.0)), overPale = LdToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middle = overGrass * 0.6 + overBrown * 0.3 + overPale * 0.1;
    float3 g = grassL - middleL, b = brownL - middleL, p = paleL - middleL;
    float keep = clamp((dot(g, overGrass - middle) * 0.6 + dot(b, overBrown - middle) * 0.3 + dot(p, overPale - middle) * 0.1)
        / (dot(g, g) * 0.6 + dot(b, b) * 0.3 + dot(p, p) * 0.1), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// round puffs that run into each other, torn at the edge. here: this pixel, in whole game pixels of the world, y up.
// puffs: x, y (counted the same way), radius, strength, from LandingDust.cs. t: seconds, running on. quad: holds every puff
float4 DustFog(float2 here, float4 puffs[LD_PUFFS], int count, float t)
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
    float v = f * (0.62 + 0.76 * LdNoise(float2(here.x * 0.19, -here.y * 0.19 - t * 2.2))), a = LdStep(v * 1.5) * 0.7;
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float lit = u / f + v * 0.3;
    return LdMix((lit > 0.34 ? float3(236.0, 222.0, 190.0) / 255.0 : lit > -0.05 ? float3(206.0, 184.0, 142.0) / 255.0 : float3(164.0, 138.0, 98.0) / 255.0) * a, a);
}

#endif
