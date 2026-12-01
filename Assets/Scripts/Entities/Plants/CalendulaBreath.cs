using System.Collections.Generic;
using UnityEngine;

// the Calendula's blown fire (Tommy, 2026-12-01: "golden fire", "trailing particles too, as if she's really breathing fire,
// rather than exploding the fire"). for as long as she blows (the clip's blowing frames) flames leave her hand in a
// stream; each flies out along her cone, fast out of her hand and slowing as it goes (Reach, the curve her damage sweep
// follows too) to the end of her range in FlameTime, grows then shrinks, goes through her lantern flame's golds from its
// white gold core to amber, and sheds embers that hang where they fell, drift up a little and fade. art pixel squares like
// her charge sparks (the look and the numbers, CalendulaData's breath fields, are Claude's, proposal). one per blow, on
// its own object, so a blow finishes even if she dies mid breath (she only stops breathing out)
public class CalendulaBreath : MonoBehaviour
{
    // how far along the cone a flame is at t, 0 to 1 of its life: fast out of her hand, slowing towards the end, as blown
    // air does
    public static float Reach(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    // her lantern flame's colours, read off her art (Tommy's golden fire): a flame goes through them as it ages
    private static readonly Color[] FlameSteps =
    {
        new Color32(0xFF, 0xF8, 0xD2, 0xFF), new Color32(0xFF, 0xE9, 0x8A, 0xFF), new Color32(0xFF, 0xD5, 0x4F, 0xFF),
        new Color32(0xF5, 0xBD, 0x3C, 0xFF), new Color32(0xEE, 0xAA, 0x30, 0xFF),
    };
    private static readonly float[] FlameStepEnds = { 0.12f, 0.3f, 0.55f, 0.8f, 1f };
    // the golds her embers, her charge sparks and her wisps' embers come in
    public static readonly Color[] EmberColours =
    {
        new Color32(0xFF, 0xD5, 0x4F, 0xFF), new Color32(0xF5, 0xBD, 0x3C, 0xFF), new Color32(0xFA, 0xB3, 0x1A, 0xFF), new Color32(0xEE, 0xAA, 0x30, 0xFF),
    };

    // drawn this far over her body, over the plants and insects it passes
    private const int OrderAboveHer = 5;

    private struct Flame
    {
        public SpriteRenderer sprite;
        public Vector2 dir;
        public float reach, age, life, peak, wobble, phase, emberDebt;
    }

    private struct Ember
    {
        public SpriteRenderer sprite;
        public Vector3 drift;
        public float age, life, pixels;
    }

    // shared by every breath: the squares go back here when they're done
    private static readonly Stack<SpriteRenderer> Pool = new Stack<SpriteRenderer>();

    private Calendula owner;
    private Vector3 origin;
    private Vector2 aim;
    private float cone, range, flameTime, breathTime;
    private float flamesPerSecond, flamePixels, embersPerSecond, emberTime;
    private int layer, order;
    private float age, flameDebt = 1f;
    private readonly List<Flame> flames = new List<Flame>();
    private readonly List<Ember> embers = new List<Ember>();

    public static void Blow(Calendula owner, Vector3 origin, Vector2 aim, float cone, float range, float flameTime, float breathTime,
        CalendulaData numbers, SpriteRenderer body)
    {
        GameObject go = new GameObject("Calendula Breath");
        go.transform.position = origin;
        CalendulaBreath breath = go.AddComponent<CalendulaBreath>();
        breath.owner = owner;
        breath.origin = origin;
        breath.aim = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.left;
        breath.cone = Mathf.Max(1f, cone);
        breath.range = Mathf.Max(0.1f, range);
        breath.flameTime = Mathf.Max(0.05f, flameTime);
        breath.breathTime = Mathf.Max(0.02f, breathTime);
        breath.flamesPerSecond = Mathf.Max(1f, numbers?.breathFlamesPerSecond ?? 160f);
        breath.flamePixels = Mathf.Max(1f, numbers?.breathFlamePixels ?? 4f);
        breath.embersPerSecond = Mathf.Max(0f, numbers?.breathEmbersPerSecond ?? 14f);
        breath.emberTime = Mathf.Max(0.05f, numbers?.breathEmberTime ?? 0.4f);
        breath.layer = body != null ? body.sortingLayerID : 0;
        breath.order = (body != null ? body.sortingOrder : 0) + OrderAboveHer;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        bool breathing = age <= breathTime && owner != null && owner.IsAlive;
        if (breathing)
        {
            flameDebt += flamesPerSecond * dt;
            while (flameDebt >= 1f)
            {
                flameDebt -= 1f;
                EmitFlame();
            }
        }
        UpdateFlames(dt);
        UpdateEmbers(dt);
        if (!breathing && flames.Count == 0 && embers.Count == 0) Destroy(gameObject);
    }

    private SpriteRenderer Take(int sortingOrder)
    {
        SpriteRenderer sr = null;
        while (sr == null && Pool.Count > 0) sr = Pool.Pop();
        if (sr == null)
        {
            GameObject go = new GameObject("Breath Flame");
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Calendula.PixelSprite();
        }
        sr.gameObject.SetActive(true);
        sr.sortingLayerID = layer;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    private static void Give(SpriteRenderer sr)
    {
        if (sr == null) return;
        sr.gameObject.SetActive(false);
        Pool.Push(sr);
    }

    private void EmitFlame()
    {
        // anywhere in the cone, more of them down its middle
        float spread = (Random.value + Random.value - 1f) * cone * 0.5f;
        float angle = (Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg + spread) * Mathf.Deg2Rad;
        SpriteRenderer sr = Take(order);
        sr.transform.position = origin;
        sr.transform.localScale = Vector3.one;
        sr.color = FlameSteps[0];
        flames.Add(new Flame
        {
            sprite = sr,
            dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
            reach = range * Random.Range(0.85f, 1f),
            age = 0f,
            life = flameTime * Random.Range(0.9f, 1f),
            peak = flamePixels + Random.Range(-1, 2),
            wobble = Random.Range(0.5f, 1.5f) / 64f,
            phase = Random.Range(0f, Mathf.PI * 2f),
            emberDebt = Random.value,
        });
    }

    private static Color FlameColour(float t)
    {
        for (int i = 0; i < FlameStepEnds.Length; i++)
            if (t < FlameStepEnds[i]) return FlameSteps[i];
        return FlameSteps[FlameSteps.Length - 1];
    }

    private void UpdateFlames(float dt)
    {
        for (int i = flames.Count - 1; i >= 0; i--)
        {
            Flame flame = flames[i];
            flame.age += dt;
            if (flame.age >= flame.life || flame.sprite == null)
            {
                Give(flame.sprite);
                flames.RemoveAt(i);
                continue;
            }
            float t = flame.age / flame.life;
            // a flicker across its way, growing as it goes
            Vector2 side = new Vector2(-flame.dir.y, flame.dir.x);
            Vector3 at = origin + (Vector3)(flame.dir * (flame.reach * Reach(t)) + side * (Mathf.Sin(flame.phase + flame.age * 18f) * flame.wobble * t));
            flame.sprite.transform.position = at;
            // already a few pixels out of her hand (so it shows from the start), biggest a third of the way, small again at the end
            float size = t < 0.35f ? Mathf.Lerp(2.5f, flame.peak, t / 0.35f) : Mathf.Lerp(flame.peak, 1f, (t - 0.35f) / 0.65f);
            flame.sprite.transform.localScale = Vector3.one * Mathf.Max(1f, Mathf.Round(size));
            Color c = FlameColour(t);
            c.a = t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f;
            flame.sprite.color = c;

            flame.emberDebt += embersPerSecond * dt;
            while (flame.emberDebt >= 1f)
            {
                flame.emberDebt -= 1f;
                EmitEmber(at, flame.dir);
            }
            flames[i] = flame;
        }
    }

    private void EmitEmber(Vector3 at, Vector2 dir)
    {
        SpriteRenderer sr = Take(order - 1);
        float pixels = Random.value < 0.3f ? 1f : 2f;
        sr.transform.localScale = Vector3.one * pixels;
        sr.color = EmberColours[Random.Range(0, EmberColours.Length)];
        sr.transform.position = at + (Vector3)(Random.insideUnitCircle * (1.5f / 64f));
        embers.Add(new Ember
        {
            sprite = sr,
            drift = (Vector3)(dir * Random.Range(0.05f, 0.2f)) + Vector3.up * Random.Range(0.1f, 0.3f),
            age = 0f,
            life = emberTime * Random.Range(0.75f, 1.25f),
            pixels = pixels,
        });
    }

    // whole until 40% of its life, then it shrinks and fades out
    private void UpdateEmbers(float dt)
    {
        for (int i = embers.Count - 1; i >= 0; i--)
        {
            Ember ember = embers[i];
            ember.age += dt;
            if (ember.age >= ember.life || ember.sprite == null)
            {
                Give(ember.sprite);
                embers.RemoveAt(i);
                continue;
            }
            float late = Mathf.Clamp01((ember.age / ember.life - 0.4f) / 0.6f);
            ember.sprite.transform.position += ember.drift * dt;
            ember.sprite.transform.localScale = Vector3.one * Mathf.Max(1f, Mathf.Round(ember.pixels * Mathf.Lerp(1f, 0.5f, late)));
            Color c = ember.sprite.color;
            c.a = 1f - late;
            ember.sprite.color = c;
            embers[i] = ember;
        }
    }

    private void OnDestroy()
    {
        foreach (Flame flame in flames) Give(flame.sprite);
        foreach (Ember ember in embers) Give(ember.sprite);
        flames.Clear();
        embers.Clear();
    }
}
