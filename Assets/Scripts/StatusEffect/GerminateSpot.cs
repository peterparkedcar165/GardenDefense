using UnityEngine;

// where a Germinate blooms, in game pixels in the world (Tommy, 2027-01-02: "germination should take height into account"): the wave and the big
// flower on the ground at its insect's feet and the rest at the middle of its body, all of it up in the air at the middle of one that flies
public readonly struct GerminateSpot
{
    public readonly Vector2 wave, middle;
    public readonly bool flies;

    public GerminateSpot(Entity on)
    {
        flies = on is Insect { InTheAir: true };
        if (!BodySpot.BoxOf(on, out middle, out _)) middle = (Vector2)on.transform.position * GlowArt.PixelsPerTile;
        Vector2 feet = (Vector2)on.Feet * GlowArt.PixelsPerTile;
        wave = flies ? middle : new Vector2(Mathf.Floor(feet.x), Mathf.Floor(feet.y));
    }
}
