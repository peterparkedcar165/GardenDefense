using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// one of the Calendula's golden wisps (Tommy, 2026-12-01, GD - Calendula Rework Prompt). her own one circles her for as long as
// she lives; the one she sends with Floral Glow flies to a plant, circles it while it guards it and fades when the guard
// ends. both shoot her backfire bolts (CalendulaBolt). its look is Tommy's winged petal wisp flapping (calendula_wisp_flap.png,
// 9 frames of 32 by 32, 2026-12-23), one art pixel to one game pixel, with a soft golden glow behind it and golden sparkles that it
// sheds, more while it flies to a plant than while it circles one (Tommy, 2027-01-01, GD - Calendula Wisp Light Prompt: "the
// wisp will remain my current one")
public class CalendulaWisp : MonoBehaviour
{
    // every wisp there is, a fading one too, and what draws it: they wear the friends' green line (Tommy, 2026-12-28,
    // FriendFoeOutlines)
    public static readonly List<CalendulaWisp> live = new List<CalendulaWisp>();
    public SpriteRenderer Drawn => sprite;

    // world units: how wide it circles, how high over the plant's feet, and how big it is drawn
    private const float OrbitRadius = 0.45f;
    private const float OrbitHeight = 0.75f;
    private const float OrbitSpeed = 2.2f;
    private const float BobAmount = 0.06f;
    // the old placeholder look's scale (goldenWisp.png, 125 per unit), for a wisp made without the flap frames
    private const float WispScale = 0.2f;
    private const float FadeTime = 0.35f;
    private const float ArrivalDistance = 0.1f;

    private Calendula owner;
    private Plant anchor;
    private SpriteRenderer sprite;
    // how it's drawn among everything else (Tommy, 2026-12-05: drawn behind a plant above it, which made no sense): the wisp
    // and its light sit in one sorting group placed where the wisp's spot on the ground would sort, the middle of the plant
    // it circles moved by how near or far its circle is there, so it sorts against every plant by height on the screen like
    // they do, in front of its plant on the near half of the circle and behind it on the far half
    private SortingGroup sorter;
    private float angle;
    private bool travelling;
    private float travelSpeed;
    private System.Action<CalendulaWisp, Plant> onArrive;
    private float fade = -1f;
    // its wing flap, looped at frameTime a frame from a random frame (Claude's pick, so two wisps don't flap together)
    private Sprite[] frames;
    private float frameTime;
    private float frameClock;

    // its glow, this many game pixels across, its middle so many under the wisp's
    private const int GlowSquare = 30, GlowUnder = 2;
    private static Material glowLook;
    private PixelLight glow;
    private float glowTime;

    // its sparkles, in game pixels: they live in the world, so they stay where they were shed and only rise a little. each grows and
    // shrinks again. a fading wisp sheds no more and goes once its last one has
    private struct Sparkle
    {
        public SpriteRenderer drawn;
        public Vector2 at;
        public float rises, age, life, strength;
    }
    private const float SparklesASecond = 6f, SparklesFlying = 18f;
    private const int SparkleHangs = 3, SparkleOrder = 2;
    private readonly List<Sparkle> sparkles = new List<Sparkle>();
    private readonly Stack<SpriteRenderer> spareSparkles = new Stack<SpriteRenderer>();
    private float sparkleDebt;

    public Plant Anchor => anchor;
    public bool Travelling => travelling;
    public float Angle => angle;
    // seconds since its last normal attack (Petals' max level), kept up by its Calendula
    [System.NonSerialized] public float attackTimer;

    // where on its circle it is, in radians (a second wisp circles opposite the first)
    public void SetAngle(float radians) => angle = radians;

    // flap: its frames. still: what it looks like without them
    public static CalendulaWisp Create(Calendula owner, Sprite[] flap, float flapFrameTime, Sprite still, Vector3 at)
    {
        bool flaps = flap != null && flap.Length > 0 && flap[0] != null;
        GameObject go = new GameObject("Golden Wisp");
        go.transform.position = at;
        CalendulaWisp wisp = go.AddComponent<CalendulaWisp>();
        wisp.owner = owner;
        GameObject sorting = new GameObject("Golden Wisp Sorting");
        sorting.transform.position = at;
        wisp.sorter = sorting.AddComponent<SortingGroup>();
        GameObject drawn = new GameObject("Wisp");
        drawn.transform.SetParent(sorting.transform, false);
        drawn.transform.localScale = Vector3.one * (flaps ? 1f : WispScale);
        wisp.sprite = drawn.AddComponent<SpriteRenderer>();
        if (flaps)
        {
            wisp.frames = flap;
            wisp.frameTime = flapFrameTime;
            wisp.frameClock = Random.Range(0, flap.Length) * Mathf.Max(0f, flapFrameTime);
            wisp.sprite.sprite = flap[0];
            wisp.Animate(0f);
        }
        else wisp.sprite.sprite = still;
        // over its glow inside its group, and under its sparkles
        wisp.sprite.sortingOrder = 1;
        if (glowLook == null) glowLook = Resources.Load<Material>("WispGlow");
        if (glowLook != null) wisp.glow = new PixelLight("Glow", sorting.transform, glowLook, 0, 0);
        wisp.angle = Random.Range(0f, Mathf.PI * 2f);
        wisp.Sort(owner);
        live.Add(wisp);
        return wisp;
    }

    // circles this plant from now on
    public void Orbit(Plant plant)
    {
        anchor = plant;
        travelling = false;
    }

    // flies to this plant, then calls onArrive (which decides whether it stays)
    public void SendTo(Plant plant, float speed, System.Action<CalendulaWisp, Plant> arrived)
    {
        anchor = plant;
        travelling = true;
        travelSpeed = speed;
        onArrive = arrived;
    }

    // fades out and goes
    public void Vanish()
    {
        if (fade >= 0f) return;
        fade = 0f;
        travelling = false;
    }

    public bool Gone => fade >= 0f;

    // a bolt from here at the insect: a backfire bolt, or with CalendulaBolt.AttackTags a normal attack
    public void FireBolt(Insect insect, float damage, float speed, DamageTag[] tags = null)
    {
        if (Gone || owner == null || insect == null) return;
        // on the plants' layer over them, as the wisp was drawn on the near half of its circle
        int layer = sorter != null ? sorter.sortingLayerID : sprite.sortingLayerID;
        int order = sorter != null ? sorter.sortingOrder + 2 : sprite.sortingOrder;
        CalendulaBolt.Create(owner, transform.position, anchor, insect, damage, speed, layer, order, tags);
    }

    private float Bob => Mathf.Sin(angle * 2.3f) * BobAmount;

    // the wing flap's next frame, still flapping while it fades
    private void Animate(float deltaTime)
    {
        if (frames == null || frames.Length < 2 || frameTime <= 0f) return;
        frameClock = Mathf.Repeat(frameClock + deltaTime, frameTime * frames.Length);
        Sprite frame = frames[Mathf.Min(frames.Length - 1, (int)(frameClock / frameTime))];
        if (frame != null) sprite.sprite = frame;
    }

    // it looks the way it heads (Tommy, 2026-12-24): the art faces left, so it flips while it moves right. round its circle it turns
    // at the circle's left and right ends; a step too small to read (the turn itself) keeps the way it faced, and so does a fade
    private void Face(float dx)
    {
        if (Mathf.Abs(dx) < 0.0005f) return;
        sprite.flipX = dx > 0f;
    }

    // round the plant's body, so it rises and falls with a floating plant's bob (Entity.BodyLift; Tommy, 2026-12-25)
    private Vector3 OrbitPoint(Plant plant)
    {
        return plant.transform.position + plant.BodyLift + new Vector3(Mathf.Cos(angle) * OrbitRadius, OrbitHeight + Mathf.Sin(angle) * OrbitRadius * 0.4f + Bob, 0f);
    }

    // its sorting group on the plant's layer and order, where its spot on the ground sorts: the plant's sort point (its sprite's
    // middle, or its own sorting group's place when it has one, under tree tops) moved by the wisp's height off its circle,
    // so the near half sorts in front of the plant and the far half behind it; its look and its light drawn where they are
    private void Sort(Plant plant)
    {
        if (sorter == null) return;
        SpriteRenderer body = plant != null ? plant.MainRenderer : null;
        Vector3 at = transform.position;
        // a floating plant's lift is in both the wisp's height and the plant's sprite middle below, so it comes off once
        float sortY = at.y - OrbitHeight - Bob - (plant != null ? plant.BodyLift.y : 0f);
        if (body != null)
        {
            SortingGroup group = body.GetComponentInParent<SortingGroup>();
            bool grouped = group != null && group.enabled;
            sorter.sortingLayerID = grouped ? group.sortingLayerID : body.sortingLayerID;
            sorter.sortingOrder = grouped ? group.sortingOrder : body.sortingOrder;
            float middle = grouped ? group.transform.position.y : body.bounds.center.y;
            sortY += middle - plant.transform.position.y;
        }
        sorter.transform.position = new Vector3(at.x, sortY, at.z);
        sprite.transform.position = at;
        DrawGlow(at);
    }

    private void Update()
    {
        UpdateSparkles();
        Animate(Time.deltaTime);
        if (fade >= 0f)
        {
            fade += Time.deltaTime;
            float a = Mathf.Clamp01(1f - fade / FadeTime);
            sprite.color = new Color(1f, 1f, 1f, a);
            Sort(anchor);
            if (fade >= FadeTime && sparkles.Count == 0) Destroy(gameObject);
            return;
        }
        // a wisp goes with its Calendula, and with the plant it flies to or guards
        if (owner == null || !owner.IsAlive || anchor == null || !anchor.IsAlive)
        {
            Vanish();
            return;
        }

        angle += OrbitSpeed * Time.deltaTime;
        Vector3 goal = OrbitPoint(anchor);
        float startX = transform.position.x;
        if (travelling)
        {
            transform.position = Vector3.MoveTowards(transform.position, goal, travelSpeed * Time.deltaTime);
            if (Vector3.Distance(transform.position, goal) <= ArrivalDistance)
            {
                travelling = false;
                onArrive?.Invoke(this, anchor);
            }
        }
        else transform.position = goal;
        Face(transform.position.x - startX);
        // drawn in front of the plant on the near half of its circle, behind it on the far half, and against the plants round
        // it by where it is
        Sort(anchor);
        ShedSparkles();
    }

    private void DrawGlow(Vector3 at)
    {
        if (glow == null) return;
        glowTime += Time.deltaTime;
        float there = fade >= 0f ? Mathf.Clamp01(1f - fade / FadeTime) : 1f;
        glow.Draw(new Vector2(Mathf.Round(at.x * GlowArt.PixelsPerTile), Mathf.Round(at.y * GlowArt.PixelsPerTile) - GlowUnder) - Vector2.one * (GlowSquare / 2), Vector2.one * GlowSquare, glowTime, there);
        if (there <= 0f) glow.drawn.enabled = false;
    }

    private void ShedSparkles()
    {
        sparkleDebt += (travelling ? SparklesFlying : SparklesASecond) * Time.deltaTime;
        while (sparkleDebt >= 1f)
        {
            sparkleDebt -= 1f;
            SpriteRenderer drawn = spareSparkles.Count > 0 ? spareSparkles.Pop() : GlowArt.Make("Sparkle", sorter.transform, 0, sorter.gameObject.layer);
            drawn.sortingOrder = SparkleOrder;
            drawn.enabled = false;
            sparkles.Add(new Sparkle
            {
                drawn = drawn,
                at = (Vector2)transform.position * GlowArt.PixelsPerTile + new Vector2(Random.Range(-13f, 13f), Random.Range(-13f, 11f)),
                rises = Random.Range(1f, 7f),
                life = Random.Range(0.4f, 0.9f),
                strength = Random.Range(0.5f, 1f),
            });
        }
    }

    // placed anew every frame, as they sit in the wisp's sorting group, which moves with it
    private void UpdateSparkles()
    {
        for (int i = sparkles.Count - 1; i >= 0; i--)
        {
            Sparkle one = sparkles[i];
            one.age += Time.deltaTime;
            one.at.y += one.rises * Time.deltaTime;
            sparkles[i] = one;
            if (one.age >= one.life)
            {
                one.drawn.enabled = false;
                spareSparkles.Push(one.drawn);
                sparkles.RemoveAt(i);
            }
        }
    }

    // after the group has its place for this frame
    private void LateUpdate()
    {
        if (sparkles.Count == 0) return;
        Sprite[] cells = GlowArt.Sheet("Calendula/WispSparkles");
        foreach (Sparkle one in sparkles)
        {
            float z = one.strength * Mathf.Sin(Mathf.PI * one.age / one.life);
            one.drawn.enabled = z > 0f;
            if (z > 0f) GlowArt.Glide(one.drawn, cells, z <= 0.4f ? 0 : z <= 0.75f ? 1 : 2, one.at, SparkleHangs);
        }
    }

    private void OnDestroy()
    {
        live.Remove(this);
        glow?.Gone();
        if (sorter != null) Destroy(sorter.gameObject);
    }
}
