using UnityEngine;

// range circles drawn per screen pixel on the game's pixel grid (Tommy, 2026-12-24: "when a plant like the leaf ranger has a huge
// range, it seems that the circle gets pixelated"): the disc (Resources/RangeCircle/RangeDisc.shader) in place of the 256 px
// circle picture stretched across the range, and the red part (SightShade.shader, used by SightShade). both are unlit like the
// Sprite-Unlit-Default material the circle wore, and take their colour from the sprite renderer. a missing or unsupported shader
// leaves the old look
public static class RangeCircleLook
{
    private static Material disc;
    private static Shader sightShader;
    private static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        disc = null;
        sightShader = null;
        loaded = false;
    }

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        Shader discShader = Resources.Load<Shader>("RangeCircle/RangeDisc");
        if (discShader != null && discShader.isSupported)
        {
            disc = new Material(discShader) { name = "Range Disc", hideFlags = HideFlags.DontSave };
            disc.SetFloat("_PixelsPerUnit", LightMask.PixelsPerUnit);
        }
        else Debug.LogWarning("RangeCircleLook: RangeDisc shader missing or unsupported, range circles keep their picture");
        Shader shade = Resources.Load<Shader>("RangeCircle/SightShade");
        sightShader = shade != null && shade.isSupported ? shade : null;
        if (sightShader == null) Debug.LogWarning("RangeCircleLook: SightShade shader missing or unsupported, range circles show no red part");
    }

    // the red part's shader, or null
    public static Shader SightShader
    {
        get
        {
            Load();
            return sightShader;
        }
    }

    // a range circle's renderer draws its disc per pixel from now on (copies made of it after this do too)
    public static void UseDisc(SpriteRenderer sr)
    {
        Load();
        if (sr != null && disc != null) sr.sharedMaterial = disc;
    }
}
