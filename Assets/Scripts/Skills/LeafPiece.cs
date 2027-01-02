using UnityEngine;

// one piece of the Leaf Assassin's cuts: a straight cut, a star, a ring, a shard or the shadow of Thousand Cuts on the ground (Tommy, 2027-01-02, GD - Leaf
// Assassin Cuts Prompt). a flat square on the game's pixels whose shader works the picture out (LeafAssassinCuts.hlsl, his numbers). all of
// them wear the same material, their numbers go with the square. LeafLights lends them. places are in game pixels in the world
public class LeafPiece
{
    private const float CutKind = 0f, StarKind = 1f, RingKind = 2f, ShardKind = 3f, ShadowKind = 4f;
    // how much room his shader wants round each. a cut's and a shard's square is turned along it, so it gets a pixel more than he says
    private const float Glow = 6f, CutRoom = 6f, ShardRoom = 8f, ShadowRoom = 11f;

    private static readonly int QuadId = Shader.PropertyToID("_Quad"), FromId = Shader.PropertyToID("_From");
    private static readonly int LookId = Shader.PropertyToID("_Look"), MoreId = Shader.PropertyToID("_More");
    private static Material look;
    private static Material Look => look != null ? look : look = Resources.Load<Material>("LeafAssassinCuts");

    private readonly SpriteRenderer drawn;
    private readonly MaterialPropertyBlock numbers = new MaterialPropertyBlock();

    public static void Load() => _ = Look;

    public LeafPiece(Transform group)
    {
        drawn = GlowArt.Make("Cut", group, 0, group.gameObject.layer, Look);
        drawn.sprite = PixelLight.Flat;
        drawn.enabled = false;
    }

    public void Sort(int sortingLayer, int order)
    {
        drawn.sortingLayerID = sortingLayer;
        drawn.sortingOrder = order;
    }

    public void Hide() => drawn.enabled = false;

    // middle: the pixel a and b are counted from. t, here and below: 0 to 1 over its life
    public void Cut(Vector2 middle, Vector2 a, Vector2 b, float thick, float t) => Along(middle, a, b, thick, thick * 0.5f + CutRoom, CutKind, t);

    // tail, head: counted from the middle as well. strong: 0 to 1
    public void Shard(Vector2 middle, Vector2 tail, Vector2 head, float thick, float strong) => Along(middle, tail, head, thick, ShardRoom, ShardKind, strong);

    private void Along(Vector2 middle, Vector2 a, Vector2 b, float thick, float room, float kind, float number)
    {
        Vector2 way = b - a;
        float whole = way.magnitude;
        way = whole > 0.001f ? way / whole : Vector2.right;
        Vector2 up = new Vector2(-way.y, way.x);
        Draw(middle + a - (way + up) * room, new Vector2(Mathf.Ceil(whole + 2f * room), 2f * Mathf.Ceil(room)), way, kind, number,
            new Vector4(a.x, a.y, b.x, b.y), new Vector4(middle.x, middle.y, thick, 0f));
    }

    // turn: in radians, clockwise from the right
    public void Star(Vector2 middle, float radius, float points, float turn, float t) =>
        Round(middle, radius + Glow, StarKind, t, new Vector4(radius, points, turn, 0f));

    public void Ring(Vector2 middle, float radius, float wide, float t) => Round(middle, radius + wide + Glow, RingKind, t, new Vector4(radius, wide, 0f, 0f));

    // grow: how far it has rolled out. left: how much of it is left. t: seconds, running on
    public void Shadow(Vector2 middle, float radius, float grow, float left, float t)
    {
        if (grow <= 0f || left <= 0f) { Hide(); return; }
        Round(middle, radius + ShadowRoom, ShadowKind, t, new Vector4(radius, grow, left, 0f));
    }

    // the pixel it is in is the middle one
    private void Round(Vector2 middle, float reach, float kind, float number, Vector4 first)
    {
        int half = Mathf.CeilToInt(reach);
        Draw(new Vector2(middle.x - half, middle.y - half), Vector2.one * (2 * half + 1), Vector2.right, kind, number, first, default);
    }

    private void Draw(Vector2 corner, Vector2 size, Vector2 way, float kind, float number, Vector4 first, Vector4 second)
    {
        Transform square = drawn.transform;
        square.SetPositionAndRotation(corner / GlowArt.PixelsPerTile, way == Vector2.right ? Quaternion.identity : Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg));
        square.localScale = new Vector3(size.x / GlowArt.PixelsPerTile, size.y / GlowArt.PixelsPerTile, 1f);
        numbers.SetVector(QuadId, new Vector4(size.x, size.y, kind, number));
        numbers.SetVector(FromId, new Vector4(corner.x, corner.y, way.x, way.y));
        numbers.SetVector(LookId, first);
        numbers.SetVector(MoreId, second);
        drawn.SetPropertyBlock(numbers);
        drawn.enabled = true;
    }
}
