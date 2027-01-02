using System.Collections.Generic;
using UnityEngine;

// three stars that circle over the head of everything that is Stunned (Tommy, 2027-01-02, GD - Acorn Knight Effects Prompt: "for the stars around the
// head for the stun, this should apply to the Stun effect in general"), whoever it is from. one for each body, and a second Stun goes on
// with the same stars. it goes by the effects the body has right now. they go when it dies. drawn with the Acorn Knight's pieces
public class StunLight : BodyShow
{
    private const int StarOrder = 44, TwinkleOrder = 43, Stars = 3;
    private const float FadeSeconds = 0.2f, TwinklesASecond = 4f, Spin = 4.5f;
    // how far out the stars go: a third of what is drawn of the body, at least and at most this (the prompt's proposal), and how far over the top
    // of one without a head they are
    private const float Narrowest = 10f, Widest = 26f, OverTop = 4f;

    private struct Twinkle { public Vector2 at; public float big, age, life; }

    private static readonly Dictionary<Entity, StunLight> byBody = new Dictionary<Entity, StunLight>();
    private static readonly Stack<StunLight> spare = new Stack<StunLight>();

    private BodySpot _on;
    private readonly List<Twinkle> _twinkles = new List<Twinkle>();
    private float _clock, _there, _due;
    private bool _stunned;

    public static void Forget() => byBody.Clear();

    public static void On(Entity body)
    {
        if (body == null) return;
        // held first: the first one of a level forgets the last level's
        BodySpot spot = BodyLights.Hold(body);
        if (byBody.ContainsKey(body))
        {
            BodyLights.Release(ref spot);
            return;
        }
        StunLight light = spare.Count > 0 ? spare.Pop() : new StunLight();
        light._on = spot;
        light._clock = light._there = light._due = 0f;
        light._stunned = true;
        light._twinkles.Clear();
        byBody[body] = light;
        BodyLights.Add(light);
    }

    public override bool Step(float seconds)
    {
        if (!Rhodiola.Alive(_on.on)) return false;
        _clock += seconds;
        _stunned = false;
        // a Webbed plant is held by a web of its own
        foreach (StatusEffect effect in _on.on.activeEffects) _stunned |= effect is StunEffect && effect is not WebbedEffect;
        _there = Mathf.MoveTowards(_there, _stunned ? 1f : 0f, seconds / FadeSeconds);
        if (_stunned)
        {
            float wide = Wide;
            for (_due += TwinklesASecond * seconds; _due >= 1f; _due--)
                _twinkles.Add(new Twinkle { at = Middle + new Vector2(Random.Range(-wide, wide), -2f + Random.Range(-4f, 4f)), big = Random.Range(0.3f, 0.7f), life = Random.Range(0.3f, 0.6f) });
        }
        for (int i = _twinkles.Count - 1; i >= 0; i--)
        {
            Twinkle one = _twinkles[i];
            one.age += seconds;
            one.at.y += 8f * seconds;
            if (one.age < one.life) _twinkles[i] = one;
            else _twinkles.RemoveAt(i);
        }
        return _stunned || _there > 0f || _twinkles.Count > 0;
    }

    private float Wide => Mathf.Clamp(_on.Size.x / 3f, Narrowest, Widest);

    // the middle of their circle. a plant or a minion has no head of its own to go by (the prompt's proposal)
    private Vector2 Middle =>
        (_on.on is Insect && _on.on is not Minion ? _on.Head + new Vector2(0f, Mathf.Round(Wide) + 1f) : _on.Middle + new Vector2(0f, Mathf.Round(_on.Size.y * 0.5f) + OverTop)) + new Vector2(0.5f, 0.5f);

    public override void Draw()
    {
        float there = Mathf.SmoothStep(0f, 1f, _there), wide = Wide;
        Vector2 middle = Middle;
        foreach (Twinkle one in _twinkles) AcornPiece.Twinkle(_on, true, TwinkleOrder, one.at, one.big, one.age / one.life);
        for (int i = 0; i < Stars; i++)
        {
            float a = i * 2.094f + Spin * _clock, front = Mathf.Sin(a);
            Vector2 at = middle + new Vector2(Mathf.Cos(a) * wide, -front * wide / 3f - 2f * Mathf.Sin(3f * _clock + i));
            AcornPiece.Bit(_on, true, StarOrder, AcornPiece.StunRow, at, there * (front >= 0f ? 1f : 0.7f));
        }
    }

    public override void End()
    {
        // not ==: the body may be gone already, which reads as null but still has its place here
        if (byBody.TryGetValue(_on.on, out StunLight light) && light == this) byBody.Remove(_on.on);
        BodyLights.Release(ref _on);
        spare.Push(this);
    }
}
