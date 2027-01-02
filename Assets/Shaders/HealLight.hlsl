// the light of a heal, on anything that is healed (Tommy's Healing 1, 2027-01-01, GD - Healing Particles Prompt): small crosses and
// sparkles that rise, and light that washes up its body. one sheet and one shader for every colour. only maths in here, nothing of Unity's.

#ifndef HEAL_LIGHT
#define HEAL_LIGHT

#define HL_STEPS 5.0

float3 HlToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }

// a colour by its hue (0 to 360), how colourful it is and how light (both 0 to 1). a screen colour (sRGB)
float3 HlColour(float hue, float much, float light)
{
    float3 k = float3(0.0, 8.0, 4.0) + hue / 30.0;
    k = k - 12.0 * floor(k / 12.0);
    float a = much * min(light, 1.0 - light);
    return light - a * max(float3(-1.0, -1.0, -1.0), min(min(k - 3.0, 9.0 - k), float3(1.0, 1.0, 1.0)));
}

// the three colours of a heal, from nearly white to deep, and the light it adds. hue and much: 125 and 0.9 is healing's own green
float3 HealWhite(float hue, float much) { return HlColour(hue, much, 0.95); }
float3 HealBright(float hue, float much) { return HlColour(hue, much, 0.634); }
float3 HealDeep(float hue, float much) { return HlColour(hue, much, 0.4655); }
float3 HealAdded(float hue, float much) { return HlColour(hue, much, 0.5); }

// ---------- crosses and sparkles ----------

// cell: heal_shapes.png here, as plain numbers: how much of the white, the bright and the deep colour, and how solid
// light: 0 to 1. added: 0.05 for a cross, 0.25 for a sparkle
// comes back for Blend One OneMinusSrcAlpha, in linear colour: rgb is added, 1 - a of what is behind stays
float4 HealShape(float4 cell, float hue, float much, float light, float added)
{
    if (cell.a <= 0.0 || light <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(cell.a * min(1.0, light), 0.85);
    float3 colour = (HealWhite(hue, much) * cell.r + HealBright(hue, much) * cell.g + HealDeep(hue, much) * cell.b) / max(0.001, cell.r + cell.g + cell.b);
    float3 drawn = colour * a + HealAdded(hue, much) * (a * added);

    // the page mixes in screen colours, the game in linear ones: this comes closest over grass, over dark plants and over pale ones
    float3 grass = float3(0.17380, 0.46947, 0.14642);
    float3 brown = float3(0.48, 0.24, 0.12);
    float3 pale = float3(0.99, 0.93, 0.62);
    float3 middleL = (HlToLinear(grass) + HlToLinear(brown)) * 0.5;
    float3 middle = (HlToLinear(min(drawn + (1.0 - a) * grass, 1.0)) + HlToLinear(min(drawn + (1.0 - a) * brown, 1.0))) * 0.5;
    float3 overPale = HlToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 apart = HlToLinear(pale) - middleL;
    float keep = clamp(dot(overPale - middle, apart) / dot(apart, apart), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// ---------- the light that washes up it ----------

// over its own picture. own: its picture here, a screen colour (sRGB) with its alpha. up: the row of this pixel, 0 at its feet
// tall: how many rows of its picture are drawn. since: seconds since the heal; it takes 0.6
// comes back as a screen colour and its alpha, for a plain alpha blend
float4 HealWash(float4 own, float up, float tall, float since, float hue, float much)
{
    float t = since / 0.6;
    if (own.a <= 0.0 || t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float band = lerp(-5.0, tall + 21.0, t);
    float z = 1.0 - abs(up - band) / 13.0;
    float q = z > 0.0 ? floor(z * HL_STEPS + 0.5) / HL_STEPS * 0.65 : 0.0;
    if (up < band) q = max(q, 0.22 * (1.0 - t) * 0.65);
    float light = own.r * 0.3 + own.g * 0.5 + own.b * 0.2;
    float3 colour = light > 0.5 ? HealWhite(hue, much) : light > 0.16 ? HealBright(hue, much) : HealDeep(hue, much);
    return float4(colour, q * (light > 0.16 ? 1.0 : 0.55) * own.a);
}

#endif
