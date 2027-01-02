using UnityEngine;

// one piece of the Dandelion's lightning: a bolt, the small arcs over an insect it hit, or a star of light (Tommy, 2027-01-01, GD -
// Dandelion Lightning Prompt). a flat square on the game's pixels whose shader works the picture out (WindLightning.hlsl, his numbers),
// never turned or scaled. all of them wear the same material, their numbers go with the square. DandelionLights lends them
public class WindPiece
{
    private const float LightningKind = 0f, StarKind = 1f;
    // how much room there is round the pieces of a bolt, for their glow
    private const int Room = 6;

    private static readonly int QuadId = Shader.PropertyToID("_Quad"), FromId = Shader.PropertyToID("_From"), LookId = Shader.PropertyToID("_Look");
    private static readonly int PiecesId = Shader.PropertyToID("_Pieces"), LooksId = Shader.PropertyToID("_Looks");
    // one list for all of them, filled and handed to the shader at once
    private static readonly Vector4[] pieces = new Vector4[WindLightning.Most], looks = new Vector4[WindLightning.Most];
    private static Material look;

    public readonly SpriteRenderer drawn;
    private readonly MaterialPropertyBlock numbers = new MaterialPropertyBlock();

    public static void Load()
    {
        if (look == null) look = Resources.Load<Material>("WindLightning");
    }

    public WindPiece(Transform group)
    {
        Load();
        drawn = GlowArt.Make("Lightning", group, 0, group.gameObject.layer, look);
        drawn.sprite = PixelLight.Flat;
        drawn.enabled = false;
    }

    // tint: white, or an element's colour
    public void Begin(int sortingLayer, int order, Color tint)
    {
        Sort(sortingLayer, order);
        drawn.color = tint;
    }

    public void Sort(int sortingLayer, int order)
    {
        drawn.sortingLayerID = sortingLayer;
        drawn.sortingOrder = order;
    }

    public void Hide() => drawn.enabled = false;

    // places in game pixels in the world, the rest as WindLightning has it
    public void Bolt(Vector2 a, Vector2 b, float since, float t, int which) => Show(WindLightning.Bolt(pieces, looks, 0, a, b, since, t, which));
    public void Arcs(Vector2 middle, float since, float t, int which) => Show(WindLightning.Arcs(pieces, looks, 0, middle, since, t, which));

    private void Show(int count)
    {
        // it flickers: now and then there is none
        if (count == 0) { Hide(); return; }
        Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
        for (int i = 0; i < count; i++)
        {
            Vector4 p = pieces[i];
            Vector2 half = Vector2.one * looks[i].x;
            low = Vector2.Min(low, Vector2.Min(new Vector2(p.x, p.y), new Vector2(p.z, p.w)) - half);
            high = Vector2.Max(high, Vector2.Max(new Vector2(p.x, p.y), new Vector2(p.z, p.w)) + half);
        }
        Vector2 corner = new Vector2(Mathf.Floor(low.x) - Room, Mathf.Floor(low.y) - Room);
        numbers.SetVectorArray(PiecesId, pieces);
        numbers.SetVectorArray(LooksId, looks);
        Draw(corner, new Vector2(Mathf.Ceil(high.x) + Room, Mathf.Ceil(high.y) + Room) - corner, LightningKind, count);
    }

    // at: the pixel of its middle. square: how wide and high, odd. turn: in radians. t: 0 to 1 over its life
    public void Star(Vector2 at, int square, float radius, float points, float turn, float t)
    {
        numbers.SetVector(LookId, new Vector4(radius, points, turn, 0f));
        Draw(new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y)) - Vector2.one * (square / 2), Vector2.one * square, StarKind, t);
    }

    private void Draw(Vector2 corner, Vector2 size, float kind, float number)
    {
        drawn.transform.position = corner / GlowArt.PixelsPerTile;
        drawn.transform.localScale = new Vector3(size.x / GlowArt.PixelsPerTile, size.y / GlowArt.PixelsPerTile, 1f);
        numbers.SetVector(QuadId, new Vector4(size.x, size.y, kind, number));
        numbers.SetVector(FromId, corner);
        drawn.SetPropertyBlock(numbers);
        drawn.enabled = true;
    }
}
