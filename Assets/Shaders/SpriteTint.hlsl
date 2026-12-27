#ifndef GARDEN_SPRITE_TINT
#define GARDEN_SPRITE_TINT

// a sprite's colour pulled toward a tint, by amount (0 to 1), with its own lights and darks kept, so its drawing stays as
// clear as it was. lift lets what is black in it take some of the tint too. for SpriteLitTint and SpriteHitFlash
half3 SpriteTinted(half3 own, half3 tint, half amount, half lift)
{
    const half3 eye = half3(0.2126, 0.7152, 0.0722);
    half bright = dot(own, eye) + lift;
    half3 full = min(half3(1, 1, 1), tint * (bright / max(0.001, dot(tint, eye))));
    return lerp(own, full, amount);
}

#endif
