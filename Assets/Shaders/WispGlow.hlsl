// the golden glow behind the Calendula's wisp (Tommy's Wisp 1, 2027-01-01, GD - Calendula Wisp Light Prompt). every game pixel is worked
// out on its own, so all of it is on the 64 px grid. only maths in here, nothing of Unity's.

#ifndef WISP_GLOW
#define WISP_GLOW

float3 WgToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }

// px: how far the middle of this pixel is from the glow's middle, in game pixels (64 a tile). t: seconds. k: 1, or less as the wisp fades
// quad: 30 x 30. comes back for Blend One OneMinusSrcAlpha, in linear colour
float4 WispGlow(float2 px, float t, float k)
{
    float beat = 0.8 + 0.2 * sin(t * 7.0);
    float a = floor(clamp((1.0 - length(px) / 13.6) * beat * 1.5, 0.0, 1.0) * 5.0 + 0.5) / 5.0 * 0.3 * k;
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    // the page mixes in screen colours, the game in linear ones: this comes closest over grass, over dark and over pale
    float3 drawn = float3(255.0, 196.0, 64.0) / 255.0 * a;
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 middleL = (WgToLinear(grass) + WgToLinear(brown)) * 0.5;
    float3 middle = (WgToLinear(drawn + (1.0 - a) * grass) + WgToLinear(drawn + (1.0 - a) * brown)) * 0.5;
    float3 apart = WgToLinear(pale) - middleL;
    float keep = clamp(dot(WgToLinear(min(drawn + (1.0 - a) * pale, 1.0)) - middle, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

#endif
