using System.Collections.Generic;
using UnityEngine;

// the bloom of a Germinate (Tommy, 2027-01-02, GD - Germinate Prompt): a star, a big flower that starts at any turn and ends at another, two waves,
// and leaves and small flowers that fly out with them. GerminateBloom moves it on and hits insects by its wave, so what is seen is what
// hits. of a seed on the ground the big flower lies under the insects and the rest is over them; flying insects are over all of it, which
// GerminateBloom sees to
public class GerminateLight : BodyShow
{
    public const float WaveSeconds = 0.54f, LastsSeconds = 0.94f;
    private const float StarSeconds = 0.34f, FlowerSeconds = 0.9f, InnerLate = 0.05f, InnerShare = 0.8f;
    private const float WideAtFirst = 6f, WideAtEnd = 1.38f;
    private const int Small = 64;
    private const float GoFrom = 0.4f, GoSeconds = 0.5f, LeafShare = 0.35f, LeafTurns = 9f, Drift = 0.5f;
    private const int FlowerOrder = 0, InnerOrder = 1, OuterOrder = 2, SmallOrder = 3, StarOrder = 4;

    // over the insects on the ground and the plants, and under the flying insects while it reaches them (GerminateBloom). on the
    // ground over the frost of a Frostbite
    public const string Layer = "Plants";
    public const int Order = 20, HitOrder = 23, FlyersOrder = 30;
    private const string GroundLayer = "Non-Colliders_Ground";
    private const int GroundOrder = 22;

    private struct Bit { public float angle, far, wide, turn; public int shape; public bool leaf; }

    private static readonly Stack<GerminateLight> spare = new Stack<GerminateLight>();

    private LightSpot _rest, _ground;
    private GerminateSpot _at;
    private float _reach, _turnFrom, _turnBy;
    private readonly Bit[] _bits = new Bit[Small];

    // seconds since it bloomed
    public float age;

    // reach: of the damage, in game pixels
    public static GerminateLight Begin(GerminateSpot at, float reach)
    {
        GerminateLight light = spare.Count > 0 ? spare.Pop() : new GerminateLight();
        light._at = at;
        light._reach = reach;
        light.age = 0f;
        light._rest = BodyLights.Open(SortingLayer.NameToID(Layer), Order);
        light._ground = at.flies ? null : BodyLights.Open(SortingLayer.NameToID(GroundLayer), GroundOrder);
        // thrown anew for every bloom
        light._turnFrom = Random.Range(0f, Mathf.PI * 2f);
        light._turnBy = (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.35f, 1f) * 1.571f;
        for (int i = 0; i < Small; i++)
        {
            float size = Random.value;
            light._bits[i] = new Bit
            {
                angle = Random.Range(0f, Mathf.PI * 2f), far = Random.Range(0.5f, 1f), leaf = Random.value < LeafShare, shape = Random.Range(0, 3), turn = Random.Range(0f, 4f),
                wide = size < 0.34f ? 13f : size < 0.72f ? 10.4f : 7.8f
            };
        }
        BodyLights.Add(light);
        return light;
    }

    private float FrontAt(float v) => _reach * (1f - (1f - v) * (1f - v));
    private static float WideAt(float v) => Mathf.Lerp(WideAtFirst, WideAtEnd, v);

    // how far the outer edge of the outer wave has got, in game pixels
    public float Edge
    {
        get
        {
            float v = Mathf.Clamp01(age / WaveSeconds);
            return FrontAt(v) + WideAt(v) * 0.5f;
        }
    }

    // whether any of it can be on this box right now
    public bool Covers(Vector2 middle, Vector2 size) =>
        Away(_at.wave, middle, size) <= Mathf.Max(GerminatePiece.AtLeastWide, Edge + 10f) + Vector2.Distance(_at.wave, _at.middle);

    // how far a spot is from the nearest point of a box
    public static float Away(Vector2 from, Vector2 middle, Vector2 size)
    {
        float x = Mathf.Max(0f, Mathf.Abs(from.x - middle.x) - size.x * 0.5f), y = Mathf.Max(0f, Mathf.Abs(from.y - middle.y) - size.y * 0.5f);
        return Mathf.Sqrt(x * x + y * y);
    }

    // GerminateBloom moves it on
    public override bool Step(float seconds) => age < LastsSeconds;

    public override void Draw()
    {
        if (age < FlowerSeconds)
        {
            float v = age / FlowerSeconds;
            GerminatePiece.Flower(_ground ?? _rest, FlowerOrder, _at.wave, S(3.2f * v), 1f - S((v - 0.45f) / 0.55f), _turnFrom + _turnBy * (1f - Mathf.Pow(1f - v, 2.2f)));
        }
        Wave(OuterOrder, age / WaveSeconds, 1f);
        Wave(InnerOrder, (age - InnerLate) / WaveSeconds, InnerShare);
        if (age < StarSeconds) GerminatePiece.Star(_rest, StarOrder, _at.middle, 80f, 8f, 0.2f, age / StarSeconds);

        float front = FrontAt(Mathf.Clamp01(age / WaveSeconds)), left = 1f - S((age - GoFrom) / GoSeconds);
        foreach (Bit one in _bits)
        {
            float a = one.angle - Drift * age;
            Vector2 at = _at.middle + new Vector2(0.5f, 0.5f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (front * one.far);
            if (one.leaf) GerminatePiece.Leaf(_rest, SmallOrder, one.shape, Mathf.FloorToInt(one.turn + LeafTurns * age), at, left, true);
            else GerminatePiece.SmallFlower(_rest, SmallOrder, at, one.wide * left);
        }
    }

    private void Wave(int order, float v, float share)
    {
        if (v >= 0f && v < 1f) GerminatePiece.Ring(_rest, order, _at.wave, Mathf.Max(4f, FrontAt(v) * share), WideAt(v), v);
    }

    private static float S(float z) => Mathf.SmoothStep(0f, 1f, z);

    public override void End()
    {
        BodyLights.Close(ref _rest);
        BodyLights.Close(ref _ground);
        spare.Push(this);
    }
}
