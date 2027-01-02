// what elemental reactions look like (Tommy's nine saves, 2027-01-02, GD - Elemental Reactions Prompt). every game pixel is worked out on its
// own, so all of it is on the 64 px grid. only maths in here, nothing of Unity's. px: how far this pixel is from the effect's middle pixel,
// in whole game pixels, y up. t: 0 to 1 over a piece's life, if it says nothing else. the light comes back for Blend One
// OneMinusSrcAlpha, in linear colour. ReactionBody at the end recolours an insect's own picture

#ifndef ELEMENT_REACTIONS
#define ELEMENT_REACTIONS

#define ER_TAU 6.28318531
#define ER_PUFFS 32
#define ER_STEPS 5.0
#define ER_GLOW 4.0

// the colours: the six elements, Brittle's glass and Corrosion's acid
#define ER_FIRE 0.0
#define ER_ICE 1.0
#define ER_WATER 2.0
#define ER_POISON 3.0
#define ER_GRASS 4.0
#define ER_WIND 5.0
#define ER_GLASS 6.0
#define ER_ACID 7.0
// and the tones of each: white, light, middle, deep, outline, and the light it adds
#define ER_W 0.0
#define ER_L 1.0
#define ER_M 2.0
#define ER_D 3.0
#define ER_O 4.0
#define ER_G 5.0

float3 ErPick(float tone, float3 w, float3 l, float3 m, float3 d, float3 o, float3 g) { return (tone < 0.5 ? w : tone < 1.5 ? l : tone < 2.5 ? m : tone < 3.5 ? d : tone < 4.5 ? o : g) / 255.0; }
// a screen colour
float3 ErTone(float el, float tone)
{
    if (el < 0.5) return ErPick(tone, float3(255.0, 251.0, 214.0), float3(255.0, 232.0, 122.0), float3(253.0, 190.0, 52.0), float3(226.0, 120.0, 30.0), float3(110.0, 50.0, 14.0), float3(255.0, 190.0, 70.0));
    if (el < 1.5) return ErPick(tone, float3(255.0, 255.0, 255.0), float3(182.5, 231.8, 255.0), float3(89.3, 186.7, 249.9), float3(42.1, 115.2, 201.2), float3(14.5, 45.0, 92.0), float3(76.4, 194.8, 255.0));
    if (el < 2.5) return ErPick(tone, float3(255.0, 255.0, 255.0), float3(173.9, 240.1, 248.4), float3(59.3, 193.4, 234.6), float3(20.6, 122.5, 196.4), float3(9.3, 43.7, 96.1), float3(77.0, 205.7, 244.9));
    if (el < 3.5) return ErPick(tone, float3(240.0, 206.0, 255.0), float3(190.0, 118.0, 236.0), float3(126.0, 56.0, 180.0), float3(76.0, 28.0, 120.0), float3(30.0, 8.0, 54.0), float3(160.0, 80.0, 224.0));
    if (el < 4.5) return ErPick(tone, float3(226.0, 246.0, 150.0), float3(160.0, 210.0, 70.0), float3(92.0, 160.0, 48.0), float3(48.0, 104.0, 40.0), float3(22.0, 48.0, 26.0), float3(150.0, 220.0, 80.0));
    if (el < 5.5) return ErPick(tone, float3(255.0, 255.0, 255.0), float3(226.0, 250.0, 248.0), float3(178.0, 235.0, 242.0), float3(110.0, 180.0, 194.0), float3(30.0, 70.0, 82.0), float3(196.0, 246.0, 252.0));
    if (el < 6.5) return ErPick(tone, float3(246.0, 255.0, 250.0), float3(194.0, 250.0, 220.0), float3(112.0, 222.0, 168.0), float3(48.0, 142.0, 108.0), float3(14.0, 60.0, 48.0), float3(130.0, 255.0, 200.0));
    return ErPick(tone, float3(255.0, 236.0, 190.0), float3(255.0, 170.0, 110.0), float3(214.0, 84.0, 150.0), float3(126.0, 40.0, 142.0), float3(40.0, 12.0, 50.0), float3(255.0, 120.0, 130.0));
}
float3 ErColour(float el, float hot) { return ErTone(el, hot > 0.72 ? ER_W : hot > 0.45 ? ER_L : hot > 0.25 ? ER_M : ER_D); }

float3 ErToLinear(float3 c) { return pow((max(c, 0.0) + 0.055) / 1.055, float3(2.4, 2.4, 2.4)); }
float ErStep(float z) { return floor(clamp(z, 0.0, 1.0) * ER_STEPS + 0.5) / ER_STEPS; }
float ErEase(float z) { z = clamp(z, 0.0, 1.0); return z * z * (3.0 - 2.0 * z); }
float ErHalo(float s, float k) { float z = 1.0 - s / ER_GLOW; return z > 0.0 ? z * z * k : 0.0; }
float ErHash(float2 p) { float3 q = frac(float3(p.x, p.y, p.x) * 0.1031); q += dot(q, float3(q.y, q.z, q.x) + 33.33); return frac((q.x + q.y) * q.z); }
float ErNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(ErHash(i), ErHash(i + float2(1.0, 0.0)), f.x), lerp(ErHash(i + float2(0.0, 1.0)), ErHash(i + float2(1.0, 1.0)), f.x), f.y);
}
// how far p is from the line a to b
float ErLine(float2 p, float2 a, float2 b)
{
    float2 from = p - a, way = b - a;
    return length(from - way * clamp(dot(from, way) / max(0.000001, dot(way, way)), 0.0, 1.0));
}

// drawn: a screen colour already times its alpha, with added light in it. a: how much of what is behind it covers. the page mixes in
// screen colours, the game in linear ones: this comes closest over grass, dark and pale, grass first
float4 ErMix(float3 drawn, float a)
{
    float3 grass = float3(0.17380, 0.46947, 0.14642), brown = float3(0.48, 0.24, 0.12), pale = float3(0.99, 0.93, 0.62);
    float3 grassL = ErToLinear(grass), brownL = ErToLinear(brown), paleL = ErToLinear(pale);
    float3 middleL = grassL * 0.6 + brownL * 0.3 + paleL * 0.1;
    float3 overGrass = ErToLinear(min(drawn + (1.0 - a) * grass, 1.0)), overBrown = ErToLinear(min(drawn + (1.0 - a) * brown, 1.0)), overPale = ErToLinear(min(drawn + (1.0 - a) * pale, 1.0));
    float3 middle = overGrass * 0.6 + overBrown * 0.3 + overPale * 0.1;
    float3 g = grassL - middleL, b = brownL - middleL, p = paleL - middleL;
    float keep = clamp((dot(g, overGrass - middle) * 0.6 + dot(b, overBrown - middle) * 0.3 + dot(p, overPale - middle) * 0.1)
        / (dot(g, g) * 0.6 + dot(b, b) * 0.3 + dot(p, p) * 0.1), 0.0, 1.0);
    return float4(clamp(middle - keep * middleL, 0.0, 1.0), 1.0 - keep);
}

// one layer more over what is drawn already. body: how solid. glow: the light round it. hot: how white
float4 ErOver(float4 under, float el, float3 piece)
{
    float k = ErStep(piece.x), l = ErStep(piece.y);
    float a = k > 0.0 ? k : l * 120.0 / 255.0, light = max(l, k * 0.25);
    float3 glow = ErTone(el, ER_G);
    return float4(min(under.rgb * (1.0 - a) + (k > 0.0 ? ErColour(el, piece.z) : glow) * a + glow * (light * 55.0 / 255.0), 1.0), 1.0 - (1.0 - under.a) * (1.0 - a));
}
float4 ErLight(float el, float3 piece)
{
    if (ErStep(piece.x) <= 0.0 && ErStep(piece.y) <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float4 c = ErOver(float4(0.0, 0.0, 0.0, 0.0), el, piece);
    return ErMix(c.rgb, c.a);
}

// ---------- light ----------

// a star of light. radius: how far its points reach. points: how many. turn: which way the first one points, in radians, clockwise from
// the right. el: its colour. quad: radius + 6 to every side
float4 ReactionStar(float2 px, float radius, float points, float turn, float t, float el)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 p = float2(px.x, -px.y);
    float u = 1.0 - t, e = 1.0 - u * u * u, heart = radius * 0.34 * pow(u, 1.3), r = length(p), a = r > 0.0 ? atan2(p.y, p.x) : 0.0;
    float n = floor((a - turn) / ER_TAU * points + 0.5), way = n / points * ER_TAU + turn;
    float along = p.x * cos(way) + p.y * sin(way), across = abs(p.y * cos(way) - p.x * sin(way));
    float odd = abs(n) - 2.0 * floor(abs(n) * 0.5), reach = (odd > 0.5 ? 0.62 : 1.0) * radius * (0.45 + 0.55 * e);
    float from = reach * ErEase((t - 0.15) / 0.85) * 0.92;
    float wide = (radius * 0.085 + 0.6) * (1.0 - t * 0.5) * (1.0 - (along - from) / max(1.0, reach - from)) * min(1.0, (along - from) / 3.0 + 0.4);
    float s = along >= from && along <= reach ? across - wide : 99.0;
    if (r < heart) s = min(s, r - heart);
    if (s <= 0.0) return ErLight(el, float3(1.0, 0.0, r < heart * 0.75 || across < wide * 0.4 ? 0.95 - 0.4 * t : 0.5 - 0.2 * t));
    float glow = ErHalo(min(s, max(0.0, r - radius * 0.5)), 0.7 * u);
    if (r < radius * 0.6) glow = max(glow, 0.5 * u * u * (1.0 - r / radius));
    return ErLight(el, float3(0.0, glow, 0.0));
}

// a ring that breaks up. radius, wide: now. quad: radius + wide + 6 to every side
float4 ReactionRing(float2 px, float radius, float wide, float t, float el)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float r = length(px), a = r > 0.0 ? atan2(-px.y, px.x) : 0.0;
    float whole = 0.5 + 0.3 * sin(a * 5.0 + 1.0) + 0.2 * sin(a * 11.0 + 3.0);
    if (whole < (t - 0.3) * 1.5) return float4(0.0, 0.0, 0.0, 0.0);
    float off = abs(r - radius), half1 = wide * 0.5 * (0.35 + 1.1 * whole);
    if (off <= half1 && half1 > 0.3) return ErLight(el, float3(1.0 - t * 0.6, 0.0, off < half1 * 0.45 ? 0.9 - 0.5 * t : 0.45 - 0.3 * t));
    return ErLight(el, float3(0.0, ErHalo(max(0.0, off - half1), 0.7 * (t < 0.7 ? 1.0 : 1.0 - (t - 0.7) / 0.3) * (1.0 - t * 0.5)), 0.0));
}

// Windshear's blade: a bent cut, 30 px long and 2 thick, that shoots through. which: 0 the first, 1 the second, that crosses it
// quad: 30 px to every side
float4 WindBlade(float2 px, float which, float t)
{
    if (t < 0.0 || t >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float turn = which < 0.5 ? -0.62 : 3.76159265, side = which < 0.5 ? 1.0 : -1.0;
    float z = 1.0 - clamp(t / 0.3, 0.0, 1.0), head = 1.0 - z * z, tail = ErEase((t - 0.35) / 0.65);
    float2 p = float2(px.x, -px.y);
    float q = (p.x * cos(turn) + p.y * sin(turn)) / 30.0 + 0.5, across = -p.x * sin(turn) + p.y * cos(turn) - 5.4 * (4.0 * q * (1.0 - q) - 0.6) * side;
    if (q < 0.0 || q > 1.0 || q > head || q < tail) return float4(0.0, 0.0, 0.0, 0.0);
    float w = pow(max(0.0, sin(3.14159265 * q)), 0.8) * (1.0 - 0.45 * t) * min(1.0, min((head - q) * 6.0 + 0.3, (q - tail) * 6.0 + 0.3)), s = abs(across) - w;
    if (s <= 0.0 && w > 0.35) return ErLight(ER_WIND, float3(1.0, 0.0, s < -w * 0.35 && w > 0.9 ? 0.95 - 0.5 * t : 0.5 - 0.25 * t));
    return ErLight(ER_WIND, float3(0.0, ErHalo(max(0.0, s), 0.8 * (1.0 - t * 0.6)), 0.0));
}

// ---------- two elements meet ----------

// where a ball is, from the insect's middle, y up. which: 0 or 1. u: 0 to 1, 1 as it touches. ReactionMeeting.Ball in C#
float2 ErBallAt(float which, float u)
{
    float a = which * 3.14159265 + u * u * 5.2 + 0.4, r = lerp(46.0, 3.0, pow(max(0.0, u), 1.6));
    return float2(cos(a) * r, -sin(a) * r * 0.55);
}
// a ball of an element that circles in, and its trail. px: from the insect's middle pixel. quad: 58 px to both sides, 36 up and down
float4 MeetBall(float2 px, float which, float u, float el)
{
    if (u < 0.0 || u >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    float4 c = float4(0.0, 0.0, 0.0, 0.0);
    float s = 99.0, k = 0.0, w = 1.0;
    for (int j = 0; j < 7; j++)
    {
        float from = u - float(j) * 0.045, to = from - 0.045;
        if (to < 0.0) break;
        float thick = max(1.0, 4.4 * (1.0 - float(j) / 7.0)), d = ErLine(px, ErBallAt(which, from), ErBallAt(which, to)) - thick * 0.5;
        if (d < s) { s = d; k = 1.0 - float(j) / 8.0; w = thick; }
    }
    if (s <= ER_GLOW) c = ErOver(c, el, s <= 0.0 ? float3(k, 0.0, s < -w * 0.22 ? 0.7 : 0.385) : float3(0.0, ErHalo(s, 0.85 * k), 0.0));
    float d1 = length(px - floor(ErBallAt(which, u) + 0.5));
    if (d1 < 10.0) c = ErOver(c, el, float3(0.0, 0.6 * pow(1.0 - d1 / 10.0, 1.2), 0.0));
    if (d1 <= 4.0) c = ErOver(c, el, float3(1.0, 0.0, d1 < 2.2 ? 1.0 : d1 < 3.4 ? 0.6 : 0.3));
    return c.a > 0.0 ? ErMix(c.rgb, c.a) : float4(0.0, 0.0, 0.0, 0.0);
}

// ---------- clouds and small things ----------

// round puffs that run into each other, torn at the edge. here: this pixel, in whole game pixels of the world, y up. puffs: x, y (counted
// the same way), radius, strength, from IcePuffs. t: seconds, running on. kind: 0 steam, 1 the smoke of Corrosion. quad: holds every puff
float4 ReactionFog(float2 here, float4 puffs[ER_PUFFS], int count, float t, float kind)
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
    float v = f * (0.62 + 0.76 * ErNoise(float2(here.x * 0.19, -here.y * 0.19 - t * 2.2))), a = ErStep(v * 1.5) * (kind < 0.5 ? 0.55 : 0.7);
    if (a <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float lit = u / f + v * 0.3;
    float3 c = kind < 0.5 ? (lit > 0.34 ? float3(255.0, 255.0, 255.0) : lit > -0.05 ? float3(226.0, 238.0, 246.0) : float3(176.0, 198.0, 214.0))
        : (lit > 0.34 ? float3(232.0, 196.0, 150.0) : lit > -0.05 ? float3(158.0, 104.0, 140.0) : float3(90.0, 52.0, 100.0));
    return ErMix(c / 255.0 * a, a);
}

// reaction_bits.png: bit: the sheet here, its plain numbers. solid: 0 to 1. glow: how much light it adds, in the colour of el
float4 ReactionBit(float4 bit, float solid, float glow, float el)
{
    if (bit.a <= 0.0 || solid <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float a = pow(min(1.0, bit.a * solid), 0.85);
    return ErMix(min(bit.rgb * a + ErTone(el, ER_G) * (a * glow), 1.0), a);
}

// frost_ground.png, under an insect with Frostbite. bit: the picture here, its plain numbers. strong: 0 to 1
float4 FrostGround(float4 bit, float strong) { float a = ErStep(bit.a * strong); return a > 0.0 ? ErMix(bit.rgb * a, a) : float4(0.0, 0.0, 0.0, 0.0); }

// ---------- on the body itself ----------
// define both before this file is included, for the shader that draws the body:
// ER_ALPHA(p): the alpha of the body's picture, p game pixels from its middle, y up
// ER_CRACKS(p): reaction_cracks.png there, its plain numbers: 64 + p.x from the left, 64 - p.y from the top, 0 outside of it
#ifdef ER_ALPHA

float ErLum(float3 c) { return dot(c, float3(0.3, 0.5, 0.2)); }
float3 ErShade(float el, float e) { return ErTone(el, e > 0.66 ? ER_W : e > 0.47 ? ER_L : e > 0.24 ? ER_M : e > 0.09 ? ER_D : ER_O); }

// the cracks as far as they have grown, and the light beside them. map: how far along its crack this pixel is (0: no crack), and the same
// for the pixel to the left and the one above. el: the colour of each
float3 ErCracks(float3 c, float3 map, float3 el, float grown, float heat)
{
    bool3 there = bool3(map.x > 0.0 && map.x * 2.0 - 0.02 <= grown, map.y > 0.0 && map.y * 2.0 - 0.02 <= grown, map.z > 0.0 && map.z * 2.0 - 0.02 <= grown);
    if (there.x) return lerp(c, ErTone(el.x, heat > 0.75 ? ER_W : heat > 0.35 ? ER_L : ER_O), heat > 0.35 ? 0.95 : 0.8);
    if (map.x > 0.0) return c;
    float beside = heat > 0.35 ? 0.55 * heat + 0.15 : 0.35, tone = heat > 0.35 ? ER_M : ER_O;
    if (there.y) c = lerp(c, ErTone(el.y, tone), beside);
    if (there.z) c = lerp(c, ErTone(el.z, tone), beside);
    return c;
}

// own: the body's screen colour here (red of a hit and all). p: whole game pixels from its middle, y up. half1: half of what is drawn of it,
// wide and high. t: seconds, running on. seed: a number of its own for every insect. what isn't on it is 0
// ice: x Freeze, y how far up Frostbite has crept, z how strong that is
// crack: x how far Fracture's cracks have grown, y how hot they are, z its cold and hot side, w how far Brittle's cracks have grown
// glass: x Brittle's glass, y where its shine is, z how hot Brittle's cracks are, w Steam's heat
// coat: x how far down Sludge has run, y how far Corrosion's rust has come, z how strong that is
// light: x Corrosion's edge, y 1 while that is white, z the two elements that meet, w both of them: the first + 8 x the second
float3 ReactionBody(float3 own, float2 p, float2 half1, float t, float seed, float4 ice, float4 crack, float4 glass, float4 coat, float4 light)
{
    float3 c = own;
    float2 at = float2(p.x, 64.0 - p.y);
    bool left = ER_ALPHA(p + float2(-1.0, 0.0)) > 0.0, right = ER_ALPHA(p + float2(1.0, 0.0)) > 0.0, above = ER_ALPHA(p + float2(0.0, 1.0)) > 0.0, below = ER_ALPHA(p + float2(0.0, -1.0)) > 0.0;

    if (ice.x > 0.0) c = lerp(c, ErShade(ER_ICE, ErLum(c)), ice.x);
    if (ice.z > 0.0)
    {
        float e = ice.y - (1.0 + p.y / half1.y) * 0.5 - (ErNoise(float2(at.x * 0.35 + 40.0, at.y * 0.35)) - 0.5) * 0.3;
        if (e >= 0.0) c = lerp(c, e < 0.05 ? ErTone(ER_ICE, ER_W) : ErShade(ER_ICE, ErLum(c) * 1.2 + 0.05), ice.z * (e < 0.05 ? 0.95 : 1.0));
    }

    if (crack.z > 0.0)
    {
        float el = at.x + (ErNoise(float2(at.y * 0.3, seed)) - 0.5) * 9.0 < 0.0 ? ER_ICE : ER_FIRE, e = ErLum(c);
        c = lerp(c, ErTone(el, e > 0.66 ? ER_W : e > 0.47 ? ER_L : e > 0.2 ? ER_M : e > 0.08 ? ER_D : ER_O), crack.z);
    }
    if (crack.x > 0.0 || crack.w > 0.0)
    {
        float4 m0 = ER_CRACKS(p), m1 = ER_CRACKS(p + float2(-1.0, 0.0)), m2 = ER_CRACKS(p + float2(0.0, 1.0));
        if (crack.x > 0.0) c = ErCracks(c, float3(m0.r, m1.r, m2.r), float3(m0.g > 0.5 ? ER_FIRE : ER_ICE, m1.g > 0.5 ? ER_FIRE : ER_ICE, m2.g > 0.5 ? ER_FIRE : ER_ICE), crack.x, crack.y);
        if (glass.x > 0.0)
        {
            c = lerp(c, ErShade(ER_GLASS, ErLum(c) * 0.92), glass.x);
            if (!left || !above) c = lerp(c, ErTone(ER_GLASS, ER_W), 0.8 * min(1.0, glass.x * 1.6));
        }
        if (crack.w > 0.0) c = ErCracks(c, float3(m0.b, m1.b, m2.b), float3(ER_GLASS, ER_GLASS, ER_GLASS), crack.w, glass.z);
    }
    else if (glass.x > 0.0)
    {
        c = lerp(c, ErShade(ER_GLASS, ErLum(c) * 0.92), glass.x);
        if (!left || !above) c = lerp(c, ErTone(ER_GLASS, ER_W), 0.8 * min(1.0, glass.x * 1.6));
    }
    if (glass.x > 0.0)
    {
        float u = p.x - p.y * 0.7 - glass.y;
        if (u >= 0.0 && u < 5.0) c = lerp(c, ErTone(ER_GLASS, ER_W), 0.75);
        else if (u >= 7.0 && u < 9.0) c = lerp(c, ErTone(ER_GLASS, ER_L), 0.6);
    }

    if (glass.w > 0.0) c = lerp(c, ErShade(ER_FIRE, ErLum(c)), glass.w);
    if (coat.x > 0.0)
    {
        // the top and the bottom of its picture in this column
        float top = 0.0, bottom = 0.0;
        int tall = int(half1.y * 2.0) + 2;
        for (int i = 1; i <= tall; i++)
        {
            if (ER_ALPHA(p + float2(0.0, float(i))) > 0.0) top = float(i);
            if (ER_ALPHA(p - float2(0.0, float(i))) > 0.0) bottom = float(i);
        }
        float n = p.x + 64.0, whole = max(2.0, coat.x * (top + bottom + 6.0) * (0.35 + 0.75 * ErNoise(float2(n * 0.22, 3.0)) + 0.25 * ErNoise(float2(n * 0.6, 9.0)))), e = whole - top;
        if (e >= 0.0)
        {
            float tone = e < 1.2 ? ER_O : top < 1.0 ? ER_L : ErNoise(float2(n * 0.25 + 9.0, at.y * 0.25 - t * 1.2)) > 0.66 ? ER_L : e < 4.0 ? ER_D : ER_M;
            if (top > 1.0 && top < 4.0 && ErNoise(float2(n * 0.5, 7.0)) > 0.62) tone = ER_W;
            c = lerp(c, ErTone(ER_POISON, tone), 0.93);
        }
    }
    if (coat.z > 0.0)
    {
        float e = coat.y - ErNoise(float2(at.x * 0.16 + seed * 9.0, at.y * 0.16)) * 0.75 - ErNoise(at * 0.45) * 0.25, l = ErLum(c);
        if (e >= 0.0)
        {
            float3 rust = e < 0.05 ? float3(255.0, 164.0, 84.0) : l > 0.5 ? float3(206.0, 112.0, 60.0) : l > 0.22 ? float3(146.0, 70.0, 44.0) : l > 0.08 ? float3(90.0, 40.0, 40.0) : float3(40.0, 18.0, 30.0);
            c = lerp(c, rust / 255.0, coat.z * (e < 0.05 ? 0.9 : 0.8));
        }
    }
    if (light.x > 0.0 && !(left && right && above && below)) c = lerp(c, ErTone(ER_ACID, light.y > 0.5 ? ER_W : ER_L), light.x);

    if (light.z > 0.0)
    {
        float second = floor(light.w / 8.0), a = length(p) > 0.0 ? atan2(-p.y, p.x) : 0.0, e = ErLum(c);
        float el = sin(a + length(p) * 0.09 - t * 7.0) > 0.0 ? light.w - second * 8.0 : second;
        c = lerp(c, ErTone(el, e > 0.5 ? ER_W : e > 0.28 ? ER_L : e > 0.08 ? ER_M : ER_D), light.z);
    }
    return c;
}
#endif

#endif
