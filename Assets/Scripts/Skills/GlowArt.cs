using System.Collections.Generic;
using UnityEngine;

// the pictures drawn as light (Tommy, 2027-01-01: the Sunray, the little sun the Sunflower throws, Rhodiola's ring, mote and heal), in
// their plant's folder in Resources, each sheet loaded once and its frames in the order of their numbers
public static class GlowArt
{
    public const float PixelsPerTile = 64f;

    private static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();
    private static Material glow;

    // for the pictures that are light (SpriteGlow.shader). the beam keeps its own
    public static Material Glow => glow != null ? glow : glow = Resources.Load<Material>("SunGlow");

    // path: in Resources, "Sunflower/SunFly"
    public static Sprite[] Sheet(string path)
    {
        if (sheets.TryGetValue(path, out Sprite[] frames) && frames.Length > 0 && frames[0] != null) return frames;
        frames = Resources.LoadAll<Sprite>(path);
        System.Array.Sort(frames, (a, b) => Number(a).CompareTo(Number(b)));
        sheets[path] = frames;
        return frames;
    }

    // SunrayFall_L0_12 -> 12
    private static int Number(Sprite s) => int.TryParse(s.name.Substring(s.name.LastIndexOf('_') + 1), out int n) ? n : 0;

    // the middle of the game pixel this is in (a place in game pixels), where a picture an odd number of pixels wide goes by its middle
    public static Vector3 PixelMiddle(Vector2 pixels) =>
        new Vector3((Mathf.Floor(pixels.x) + 0.5f) / PixelsPerTile, (Mathf.Floor(pixels.y) + 0.5f) / PixelsPerTile, 0f);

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
