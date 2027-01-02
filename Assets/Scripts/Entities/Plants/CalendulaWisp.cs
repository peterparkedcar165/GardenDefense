using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// one of the Calendula's golden wisps (Tommy, 2026-12-01, GD - Calendula Rework Prompt). her own one circles her for as long as
// she lives; the one she sends with Floral Glow flies to a plant, circles it while it guards it and fades when the guard
// ends. both shoot her backfire bolts (CalendulaBolt). its look is Tommy's winged petal wisp flapping (calendula_wisp_flap.png,
// 9 frames of 32 by 32, 2026-12-23), one art pixel to one game pixel; the bolts keep the old placeholder, Gloriosa's fiery
// wisp recoloured golden (goldenWisp.png). it sheds golden embers as it flies (Tommy, 2026-12-01), more while it flies to a
// plant than while it circles one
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
    // and its embers sit in one sorting group placed where the wisp's spot on the ground would sort, the middle of the plant
    // it circles moved by how near or far its circle is there, so it sorts against every plant by height on the screen like
    // they do, in front of its plant on the near half of the circle and behind it on the far half
    private SortingGroup sorter;
    private float angle;
    private bool travelling;
    private float travelSpeed;
    private System.Action<CalendulaWisp, Plant> onArrive;
    private float fade = -1f;
    // its wing flap, looped at frameTime a frame from a random frame (Claude's pick, so two wisps don't flap together), and
    // the look its bolts wear
    private Sprite[] frames;
    private float frameTime;
    private float frameClock;
    private Sprite boltLook;

    // its embers: art pixel squares in golds that drift up a little, then shrink and fade (the look and the numbers,
    // CalendulaData's wisp ember fields, are Claude's, proposal). they live in the world, so they stay where they were
    // shed; a fading wisp sheds no more and goes once its last ember has
    private struct Ember
    {
        public SpriteRenderer sprite;
        // where it is in the world (it sits in the wisp's sorting group, which moves with the wisp)
        public Vector3 at;
        public Vector3 drift;
        public float age, life, pixels;
    }
    private readonly List<Ember> embers = new List<Ember>();
    private readonly Stack<SpriteRenderer> emberPool = new Stack<SpriteRenderer>();
    private float emberDebt;
    // her lantern flame's golds, read off her art (Tommy, 2026-12-01: golden fire)
    private static readonly Color[] EmberColours =
    {
        new Color32(0xFF, 0xD5, 0x4F, 0xFF), new Color32(0xF5, 0xBD, 0x3C, 0xFF), new Color32(0xFA, 0xB3, 0x1A, 0xFF), new Color32(0xEE, 0xAA, 0x30, 0xFF),
    };
    // world units: how far from its middle an ember starts, and how fast it drifts up
    private const float EmberSpread = 0.06f;
    private const float EmberRise = 0.25f;

    public Plant Anchor => anchor;
    public bool Travelling => travelling;
    public float Angle => angle;
    // seconds since its last normal attack (Petals' max level), kept up by its Calendula
    [System.NonSerialized] public float attackTimer;

    // where on its circle it is, in radians (a second wisp circles opposite the first)
    public void SetAngle(float radians) => angle = radians;

    // flap: its frames (none, and it wears the bolt look still); boltLook: what its bolts look like
    public static CalendulaWisp Create(Calendula owner, Sprite[] flap, float flapFrameTime, Sprite boltLook, Vector3 at)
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
        wisp.boltLook = boltLook;
        if (flaps)
        {
            wisp.frames = flap;
            wisp.frameTime = flapFrameTime;
            wisp.frameClock = Random.Range(0, flap.Length) * Mathf.Max(0f, flapFrameTime);
            wisp.sprite.sprite = flap[0];
            wisp.Animate(0f);
        }
        else wisp.sprite.sprite = boltLook;
        // over its own embers inside its group
        wisp.sprite.sortingOrder = 1;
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
    // so the near half sorts in front of the plant and the far half behind it; its look and embers drawn where they are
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
    }

    private void Update()
    {
        UpdateEmbers();
        Animate(Time.deltaTime);
        if (fade >= 0f)
        {
            fade += Time.deltaTime;
            float a = Mathf.Clamp01(1f - fade / FadeTime);
            sprite.color = new Color(1f, 1f, 1f, a);
            Sort(anchor);
            if (fade >= FadeTime && embers.Count == 0) Destroy(gameObject);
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
        ShedEmbers();
    }

    private CalendulaData Numbers => owner != null ? owner.data as CalendulaData : null;

    private void ShedEmbers()
    {
        CalendulaData d = Numbers;
        float rate = travelling ? (d?.wispEmbersFlyingPerSecond ?? 30f) : (d?.wispEmbersPerSecond ?? 10f);
        emberDebt += Mathf.Max(0f, rate) * Time.deltaTime;
        while (emberDebt >= 1f)
        {
            emberDebt -= 1f;
            EmitEmber(d);
        }
    }

    private void EmitEmber(CalendulaData d)
    {
        SpriteRenderer sr = emberPool.Count > 0 ? emberPool.Pop() : null;
        if (sr == null)
        {
            GameObject go = new GameObject("Wisp Ember");
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Calendula.PixelSprite();
            // in the wisp's sorting group, just behind the wisp
            if (sorter != null) go.transform.SetParent(sorter.transform, false);
            sr.sortingOrder = 0;
        }
        sr.gameObject.SetActive(true);
        float pixels = Mathf.Max(1f, d?.wispEmberPixels ?? 2f) + (Random.value < 0.35f ? 1f : 0f);
        sr.transform.localScale = Vector3.one * pixels;
        sr.color = EmberColours[Random.Range(0, EmberColours.Length)];
        Vector3 shed = transform.position + (Vector3)(Random.insideUnitCircle * EmberSpread);
        sr.transform.position = shed;
        embers.Add(new Ember
        {
            sprite = sr,
            at = shed,
            drift = new Vector3(Random.Range(-0.08f, 0.08f), EmberRise * Random.Range(0.6f, 1.2f), 0f),
            age = 0f,
            life = Mathf.Max(0.05f, d?.wispEmberTime ?? 0.6f) * Random.Range(0.8f, 1.2f),
            pixels = pixels,
        });
    }

    // whole until halfway, then it shrinks and fades out
    private void UpdateEmbers()
    {
        for (int i = embers.Count - 1; i >= 0; i--)
        {
            Ember ember = embers[i];
            ember.age += Time.deltaTime;
            if (ember.age >= ember.life || ember.sprite == null)
            {
                if (ember.sprite != null)
                {
                    ember.sprite.gameObject.SetActive(false);
                    emberPool.Push(ember.sprite);
                }
                embers.RemoveAt(i);
                continue;
            }
            float t = ember.age / ember.life;
            float late = Mathf.Clamp01((t - 0.5f) / 0.5f);
            ember.at += ember.drift * Time.deltaTime;
            ember.sprite.transform.position = ember.at;
            ember.sprite.transform.localScale = Vector3.one * (ember.pixels * Mathf.Lerp(1f, 0.5f, late));
            Color c = ember.sprite.color;
            c.a = 1f - late;
            ember.sprite.color = c;
            embers[i] = ember;
        }
    }

    private void OnDestroy()
    {
        live.Remove(this);
        if (sorter != null) Destroy(sorter.gameObject);
        foreach (Ember ember in embers)
            if (ember.sprite != null) Destroy(ember.sprite.gameObject);
        embers.Clear();
        while (emberPool.Count > 0)
        {
            SpriteRenderer sr = emberPool.Pop();
            if (sr != null) Destroy(sr.gameObject);
        }
    }
}
