#ifndef GARDEN_WATER_SURFACE
#define GARDEN_WATER_SURFACE

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// the numbers of WaterSurface.shader, the same in all of its passes, which pixels of a water sheet are flat water, and the
// clouds that drift through them

CBUFFER_START(UnityPerMaterial)
    half4 _Color;
    // the sheet's flat colours as they are seen (gamma), and how far off a pixel may be from one of them
    half4 _FlatA;
    half4 _FlatB;
    half4 _FlatC;
    half _FlatReach;
    // the clouds: how strong they are, how far the sky has drifted (whole pixels of the map), and for each of the three sizes how
    // likely a square of the sky holds one. per size: a cloud's pixels, a square's pixels, the sheet's columns and rows
    half _CloudStrength;
    float4 _CloudDrift;
    float4 _CloudChance;
    float4 _CloudCutA;
    float4 _CloudCutB;
    float4 _CloudCutC;
CBUFFER_END

TEXTURE2D(_CloudSheetA);
SAMPLER(sampler_CloudSheetA);
TEXTURE2D(_CloudSheetB);
SAMPLER(sampler_CloudSheetB);
TEXTURE2D(_CloudSheetC);
SAMPLER(sampler_CloudSheetC);

half MostOff(half3 a, half3 b)
{
    half3 off = abs(a - b);
    return max(off.r, max(off.g, off.b));
}

// flat water, not the bank, the shore's light edge or a glint
bool IsFlatWater(half4 drawn)
{
    half3 seen = LinearToSRGB(drawn.rgb);
    half off = min(MostOff(seen, _FlatA.rgb), min(MostOff(seen, _FlatB.rgb), MostOff(seen, _FlatC.rgb)));
    return drawn.a > 0.9 && off <= _FlatReach;
}

// four numbers from 0 to 1, always the same ones for the same square of the sky
float4 SkyDice(float2 square)
{
    float4 p = frac(square.xyxy * float4(0.1031, 0.1030, 0.0973, 0.1099));
    p += dot(p, p.wzxy + 33.33);
    return frac((p.xxyz + p.yzzw) * p.zywx);
}

// the clouds of one size over a pixel of the sky. the sky is cut into squares a little bigger than such a cloud, and each holds one
// of the sheet's shapes or none, somewhere in it, mirrored half of the time, at exactly its own pixels
half SkyCloud(TEXTURE2D_PARAM(sheet, sheetSampler), float2 pixel, float4 cut, float chance, float seed)
{
    float2 square = floor(pixel / cut.y);
    float4 dice = SkyDice(square + seed);
    float2 at = pixel - square * cut.y - floor(dice.yz * (cut.y - cut.x));
    if (dice.x >= chance || any(at < 0) || any(at >= cut.x)) return 0;
    if (frac(dice.w * 97) < 0.5) at.x = cut.x - 1 - at.x;
    float shape = min(floor(dice.w * cut.z * cut.w), cut.z * cut.w - 1);
    float2 corner = float2(fmod(shape, cut.z), floor(shape / cut.z));
    float2 uv = (corner + (at + 0.5) / cut.x) / cut.zw;
    return SAMPLE_TEXTURE2D_LOD(sheet, sheetSampler, uv, 0).a;
}

// how much cloud lies over a place in the world, 0 to 1. where two overlap the thicker one counts, they don't add up
half SkyClouds(float2 world)
{
    float2 pixel = floor(world * 64) - _CloudDrift.xy;
    half a = SkyCloud(TEXTURE2D_ARGS(_CloudSheetA, sampler_CloudSheetA), pixel, _CloudCutA, _CloudChance.x, 0);
    half b = SkyCloud(TEXTURE2D_ARGS(_CloudSheetB, sampler_CloudSheetB), pixel, _CloudCutB, _CloudChance.y, 37);
    half c = SkyCloud(TEXTURE2D_ARGS(_CloudSheetC, sampler_CloudSheetC), pixel, _CloudCutC, _CloudChance.z, 71);
    return max(a, max(b, c));
}

#endif
