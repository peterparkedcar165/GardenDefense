using System.Collections.Generic;
using UnityEngine;

// the heals on one body (HealParticleEffect): the crosses and sparkles of every one of them, and the light that washes up its picture.
// the numbers are Tommy's Healing 1 (2027-01-01, GD - Healing Particles Prompt), HealLight.hlsl has the colours and the light. once out a
// cross stays where it is in the world. every one is a quad of the same material, with its colour and light in the quad's own colour
public class HealLight : BodyShow
{
    private const int MostOnOne = 40, Hangs = 4, Sparkles = 4, WashOrder = 2, ShapeOrder = 40;
    private const float WashSeconds = 0.6f, CrossAdded = 0.05f, SparkleAdded = 0.25f, InBack = 0.35f;
    private const float SmallHeal = 10f, BigHeal = 100f, Rises = 28f, Sways = 2f;
    // where they start, from the middle and the feet: game pixels for a plant, shares of its width and height for an insect
    private const float PlantAside = 23f, PlantLow = 4f, PlantHigh = 40f, InsectAside = 0.43f, InsectLow = 0.06f, InsectHigh = 0.63f;

    private struct Shape
    {
        public bool sparkle, behind, big;
        public int row;
        // where it starts, known from when it does (age 0). aside and up: 0 to 1 until then
        public Vector2 at;
        public float age, life, speed, sway, start, beat;
        public Vector2 colour;
    }

    private static readonly Dictionary<Entity, HealLight> byBody = new Dictionary<Entity, HealLight>();
    private static readonly Stack<HealLight> spare = new Stack<HealLight>();
    private static readonly int WashId = Shader.PropertyToID("_Wash");
    private static Sprite[] cells;
    private static Material shapeLook, washLook;

    private readonly List<Shape> _shapes = new List<Shape>();
    private BodySpot _on;
    private float _wash;
    private Vector2 _washColour;

    public static void Forget() => byBody.Clear();

    // colour: its hue and how colourful it is
    public static void Begin(Entity on, float amount, Vector2 colour)
    {
        if (shapeLook == null)
        {
            shapeLook = Resources.Load<Material>("HealShape");
            washLook = Resources.Load<Material>("HealWash");
            cells = GlowArt.Sheet("Heal/HealShapes");
        }
        // held first: the first one of a level forgets the last level's
        BodySpot spot = BodyLights.Hold(on);
        if (!byBody.TryGetValue(on, out HealLight light))
        {
            light = spare.Count > 0 ? spare.Pop() : new HealLight();
            light._on = spot;
            light._wash = WashSeconds;
            light._shapes.Clear();
            byBody[on] = light;
            BodyLights.Add(light);
        }
        else BodyLights.Release(ref spot);
        // small heals that keep coming don't start it again while it runs (the prompt's proposal)
        if (light._wash >= WashSeconds)
        {
            light._wash = 0f;
            light._washColour = colour;
        }
        light.Add(amount, colour);
    }

    private void Add(float amount, Vector2 colour)
    {
        float size = Mathf.InverseLerp(SmallHeal, BigHeal, amount);
        float many = Mathf.Round(12f * (0.45f + 0.7f * size));
        if (amount < SmallHeal) many = Mathf.Round(many * amount / SmallHeal);
        int crosses = Mathf.Max(1, (int)many), sparkles = Mathf.RoundToInt(crosses * 0.7f);
        for (int i = 0; i < crosses + sparkles && _shapes.Count < MostOnOne; i++)
        {
            bool sparkle = i >= crosses;
            _shapes.Add(new Shape
            {
                sparkle = sparkle,
                behind = Random.value < InBack,
                big = Random.value < 0.4f,
                row = sparkle ? 0 : Mathf.Clamp(Mathf.RoundToInt(1.5f + size + Random.Range(-0.6f, 0.6f)), 0, 3),
                at = new Vector2(Random.Range(-1f, 1f), Random.value),
                age = -Random.Range(0f, 0.3f),
                life = Random.Range(0.7f, 1.15f),
                speed = Rises * Random.Range(0.65f, 1.35f),
                sway = Random.Range(2.5f, 4f),
                start = Random.Range(0f, Mathf.PI * 2f),
                beat = Random.Range(0f, Mathf.PI * 2f),
                colour = colour,
            });
        }
    }

    public override bool Step(float seconds)
    {
        _wash += seconds;
        for (int i = _shapes.Count - 1; i >= 0; i--)
        {
            Shape one = _shapes[i];
            bool waited = one.age < 0f;
            one.age += seconds;
            if (one.age >= one.life)
            {
                _shapes[i] = _shapes[_shapes.Count - 1];
                _shapes.RemoveAt(_shapes.Count - 1);
                continue;
            }
            if (waited && one.age >= 0f) one.at = Start(one.at);
            _shapes[i] = one;
        }
        return _shapes.Count > 0 || _wash < WashSeconds;
    }

    private Vector2 Start(Vector2 share)
    {
        Vector2 size = _on.Size;
        float feet = Feet;
        if (_on.on is Insect) return new Vector2(_on.Middle.x + share.x * InsectAside * size.x, feet + Mathf.Lerp(InsectLow, InsectHigh, share.y) * size.y);
        return new Vector2(_on.Middle.x + share.x * PlantAside, feet + Mathf.Lerp(PlantLow, PlantHigh, share.y));
    }

    // the lowest row that is drawn of its body, in the world
    private float Feet => _on.Middle.y - Mathf.Round(_on.Size.y * 0.5f);

    public override void Draw()
    {
        if (shapeLook == null || washLook == null) return;
        if (_wash < WashSeconds)
        {
            PixelLight wash = _on.OverBody(washLook, true, WashOrder, 1, _wash, Mathf.Round(_on.Size.y), out Vector2 corner);
            if (wash != null) wash.look.SetVector(WashId, new Vector4(_washColour.x, _washColour.y, Feet - corner.y, 0f));
        }
        foreach (Shape one in _shapes)
        {
            if (one.age < 0f) continue;
            float v = one.age / one.life, light;
            int row;
            if (one.sparkle)
            {
                float z = Mathf.Sin(Mathf.PI * v) * (0.75f + 0.25f * Mathf.Sin(one.age * 14f + one.beat));
                light = Mathf.Min(1f, 1.6f * z);
                row = Sparkles + (z <= 0.4f ? 0 : z > 0.8f && one.big ? 2 : 1);
            }
            else
            {
                light = Mathf.Clamp01(v / 0.08f) * Mathf.Clamp01((1f - v) / 0.22f);
                row = v < 0.06f || v > 0.82f ? Mathf.Max(0, one.row - 1) : one.row;
            }
            if (light <= 0f) continue;
            Vector2 at = one.at + new Vector2(Mathf.Sin(one.start + one.age * one.sway) * Sways, one.age * one.speed);
            SpriteRenderer drawn = _on.Spark(cells, row, at, Hangs, !one.behind, ShapeOrder, shapeLook);
            // the shader takes these as numbers, not as a colour (HealShape.shader)
            drawn.color = new Color(one.colour.x / 360f, one.colour.y, one.sparkle ? SparkleAdded : CrossAdded, light);
        }
    }

    public override void End()
    {
        // it may be gone already, and another level begun
        if (byBody.TryGetValue(_on.on, out HealLight light) && light == this) byBody.Remove(_on.on);
        BodyLights.Release(ref _on);
        spare.Push(this);
    }
}
