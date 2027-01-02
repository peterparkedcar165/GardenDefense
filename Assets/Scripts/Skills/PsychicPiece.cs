using System.Collections.Generic;
using UnityEngine;

// one piece of the Dandelion's psychic hold (Tommy, 2027-01-01, GD - Dandelion Hold Prompt): the beam, the glow round a shot he caught, the
// light on that shot itself, a star or the ring as he throws it. a flat square on the game's pixels whose shader works the picture out
// (PsychicHold.hlsl, his numbers), never turned or scaled; only the light on the shot is a copy of its sprite, lying right on it. all of
// them wear the same material, their numbers go with the square. DandelionLights lends them
public class PsychicPiece
{
    private const float BeamKind = 0f, GlowKind = 1f, LitKind = 2f, StarKind = 3f, RingKind = 4f;
    // how much room there is round the beam's ends, for its glow
    private const int BeamRoom = 14, RingSquare = 65;

    private static readonly int QuadId = Shader.PropertyToID("_Quad"), FromId = Shader.PropertyToID("_From"), LookId = Shader.PropertyToID("_Look");
    private static readonly int EndsId = Shader.PropertyToID("_Ends"), ToCellId = Shader.PropertyToID("_ToCell"), CellsId = Shader.PropertyToID("_Cells"), AwayId = Shader.PropertyToID("_Away");
    private static Material look;

    // how far every game pixel round a shot is from it: one picture for each sprite at each size it is drawn
    private struct Away { public Texture2D picture; public int wide, high; }
    private static readonly Dictionary<(Sprite, int, int), Away> aways = new Dictionary<(Sprite, int, int), Away>();

    private readonly SpriteRenderer drawn;
    private readonly MaterialPropertyBlock numbers = new MaterialPropertyBlock();

    public static void Load()
    {
        if (look == null) look = Resources.Load<Material>("PsychicHold");
    }

    public PsychicPiece(Transform group)
    {
        Load();
        drawn = GlowArt.Make("PsychicHold", group, 0, group.gameObject.layer, look);
        drawn.sprite = PixelLight.Flat;
        drawn.enabled = false;
    }

    public void Sort(int sortingLayer, int order)
    {
        drawn.sortingLayerID = sortingLayer;
        drawn.sortingOrder = order;
    }

    public void Hide() => drawn.enabled = false;

    // as it was made, for the next one who takes it
    public void PutAway()
    {
        Hide();
        drawn.sprite = PixelLight.Flat;
        drawn.flipX = drawn.flipY = false;
        drawn.color = Color.white;
        drawn.transform.rotation = Quaternion.identity;
    }

    // places in game pixels in the world. shot: how far it has shot out. t: seconds, running on
    public void Beam(Vector2 from, Vector2 to, float shot, float strong, float t)
    {
        Vector2 low = Vector2.Min(from, to), high = Vector2.Max(from, to);
        Vector2 corner = new Vector2(Mathf.Floor(low.x) - BeamRoom, Mathf.Floor(low.y) - BeamRoom);
        numbers.SetVector(EndsId, new Vector4(from.x, from.y, to.x, to.y));
        numbers.SetVector(LookId, new Vector4(shot, strong, 0f, 0f));
        Draw(corner, new Vector2(Mathf.Ceil(high.x) + BeamRoom, Mathf.Ceil(high.y) + BeamRoom) - corner, BeamKind, t);
    }

    // at: the pixel of its middle. square: how wide and high, odd. turn: in radians. life: 0 to 1
    public void Star(Vector2 at, int square, float radius, float points, float turn, float life)
    {
        numbers.SetVector(LookId, new Vector4(radius, points, turn, 0f));
        Round(at, square, StarKind, life);
    }

    public void Ring(Vector2 at, float since) => Round(at, RingSquare, RingKind, since);

    private void Round(Vector2 at, int square, float kind, float number) =>
        Draw(new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y)) - Vector2.one * (square / 2), Vector2.one * square, kind, number);

    // the glow round a shot, by its shape as it is drawn. up: 0 to 1 as it comes up
    public void Glow(SpriteRenderer shot, float up, float t)
    {
        Sprite sprite = shot.sprite;
        Transform on = shot.transform;
        float unit = sprite.pixelsPerUnit;
        // how many game pixels one of its own is drawn as
        Vector3 scale = on.lossyScale;
        float across = Mathf.Abs(scale.x) * GlowArt.PixelsPerTile / unit, high = Mathf.Abs(scale.y) * GlowArt.PixelsPerTile / unit;
        Away away = AwayFrom(sprite, across, high);
        if (away.picture == null) { Hide(); return; }
        Bounds box = shot.bounds;
        int room = ShotGlow.Reach + 1;
        Vector2 corner = new Vector2(Mathf.Floor(box.min.x * GlowArt.PixelsPerTile) - room, Mathf.Floor(box.min.y * GlowArt.PixelsPerTile) - room);
        Vector2 size = new Vector2(Mathf.Ceil(box.max.x * GlowArt.PixelsPerTile) + room, Mathf.Ceil(box.max.y * GlowArt.PixelsPerTile) + room) - corner;
        // a game pixel to the right and one up, and the square's corner, in the picture of how far away they are (as PixelLight.Read does)
        float step = unit / GlowArt.PixelsPerTile, x = shot.flipX ? -across : across, y = shot.flipY ? -high : high;
        Vector3 right = on.InverseTransformVector(Vector3.right) * step, upward = on.InverseTransformVector(Vector3.up) * step;
        Vector3 at = on.InverseTransformPoint(new Vector3(corner.x / GlowArt.PixelsPerTile, corner.y / GlowArt.PixelsPerTile, on.position.z)) * unit;
        numbers.SetTexture(AwayId, away.picture);
        numbers.SetVector(ToCellId, new Vector4(right.x * x, upward.x * x, right.y * y, upward.y * y));
        numbers.SetVector(CellsId, new Vector4(at.x * x + sprite.pivot.x * across + ShotGlow.Reach, at.y * y + sprite.pivot.y * high + ShotGlow.Reach, away.wide, away.high));
        numbers.SetVector(LookId, new Vector4(up, 0f, 0f, 0f));
        Draw(corner, size, GlowKind, t);
    }

    // the light on the shot itself: a copy of it, right on it
    public void Lit(SpriteRenderer shot, float up, float t)
    {
        drawn.sprite = shot.sprite;
        drawn.flipX = shot.flipX;
        drawn.flipY = shot.flipY;
        drawn.color = shot.color;
        Transform on = shot.transform;
        drawn.transform.SetPositionAndRotation(on.position, on.rotation);
        drawn.transform.localScale = on.lossyScale;
        numbers.SetVector(QuadId, new Vector4(1f, 1f, LitKind, t));
        numbers.SetVector(LookId, new Vector4(up, 0f, 0f, 0f));
        drawn.SetPropertyBlock(numbers);
        drawn.enabled = true;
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

    // made once for each. its shape is looked at in game pixels, however big or small the sprite's own are (the wood ant's blob has 1024 of
    // them across for 32 on the map, the bombardier's bomb 7 for 35), so the glow is as wide and as fine on any shot (Claude's way)
    private static Away AwayFrom(Sprite sprite, float across, float high)
    {
        int wide = Mathf.Max(1, Mathf.RoundToInt(sprite.rect.width * across)), tall = Mathf.Max(1, Mathf.RoundToInt(sprite.rect.height * high));
        if (aways.TryGetValue((sprite, wide, tall), out Away kept) && (kept.picture != null || kept.wide < 0)) return kept;
        PixelMask.Spread shape = PixelMask.SpreadOf(sprite, across * sprite.pixelsPerUnit / GlowArt.PixelsPerTile);
        if (shape == null) return aways[(sprite, wide, tall)] = new Away { wide = -1 };
        bool[] drawn = new bool[wide * tall];
        for (int y = 0; y < tall; y++)
            for (int x = 0; x < wide; x++)
                drawn[y * wide + x] = shape.drawn[(int)((y + 0.5f) / tall * shape.up) * shape.across + (int)((x + 0.5f) / wide * shape.across)];
        float[] far = ShotGlow.Distances(drawn, wide, tall, ShotGlow.Reach);
        ushort[] halves = new ushort[far.Length];
        for (int i = 0; i < far.Length; i++) halves[i] = Mathf.FloatToHalf(far[i]);
        Away made = new Away { wide = wide + 2 * ShotGlow.Reach, high = tall + 2 * ShotGlow.Reach };
        made.picture = new Texture2D(made.wide, made.high, TextureFormat.RHalf, false, true) { name = sprite.name + " Away", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        made.picture.SetPixelData(halves, 0);
        made.picture.Apply(false, true);
        return aways[(sprite, wide, tall)] = made;
    }
}
