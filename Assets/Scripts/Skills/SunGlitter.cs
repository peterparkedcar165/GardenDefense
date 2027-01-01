using System.Collections.Generic;
using UnityEngine;

// the small sparkles of the Sunray and of the Sunflower's little sun (Tommy, 2027-01-01): always upright, never scaled, each on its
// own straight way at one speed ("they should keep moving": no gravity, no slowing down), fading in and out ("for all glitters on
// this sunray, make it so that they fade in and fade out"). the effect they belong to owns this and feeds it time. everything is in
// pixels, 64 a tile, from a corner of the pixel grid they are drawn on
public class SunGlitter
{
    // over the first 30% of its life, and over the last 45%
    private const float FadeIn = 0.3f, FadeOut = 0.45f;

    private class Speck
    {
        public SpriteRenderer drawn;
        public Vector2 at, speed;
        public float age, life;
        public bool front, held, fades;
    }

    private readonly Vector2 corner;
    private readonly Transform back, front;
    private readonly int backOrder, frontOrder, sortingLayer, objectLayer;
    private readonly List<Speck> live = new List<Speck>(), spareBack = new List<Speck>(), spareFront = new List<Speck>();

    // where the held ones are counted from, for those drawn into something that may still move
    public Vector2 anchor;
    public int Count => live.Count;

    // corner: a corner of the pixel grid, in the world. back and front: the groups the ones behind and in front are drawn in
    public SunGlitter(Vector2 corner, Transform back, int backOrder, Transform front, int frontOrder, int sortingLayer, int objectLayer)
    {
        this.corner = corner;
        this.back = back;
        this.backOrder = backOrder;
        this.front = front;
        this.frontOrder = frontOrder;
        this.sortingLayer = sortingLayer;
        this.objectLayer = objectLayer;
    }

    // held: moves along with the anchor. fades: weaker with whatever it came from (Tick)
    public void Add(Vector2 at, Vector2 speed, float life, bool big, bool inFront, bool held = false, bool fades = false)
    {
        Sprite[] cells = GlowArt.Sheet("Sunflower/SunGlitter");
        if (cells.Length < 2 || life <= 0f) return;
        List<Speck> spare = inFront ? spareFront : spareBack;
        Speck speck;
        if (spare.Count > 0)
        {
            speck = spare[spare.Count - 1];
            spare.RemoveAt(spare.Count - 1);
        }
        else
        {
            speck = new Speck { front = inFront, drawn = GlowArt.Make("Glitter", inFront ? front : back, sortingLayer, objectLayer) };
            speck.drawn.sortingOrder = inFront ? frontOrder : backOrder;
        }
        speck.at = at;
        speck.speed = speed;
        speck.life = life;
        speck.age = 0f;
        speck.held = held;
        speck.fades = fades;
        speck.drawn.sprite = cells[big ? 0 : 1];
        speck.drawn.enabled = true;
        live.Add(speck);
        Place(speck, 1f);
    }

    // fade: how strong the ones that fade with their source still are
    public void Tick(float seconds, float fade)
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Speck speck = live[i];
            speck.age += seconds;
            speck.at += speck.speed * seconds;
            if (speck.age < speck.life && !(speck.fades && fade <= 0f)) { Place(speck, fade); continue; }
            speck.drawn.enabled = false;
            (speck.front ? spareFront : spareBack).Add(speck);
            live[i] = live[live.Count - 1];
            live.RemoveAt(live.Count - 1);
        }
    }

    private void Place(Speck speck, float fade)
    {
        // its picture is 5 pixels across, so its middle is in the middle of a pixel
        Vector2 at = speck.held ? anchor + speck.at : speck.at;
        Vector2 world = corner + new Vector2(Mathf.Floor(at.x) + 0.5f, Mathf.Floor(at.y) + 0.5f) / GlowArt.PixelsPerTile;
        speck.drawn.transform.localPosition = (Vector3)world - Flat((speck.front ? front : back).position);
        float way = speck.age / speck.life;
        speck.drawn.color = new Color(1f, 1f, 1f, Mathf.Min(1f, way / FadeIn, (1f - way) / FadeOut) * (speck.fades ? fade : 1f));
    }

    private static Vector3 Flat(Vector3 at) => new Vector3(at.x, at.y, 0f);
}
