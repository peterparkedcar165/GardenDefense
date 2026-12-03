using System.Collections.Generic;
using UnityEngine;

// cloud shadows over levels with sun (Tommy, 2026-11-26), made with the same particle system as the rain,
// snow and sandstorm (Tommy: same system, same logic, other numbers): one copy of the sandstorm's prefab
// per size of shadow (CloudShadowStyle.sizes: his 256, 512 and 1024 px shapes, each size packed in its own
// sheet), its numbers changed here. every shadow is one random cell of its sheet, pitch black, drawn at
// exactly its own pixels (64 a tile, like the map: a 512 px cloud covers 512 game pixels; Tommy, no
// mixels), see through at the style's opacity. they drift up and to the right at the style's angle over
// the whole camera view, on real time like the weather (on while paused, no faster at a higher game
// speed), drawn above everything in the world and under the mulch drops, indicators and ui. they cover the
// camera's fully zoomed out view (CameraFit.ZoomedOutView), set once: zooming or panning never moves or
// re-scatters them. a shadow is born just outside the view's upwind edges (its left and bottom, half a
// shadow out) and lives until it's half a shadow past its right or top edge, so none appears or goes in
// sight and none drifts by off screen (Tommy, 2026-12-02: they were born along a line upwind of the view,
// far wider than it, so most never crossed the screen). the view starts full.
// where two overlap the pixel is darkened once (Custom/CloudShadow, a stencil mark per pixel; Tommy). they
// show on day, desert and snow levels, and on night and desert night levels only while Sunny weather has
// the sun out; never in the cave or underwater (the interiors). they fade out while it rains, snows or a
// sandstorm blows. made by ProceduralLevel when the level starts, built once the camera has centred
public class CloudShadows : MonoBehaviour
{
    // game pixels a tile, the map's
    private const float PixelsPerUnit = 64f;

    // one size's particle system and what it was last set up with
    private class Layer
    {
        public CloudShadowStyle.CloudSize size;
        public ParticleSystem particles;
        public ParticleSystemRenderer renderer;
        public Material material;
        public float speed = -1f, angle = -1f, count = -1f;
        public int cellPixels = -1;
        // where its shadows live: the view grown by half a shadow on every side (the drawn squares are never
        // turned), so one in the edge of it is out of sight
        public Rect area;
        public Vector2 dir;
        // shadows born a real second, and the part of one still owed
        public float rate, owed;
    }

    private CloudShadowStyle style;
    private Biome biome;
    private readonly List<Layer> layers = new List<Layer>();
    private float shown;

    public static CloudShadows Create(LevelConfig config)
    {
        if (config == null) return null;
        Biome biome = config.CurrentBiome;
        // the interiors never get them
        if (biome == Biome.Cave || biome == Biome.Underwater) return null;
        CloudShadowStyle style = CloudShadowStyle.Instance;
        if (style.particlePrefab == null || style.sizes == null || style.sizes.Length == 0)
        {
            Debug.LogWarning("[CloudShadows] Resources/CloudShadowStyle.asset has no particle prefab or sizes (or didn't load). Right click it and Reimport.");
            return null;
        }
        GameObject go = new GameObject("CloudShadows");
        CloudShadows clouds = go.AddComponent<CloudShadows>();
        clouds.style = style;
        clouds.biome = biome;
        // built once the level's camera has centred (its zoomed out view is known), see Update
        return clouds;
    }

    // the area they cover, fixed when they're built
    private Rect view;
    private bool built;
    private float waited;

    // the camera's fully zoomed out view, or (no CameraFit in the scene) what the camera shows now (the sun rays use it too)
    internal static bool TryGetView(bool fallback, out Rect rect)
    {
        rect = CameraFit.ZoomedOutView;
        if (rect.width > 0f) return true;
        if (!fallback) return false;
        Camera cam = Camera.main;
        float h = cam != null && cam.orthographic ? cam.orthographicSize : 8.5f;
        float w = h * (cam != null ? cam.aspect : 16f / 9f);
        Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
        rect = new Rect(c.x - w, c.y - h, 2f * w, 2f * h);
        return true;
    }

    private void Build()
    {
        foreach (CloudShadowStyle.CloudSize size in style.sizes)
        {
            if (size == null || size.sheet == null) continue;
            Layer layer = BuildLayer(size);
            if (layer != null) layers.Add(layer);
        }
        shown = Wanted() ? 1f : 0f;
        ApplyAlpha();
        foreach (Layer layer in layers) layer.particles.Play();
    }

    private Layer BuildLayer(CloudShadowStyle.CloudSize size)
    {
        GameObject made = Instantiate(style.particlePrefab, transform);
        made.name = "CloudShadows " + size.cellPixels;
        ParticleSystem particles = made.GetComponentInChildren<ParticleSystem>();
        if (particles == null)
        {
            Destroy(made);
            return null;
        }
        // only the one system: any others in the prefab go
        foreach (ParticleSystem other in made.GetComponentsInChildren<ParticleSystem>(true))
            if (other != particles) other.gameObject.SetActive(false);
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        // at the world's origin, unturned and unscaled: the shadows are placed in world space (Emit)
        particles.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        particles.transform.localScale = Vector3.one;
        Layer layer = new Layer { size = size, particles = particles, renderer = particles.GetComponent<ParticleSystemRenderer>() };

        // Custom/CloudShadow, so two overlapping shadows darken a pixel once (Tommy); without it, the
        // weather's own material. either given this size's sheet, black
        layer.material = style.shader != null ? new Material(style.shader) : new Material(layer.renderer.sharedMaterial);
        layer.material.name = made.name;
        layer.material.mainTexture = size.sheet;
        layer.renderer.sharedMaterial = layer.material;
        layer.renderer.renderMode = ParticleSystemRenderMode.Billboard;
        layer.renderer.sortingLayerName = style.sortingLayer;
        layer.renderer.sortingOrder = style.sortingOrder;
        // big shadows are allowed (the sandstorm's grains were held to half the screen; a 1024 px cloud is
        // the whole view when zoomed in)
        layer.renderer.maxParticleSize = 10f;
        // half of them mirrored, for more shapes
        layer.renderer.flip = new Vector3(0.5f, 0f, 0f);

        var main = particles.main;
        main.loop = true;
        // born by Emit with their own lives (Configure, Update), the system's own emission off
        main.prewarm = false;
        main.startLifetime = 1000f;
        main.playOnAwake = false;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.startSpeed = 0f;
        main.startRotation = 0f;
        main.gravityModifier = 0f;
        main.startColor = Color.black;
        main.simulationSpeed = 1f;
        // never paused for looking off camera
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        var shape = particles.shape;
        shape.enabled = false;
        var emission = particles.emission;
        emission.enabled = false;

        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        // the sandstorm halves its velocity (speed modifier 0.5): left at that, the shadows moved at half the
        // style's speed and their lives (worked out from it) ran out halfway across the view (Tommy: they
        // vanished mid screen)
        velocity.speedModifier = 1f;
        velocity.orbitalX = velocity.orbitalY = velocity.orbitalZ = 0f;
        velocity.radial = 0f;

        // no fading over a shadow's life: every one is born and dies out of sight (Configure), and a half faded
        // one would leave a lighter patch where it overlaps a whole one
        var colour = particles.colorOverLifetime;
        colour.enabled = false;

        // one random cell of the sheet each, kept for its whole life
        var cells = particles.textureSheetAnimation;
        cells.enabled = true;
        cells.mode = ParticleSystemAnimationMode.Grid;
        cells.numTilesX = size.columns;
        cells.numTilesY = size.rows;
        cells.animation = ParticleSystemAnimationType.WholeSheet;
        cells.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.9999f);
        cells.startFrame = 0f;
        cells.cycleCount = 1;

        // the sandstorm's other movers off
        var noise = particles.noise; noise.enabled = false;
        var force = particles.forceOverLifetime; force.enabled = false;
        var grow = particles.sizeOverLifetime; grow.enabled = false;
        var spin = particles.rotationOverLifetime; spin.enabled = false;
        var limit = particles.limitVelocityOverLifetime; limit.enabled = false;
        var inherit = particles.inheritVelocity; inherit.enabled = false;
        var collision = particles.collision; collision.enabled = false;
        var trails = particles.trails; trails.enabled = false;
        var lights = particles.lights; lights.enabled = false;
        var subs = particles.subEmitters; subs.enabled = false;

        Configure(layer);
        return layer;
    }

    // the numbers that follow the style live (speed, direction, how many, the cell size): only a change to
    // one of them sets a system up again; the camera never does
    private void Configure(Layer layer)
    {
        CloudShadowStyle.CloudSize size = layer.size;
        if (style.speed == layer.speed && style.angle == layer.angle && size.count == layer.count && size.cellPixels == layer.cellPixels) return;
        layer.speed = style.speed;
        layer.angle = style.angle;
        layer.count = size.count;
        layer.cellPixels = size.cellPixels;
        ParticleSystem particles = layer.particles;

        // exactly its own pixels: a cell of n pixels is n / 64 tiles across
        float tiles = size.cellPixels / PixelsPerUnit;
        float a = style.angle * Mathf.Deg2Rad;
        layer.dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        // half a shadow and a pixel more round the view: a shadow whose middle is on the area's edge is out of sight
        float margin = tiles * 0.5f + 1f / PixelsPerUnit;
        Rect area = new Rect(view.xMin - margin, view.yMin - margin, view.width + 2f * margin, view.height + 2f * margin);
        layer.area = area;
        // about count over the view at once: that many a view's worth of ground, all over the area
        float density = size.count / Mathf.Max(0.01f, view.width * view.height);
        // the drift is up and right, so they come in through the area's left and bottom edges, each as much as the
        // drift crosses it
        layer.rate = density * style.speed * (area.height * layer.dir.x + area.width * layer.dir.y);
        layer.owed = 0f;

        var main = particles.main;
        main.startSize = tiles;
        main.maxParticles = Mathf.Max(8, Mathf.CeilToInt(density * area.width * area.height * 1.5f) + 8);
        var velocity = particles.velocityOverLifetime;
        velocity.x = layer.dir.x * style.speed;
        velocity.y = layer.dir.y * style.speed;
        velocity.z = 0f;

        // a fresh start, already full: the area scattered with as many as it holds, each living until it's past the view
        if (!particles.isPlaying) particles.Play();
        particles.Clear();
        float fill = density * area.width * area.height;
        int fillCount = Mathf.FloorToInt(fill) + (Random.value < fill - Mathf.Floor(fill) ? 1 : 0);
        for (int i = 0; i < fillCount; i++)
            Emit(layer, new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax)));
    }

    // a new shadow on the area's left or bottom edge, each picked as often as the drift crosses it
    private void EmitAtEdge(Layer layer)
    {
        Rect r = layer.area;
        float left = r.height * layer.dir.x, bottom = r.width * layer.dir.y;
        Vector2 at = Random.value * (left + bottom) < left
            ? new Vector2(r.xMin, Random.Range(r.yMin, r.yMax))
            : new Vector2(Random.Range(r.xMin, r.xMax), r.yMin);
        Emit(layer, at);
    }

    // one shadow at a point of the area, living until its middle leaves the area's right or top edge
    private void Emit(Layer layer, Vector2 at)
    {
        Rect r = layer.area;
        float way = float.MaxValue;
        if (layer.dir.x > 0.0001f) way = Mathf.Min(way, (r.xMax - at.x) / layer.dir.x);
        if (layer.dir.y > 0.0001f) way = Mathf.Min(way, (r.yMax - at.y) / layer.dir.y);
        float life = way / Mathf.Max(0.01f, style.speed);
        if (life <= 0f || float.IsInfinity(life)) return;
        var shadow = new ParticleSystem.EmitParams
        {
            position = new Vector3(at.x, at.y, 0f),
            startLifetime = life,
            applyShapeToPosition = false,
        };
        layer.particles.Emit(shadow, 1);
    }

    // the sun is out and the sky isn't overcast
    private bool Wanted()
    {
        bool sun = biome == Biome.Nighttime || biome == Biome.DesertNight
            ? DarknessManager.instance != null && DarknessManager.instance.SunlightActive
            : true;
        WeatherManager weather = WeatherManager.instance;
        bool overcast = weather != null && (weather.HasWeather(WeatherType.Rain) || weather.HasWeather(WeatherType.Snow)
            || weather.HasWeather(WeatherType.Sandstorm) || weather.HasWeather(WeatherType.Underwater));
        return sun && !overcast;
    }

    private void Update()
    {
        // real time, like the weather's particles
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (!built)
        {
            // the camera centres in its own Start; without a CameraFit, half a second on, what it shows
            waited += dt;
            if (!TryGetView(waited > 0.5f, out view)) return;
            built = true;
            Build();
            if (layers.Count == 0) { Destroy(gameObject); return; }
        }
        foreach (Layer layer in layers)
        {
            Configure(layer);
            layer.owed += layer.rate * dt;
            while (layer.owed >= 1f)
            {
                layer.owed -= 1f;
                EmitAtEdge(layer);
            }
        }
        float target = Wanted() ? 1f : 0f;
        if (shown != target || appliedOpacity != style.opacity)
        {
            shown = Mathf.MoveTowards(shown, target, dt / style.fadeSeconds);
            ApplyAlpha();
        }
    }

    private float appliedOpacity = -1f;

    // every size's darkness: the materials' colour (the shapes are pitch black)
    private void ApplyAlpha()
    {
        appliedOpacity = style.opacity;
        Color c = new Color(0f, 0f, 0f, style.opacity * shown);
        foreach (Layer layer in layers)
        {
            if (layer.material.HasProperty("_Color")) layer.material.SetColor("_Color", c);
            if (layer.material.HasProperty("_BaseColor")) layer.material.SetColor("_BaseColor", c);
            layer.renderer.enabled = shown > 0f;
        }
    }

    private void OnDestroy()
    {
        foreach (Layer layer in layers)
            if (layer.material != null) Destroy(layer.material);
    }
}
