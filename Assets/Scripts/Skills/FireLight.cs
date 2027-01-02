using UnityEngine;

// one fire in the world: a square of light that is drawn from its kind's list (FireKind). FireLights lends them out
public class FireLight
{
    public readonly FireKind kind;
    private readonly PixelLight light;

    // the place on the pixel grid its pieces are counted from, in game pixels in the world
    public Vector2 From { get; private set; }

    public FireLight(FireKind kind, Transform group)
    {
        this.kind = kind;
        light = new PixelLight(kind.Look.name, group, kind.Look, 0, 0);
    }

    public void Begin(Vector2 at, int sortingLayer, int order)
    {
        From = new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y));
        light.drawn.sortingLayerID = sortingLayer;
        light.drawn.sortingOrder = order;
        light.drawn.enabled = false;
    }

    // count: how many pieces there are in the list now. t: its seconds
    public void Draw(int count, Vector2 flow, float ragged, float t)
    {
        if (!kind.Box(count, out Vector2 corner, out Vector2 size)) { light.drawn.enabled = false; return; }
        light.Draw(From + corner, size, count, t);
        kind.Fill(light, corner, flow, ragged);
    }

    public void Hide()
    {
        if (light.drawn != null) light.drawn.enabled = false;
    }

    public void Gone() => light.Gone();
}
