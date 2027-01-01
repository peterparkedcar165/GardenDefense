using System.Collections.Generic;
using UnityEngine;

// the pictures of the Sunray and of the little sun the Sunflower throws (Tommy, 2027-01-01, GD - Sunray Light Prompt and GD -
// Sunflower Sun Throw Prompt), in Resources/Sunflower, each sheet loaded once and its frames in the order of their numbers
public static class SunArt
{
    public const float PixelsPerTile = 64f;

    private static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();
    private static Material glow;

    // for the pictures that are light (SpriteGlow.shader). the beam keeps its own
    public static Material Glow => glow != null ? glow : glow = Resources.Load<Material>("SunGlow");

    public static Sprite[] Sheet(string name)
    {
        if (sheets.TryGetValue(name, out Sprite[] frames) && frames.Length > 0 && frames[0] != null) return frames;
        frames = Resources.LoadAll<Sprite>("Sunflower/" + name);
        System.Array.Sort(frames, (a, b) => Number(a).CompareTo(Number(b)));
        sheets[name] = frames;
        return frames;
    }

    // SunrayFall_L0_12 -> 12
    private static int Number(Sprite s) => int.TryParse(s.name.Substring(s.name.LastIndexOf('_') + 1), out int n) ? n : 0;

    // a sprite renderer under this group that draws light on the group's layer
    public static SpriteRenderer Make(string name, Transform group, int sortingLayer, int objectLayer)
    {
        SpriteRenderer made = new GameObject(name) { layer = objectLayer }.AddComponent<SpriteRenderer>();
        made.transform.SetParent(group, false);
        if (Glow != null) made.sharedMaterial = Glow;
        made.sortingLayerID = sortingLayer;
        return made;
    }
}
