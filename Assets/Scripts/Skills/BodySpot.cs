using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// what is drawn on one body right now, over it and behind it (BodyLights). everything is asked for anew every frame: a square of light
// whose shader works it out (Light), a sparkle of a sheet (Spark), and on the body itself the Poison Shroom's hold (Glow, Grip, Skin) and the
// colours of elemental reactions (React).
// what nobody asks for any more goes. it is sorted a hair in front of the body or behind it, so whatever stands in front of the body
// covers it too, and it is hidden while the body is (fog, darkness, under the ground). once the body is gone the rest plays on where it was
public class BodySpot
{
    // over the body, and behind it and its friend or foe outline
    private const float InFront = 0.003f, Behind = 0.003f;
    private const string MindBodyLook = "MindBody";
    // the kinds of MindBody.shader, and how far round the picture each has to reach, in game pixels: 6 and the warp's 3, or the warp's
    private const float GlowKind = 0f, CopyKind = 1f, SkinKind = 2f, ReactKind = 3f;
    private const int GlowRoom = 10, CopyRoom = 4;
    // in front of it from the back: its copy, what lies on its skin, then what the shows ask for
    private const int GlowOrder = 10, CopyOrder = 0, SkinOrder = 1;

    private static readonly int SpriteTintId = Shader.PropertyToID("_SpriteTint"), SpriteTintById = Shader.PropertyToID("_SpriteTintBy");
    private static readonly int FlashId = Shader.PropertyToID("_Flash"), HoldId = Shader.PropertyToID("_Hold"), MiddleId = Shader.PropertyToID("_Middle");
    private static readonly int SkinId = Shader.PropertyToID("_Skin"), VeinsFromId = Shader.PropertyToID("_VeinsFrom");
    private static readonly int ReactId = Shader.PropertyToID("_React"), ReactIceId = Shader.PropertyToID("_ReactIce"), ReactCrackId = Shader.PropertyToID("_ReactCrack");
    private static readonly int ReactGlassId = Shader.PropertyToID("_ReactGlass"), ReactCoatId = Shader.PropertyToID("_ReactCoat"), ReactLightId = Shader.PropertyToID("_ReactLight");
    private static readonly int TintColorId = Shader.PropertyToID("_TintColor"), TintAmountId = Shader.PropertyToID("_TintAmount"), TintLiftId = Shader.PropertyToID("_TintLift");

    // the bodies a copy stands in for right now, and how far it is pushed out of its shape, 0 to 1
    private static readonly Dictionary<SpriteRenderer, float> copied = new Dictionary<SpriteRenderer, float>();
    private static Material mindBody;

    private class LightSlot
    {
        public Material from;
        public bool front, used;
        public PixelLight light;
    }

    // one side of the body, and its sparkles
    private class Side
    {
        public SortingGroup group;
        public readonly List<SpriteRenderer> sparks = new List<SpriteRenderer>();
        public int used;
    }

    private readonly Side front, behind;
    private readonly List<LightSlot> lights = new List<LightSlot>();

    public int holders;
    public Entity on { get; private set; }
    public SpriteRenderer Body { get; private set; }
    // whether the body can be seen, or could be as it went
    public bool Seen { get; private set; }
    // in game pixels, in the world: the pixel the middle of its body is in (of what is drawn of it as it stands, so its animation
    // doesn't jolt it), and how wide and high it is drawn then
    public Vector2 Middle { get; private set; }
    public Vector2 Size { get; private set; }
    // the pixel the middle of an insect's head is in (Tommy, 2027-01-02, GD - Poison Shroom Head Prompt), on the picture it has right now, in
    // the air or on the ground (Insect.HeadPicture). any other body's is its middle
    public Vector2 Head { get; private set; }
    // 1 while its picture is turned to the right, -1 to the left
    public int Faces { get; private set; }
    // the middle of it in its sprite's own space, and the sprite that was measured
    private Rect _box;

    private float _glow, _grip, _gripTime, _purple, _tintShare;
    private bool _held, _skin;
    private Vector3 _skinNumbers;
    private ReactionNumbers _reactions;
    private float _reactionSeed;

    // it isn't drawn right now, and not by a copy that stands in for it either
    public static bool IsOff(SpriteRenderer body) => body.forceRenderingOff && !copied.ContainsKey(body);
    // how much of its shape it has lost to the copy, 0 to 1
    public static float Warped(SpriteRenderer body) => copied.TryGetValue(body, out float much) ? much : 0f;
    public static void Forget() => copied.Clear();
    // whether the player can see it, for what is drawn where it is but not on it
    public static bool Shows(Insect insect)
    {
        SpriteRenderer body = insect != null ? insect.MainRenderer : null;
        return body != null && body.enabled && body.gameObject.activeInHierarchy && !insect.HiddenInDark;
    }

    // how wide a body is drawn as it stands, in game pixels
    public static float Wide(Entity body)
    {
        SpriteRenderer drawn = body.MainRenderer, stands = body.Standing;
        if (drawn == null || stands == null) return 0f;
        return PixelMask.DrawnBox(stands.sprite).width * Mathf.Abs(drawn.transform.lossyScale.x) * GlowArt.PixelsPerTile;
    }

    public BodySpot(Transform all)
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

    public void Begin(Entity body)
    {
        on = body;
        holders = 0;
        Seen = false;
        Body = body.MainRenderer;
        SpriteRenderer stands = body.Standing;
        _box = PixelMask.DrawnBox(stands != null && stands.sprite != null ? stands.sprite : Body != null ? Body.sprite : null);
        front.group.gameObject.SetActive(true);
        behind.group.gameObject.SetActive(true);
        Place();
    }

    // where the body is this frame, before anything is asked for
    public void Place()
    {
        _glow = _grip = _gripTime = _purple = 0f;
        _tintShare = 1f;
        _held = _skin = false;
        _reactions = null;
        if (Body == null) return;
        Insect insect = on as Insect;
        // what was on it as it died plays on over it
        if (Rhodiola.Alive(on))
            Seen = Body.enabled && Body.sprite != null && Body.gameObject.activeInHierarchy && Body.color.a > 0.004f
                && (insect != null ? !insect.HiddenInDark : !IsOff(Body));
        Middle = MiddleOf(_box);
        Size = SizeOf(_box);
        Faces = Body.flipX ? 1 : -1;
        Head = insect != null ? HeadOf(insect) : Middle;
        MindAfterimage.SortInFront(front.group, Body, InFront);
        MindAfterimage.SortInFront(behind.group, Body, -Behind);
    }

    // the pixel the middle of a box of its sprite's own space is in, and how wide and high that is drawn
    private Vector2 MiddleOf(Rect box)
    {
        Vector2 middle = new Vector2(Body.flipX ? -box.center.x : box.center.x, Body.flipY ? -box.center.y : box.center.y);
        Vector2 world = Body.transform.TransformPoint(middle) * GlowArt.PixelsPerTile;
        return new Vector2(Mathf.Floor(world.x), Mathf.Floor(world.y));
    }

    private Vector2 SizeOf(Rect box)
    {
        Vector3 big = Body.transform.lossyScale;
        return new Vector2(box.width * Mathf.Abs(big.x), box.height * Mathf.Abs(big.y)) * GlowArt.PixelsPerTile;
    }

    private Vector2 HeadOf(Insect insect)
    {
        Sprite picture = insect.HeadPicture;
        Rect box = picture != null ? PixelMask.DrawnBox(picture) : _box;
        Vector2 size = SizeOf(box), share = insect.HeadShare;
        return MiddleOf(box) + new Vector2(Mathf.Round(Faces * share.x * size.x), Mathf.Round(share.y * size.y));
    }

    // ---------- what the shows ask for ----------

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

    // the same round a pixel of its own, the middle of the body unless it is moved
    public PixelLight Round(Material look, bool inFront, int order, int wide, int high, float a, float b, Vector2 moved = default) =>
        Light(look, inFront, order, Middle + moved - new Vector2(wide / 2, high / 2), new Vector2(wide, high), a, b);

    // a sparkle of a sheet with a picture for every quarter of a pixel (GlowArt.Glide). at: game pixels in the world
    public SpriteRenderer Spark(Sprite[] cells, int row, Vector2 at, int hangs, bool inFront, int order, Material look = null)
    {
        Side side = inFront ? front : behind;
        if (side.used == side.sparks.Count) side.sparks.Add(GlowArt.Make("Spark", side.group.transform, 0, side.group.gameObject.layer));
        SpriteRenderer spark = side.sparks[side.used++];
        if (look == null) look = GlowArt.Glow;
        if (spark.sharedMaterial != look) spark.sharedMaterial = look;
        spark.sortingOrder = order;
        spark.color = Color.white;
        GlowArt.Glide(spark, cells, row, at, hangs);
        spark.enabled = Seen;
        return spark;
    }

    // the purple glow round its shape. one only, the strongest that is asked for
    public void Glow(float strong) => _glow = Mathf.Max(_glow, strong);

    // his mind holds it: a copy of it is drawn instead, its rows pushed about by grip (0 to 1, at this many seconds) and turned purple by
    // as much. the strongest of them counts
    public void Grip(float grip, float seconds, float purple)
    {
        _held = true;
        if (grip >= _grip) { _grip = grip; _gripTime = seconds; }
        _purple = Mathf.Max(_purple, purple);
    }

    // how much of the tint it wears shows yet (Entity.SpriteTint)
    public void TintShare(float share) => _tintShare = Mathf.Min(_tintShare, share);

    // Neurotoxin's veins over its skin (NeurotoxinSkin in MindEffects.hlsl)
    public void Skin(float seconds, float there, float pulse)
    {
        _skin = true;
        _skinNumbers = new Vector3(seconds, there, pulse);
    }

    // the colours of the elemental reactions on it (ReactionBody in ElementReactions.hlsl), worked out already. seed: a whole number of its own
    public void React(ReactionNumbers numbers, float seed)
    {
        _reactions = numbers;
        _reactionSeed = seed;
    }

    // ---------- at the end of the frame ----------

    public void Finish()
    {
        if (Body != null && (_glow > 0.02f || _held || _skin || _reactions != null)) DrawMind();
        StandIn(Body != null && _held && MindBody != null);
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

    private static Material MindBody => mindBody != null ? mindBody : mindBody = Resources.Load<Material>(MindBodyLook);

    private void DrawMind()
    {
        if (MindBody == null || Body.sprite == null) return;
        if (_glow > 0.02f) Over(false, GlowOrder, GlowRoom, GlowKind);
        if (_held) Over(true, CopyOrder, CopyRoom, CopyKind);
        // the whole body in their colours, veins and all, over it
        else if (_reactions != null) Over(true, SkinOrder, 0, ReactKind);
        else if (_skin) Over(true, SkinOrder, CopyRoom, SkinKind);
    }

    // a square of light over the picture the body shows right now, with room round it, whose shader reads that picture (BodyPicture.hlsl).
    // corner: its bottom left. null once the body is gone
    public PixelLight OverBody(Material look, bool inFront, int order, int room, float a, float b, out Vector2 corner)
    {
        corner = default;
        if (Body == null || Body.sprite == null) return null;
        Bounds box = Body.bounds;
        Vector2 low = new Vector2(Mathf.Floor(box.min.x * GlowArt.PixelsPerTile) - room, Mathf.Floor(box.min.y * GlowArt.PixelsPerTile) - room);
        Vector2 high = new Vector2(Mathf.Ceil(box.max.x * GlowArt.PixelsPerTile) + room, Mathf.Ceil(box.max.y * GlowArt.PixelsPerTile) + room);
        PixelLight light = Light(look, inFront, order, low, high - low, a, b);
        light.Read(Body, low);
        light.drawn.color = new Color(1f, 1f, 1f, Body.color.a);
        light.look.SetColor(FlashId, on != null ? on.HitColor : Color.clear);
        corner = low;
        return light;
    }

    private void Over(bool inFront, int order, int room, float kind)
    {
        PixelLight light = OverBody(MindBody, inFront, order, room, kind, Time.time, out Vector2 low);
        Color own = Body.color;
        light.drawn.color = kind == GlowKind ? new Color(1f, 1f, 1f, own.a) : own;

        Material look = light.look;
        Vector2 middle = Middle - low;
        look.SetVector(MiddleId, new Vector4(middle.x, middle.y, _glow, 0f));
        look.SetVector(HoldId, new Vector4(_grip, _gripTime, _purple, 0f));
        if (kind == GlowKind) return;
        look.SetVector(SkinId, new Vector4(_skinNumbers.x, _skinNumbers.y, _skinNumbers.z, _skin ? 1f : 0f));
        look.SetVector(ReactId, new Vector4(Size.x * 0.5f, Size.y * 0.5f, _reactionSeed, _reactions != null ? 1f : 0f));
        if (_reactions != null)
        {
            look.SetVector(ReactIceId, _reactions.ice);
            look.SetVector(ReactCrackId, _reactions.crack);
            look.SetVector(ReactGlassId, _reactions.glass);
            look.SetVector(ReactCoatId, _reactions.coat);
            look.SetVector(ReactLightId, _reactions.light);
        }
        Sprite sprite = Body.sprite;
        Vector3 big = Body.transform.lossyScale;
        Vector2 cell = (Vector2)_box.center * sprite.pixelsPerUnit + sprite.pivot;
        look.SetVector(VeinsFromId, new Vector4(cell.x, cell.y, Mathf.Abs(big.x) * GlowArt.PixelsPerTile / sprite.pixelsPerUnit, Mathf.Abs(big.y) * GlowArt.PixelsPerTile / sprite.pixelsPerUnit));
        Material tint = on.SpriteTint;
        look.SetColor(SpriteTintId, tint != null ? tint.GetColor(TintColorId) : Color.white);
        look.SetVector(SpriteTintById, tint != null ? new Vector4(tint.GetFloat(TintAmountId) * _tintShare, tint.GetFloat(TintLiftId), 0f, 0f) : Vector4.zero);
    }

    // the copy stands in for the body, or the body is drawn itself again
    private void StandIn(bool copy)
    {
        if (Body == null) { if (!ReferenceEquals(Body, null)) copied.Remove(Body); return; }
        if (copy)
        {
            copied[Body] = _grip;
            Body.forceRenderingOff = true;
        }
        else if (copied.Remove(Body)) Body.forceRenderingOff = on is Insect insect && insect != null && insect.HiddenInDark;
    }

    public void PutAway()
    {
        StandIn(false);
        front.group.gameObject.SetActive(false);
        behind.group.gameObject.SetActive(false);
    }

    // the level is gone
    public void Gone()
    {
        foreach (LightSlot slot in lights) slot.light.Gone();
    }
}
