using System.Collections.Generic;
using UnityEngine;

// what Rhodiola's light leaves in the world (Tommy, 2027-01-01, GD - Rhodiola Ring Prompt and GD - Rhodiola Healing Beam Prompt): rings
// that open once where they were put, the growing and the fading in their frames, and small sparkles that fade in and out. one shared
// place for all of them, so once out nothing of what made them reaches them. on game time, every pixel on the 64 a tile grid, nothing
// scaled or turned
public class RhodiolaLights : MonoBehaviour
{
    // the sparkle's three pictures, in the order of its sheet: two sizes, and only the small one's middle pixel
    public enum Spark { Big, Small, Dot }

    // over the first 15% of a sparkle's life, and over its last half
    private const float FadeIn = 0.15f, FadeOut = 0.5f;

    private class Ring
    {
        public SpriteRenderer drawn;
        public Sprite[] frames;
        public float age, lasts;
    }

    // at and speed in game pixels
    private class Speck
    {
        public SpriteRenderer drawn;
        public Vector2 at, speed;
        public float age, life, drag;
    }

    private static RhodiolaLights shared;
    private readonly List<Ring> rings = new List<Ring>(), spareRings = new List<Ring>();
    private readonly List<Speck> specks = new List<Speck>(), spareSpecks = new List<Speck>();

    private static RhodiolaLights Shared
    {
        get
        {
            if (shared == null) shared = new GameObject("RhodiolaLights") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<RhodiolaLights>();
            return shared;
        }
    }

    // sheet: its frames (GlowArt.Sheet), played once over lasts seconds round the game pixel this place is in
    public static void OpenRing(string sheet, Vector2 place, float lasts, int sortingLayer, int order)
    {
        Sprite[] frames = GlowArt.Sheet(sheet);
        if (frames.Length == 0 || lasts <= 0f) return;
        RhodiolaLights lights = Shared;
        Ring ring = Take(lights.spareRings);
        if (ring == null) ring = new Ring { drawn = GlowArt.Make("Ring", lights.transform, sortingLayer, lights.gameObject.layer) };
        ring.frames = frames;
        ring.age = 0f;
        ring.lasts = lasts;
        ring.drawn.sortingLayerID = sortingLayer;
        ring.drawn.sortingOrder = order;
        ring.drawn.sprite = frames[0];
        ring.drawn.transform.position = GlowArt.PixelMiddle(place * GlowArt.PixelsPerTile);
        ring.drawn.enabled = true;
        lights.rings.Add(ring);
    }

    // at: game pixels, in the world. speed: game pixels a second, its own all its life. drag: how much of it is lost a second
    public static void AddSpark(Spark kind, Vector2 at, Vector2 speed, float life, float drag, int sortingLayer, int order)
    {
        Sprite[] pictures = GlowArt.Sheet("Rhodiola/RhodiolaGlitter");
        if ((int)kind >= pictures.Length || life <= 0f) return;
        RhodiolaLights lights = Shared;
        Speck speck = Take(lights.spareSpecks);
        if (speck == null) speck = new Speck { drawn = GlowArt.Make("Sparkle", lights.transform, sortingLayer, lights.gameObject.layer) };
        speck.at = at;
        speck.speed = speed;
        speck.age = 0f;
        speck.life = life;
        speck.drag = drag;
        speck.drawn.sortingLayerID = sortingLayer;
        speck.drawn.sortingOrder = order;
        speck.drawn.sprite = pictures[(int)kind];
        speck.drawn.enabled = true;
        lights.specks.Add(speck);
        Place(speck);
    }

    private static T Take<T>(List<T> spare) where T : class
    {
        if (spare.Count == 0) return null;
        T taken = spare[spare.Count - 1];
        spare.RemoveAt(spare.Count - 1);
        return taken;
    }

    private static void Retire<T>(List<T> live, int i, List<T> spare)
    {
        spare.Add(live[i]);
        live[i] = live[live.Count - 1];
        live.RemoveAt(live.Count - 1);
    }

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        for (int i = rings.Count - 1; i >= 0; i--)
        {
            Ring ring = rings[i];
            ring.age += seconds;
            int frame = Mathf.FloorToInt(ring.age / ring.lasts * ring.frames.Length);
            if (frame < ring.frames.Length) { ring.drawn.sprite = ring.frames[frame]; continue; }
            ring.drawn.enabled = false;
            Retire(rings, i, spareRings);
        }
        for (int i = specks.Count - 1; i >= 0; i--)
        {
            Speck speck = specks[i];
            speck.age += seconds;
            speck.speed *= Mathf.Max(0f, 1f - speck.drag * seconds);
            speck.at += speck.speed * seconds;
            if (speck.age < speck.life) { Place(speck); continue; }
            speck.drawn.enabled = false;
            Retire(specks, i, spareSpecks);
        }
    }

    private static void Place(Speck speck)
    {
        float way = speck.age / speck.life;
        speck.drawn.transform.position = GlowArt.PixelMiddle(speck.at);
        speck.drawn.color = new Color(1f, 1f, 1f, Mathf.Min(1f, way / FadeIn, (1f - way) / FadeOut));
    }
}
