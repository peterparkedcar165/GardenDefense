#ifndef GARDEN_WATER_MIX
#define GARDEN_WATER_MIX

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// for what shows in the water (WaterReflection and WaterStar; Tommy, 2026-12-27, GD - Water Reflections Prompt). include it
// after Lit2DCommon.hlsl

// the water sheet's main flat colour, linear, set for every shader by WaterReflections
half4 _WaterMain;

// a plain colour the way the 2d lights light it at a place on the screen
half3 WaterLit(half3 albedo, half2 lightingUV)
{
    SurfaceData2D surfaceData;
    InputData2D inputData;
    InitializeSurfaceData(albedo, 1, surfaceData);
    InitializeInputData(float2(0, 0), lightingUV, inputData);
    return CombinedShapeLightShared(surfaceData, inputData).rgb;
}

// a colour laid over the water at a strength. water: the flat water's main colour as it is lit here, linear. over: the colour as
// it is seen (gamma). goes out with Blend One OneMinusSrcAlpha.
// the page Tommy picked the look on mixes colours as they are seen, where 50% lies halfway. this screen is linear, where a plain
// 50% leaves dark things in the water about half as strong and makes light ones stronger. so the mix is worked out as on the
// page, and what goes out is what the blending has to add and how much of the water it has to keep to come to it: exactly right
// on the main colour, and on the two darker flat colours and the clouds the difference to it stays as clear as it would
half4 OverWater(half3 water, half3 over, half strength)
{
    half3 under = LinearToSRGB(water);
    half3 mixed = lerp(under, over, strength);
    half3 goal = SRGBToLinear(mixed);
    half3 slope = (1 - strength) * pow(max(mixed, 0.001) / max(under, 0.001), 1.2);
    // no more than the blending can take away again
    half3 most = goal / max(water, 0.0001);
    half keep = min(saturate(dot(slope, half3(0.2, 0.5, 0.3))), min(most.r, min(most.g, most.b)));
    return half4(goal - keep * water, 1 - keep);
}

#endif
