using System.Collections.Generic;
using UnityEngine;

// the Snow Mark on a marked insect (Tommy's Snow Mark 2, 2027-01-02, GD - Snowdrop Ice Prompt; a picture on its middle before): a snowflake over
// its head, three flakes that circle it, mist at its feet and glints on its body. a mark that is renewed goes on, one that runs out
// fades, and the one his bonded plant sets off bursts (SetOff). one an insect, whoever marked it
public class SnowMarkLight : BodyShow
{
    private const float GrowSeconds = 0.35f, FadeSeconds = 0.25f, OverHead = 13f;
    private const float MistASecond = 4f, GlintsASecond = 9f, GlintGlow = 0.15f, CircleGlow = 0.1f, MistSolid = 0.6f;
    private const int Circling = 3, BurstPuffs = 11, BurstFlakes = 18;
    private const float BurstRadius = 18f;
    // on its side of the body
    private const int MistOrder = 20, CircleOrder = 22, GlintOrder = 21, FlakeOrder = 23;

    private struct Glint
    {
        // from its middle: they go along with it
        public Vector2 off;
        public float big, age, life;
    }

    private static readonly Dictionary<Entity, SnowMarkLight> byBody = new Dictionary<Entity, SnowMarkLight>();
    private static readonly Stack<SnowMarkLight> spare = new Stack<SnowMarkLight>();

    private readonly IcePuffs _mist = new IcePuffs();
    private readonly List<Glint> _glints = new List<Glint>();
    private BodySpot _on;
    private bool _marked;
    // 0 to 1: how far it has come, and back again as it fades
    private float _grown;
    private float _clock, _mistDue, _glintDue;

    public static void Forget() => byBody.Clear();

    // it is marked now, or marked again
    public static void Put(Entity on)
    {
        if (on == null) return;
        // held first: the first one of a level forgets the last level's
        BodySpot spot = BodyLights.Hold(on);
        if (!byBody.TryGetValue(on, out SnowMarkLight light))
        {
            light = spare.Count > 0 ? spare.Pop() : new SnowMarkLight();
            light._on = spot;
            light._grown = light._clock = light._mistDue = light._glintDue = 0f;
            byBody[on] = light;
            BodyLights.Add(light);
        }
        else BodyLights.Release(ref spot);
        light._marked = true;
    }

    // the mark is gone. one that is put on again at once goes on as it was
    public static void Fade(Entity on)
    {
        if (!ReferenceEquals(on, null) && byBody.TryGetValue(on, out SnowMarkLight light)) light._marked = false;
    }

    // his bonded plant sets it off: it bursts on the insect's middle, killed by it or not
    public static void SetOff(Entity on)
    {
        if (!byBody.TryGetValue(on, out SnowMarkLight light)) return;
        light._marked = false;
        light._grown = 0f;
        BodySpot spot = light._on;
        if (!spot.Seen || spot.Body == null) return;
        int layer = spot.Body.sortingLayerID, order = spot.Body.sortingOrder;
        Vector2 at = spot.Middle + new Vector2(0.5f, 0.5f);
        IceCloud cloud = SnowdropLights.Cloud(layer, order + 2);
        cloud.puffs.Burst(at, BurstRadius, BurstPuffs);
        cloud.LetGo();
        SnowdropLights.Play(SnowdropLights.Flash.MarkFlake, at, layer, order + 3);
        SnowdropLights.Play(SnowdropLights.Flash.MarkStar, at, layer, order + 4);
        for (int i = 0; i < BurstFlakes; i++)
            SnowdropLights.Fall(at + new Vector2(Random.Range(-33f, 33f), 16f + Random.Range(-12f, 12f)), layer, order + 5, 0.5f);
    }

    public override bool Step(float seconds)
    {
        _clock += seconds;
        // gone with its mark on
        if (_marked && !Rhodiola.Alive(_on.on)) _marked = false;
        _grown = Mathf.MoveTowards(_grown, _marked ? 1f : 0f, seconds / (_marked ? GrowSeconds : FadeSeconds));
        _mist.Step(seconds);
        for (int i = _glints.Count - 1; i >= 0; i--)
        {
            Glint one = _glints[i];
            one.age += seconds;
            if (one.age < one.life) _glints[i] = one;
            else _glints.RemoveAt(i);
        }
        if (_marked)
        {
            Vector2 feet = _on.Middle + new Vector2(0.5f, 0.5f - _on.Size.y * 0.5f);
            for (_mistDue += MistASecond * seconds; _mistDue >= 1f; _mistDue--)
                _mist.Add(feet + new Vector2(Random.Range(-24f, 24f), Random.Range(-6f, 3f)), new Vector2(Random.Range(-9f, 9f), Random.Range(-1f, 5f)), 0.5f, Random.Range(6f, 11f),
                    Random.Range(0.7f, 1.3f), 0.75f);
            // never beside a small one (claude's reading of "on its body")
            Vector2 reach = Vector2.Min(new Vector2(24f, 13f), _on.Size * 0.5f);
            for (_glintDue += GlintsASecond * seconds; _glintDue >= 1f; _glintDue--)
                _glints.Add(new Glint { off = new Vector2(Random.Range(-reach.x, reach.x), Random.Range(-reach.y, reach.y)), big = Random.Range(0.5f, 1f), life = Random.Range(0.25f, 0.5f) });
        }
        return _marked || _grown > 0f || _mist.Count > 0 || _glints.Count > 0;
    }

    public override void Draw()
    {
        Vector2 middle = _on.Middle + new Vector2(0.5f, 0.5f);
        IcePiece.Fog(_on, false, MistOrder, _mist, _clock, MistSolid);
        foreach (Glint one in _glints)
            SnowdropLights.Place(_on, SnowdropLights.SparkleOf(one.big, one.age / one.life), middle + one.off, 1f, GlintGlow, true, GlintOrder);
        float g = Mathf.SmoothStep(0f, 1f, _grown);
        if (g <= 0f) return;
        IcePiece.Flake(_on, true, FlakeOrder, middle + new Vector2(0f, _on.Size.y * 0.5f + OverHead + Mathf.Sin(3f * _clock)), 8f, 0.7f * _clock, 1.5f, g, 1f, g);
        for (int q = 0; q < Circling; q++)
        {
            float a = q * 2.0944f + 2.12f * _clock, up = Mathf.Sin(a);
            Vector2 off = new Vector2(Mathf.Cos(a) * (_on.Size.x * 0.5f + 3f * Mathf.Sin(3f * q)), -2f - 12f * up - 3f * Mathf.Sin(3f * _clock + q));
            bool inFront = up >= 0f;
            SnowdropLights.Place(_on, q < 2 ? 1 : 2, middle + off, inFront ? g : 0.7f * g, CircleGlow, inFront, CircleOrder);
        }
    }

    public override void End()
    {
        // not ==: the insect may be gone already, which reads as null but still has its place here
        if (byBody.TryGetValue(_on.on, out SnowMarkLight light) && light == this) byBody.Remove(_on.on);
        BodyLights.Release(ref _on);
        _glints.Clear();
        spare.Push(this);
    }
}
