using UnityEngine;

// the pieces the light of the Wood Ant and the Bombardier Beetle, and of Scorch, is drawn with (Tommy, 2027-01-02, GD - Wood Ant and Bombardier
// Effects Prompt): flat squares on the game's pixels whose shader works the picture out (ShooterInsects.hlsl, his numbers), and the small
// things of his sheet. places are in game pixels in the world. v: 0 to 1 over a piece's life. mirrored: for one that faces right, as all
// of it is drawn for an insect that faces left. what the camera doesn't see isn't drawn
public static class ShooterPiece
{
    // whose colours
    public const float Acid = 0f, Fire = 1f;
    // what a cloud is made of
    public const float Fumes = 0f, Steam = 1f, Smoke = 2f, Dust = 3f;

    private const string Sheet = "ShooterInsects/ShooterBits";
    private const int Hangs = 5;
    // the first rows of the sheet: three sizes each, the biggest first
    private const int BubbleRow = 0, TwinkleRow = 3, HotRow = 6;

    private const float StarKind = 0f, RingKind = 1f, BallKind = 2f, CircleKind = 3f, SparkKind = 4f, DotsKind = 5f, SplatKind = 6f;
    private const float SlimeKind = 0f, BlazeKind = 1f, CloudKind = 2f;
    // how much room his shader wants round each
    private const float Glow = 6f, SparkReach = 8f, BallReach = 2.4f, BallLeast = 4f;
    // how many pieces one square of acid or fire takes
    private const int MostPieces = 64;

    private static readonly int LookId = Shader.PropertyToID("_Look"), TellId = Shader.PropertyToID("_Tell"), FromId = Shader.PropertyToID("_From"), QuadId = Shader.PropertyToID("_Quad");
    private static readonly int PiecesId = Shader.PropertyToID("_Pieces"), PuffsId = Shader.PropertyToID("_Puffs");
    // one list for all of them, filled and handed to the shader at once
    private static readonly Vector4[] pieces = new Vector4[MostPieces], puffs = new Vector4[ReactionPuffs.Most];
    private static Material look, massLook, bitLook;
    private static Material Look => look != null ? look : look = Resources.Load<Material>("ShooterLight");
    private static Material MassLook => massLook != null ? massLook : massLook = Resources.Load<Material>("ShooterMass");
    // what every small thing wears, so they go out together
    private static Material BitLook => bitLook != null ? bitLook : bitLook = Resources.Load<Material>("ShooterBit");

    public static void Load()
    {
        _ = Look;
        _ = MassLook;
        _ = BitLook;
        GlowArt.Sheet(Sheet);
    }

    // ---------- what the camera sees ----------

    private static int viewFrame = -1;
    private static Vector2 viewLow, viewHigh;
    // the screen shake moves it a little after this
    private const float ViewRoom = 8f;

    // whether the camera sees any of a square this far round a spot
    public static bool InView(Vector2 at, float room) => InView(at - Vector2.one * room, at + Vector2.one * room);

    private static bool InView(Vector2 low, Vector2 high)
    {
        if (viewFrame != Time.frameCount)
        {
            viewFrame = Time.frameCount;
            Camera camera = Camera.main;
            if (camera == null || !camera.orthographic)
            {
                viewLow = Vector2.negativeInfinity;
                viewHigh = Vector2.positiveInfinity;
            }
            else
            {
                Vector2 middle = (Vector2)camera.transform.position * GlowArt.PixelsPerTile;
                Vector2 half = new Vector2(camera.orthographicSize * camera.aspect, camera.orthographicSize) * GlowArt.PixelsPerTile + Vector2.one * ViewRoom;
                viewLow = middle - half;
                viewHigh = middle + half;
            }
        }
        return high.x >= viewLow.x && low.x <= viewHigh.x && high.y >= viewLow.y && low.y <= viewHigh.y;
    }

    // ---------- light ----------

    // turn: which way its first point is, in radians, counter clockwise from the right. lean: 1 if the points that look away from that are shorter
    public static void Star(LightSpot on, int order, Vector2 at, float radius, float points, float turn, float v, float lean, float colour, bool mirrored = false) =>
        Round(on, order, at, radius + Glow, StarKind, v, new Vector4(radius, points, turn, lean), colour, mirrored);

    public static void Ring(LightSpot on, int order, Vector2 at, float radius, float wide, float v, float colour) =>
        Round(on, order, at, radius + wide + Glow, RingKind, v, new Vector4(radius, wide, 0f, 0f), colour, false);

    // the ball of light at the beetle's tail
    public static void Ball(LightSpot on, int order, Vector2 at, float radius, float strong)
    {
        if (radius > 0f) Round(on, order, at, Mathf.Max(radius * BallReach, radius + BallLeast), BallKind, 0f, new Vector4(radius, strong, 0f, 0f), Fire, false);
    }

    // the circle on the ground where a bomb will hit. turn: 0.5 of its seconds
    public static void Circle(LightSpot on, int order, Vector2 at, float radius, float turn, float strong) =>
        Round(on, order, at, radius + Glow, CircleKind, 0f, new Vector4(radius, turn, strong, 0f), Fire, false);

    // light: 0 to 1
    public static void Spark(LightSpot on, int order, Vector2 at, Vector2 speed, float light)
    {
        Vector2 pixel = Pixel(at);
        if (light > 0f) Round(on, order, pixel, SparkReach, SparkKind, light, new Vector4(at.x - pixel.x, at.y - pixel.y, speed.x, speed.y), Fire, false);
    }

    private static void Round(LightSpot on, int order, Vector2 at, float room, float kind, float number, Vector4 told, float colour, bool mirrored)
    {
        if (Look == null || !InView(at, room)) return;
        Vector2 half = Vector2.one * Mathf.Ceil(room);
        Material own = on.Light(Look, true, order, Pixel(at) - half, half * 2f + Vector2.one, kind, number).look;
        own.SetVector(LookId, told);
        own.SetVector(TellId, new Vector4(mirrored ? 1f : 0f, colour, 0f, 0f));
    }

    // the dots that run from the Wood Ant to what it aims at. run: 0.35 of its seconds. charged: 0 to 1
    public static void Dots(LightSpot on, int order, Vector2 from, Vector2 to, float run, float charged)
    {
        from = Pixel(from);
        to = Pixel(to);
        Vector2 low = Vector2.Min(from, to) - Vector2.one * Glow, high = Vector2.Max(from, to) + Vector2.one * (Glow + 1f);
        if (Look == null || !InView(low, high)) return;
        Material own = on.Light(Look, true, order, low, high - low, DotsKind, run).look;
        own.SetVector(LookId, new Vector4(from.x, from.y, to.x, to.y));
        own.SetVector(TellId, new Vector4(0f, Acid, charged, 0f));
        own.SetVector(FromId, new Vector4(low.x, low.y, 0f, 0f));
    }

    // ---------- acid, fire and clouds ----------

    // acid that melts together. list: x, y (from a pixel's corner) and radius. more than one square takes go into the next
    public static void Slime(LightSpot on, int order, Vector4[] list, int count) => Mass(on, order, list, count, SlimeKind, 1.3f, 3f, 0f);

    // fire. list: x, y, radius and heat
    public static void Blaze(LightSpot on, int order, Vector4[] list, int count) => Mass(on, order, list, count, BlazeKind, 1f, 1f, Time.timeSinceLevelLoad);

    private static void Mass(LightSpot on, int order, Vector4[] list, int count, float kind, float reach, float more, float clock)
    {
        for (int first = 0; first < count; first += MostPieces)
        {
            int now = Mathf.Min(MostPieces, count - first);
            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            for (int i = 0; i < now; i++)
            {
                Vector4 piece = list[first + i];
                float room = piece.z * reach + more;
                low = Vector2.Min(low, new Vector2(piece.x - room, piece.y - room));
                high = Vector2.Max(high, new Vector2(piece.x + room, piece.y + room));
                // the shader goes by the middles of pixels
                pieces[i] = new Vector4(piece.x - 0.5f, piece.y - 0.5f, piece.z, piece.w);
            }
            if (Square(on, order, ref low, ref high, kind, clock) is Material own)
            {
                own.SetVectorArray(PiecesId, pieces);
                own.SetVector(LookId, new Vector4(now, 0f, 0f, 0f));
            }
        }
    }

    // a cloud of puffs. made: Fumes, Steam, Smoke or Dust
    public static void Cloud(LightSpot on, int order, ReactionPuffs cloud, float made)
    {
        int count = cloud.Fill(puffs);
        if (count == 0) return;
        Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
        for (int i = 0; i < count; i++)
        {
            Vector2 at = puffs[i], reach = Vector2.one * puffs[i].z;
            low = Vector2.Min(low, at - reach);
            high = Vector2.Max(high, at + reach);
        }
        if (Square(on, order, ref low, ref high, CloudKind, Time.timeSinceLevelLoad) is not Material own) return;
        own.SetVectorArray(PuffsId, puffs);
        own.SetVector(LookId, new Vector4(count, made, 0f, 0f));
    }

    private static Material Square(LightSpot on, int order, ref Vector2 low, ref Vector2 high, float kind, float clock)
    {
        if (MassLook == null || !InView(low, high)) return null;
        low = Pixel(low);
        high = new Vector2(Mathf.Ceil(high.x), Mathf.Ceil(high.y));
        Material own = on.Light(MassLook, true, order, low, high - low, kind, clock).look;
        own.SetVector(FromId, new Vector4(low.x, low.y, 0f, 0f));
        return own;
    }

    // ---------- small things ----------

    public static void Bubble(LightSpot on, int order, Vector2 at, float big, float v) =>
        Bit(on, order, BubbleRow + (big > 0.75f ? 0 : big > 0.35f ? 1 : 2), at, 0.95f * S((1f - v) / 0.4f), Acid, false);

    // one in the ball of acid. size: 0 the biggest to 2
    public static void Bubble(LightSpot on, int order, Vector2 at, int size, float solid) => Bit(on, order, BubbleRow + size, at, solid, Acid, false);

    public static void Twinkle(LightSpot on, int order, Vector2 at, float big, float v)
    {
        float now = big * Mathf.Sin(Mathf.PI * v);
        Bit(on, order, TwinkleRow + (now > 0.75f ? 0 : now > 0.4f ? 1 : 2), at, 1f, Fire, true);
    }

    public static void Hot(LightSpot on, int order, Vector2 at, float big, float v)
    {
        float now = big * (1f - 0.4f * v);
        Bit(on, order, HotRow + (now > 0.66f ? 0 : now > 0.33f ? 1 : 2), at, S((1f - v) / 0.4f), Fire, false);
    }

    // its shader reads its numbers from its renderer's colour: red for fire, green for the ones that add more light, and how solid it is
    private static void Bit(LightSpot on, int order, int row, Vector2 at, float solid, float colour, bool bright)
    {
        if (solid > 0f && InView(at, Hangs + 1f)) on.Spark(GlowArt.Sheet(Sheet), row, at, Hangs, true, order, BitLook).color = new Color(colour, bright ? 1f : 0f, 0f, solid);
    }

    // ---------- acid on the ground ----------

    // the widest mark is 5.1 (1.5 times a drop of 3.4), and his splat wants 2 more to both sides, half up and down
    private const int SplatWide = 17, SplatHigh = 9, SplatSteps = 4;
    private const float SmallestSplat = 3f, WidestSplat = 6f;
    // every quarter of a pixel wide one look, which all the splats of that size share
    private static readonly Material[] splatLooks = new Material[(int)(WidestSplat * SplatSteps) + 1];
    private static Sprite splat, smallMark;

    // radius: now. strong: 0 to 1
    public static void Mark(LightSpot on, int order, Vector2 at, float radius, float strong)
    {
        if (strong <= 0f || Look == null || !InView(at, SplatWide)) return;
        Vector2 pixel = Pixel(at);
        if (radius < SmallestSplat)
        {
            on.Picture(SmallMark, pixel - new Vector2(1f, 0f), true, order, BitLook).color = new Color(0f, 0f, 1f, strong);
            return;
        }
        int step = Mathf.Min(splatLooks.Length - 1, Mathf.RoundToInt(radius * SplatSteps));
        if (splatLooks[step] == null)
        {
            splatLooks[step] = new Material(Look) { name = "Splat" };
            splatLooks[step].SetVector(QuadId, new Vector4(SplatWide, SplatHigh, SplatKind, 0f));
            splatLooks[step].SetVector(LookId, new Vector4(step / (float)SplatSteps, 0f, 0f, 0f));
        }
        on.Picture(Splat, pixel - new Vector2(SplatWide / 2, SplatHigh / 2), true, order, splatLooks[step]).color = new Color(1f, 1f, 1f, strong);
    }

    private static Sprite Splat => splat != null ? splat : splat = Made(SplatWide, SplatHigh, Vector2.zero, (x, y) => Color.white, "Splat");

    // 3 pixels of his middle violet, and 2 of the light one right above them on the left
    private static Sprite SmallMark => smallMark != null ? smallMark : smallMark = Made(3, 2, Vector2.zero,
        (x, y) => y == 0 ? new Color32(140, 52, 204, 255) : x < 2 ? new Color32(214, 128, 250, 255) : new Color32(0, 0, 0, 0), "Acid Mark");

    private static Sprite Made(int wide, int high, Vector2 pivot, System.Func<int, int, Color> colour, string name)
    {
        // plain numbers, as his sheet's
        Texture2D picture = new Texture2D(wide, high, TextureFormat.RGBA32, false, true) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++) picture.SetPixel(x, y, colour(x, y));
        picture.Apply(false);
        Sprite made = Sprite.Create(picture, new Rect(0f, 0f, wide, high), pivot, GlowArt.PixelsPerTile, 0, SpriteMeshType.FullRect);
        made.name = name;
        return made;
    }

    // ---------- the shots ----------

    private static Sprite acidShape, fireShape;
    private const int AcidShape = 8, FireShape = 12;

    // a shot's own sprite isn't drawn any more, its light is. it still says what shape and size the shot has, for the glow on one the
    // Dandelion holds (HeldShot): a round one as big as the light
    public static void TakeOver(SpriteRenderer shot, bool fire)
    {
        if (shot == null || MassLook == null) return;
        shot.sprite = fire ? fireShape != null ? fireShape : fireShape = Disc(FireShape, "Bomb") : acidShape != null ? acidShape : acidShape = Disc(AcidShape, "Acid");
        shot.transform.localScale = Vector3.one;
        shot.color = Color.white;
        shot.forceRenderingOff = true;
    }

    private static Sprite Disc(int radius, string name)
    {
        float middle = radius - 0.5f;
        return Made(radius * 2, radius * 2, new Vector2(0.5f, 0.5f),
            (x, y) => (x - middle) * (x - middle) + (y - middle) * (y - middle) <= radius * radius ? Color.white : Color.clear, name);
    }

    // where a spray hits: 16 over the feet of a plant or the buckler, the middle of an insect it follows
    public static Vector2 HitSpot(Entity on)
    {
        if (on is Insect foe && on is not AcornKnightShield) return Middle((Vector2)foe.GetAimPoint() * GlowArt.PixelsPerTile);
        return Middle(new Vector2(on.transform.position.x, on.Feet.y) * GlowArt.PixelsPerTile + new Vector2(0f, HitHeight));
    }

    public const float HitHeight = 16f;

    // ---------- numbers ----------

    private static Vector2 Pixel(Vector2 at) => new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y));
    // the middle of the pixel a spot is in
    public static Vector2 Middle(Vector2 at) => Pixel(at) + new Vector2(0.5f, 0.5f);
    public static float S(float z) => Mathf.SmoothStep(0f, 1f, z);
    // how far a wave has got: fast, then slower
    public static float Out(float v) => 1f - Mathf.Pow(1f - v, 2.2f);
    public static Vector2 Way(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    // the same way for an insect that faces right
    public static float Turned(float angle, bool toRight) => toRight ? Mathf.PI - angle : angle;
}
