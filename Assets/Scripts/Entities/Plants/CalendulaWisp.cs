using System.Collections.Generic;
using UnityEngine;

// one of the Calendula's golden wisps (Tommy, 2026-12-01, GD - Calendula Rework Prompt). her own one circles her for as long as
// she lives; the one she sends with Floral Glow flies to a plant, circles it while it guards it and fades when the guard
// ends. both shoot her backfire bolts (CalendulaBolt). the look is Gloriosa's fiery wisp recoloured golden
// (goldenWisp.png), a placeholder until art exists. it sheds golden embers as it flies (Tommy, 2026-12-01), more while it
// flies to a plant than while it circles one
public class CalendulaWisp : MonoBehaviour
{
    // world units: how wide it circles, how high over the plant's feet, and how big it is drawn
    private const float OrbitRadius = 0.45f;
    private const float OrbitHeight = 0.75f;
    private const float OrbitSpeed = 2.2f;
    private const float BobAmount = 0.06f;
    private const float WispScale = 0.2f;
    private const float FadeTime = 0.35f;
    private const float ArrivalDistance = 0.1f;

    private Calendula owner;
    private Plant anchor;
    private SpriteRenderer sprite;
    private float angle;
    private bool travelling;
    private float travelSpeed;
    private System.Action<CalendulaWisp, Plant> onArrive;
    private float fade = -1f;

    // its embers: art pixel squares in golds that drift up a little, then shrink and fade (the look and the numbers,
    // CalendulaData's wisp ember fields, are Claude's, proposal). they live in the world, so they stay where they were
    // shed; a fading wisp sheds no more and goes once its last ember has
    private struct Ember
    {
        public SpriteRenderer sprite;
        public Vector3 drift;
        public float age, life, pixels;
    }
    private readonly List<Ember> embers = new List<Ember>();
    private readonly Stack<SpriteRenderer> emberPool = new Stack<SpriteRenderer>();
    private float emberDebt;
    // her lantern flame's golds, as her breath's embers (Tommy, 2026-12-01: golden fire)
    private static Color[] EmberColours => CalendulaBreath.EmberColours;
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

    public static CalendulaWisp Create(Calendula owner, Sprite look, Vector3 at)
    {
        GameObject go = new GameObject("Golden Wisp");
        go.transform.position = at;
        go.transform.localScale = Vector3.one * WispScale;
        CalendulaWisp wisp = go.AddComponent<CalendulaWisp>();
        wisp.owner = owner;
        wisp.sprite = go.AddComponent<SpriteRenderer>();
        wisp.sprite.sprite = look;
        SpriteRenderer body = owner != null ? owner.MainRenderer : null;
        if (body != null)
        {
            wisp.sprite.sortingLayerID = body.sortingLayerID;
            wisp.sprite.sortingOrder = body.sortingOrder + 2;
        }
        wisp.angle = Random.Range(0f, Mathf.PI * 2f);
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
        CalendulaBolt.Create(owner, sprite.sprite, transform.position, insect, damage, speed, sprite.sortingLayerID, sprite.sortingOrder, tags);
    }

    private Vector3 OrbitPoint(Plant plant)
    {
        float bob = Mathf.Sin(angle * 2.3f) * BobAmount;
        return plant.transform.position + new Vector3(Mathf.Cos(angle) * OrbitRadius, OrbitHeight + Mathf.Sin(angle) * OrbitRadius * 0.4f + bob, 0f);
    }

    private void Update()
    {
        UpdateEmbers();
        if (fade >= 0f)
        {
            fade += Time.deltaTime;
            float a = Mathf.Clamp01(1f - fade / FadeTime);
            sprite.color = new Color(1f, 1f, 1f, a);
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
        // drawn in front of the plant on the near half of its circle, behind it on the far half
        SpriteRenderer body = anchor.MainRenderer;
        if (body != null) sprite.sortingOrder = body.sortingOrder + (Mathf.Sin(angle) < 0f ? 2 : -1);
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
        }
        sr.gameObject.SetActive(true);
        // just behind the wisp, wherever it is drawn now
        sr.sortingLayerID = sprite.sortingLayerID;
        sr.sortingOrder = sprite.sortingOrder - 1;
        float pixels = Mathf.Max(1f, d?.wispEmberPixels ?? 2f) + (Random.value < 0.35f ? 1f : 0f);
        sr.transform.localScale = Vector3.one * pixels;
        sr.color = EmberColours[Random.Range(0, EmberColours.Length)];
        sr.transform.position = transform.position + (Vector3)(Random.insideUnitCircle * EmberSpread);
        embers.Add(new Ember
        {
            sprite = sr,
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
            ember.sprite.transform.position += ember.drift * Time.deltaTime;
            ember.sprite.transform.localScale = Vector3.one * (ember.pixels * Mathf.Lerp(1f, 0.5f, late));
            Color c = ember.sprite.color;
            c.a = 1f - late;
            ember.sprite.color = c;
            embers[i] = ember;
        }
    }

    private void OnDestroy()
    {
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
