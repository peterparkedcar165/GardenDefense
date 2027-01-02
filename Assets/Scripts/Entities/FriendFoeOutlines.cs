using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;

// a thin line round every plant and every insect on the map, green for what fights for the garden and red for what attacks it, so a
// player tells them apart at a glance in a busy wave (Tommy, 2026-12-27, GD - Friend and Foe Outlines Prompt: "should all my plants
// have a sort of mini outline to show the player that they are friendly, and the insects have a red outline?"). always there. an
// insect that changes sides changes colour, and the Calendula's wisps are green, her own and the ones she sends (Tommy, 2026-12-28:
// "calendula wisp should have outline, mind controlled insect should be given a friendly outline"); so is what a plant summons to
// fight (a proposal of the prompt). the outlines that were there before win: while a body is hovered, selected, targeted or lit up by
// a plant, it has that one alone (Entity.OutlineReach). none round the Acorn Knight's Buckler, pots, shots, pickups, a plant being
// placed, or in the water.
// how it is drawn: one square a body, a hair behind it, whose shader finds the line itself on the screen's own pixels
// (GardenDefense/FriendFoeOutline). so it is as wide round every body whatever its art and size, needs no picture for each frame of
// an animation, and stays sharp at every zoom. a painted body is read once, as the level starts (OutlineMask). its numbers are on
// FriendFoeOutlineStyle, and a player can turn it off in Settings > Accessibility. made by ProceduralLevel when a level starts; it
// runs after all that moves a body (HitShake too), so a line is never a frame behind
[DefaultExecutionOrder(9000)]
public class FriendFoeOutlines : MonoBehaviour
{
    private const float PixelsPerTile = 64f;
    // how much further back than its body a line is sorted: next to nothing, so it lies over whatever the body stands in front of
    private const float Behind = 0.001f;
    private const int Widest = 16;
    // smaller changes of a body's size and place than this many tiles aren't worth writing to a material
    private const float Same = 0.00001f;

    private static readonly int BodyTexId = Shader.PropertyToID("_BodyTex"), FrameId = Shader.PropertyToID("_Frame"),
        QuadId = Shader.PropertyToID("_Quad"), BodyAlphaId = Shader.PropertyToID("_BodyAlpha"), LineId = Shader.PropertyToID("_OutlineLine");

    // what a sprite draws, and where in which texture: its own sheet, or the mask of a painted one
    private class Look
    {
        public Texture texture;
        public bool painted;
        public Vector4 frame;                // the lowest and highest place in it
        public Vector2 pivot, perUnit;       // the place of the sprite's pivot, and how far one of its units goes
        public Rect box;                     // its frame round the pivot, in its units
    }

    // the line round one sprite renderer
    private class Line
    {
        public SpriteRenderer drawn;
        public Material material;
        // what its material holds
        public Sprite sprite;
        public Look look;
        public Vector2 scale, middle, half;
        public float bodyAlpha;
    }

    // a plant, an insect or a wisp, from when it is there until its object is gone: one that dies leaves the game's lists before it
    // fades
    private class Body
    {
        public Component on;                 // whose it is
        public Entity entity;                // null for a wisp, which is none
        public Insect insect;                // null for a plant
        public SpriteRenderer wisp;          // what a wisp is drawn by
        public Line own, held;               // its own, and the one round what it holds in a renderer of its own (the Sunflower's book)
    }

    private FriendFoeOutlineStyle style;
    private Camera view;
    private Transform all;
    private Texture2D white;
    private Sprite square;
    private float margin;

    private readonly HashSet<Component> known = new HashSet<Component>();
    private readonly List<Body> bodies = new List<Body>();
    private readonly Stack<Line> spare = new Stack<Line>();
    private readonly List<Object> made = new List<Object>();
    private readonly Dictionary<Sprite, Look> looks = new Dictionary<Sprite, Look>();
    // painted sprites that have no mask yet, and how many of their pixels make a tile as they are drawn
    private readonly Queue<Sprite> waiting = new Queue<Sprite>();
    private readonly Dictionary<Sprite, float> asked = new Dictionary<Sprite, float>();
    private List<string> loadout;

    // insects: the prefabs of all that can come in this level
    public static FriendFoeOutlines Create(GameObject[] insects)
    {
        FriendFoeOutlineStyle style = FriendFoeOutlineStyle.Instance;
        if (!style.Ready)
        {
            Debug.LogWarning("[FriendFoeOutlines] no outlines: Resources/FriendFoeOutlineStyle.asset has no shader, didn't load, or this graphics card can't draw it. Right click it and Reimport.");
            return null;
        }
        FriendFoeOutlines lines = new GameObject("FriendFoeOutlines").AddComponent<FriendFoeOutlines>();
        lines.style = style;
        lines.Prepare();
        lines.AskForInsects(insects);
        return lines;
    }

    private void Prepare()
    {
        all = new GameObject("Lines").transform;
        all.SetParent(transform, false);
        white = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Outline Square", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] pixels = new Color32[16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
        white.SetPixels32(pixels);
        white.Apply(false, true);
        // one tile big, so a line's scale is the size of its square
        square = Sprite.Create(white, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
    }

    private void LateUpdate()
    {
        bool on = style.on && GameSettings.FriendFoeOutlines;
        if (all.gameObject.activeSelf != on) all.gameObject.SetActive(on);
        if (!on) return;
        if (view == null) view = Camera.main;
        if (view == null) return;

        AskForPlants();
        MakeNextMask();
        SetWidth();
        foreach (Plant plant in Plant.allPlants) Meet(plant, null);
        foreach (Insect insect in Insect.allInsects) Meet(insect, insect);
        foreach (Insect insect in Insect.friendlyInsects) Meet(insect, insect);
        foreach (CalendulaWisp wisp in CalendulaWisp.live) Meet(wisp);
        Color friend = style.Friend, foe = style.Foe;
        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            Body body = bodies[i];
            if (body.on != null) { Outline(body, body.insect == null || body.insect.team == Team.Friendly ? friend : foe); continue; }
            PutAway(ref body.own);
            PutAway(ref body.held);
            known.Remove(body.on);
            bodies.RemoveAt(i);
        }
    }

    // a pixel of the map is as many pixels of the screen as the zoom makes it, rounded: the line is whole ones, at least one
    private void SetWidth()
    {
        float pixels = Mathf.Max(0.01f, view.pixelHeight / (2f * view.orthographicSize * PixelsPerTile));
        int wide = Mathf.Clamp(Mathf.RoundToInt(style.thickness * pixels), 1, Widest);
        // the room for it round a body's frame, in steps, so zooming doesn't change every line's material each frame
        margin = Mathf.Ceil((wide + 1) / (pixels * PixelsPerTile) * 16f) / 16f;
        Shader.SetGlobalVector(LineId, new Vector4(wide, style.thickness > 1f ? 1f : 0f, 0f, 0f));
    }

    private void Meet(Entity entity, Insect insect)
    {
        if (entity == null || known.Contains(entity)) return;
        if (insect != null)
        {
            // the Acorn Knight's Buckler is a shield, no fighter. any other has its Visual from its Start on
            if (insect is AcornKnightShield || insect.visual == null) return;
            SpriteRenderer drawn = insect.MainRenderer;
            if (drawn == null || drawn.transform != insect.visual) return;
        }
        known.Add(entity);
        bodies.Add(new Body { on = entity, entity = entity, insect = insect });
    }

    private void Meet(CalendulaWisp wisp)
    {
        if (wisp != null && wisp.Drawn != null && known.Add(wisp)) bodies.Add(new Body { on = wisp, wisp = wisp.Drawn });
    }

    // hidden with its body: in the fog and the dark, dug in, and as it fades out
    private static bool Seen(SpriteRenderer drawn) => drawn != null && drawn.enabled && !BodySpot.IsOff(drawn) && drawn.sprite != null
        && drawn.color.a > 0.004f && drawn.gameObject.activeInHierarchy;

    private void Outline(Body body, Color colour)
    {
        SpriteRenderer drawn = body.entity == null ? body.wisp : body.entity.OutlineReach > 0f ? null : body.entity.MainRenderer;
        if (!Seen(drawn))
        {
            Hide(body.own);
            Hide(body.held);
            return;
        }
        // both behind the body, so it and what it holds have one line round the two of them
        float sortY = MindAfterimage.SortedAt(drawn, out int layer, out int order) + Behind;
        // it fades as the Poison Shroom's mind warps the body out of its line (Claude's pick)
        colour.a *= style.strength * (1f - BodySpot.Warped(drawn));
        Show(ref body.own, drawn, colour, layer, order, sortY);
        SpriteRenderer held = body.entity != null ? body.entity.HeldRenderer : null;
        if (Seen(held)) Show(ref body.held, held, colour, layer, order, sortY);
        else Hide(body.held);
    }

    private void Show(ref Line line, SpriteRenderer drawn, Color colour, int layer, int order, float sortY)
    {
        line ??= spare.Count > 0 ? spare.Pop() : NewLine();
        Transform from = drawn.transform;
        Vector3 at = from.position, size = from.lossyScale;
        // how far one of the sprite's units goes in the world, along the body's own sides
        Vector2 scale = new Vector2(drawn.flipX ? -size.x : size.x, drawn.flipY ? -size.y : size.y);
        Sprite sprite = drawn.sprite;
        Look look = sprite == line.sprite && line.look != null ? line.look : LookOf(sprite, size);
        if (look == null || Mathf.Abs(scale.x) < 0.001f || Mathf.Abs(scale.y) < 0.001f) { Hide(line); return; }

        // its frame round the pivot, and a square over it whose middle lies as high as the body is sorted
        Quaternion turn = from.rotation;
        Vector2 a = Vector2.Scale(look.box.min, scale), b = Vector2.Scale(look.box.max, scale);
        Vector2 low = Vector2.Min(a, b), high = Vector2.Max(a, b);
        Vector3 place = at + turn * ((low + high) * 0.5f);
        place.y = sortY;
        Vector2 middle = Quaternion.Inverse(turn) * (place - at);
        Vector2 half = Vector2.Max(high - middle, middle - low) + new Vector2(margin, margin);

        if (look != line.look || !Close(scale, line.scale) || !Close(middle, line.middle) || !Close(half, line.half) || line.bodyAlpha != style.bodyAlpha)
        {
            if (look != line.look)
            {
                line.material.SetTexture(BodyTexId, look.texture);
                line.material.SetVector(FrameId, look.frame);
            }
            Vector2 first = look.pivot + (middle - half) / scale * look.perUnit, last = look.pivot + (middle + half) / scale * look.perUnit;
            line.material.SetVector(QuadId, new Vector4(first.x, first.y, last.x, last.y));
            line.material.SetFloat(BodyAlphaId, look.painted ? 0.5f : (style.bodyAlpha - 0.5f) / 255f);
            line.look = look;
            line.scale = scale;
            line.middle = middle;
            line.half = half;
            line.bodyAlpha = style.bodyAlpha;
            line.drawn.transform.localScale = new Vector3(half.x * 2f, half.y * 2f, 1f);
        }
        line.sprite = sprite;
        line.drawn.transform.SetPositionAndRotation(place, turn);
        colour.a *= drawn.color.a;
        if (line.drawn.color != colour) line.drawn.color = colour;
        if (line.drawn.sortingLayerID != layer) line.drawn.sortingLayerID = layer;
        if (line.drawn.sortingOrder != order) line.drawn.sortingOrder = order;
        if (!line.drawn.enabled) line.drawn.enabled = true;
    }

    private static bool Close(Vector2 a, Vector2 b) => Mathf.Abs(a.x - b.x) < Same && Mathf.Abs(a.y - b.y) < Same;

    private Line NewLine()
    {
        GameObject go = new GameObject("Line");
        go.transform.SetParent(all, false);
        Line line = new Line { drawn = go.AddComponent<SpriteRenderer>(), material = new Material(style.shader) { name = "Friend Foe Outline" } };
        line.drawn.sprite = square;
        line.drawn.sharedMaterial = line.material;
        made.Add(line.material);
        return line;
    }

    private static void Hide(Line line)
    {
        if (line != null && line.drawn != null && line.drawn.enabled) line.drawn.enabled = false;
    }

    private void PutAway(ref Line line)
    {
        if (line == null) return;
        Hide(line);
        spare.Push(line);
        line = null;
    }

    // ---------- what the sprites draw ----------

    // null for a painted one that has no mask yet: it is asked for and there a frame later
    private Look LookOf(Sprite sprite, Vector3 size)
    {
        if (looks.TryGetValue(sprite, out Look look)) return look;
        float perTile = PixelsPerTileOf(sprite, size);
        if (!OutlineMask.Painted(perTile)) return looks[sprite] = NewLook(sprite, null, Vector2.one);
        if (asked.ContainsKey(sprite)) return null;
        asked[sprite] = perTile;
        waiting.Enqueue(sprite);
        return null;
    }

    // how many of its texture's pixels make a tile where it is drawn this big
    private static float PixelsPerTileOf(Sprite sprite, Vector3 size)
    {
        Vector4 part = DataUtility.GetOuterUV(sprite), empty = DataUtility.GetPadding(sprite);
        float across = (sprite.rect.width - empty.x - empty.z) / sprite.pixelsPerUnit * Mathf.Abs(size.x);
        return across > 0f && sprite.texture != null ? (part.z - part.x) * sprite.texture.width / across : 0f;
    }

    // mask: a painted sprite's, and how much of it the sprite takes up; none for one whose own pixels are its outline
    private static Look NewLook(Sprite sprite, Texture2D mask, Vector2 used)
    {
        // the part of its frame that is in the texture, and where: a sprite's empty edges may be left out
        Vector4 part = mask != null ? new Vector4(0f, 0f, used.x, used.y) : DataUtility.GetOuterUV(sprite), empty = DataUtility.GetPadding(sprite);
        Rect frame = sprite.rect;
        float unit = sprite.pixelsPerUnit;
        Vector2 low = new Vector2(empty.x, empty.y), size = new Vector2(frame.width - empty.x - empty.z, frame.height - empty.y - empty.w);
        Texture texture = mask != null ? mask : sprite.texture;
        if (texture == null || size.x <= 0f || size.y <= 0f) return null;
        Vector2 perPixel = new Vector2((part.z - part.x) / size.x, (part.w - part.y) / size.y);
        return new Look
        {
            texture = texture,
            painted = mask != null,
            frame = part,
            pivot = new Vector2(part.x, part.y) + (sprite.pivot - low) * perPixel,
            perUnit = perPixel * unit,
            box = new Rect((low - sprite.pivot) / unit, size / unit)
        };
    }

    // the masks are made one a frame, most of them while the player picks plants
    private void MakeNextMask()
    {
        if (waiting.Count == 0) return;
        Sprite sprite = waiting.Dequeue();
        if (sprite == null || sprite.texture == null) return;
        Vector4 part = DataUtility.GetOuterUV(sprite);
        int width = sprite.texture.width, height = sprite.texture.height;
        int x = Mathf.RoundToInt(part.x * width), y = Mathf.RoundToInt(part.y * height);
        RectInt cut = new RectInt(x, y, Mathf.RoundToInt(part.z * width) - x, Mathf.RoundToInt(part.w * height) - y);
        Texture2D mask = OutlineMask.Make(sprite.texture, cut, asked[sprite], style.bodyAlpha, out Vector2 used);
        if (mask != null) made.Add(mask);
        looks[sprite] = NewLook(sprite, mask, used);
    }

    private void AskForInsects(GameObject[] insects)
    {
        List<Sprite> sprites = new List<Sprite>();
        foreach (GameObject prefab in insects)
        {
            Transform visual = prefab != null ? prefab.transform.Find("Visual") : null;
            if (visual == null || !visual.TryGetComponent(out SpriteRenderer drawn) || !prefab.TryGetComponent(out Insect insect)) continue;
            sprites.Clear();
            sprites.Add(drawn.sprite);
            insect.AddSprites(sprites);
            foreach (Sprite sprite in sprites)
                if (sprite != null) LookOf(sprite, visual.lossyScale);
        }
    }

    // the plants of the loadout, once they are picked: that is a new list each time (LoadoutSelectionUI.Confirm)
    private void AskForPlants()
    {
        List<string> picked = SaveManager.instance != null ? SaveManager.instance.selectedLoadout : null;
        if (picked == loadout) return;
        loadout = picked;
        foreach (PlantData data in FertilizerManager.GetCurrentLoadout())
        {
            SpriteRenderer drawn = data.plantPrefab != null ? data.plantPrefab.MainRenderer : null;
            if (drawn != null && drawn.sprite != null) LookOf(drawn.sprite, drawn.transform.lossyScale);
        }
    }

    private void OnDestroy()
    {
        foreach (Object thing in made)
            if (thing != null) Destroy(thing);
        if (square != null) Destroy(square);
        if (white != null) Destroy(white);
    }
}
