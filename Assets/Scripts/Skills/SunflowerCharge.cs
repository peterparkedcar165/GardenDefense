using System.Collections.Generic;
using UnityEngine;

// the fireballs the Sunflower forms (Tommy, 2027-01-01, GD - Sunflower Fireball Attack Prompt: "i want the formation of the fireball to be
// the same logic, like a fireball forming in a circle motion"): two flames that turn round each other and close into the ball, embers drawn
// into it, and its light on her. one ball in front of her, or one to her left, one in front and one to her right (Places). where the
// pieces are is SunflowerFire.cs. she says how far each has come (Sunflower.FormBall), and it waits with her while she is Frozen Solid. in front
// of her and behind her book. one each, used again for every attack
public class SunflowerCharge : BodyShow
{
    // as many as can form at once: three at her attack's max level and one of her Plant Growth
    private const int Most = 4;
    private const int LitOrder = 3, EmberOrder = 20, BallOrder = 30;
    private const float EmbersASecond = 26f, EmbersUntil = 0.85f, Ragged = 0.75f;
    private static readonly Vector2 Flow = new Vector2(0f, 30f);
    private static readonly int[] LightIds = { Shader.PropertyToID("_Light0"), Shader.PropertyToID("_Light1"), Shader.PropertyToID("_Light2"), Shader.PropertyToID("_Light3") };
    private static Material litLook;
    // where they form and leave from, in game pixels from the spot she stands on: where her charge circles were before the fireball
    // (Tommy, 2027-01-02: "make it so that the projectiles spawn at their old location before the change"). whichever way she faces, and
    // the 4th of her Plant Growth is the first one's place again, as it was
    private static readonly Vector2 InFront = new Vector2(0f, -12.8f);
    private static readonly Vector2[] Places = { new Vector2(-22.4f, 6.4f), InFront, new Vector2(22.4f, 6.4f) };

    private struct Ball
    {
        public bool forms;
        public float charged, emberDebt;
    }

    // one that is drawn into its ball: how far from its middle it starts and where, and how far it turns on its way
    private struct Ember
    {
        public Vector2 middle;
        public float angle, far, turns, age, life, heat;
    }

    private readonly Sunflower her;
    private readonly Ball[] balls = new Ball[Most];
    private readonly List<Ember> embers = new List<Ember>();
    private BodySpot _on;
    private Vector2 _from;
    private int _count, _left;
    private float _t;

    public SunflowerCharge(Sunflower her) => this.her = her;

    public static void Load()
    {
        FireKind.Sunflower.Load();
        if (litLook == null) litLook = Resources.Load<Material>("SunflowerLit");
    }

    public void Begin(int count)
    {
        _count = _left = Mathf.Min(count, Most);
        _t = 0f;
        for (int i = 0; i < Most; i++) balls[i] = default;
        if (_on != null) return;
        embers.Clear();
        _on = BodyLights.Hold(her);
        Vector3 at = her.transform.position * GlowArt.PixelsPerTile;
        _from = new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y));
        BodyLights.Add(this);
    }

    // charged: how far through its charge ball number which is, 0 to 1
    public void Form(int which, float charged)
    {
        if (which >= Most) return;
        balls[which].forms = true;
        balls[which].charged = charged;
    }

    public void Leave(int which)
    {
        if (which >= Most) return;
        balls[which].forms = false;
        _left--;
    }

    // the middle of a ball, in game pixels in the world
    public Vector2 Middle(int which) => (Vector2)her.BodySpot * GlowArt.PixelsPerTile + (_count < 2 ? InFront : Places[which % Places.Length]);

    public override bool Step(float seconds)
    {
        // they go out with her
        if (!Rhodiola.Alive(her)) return false;
        if (her.IsFrozenSolid) return true;
        _t += seconds;
        for (int i = embers.Count - 1; i >= 0; i--)
        {
            Ember one = embers[i];
            one.age += seconds;
            if (one.age < one.life) { embers[i] = one; continue; }
            embers[i] = embers[embers.Count - 1];
            embers.RemoveAt(embers.Count - 1);
        }
        for (int i = 0; i < _count; i++)
        {
            if (!balls[i].forms || balls[i].charged >= EmbersUntil) continue;
            balls[i].emberDebt += EmbersASecond * seconds / Mathf.Sqrt(_count);
            while (balls[i].emberDebt >= 1f)
            {
                balls[i].emberDebt -= 1f;
                embers.Add(new Ember
                {
                    middle = Middle(i),
                    angle = Random.Range(0f, Mathf.PI * 2f),
                    far = Random.Range(9.6f, 19.2f),
                    turns = Random.Range(-1.2f, 1.6f),
                    life = Random.Range(0.3f, 0.5f),
                    heat = Random.Range(0.2f, 1f),
                });
            }
        }
        return _left > 0 || embers.Count > 0;
    }

    public override void Draw()
    {
        FireKind kind = FireKind.Sunflower;
        if (kind.Look == null || !Rhodiola.Alive(her)) return;
        PixelLight lit = null;
        for (int i = 0; i < _count; i++)
        {
            if (!balls[i].forms) continue;
            float charged = balls[i].charged;
            Vector2 middle = Middle(i);
            if (lit == null && litLook != null)
            {
                lit = _on.OverBody(litLook, true, LitOrder, 1, 0f, 0f, out Vector2 low);
                _low = low;
                if (lit != null)
                    foreach (int id in LightIds) lit.look.SetVector(id, Vector4.zero);
            }
            lit?.look.SetVector(LightIds[i], new Vector4(middle.x - _low.x, middle.y - _low.y, 12.8f + 20f * charged, 0.9f * charged));

            int count = SunflowerFire.Forming(kind.list, 0, middle - _from, charged, _t, i);
            if (!kind.Box(count, out Vector2 corner, out Vector2 size)) continue;
            kind.Fill(_on.Light(kind.Look, true, BallOrder + i, _from + corner, size, count, _t), corner, Flow, Ragged);
        }
        foreach (Ember one in embers)
        {
            float v = one.age / one.life, a = one.angle + one.turns * v, far = one.far * (1f - v * v);
            int light = Mathf.RoundToInt(FireLights.Lights * Mathf.SmoothStep(0f, 1f, v / 0.25f));
            if (light > 0) _on.Spark(kind.Embers, FireLights.EmberRow(one.heat, v, light), one.middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * far, FireLights.EmberHangs, true, EmberOrder);
        }
    }

    // the corner of the light on her
    private Vector2 _low;

    public override void End()
    {
        _left = 0;
        BodyLights.Release(ref _on);
    }
}
