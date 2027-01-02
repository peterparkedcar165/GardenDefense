using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

// what shows in a level's water (Tommy, 2026-12-27, GD - Water Reflections Prompt: "can you show what water reflection could look like
// in game", "i like it a lot. medium strength", "let's keep it still"). every plant and insect with water under its feet is mirrored
// in it, upside down from the line its feet stand on, and so are the boulders, bushes and trees by the water (WaterObstacles).
// white clouds drift through it by day, and stars twinkle in it at night (WaterStars). nothing wobbles: a reflection moves only
// when its body does. water shows only what stands at its own height: a boulder on low ground isn't in a pond up on high ground,
// nor the other way round (Tommy, 2026-12-27: "the water reflection logic should take into account elevations")
// how it is drawn: the level's Water map wears GardenDefense/WaterSurface, which draws the clouds into the flat water and marks the
// flat water in the stencil buffer. the reflections lie right over it on its own sorting layer and show only on that mark, so the
// bank, the shore's light edge and the glints stay on top. then come the stars, and last a sprite that wipes the mark away.
// its numbers are on WaterReflectionStyle. made by ProceduralLevel when a level starts; one without water has none. it runs after
// all that moves a body (HitShake too), so a reflection is never a frame behind
[DefaultExecutionOrder(9000)]
public class WaterReflections : MonoBehaviour
{
    // the map's pixels; a tile is one unit
    public const float PixelsPerUnit = 64f;

    private static readonly int LineId = Shader.PropertyToID("_LineY"), FadeId = Shader.PropertyToID("_FadePixels"),
        TintColorId = Shader.PropertyToID("_TintColor"), TintAmountId = Shader.PropertyToID("_TintAmount"), TintLiftId = Shader.PropertyToID("_TintLift"),
        MainId = Shader.PropertyToID("_WaterMain"), MirrorId = Shader.PropertyToID("_WaterMirror"), StepsId = Shader.PropertyToID("_WaterMirrorSteps"),
        FlatAId = Shader.PropertyToID("_FlatA"), FlatBId = Shader.PropertyToID("_FlatB"), FlatCId = Shader.PropertyToID("_FlatC"),
        ReachId = Shader.PropertyToID("_FlatReach"), CloudStrengthId = Shader.PropertyToID("_CloudStrength"), CloudDriftId = Shader.PropertyToID("_CloudDrift"),
        GroundId = Shader.PropertyToID("_Ground"), WaterGroundId = Shader.PropertyToID("_WaterGround"), WaterCornerId = Shader.PropertyToID("_WaterCorner");

    // an obstacle is gone (GridTilemaps.BreakRock): what is mirrored of them is made again
    private static bool obstaclesChanged;
    public static void ObstaclesChanged() => obstaclesChanged = true;

    // a reflection: a body's sprite upside down, and what the body holds. another body takes it over when its own needs none
    private class Mirror
    {
        public Transform root;
        public Material material, tint;
        public SpriteRenderer body, held;
    }

    // a plant or an insect, from when it is there until its object is gone: one that dies leaves the game's lists before it fades
    private class Body
    {
        public Entity entity;
        public Insect insect;              // null for a plant
        public float rest;                 // how high an insect's Visual is on the ground
        public Sprite stands;              // the sprite its feet are measured on, the one it came with
        public SpriteRenderer measured;    // the renderer a plant's feet were measured on
        public float foot;                 // how far over its root they are
        public Mirror mirror;
    }

    private WaterReflectionStyle style;
    private WaterReflectionStyle.FlatWater look;
    private Biome biome;
    private bool built, isOn;
    private float waited, sun;
    private Vector2 drift;

    private TilemapRenderer water;
    private Material waterOwn, surface, starMaterial, clearMaterial;
    private Transform all;
    private int layer, order;
    private Texture2D dots;
    private Sprite dot, arms;

    // which cells have water, from the bottom left one's corner, and how high it lies: its ground (GroundAt) + 1, or 0 for none. the
    // reflections' shader reads the same from a texture with a pixel a cell
    private byte[] wet;
    private int wide, high;
    private Vector2 corner;
    private Texture2D grounds;

    private readonly HashSet<Entity> known = new HashSet<Entity>();
    private readonly List<Body> bodies = new List<Body>();
    private readonly Stack<Mirror> spare = new Stack<Mirror>();
    private readonly List<Material> mirrorMaterials = new List<Material>();
    private readonly List<WaterStars.Cover> covers = new List<WaterStars.Cover>();
    private WaterObstacles obstacles;
    private WaterStars stars;

    // for what else lies in the water (the Waterlily's ripples; Tommy, 2027-01-01): its layer, and the order of what is mirrored in it. false
    // while the level's water has none
    private static WaterReflections shown;
    public static bool Shown(out int sortingLayer, out int sortingOrder)
    {
        bool there = shown != null && shown.built && shown.isOn;
        sortingLayer = there ? shown.layer : 0;
        sortingOrder = there ? shown.order + 1 : 0;
        return there;
    }

    public static WaterReflections Create(LevelConfig config)
    {
        if (config == null) return null;
        WaterReflectionStyle style = WaterReflectionStyle.Instance;
        if (!style.Ready)
        {
            Debug.LogWarning("[WaterReflections] the water stays plain: Resources/WaterReflectionStyle.asset has no shaders, didn't load, or this graphics card can't draw them. Right click it and Reimport.");
            return null;
        }
        WaterReflections made = new GameObject("WaterReflections").AddComponent<WaterReflections>();
        made.style = style;
        made.biome = config.CurrentBiome;
        shown = made;
        return made;
    }

    // stars in night levels, clouds in day and desert ones, no sky in the cave, underwater or in the snow (a proposal of the prompt)
    private bool Night => biome == Biome.Nighttime || biome == Biome.DesertNight;
    private bool HasSky => Night || biome == Biome.Daytime || biome == Biome.Desert;

    private void LateUpdate()
    {
        // real time, as the cloud shadows and the weather have it: the sky goes on while the game is paused, no faster at a higher speed
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (!built)
        {
            // the level's maps are known once its grid manager has made its tiles
            Tilemap map = GridTilemaps.LevelMap("Water");
            waited += dt;
            if (map == null && waited < 2f) return;
            if (map == null || !Build(map)) { Destroy(gameObject); return; }
            built = true;
        }
        if (isOn != style.on) Switch(style.on);
        if (!isOn) return;

        Shader.SetGlobalVector(MainId, look.main.linear);
        Shader.SetGlobalVector(MirrorId, new Vector4(style.strength, style.waterInThem, 0f, 0f));
        Shader.SetGlobalVector(StepsId, style.steps);
        ShowSky(dt);
        if (obstaclesChanged) MirrorObstacles();
        obstacles.Tick();
        MirrorBodies();
        stars?.Tick(dt, 1f - sun, covers);
    }

    // false when the level has no water
    private bool Build(Tilemap map)
    {
        water = map.GetComponent<TilemapRenderer>();
        List<Vector3Int> cells = new List<Vector3Int>();
        foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
            if (map.HasTile(cell)) cells.Add(cell);
        if (cells.Count == 0 || water == null || !map.gameObject.activeInHierarchy) return false;

        Vector2 low = map.GetCellCenterWorld(cells[0]), top = low;
        foreach (Vector3Int cell in cells)
        {
            low = Vector2.Min(low, map.GetCellCenterWorld(cell));
            top = Vector2.Max(top, map.GetCellCenterWorld(cell));
        }
        corner = low - new Vector2(0.5f, 0.5f);
        wide = Mathf.RoundToInt(top.x - low.x) + 1;
        high = Mathf.RoundToInt(top.y - low.y) + 1;
        wet = new byte[wide * high];
        foreach (Vector3Int cell in cells)
        {
            Vector2 middle = map.GetCellCenterWorld(cell), at = middle - corner;
            wet[Mathf.FloorToInt(at.y) * wide + Mathf.FloorToInt(at.x)] = (byte)(GroundAt(middle) + 1);
        }
        grounds = new Texture2D(wide, high, TextureFormat.R8, false, true) { name = "Water Ground", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        grounds.SetPixelData(wet, 0);
        grounds.Apply(false, true);
        Shader.SetGlobalTexture(WaterGroundId, grounds);
        Shader.SetGlobalVector(WaterCornerId, corner);

        layer = water.sortingLayerID;
        order = water.sortingOrder;
        look = biome == Biome.Cave ? style.caveWater : style.water;
        waterOwn = water.sharedMaterial;
        surface = new Material(style.surfaceShader) { name = "Water Surface" };
        SetClouds();

        all = new GameObject("In The Water").transform;
        all.SetParent(transform, false);
        MakeDots();
        // over all of the water, once everything in it is drawn
        clearMaterial = new Material(style.clearShader) { name = "Water Mark Clear" };
        SpriteRenderer clear = NewRenderer(all, "Mark Clear", clearMaterial, order + 3);
        clear.sprite = dot;
        clear.transform.position = (low + top) * 0.5f;
        clear.transform.localScale = new Vector3(wide * PixelsPerUnit, high * PixelsPerUnit, 1f);

        if (Night)
        {
            starMaterial = new Material(style.starShader) { name = "Water Star" };
            stars = new WaterStars(all, style, map, cells, dot, arms, starMaterial, layer, order + 2);
        }
        sun = SunOut ? 1f : 0f;
        obstacles = new WaterObstacles(all, style, OnWater, layer, order + 1);
        MirrorObstacles();
        Switch(style.on);
        return true;
    }

    private void Switch(bool on)
    {
        isOn = on;
        if (water != null) water.sharedMaterial = on ? surface : waterOwn;
        all.gameObject.SetActive(on);
    }

    // a white pixel of the map, and the four round one
    private void MakeDots()
    {
        dots = new Texture2D(5, 3, TextureFormat.RGBA32, false) { name = "Water Dots", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32 on = new Color32(255, 255, 255, 255), off = new Color32(255, 255, 255, 0);
        dots.SetPixels32(new[]
        {
            off, on, off, off, off,
            on, off, on, off, on,
            off, on, off, off, off
        });
        dots.Apply(false, true);
        dot = Sprite.Create(dots, new Rect(4f, 1f, 1f, 1f), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
        arms = Sprite.Create(dots, new Rect(0f, 0f, 3f, 3f), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    private SpriteRenderer NewRenderer(Transform parent, string name, Material material, int at)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer made = go.AddComponent<SpriteRenderer>();
        made.sharedMaterial = material;
        made.sortingLayerID = layer;
        made.sortingOrder = at;
        return made;
    }

    // how high the ground is at a point: low ground, high ground, or a decoration tier on it, by the numbers of the line of sight
    // (LightMask.LevelOf)
    public static int GroundAt(Vector2 at)
    {
        Tile tile = Tile.At(at);
        return LightMask.LevelOf(at, tile != null && tile.isHighground);
    }

    // whether a box of the world lies over a tile with water; with a ground, over one whose water lies that high
    private bool OnWater(Rect box, int ground = -1)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(box.xMin - corner.x)), x1 = Mathf.Min(wide, Mathf.CeilToInt(box.xMax - corner.x));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(box.yMin - corner.y)), y1 = Mathf.Min(high, Mathf.CeilToInt(box.yMax - corner.y));
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                if (ground < 0 ? wet[y * wide + x] > 0 : wet[y * wide + x] == ground + 1) return true;
        return false;
    }

    // ---------- the sky ----------

    // in a night level the sun can come out (Sunny weather): then the water has clouds in it for as long, as the ground has their
    // shadows (Claude's pick). rain or a sandstorm doesn't take the sky away: whole levels have them
    private bool SunOut => !Night || DarknessManager.instance != null && DarknessManager.instance.SunlightActive;

    // the cloud shadows' own shapes, at their own pixels and about as many of them (CloudShadowStyle). the sky is cut into squares a
    // quarter wider than a cloud, and each of them holds one or none
    private void SetClouds()
    {
        CloudShadowStyle.CloudSize[] sizes = CloudShadowStyle.Instance.sizes;
        CloudShadows.TryGetView(true, out Rect view);
        Vector4 chance = Vector4.zero;
        for (int i = 0; i < 3 && HasSky && sizes != null && i < sizes.Length; i++)
        {
            if (sizes[i] == null || sizes[i].sheet == null) continue;
            string which = "ABC".Substring(i, 1);
            float square = Mathf.Round(sizes[i].cellPixels * 1.25f), tiles = square / PixelsPerUnit;
            chance[i] = Mathf.Min(1f, sizes[i].count * tiles * tiles / Mathf.Max(1f, view.width * view.height));
            surface.SetTexture("_CloudSheet" + which, sizes[i].sheet);
            surface.SetVector("_CloudCut" + which, new Vector4(sizes[i].cellPixels, square, sizes[i].columns, sizes[i].rows));
        }
        surface.SetVector("_CloudChance", chance);
    }

    private void ShowSky(float dt)
    {
        CloudShadowStyle clouds = CloudShadowStyle.Instance;
        sun = Mathf.MoveTowards(sun, SunOut ? 1f : 0f, dt / Mathf.Max(0.01f, clouds.fadeSeconds));
        float angle = clouds.angle * Mathf.Deg2Rad;
        drift += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (clouds.speed * PixelsPerUnit * dt);
        surface.SetVector(FlatAId, look.main);
        surface.SetVector(FlatBId, look.second);
        surface.SetVector(FlatCId, look.third);
        surface.SetFloat(ReachId, look.reach / 255f);
        surface.SetFloat(CloudStrengthId, HasSky ? style.clouds * sun : 0f);
        surface.SetVector(CloudDriftId, new Vector4(Mathf.Floor(drift.x), Mathf.Floor(drift.y), 0f, 0f));
    }

    // ---------- the obstacles ----------

    private void MirrorObstacles()
    {
        obstaclesChanged = false;
        obstacles.Build();
        stars?.Block(obstacles.Covers);
    }

    // ---------- the plants and insects ----------

    private void MirrorBodies()
    {
        foreach (Plant plant in Plant.allPlants) Meet(plant, null);
        foreach (Insect insect in Insect.allInsects) Meet(insect, insect);
        foreach (Insect insect in Insect.friendlyInsects) Meet(insect, insect);
        covers.Clear();
        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            Body body = bodies[i];
            if (body.entity != null) { Reflect(body); continue; }
            PutAway(body);
            known.Remove(body.entity);
            bodies.RemoveAt(i);
        }
    }

    private void Meet(Entity entity, Insect insect)
    {
        // an insect has its Visual from its Start on. the Acorn Knight's Buckler is a thing, neither plant nor insect (Claude's pick)
        if (entity == null || known.Contains(entity) || insect != null && (insect.visual == null || insect is AcornKnightShield)) return;
        known.Add(entity);
        // 0.4 is the ground for an insect's Visual, and one whose prefab has it lower stays there (Insect.isOnGround)
        float rest = insect != null ? Mathf.Min(insect.visual.localPosition.y, 0.4f) : 0f;
        SpriteRenderer drawn = insect != null ? insect.MainRenderer : null;
        bodies.Add(new Body { entity = entity, insect = insect, rest = rest, stands = drawn != null ? drawn.sprite : null });
    }

    private static bool Seen(SpriteRenderer drawn) => drawn != null && drawn.enabled && !BodySpot.IsOff(drawn) && drawn.sprite != null
        && drawn.color.a > 0.004f && drawn.gameObject.activeInHierarchy;

    private void Reflect(Body body)
    {
        // most have no water near them, and none of the rest is asked of those
        Vector2 root = body.entity.transform.position;
        SpriteRenderer drawn = OnWater(Rect.MinMaxRect(root.x - 2f, root.y - 4f, root.x + 2f, root.y + 2f)) ? body.entity.MainRenderer : null;
        if (!Seen(drawn)) { PutAway(body); return; }

        float line = root.y + Foot(body, drawn);
        // a plant the Iris pushes aside is measured where nothing moves it. one with a line of its own has it on its shadow, moved along
        if (body.entity is Plant pushed && pushed.GroundLine == null) line += pushed.Aside.y;
        int ground = GroundAt(root);
        Bounds box = drawn.bounds;
        if (OnWater(Rect.MinMaxRect(box.min.x, 2f * line - box.max.y, box.max.x, 2f * line - box.min.y), ground)) Place(body, drawn, line, ground);
        else PutAway(body);
        if (stars == null || sun >= 1f) return;
        Cover(drawn, line, ground);
        if (Seen(body.entity.HeldRenderer)) Cover(body.entity.HeldRenderer, line, ground);
    }

    private void Cover(SpriteRenderer drawn, float line, int ground)
    {
        if (WaterStars.Cover.Of(drawn, line, ground, style.starDistance / PixelsPerUnit, out WaterStars.Cover cover)
            && (OnWater(cover.box) || OnWater(cover.below, ground))) covers.Add(cover);
    }

    // how far over its root the line lies that its reflection turns over: its own word for it (GroundLine), or where the lowest pixel
    // drawn of it is as it stands on the ground. an insect in the air, a flyer and a plant lifted by its pot keep theirs on the
    // ground under them, so the higher they are the further down they show. it is measured on one sprite and not on each it shows,
    // or a leg lifted as it walks would move the whole reflection
    private float Foot(Body body, SpriteRenderer drawn)
    {
        float? own = body.entity.GroundLine;
        if (own.HasValue) return own.Value;
        if (body.insect != null)
            return body.rest * Mathf.Abs(body.insect.transform.lossyScale.y) + PixelMask.DrawnBox(body.stands).yMin * Mathf.Abs(drawn.transform.lossyScale.y);
        if (body.measured == drawn) return body.foot;

        // a plant is measured on its prefab, where nothing it does moves it
        Transform root = body.entity.transform, at = drawn.transform;
        SpriteRenderer rest = drawn;
        GameObject prefab = ((Plant)body.entity).selfPrefab;
        Transform same = prefab == null ? null : at == root ? prefab.transform : prefab.transform.Find(at.name);
        if (same != null && same.TryGetComponent(out SpriteRenderer stands) && stands.sprite != null)
        {
            root = prefab.transform;
            at = same;
            rest = stands;
        }
        body.measured = drawn;
        body.foot = at.position.y - root.position.y + PixelMask.DrawnBox(rest.sprite).yMin * Mathf.Abs(at.lossyScale.y) + style.plantRise / PixelsPerUnit;
        return body.foot;
    }

    private void Place(Body body, SpriteRenderer drawn, float line, int ground)
    {
        Mirror mirror = body.mirror ??= spare.Count > 0 ? spare.Pop() : NewMirror();
        if (!mirror.root.gameObject.activeSelf) mirror.root.gameObject.SetActive(true);
        // reflections are sorted by the line they hang from, like the bodies that stand on it
        mirror.root.position = new Vector3(drawn.transform.position.x, line, 0f);
        mirror.material.SetFloat(LineId, line);
        mirror.material.SetFloat(FadeId, style.fadePixels);
        mirror.material.SetFloat(GroundId, ground + 1);
        Material tint = body.entity.SpriteTint;
        if (tint != mirror.tint)
        {
            mirror.tint = tint;
            mirror.material.SetFloat(TintAmountId, tint != null ? tint.GetFloat(TintAmountId) : 0f);
            if (tint != null) mirror.material.SetColor(TintColorId, tint.GetColor(TintColorId));
            if (tint != null) mirror.material.SetFloat(TintLiftId, tint.GetFloat(TintLiftId));
        }

        UpsideDown(drawn, mirror.body, line);
        SpriteRenderer held = body.entity.HeldRenderer;
        bool holds = Seen(held);
        if (holds && mirror.held == null) mirror.held = NewRenderer(mirror.root, "Held", mirror.material, 0);
        if (mirror.held == null) return;
        mirror.held.enabled = holds;
        if (!holds) return;
        UpsideDown(held, mirror.held, line);
        mirror.held.sortingOrder = held.sortingOrder - drawn.sortingOrder;
    }

    private static void UpsideDown(SpriteRenderer drawn, SpriteRenderer mirror, float line)
    {
        Transform from = drawn.transform;
        Vector3 at = from.position, size = from.lossyScale;
        mirror.transform.SetPositionAndRotation(new Vector3(at.x, 2f * line - at.y, 0f), Quaternion.Inverse(from.rotation));
        mirror.transform.localScale = new Vector3(size.x, -size.y, 1f);
        if (mirror.sprite != drawn.sprite) mirror.sprite = drawn.sprite;
        mirror.flipX = drawn.flipX;
        mirror.flipY = drawn.flipY;
        mirror.color = drawn.color;
    }

    private Mirror NewMirror()
    {
        Transform root = new GameObject("Reflection").transform;
        root.SetParent(all, false);
        SortingGroup group = root.gameObject.AddComponent<SortingGroup>();
        group.sortingLayerID = layer;
        group.sortingOrder = order + 1;
        Material material = new Material(style.reflectionShader) { name = "Water Reflection" };
        mirrorMaterials.Add(material);
        return new Mirror { root = root, material = material, body = NewRenderer(root, "Body", material, 0) };
    }

    private void PutAway(Body body)
    {
        if (body.mirror == null) return;
        if (body.mirror.root != null) body.mirror.root.gameObject.SetActive(false);
        spare.Push(body.mirror);
        body.mirror = null;
    }

    private void OnDestroy()
    {
        if (water != null && waterOwn != null) water.sharedMaterial = waterOwn;
        obstacles?.Clear();
        foreach (Material material in mirrorMaterials) Destroy(material);
        foreach (Object made in new Object[] { surface, starMaterial, clearMaterial, dot, arms, dots, grounds })
            if (made != null) Destroy(made);
    }
}
