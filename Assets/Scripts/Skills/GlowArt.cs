using System.Collections.Generic;
using UnityEngine;

// the pictures drawn as light (Tommy, 2027-01-01: the Sunray, the little sun the Sunflower throws, Rhodiola's ring, mote, heal and revive), in
// their plant's folder in Resources, each sheet loaded once and its frames in the order of their numbers
public static class GlowArt
{
    public const float PixelsPerTile = 64f;

    private static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();
    private static Material glow, bright;

    // for the pictures that are light (SpriteGlow.shader). the beam keeps its own
    public static Material Glow => glow != null ? glow : glow = Resources.Load<Material>("SunGlow");
    // the same without the lights, for what night doesn't dim (SpriteGlowBright.shader)
    public static Material Bright => bright != null ? bright : bright = Resources.Load<Material>("BrightGlow");

    // this frame's seconds for what game speed doesn't hurry: real time, but none while the game is paused
    public static float RealSeconds => Time.timeScale > 0f ? Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime) : 0f;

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

    // how many columns a sheet of something that glides has: a picture for every quarter of a pixel it can be at, across and up
    public const int GlideColumns = 16;

    // puts a sparkle where it is, to a quarter of a pixel, while its picture stays on the game's pixels: the column says how far into its
    // pixel it is. at: game pixels in the world. hangs: how many pixels its picture starts left of and under the one it is in
    public static void Glide(SpriteRenderer drawn, Sprite[] cells, int row, Vector2 at, int hangs)
    {
        // & 3 and >> 2 go the right way left of and under the middle of the map too
        int x = Mathf.FloorToInt((at.x - 0.5f) * 4f + 0.5f), y = Mathf.FloorToInt((at.y - 0.5f) * 4f + 0.5f), cell = row * GlideColumns + (x & 3) + 4 * (y & 3);
        drawn.sprite = cell < cells.Length ? cells[cell] : null;
        drawn.transform.position = new Vector3((x >> 2) - hangs, (y >> 2) - hangs, 0f) / PixelsPerTile;
    }

    // a sprite renderer under this group that draws light on the group's layer, the glow's unless it is given another look
    public static SpriteRenderer Make(string name, Transform group, int sortingLayer, int objectLayer, Material look = null)
    {
        SpriteRenderer made = new GameObject(name) { layer = objectLayer }.AddComponent<SpriteRenderer>();
        made.transform.SetParent(group, false);
        if (look == null) look = Glow;
        if (look != null) made.sharedMaterial = look;
        made.sortingLayerID = sortingLayer;
        return made;
    }
}
