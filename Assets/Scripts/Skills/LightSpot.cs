using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// a place light is drawn at, in front of something and behind it (BodyLights): squares of light whose shader works them out (Light) and small
// things of a sheet (Spark), both asked for anew every frame. what nobody asks for any more goes. one on a body is a BodySpot, one by
// itself is round something that flies (BodyLights.Open)
public class LightSpot
{
    private class LightSlot
    {
        public Material from;
        public bool front, used;
        public PixelLight light;
    }

    // one side of it, and its sparkles
    protected class Side
    {
        public SortingGroup group;
        public readonly List<SpriteRenderer> sparks = new List<SpriteRenderer>();
        public int used;
    }

    protected readonly Side front, behind;
    private readonly List<LightSlot> lights = new List<LightSlot>();

    // whether what it is on can be seen, or could be as it went
    public bool Seen { get; protected set; }

    public LightSpot(Transform all)
    {
        front = NewSide("Front", all);
        behind = NewSide("Behind", all);
    }

    private static Side NewSide(string name, Transform all)
    {
        GameObject go = new GameObject(name) { layer = all.gameObject.layer };
        go.transform.SetParent(all, false);
        return new Side { group = go.AddComponent<SortingGroup>() };
    }

    protected void Show()
    {
        front.group.gameObject.SetActive(true);
        behind.group.gameObject.SetActive(true);
    }

    // round something that is drawn in this layer and at this order
    public void Open(int sortingLayer, int order)
    {
        Show();
        Seen = true;
        front.group.sortingLayerID = behind.group.sortingLayerID = sortingLayer;
        front.group.sortingOrder = order + 1;
        behind.group.sortingOrder = order - 1;
    }

    // a square of light: its look (a material in Resources), on which side and how far in front there, its bottom left corner and size in
    // whole game pixels, and the two numbers that go with the size. the rest of its numbers go on its look. never null
    public PixelLight Light(Material look, bool inFront, int order, Vector2 corner, Vector2 size, float a, float b)
    {
        LightSlot slot = null;
        foreach (LightSlot one in lights)
            if (!one.used && one.front == inFront && one.from == look) { slot = one; break; }
        if (slot == null)
        {
            slot = new LightSlot { from = look, front = inFront, light = new PixelLight(look.name, (inFront ? front : behind).group.transform, look, 0, order) };
            lights.Add(slot);
        }
        slot.used = true;
        slot.light.drawn.sortingOrder = order;
        slot.light.drawn.color = Color.white;
        slot.light.Draw(corner, size, a, b);
        if (!Seen) slot.light.drawn.enabled = false;
        return slot.light;
    }

    // a sparkle of a sheet with a picture for every quarter of a pixel (GlowArt.Glide). at: game pixels in the world
    public SpriteRenderer Spark(Sprite[] cells, int row, Vector2 at, int hangs, bool inFront, int order, Material look = null)
    {
        SpriteRenderer spark = Next(inFront, order, look);
        GlowArt.Glide(spark, cells, row, at, hangs);
        return spark;
    }

    // one picture as it is. corner: the pixel its bottom left one is on, in the world
    public SpriteRenderer Picture(Sprite picture, Vector2 corner, bool inFront, int order, Material look = null)
    {
        SpriteRenderer drawn = Next(inFront, order, look);
        drawn.sprite = picture;
        drawn.transform.position = corner / GlowArt.PixelsPerTile;
        return drawn;
    }

    private SpriteRenderer Next(bool inFront, int order, Material look)
    {
        Side side = inFront ? front : behind;
        if (side.used == side.sparks.Count) side.sparks.Add(GlowArt.Make("Spark", side.group.transform, 0, side.group.gameObject.layer));
        SpriteRenderer spark = side.sparks[side.used++];
        if (look == null) look = GlowArt.Glow;
        if (spark.sharedMaterial != look) spark.sharedMaterial = look;
        spark.sortingOrder = order;
        spark.color = Color.white;
        spark.enabled = Seen;
        return spark;
    }

    // at the end of the frame: what nobody asked for goes
    public virtual void Finish()
    {
        foreach (LightSlot slot in lights)
        {
            if (!slot.used) slot.light.drawn.enabled = false;
            slot.used = false;
        }
        Finish(front);
        Finish(behind);
    }

    private static void Finish(Side side)
    {
        for (int i = side.used; i < side.sparks.Count; i++) side.sparks[i].enabled = false;
        side.used = 0;
    }

    public virtual void PutAway()
    {
        front.group.gameObject.SetActive(false);
        behind.group.gameObject.SetActive(false);
    }

    // the level is gone
    public void Gone()
    {
        foreach (LightSlot slot in lights) slot.light.Gone();
    }
}
