using System.Collections.Generic;
using UnityEngine;

// Germinate while it waits to bloom (Tommy, 2027-01-02, GD - Germinate Prompt): it beats faster and faster, its insect turns green with each
// beat and a ring runs out from its middle. the seed of an insect that dies goes on beating where it was until it blooms (the prompt's
// proposal). one for each Germinate, as the effect keeps hold of it
public class GerminateBeat : BodyShow
{
    // his numbers are for this many seconds. a shorter one beats that much faster
    private const float WholeSeconds = 2f;
    private const float Green = 0.55f, GreenShare = 0.6f, RingSeconds = 0.34f, RingFrom = 6f, RingReach = 76f;
    private const int RingOrder = 33;

    private struct Ring { public float ripe, age; }

    private BodySpot _on;
    private readonly List<Ring> _rings = new List<Ring>();
    private readonly float _hurry;
    private float _t;
    private bool _lingers, _over;

    private float Beat => 1.4f * _t + 1.5f * _t * _t;

    public GerminateBeat(Entity on, float seconds)
    {
        _on = BodyLights.Hold(on);
        _hurry = WholeSeconds / Mathf.Max(0.01f, seconds);
        BodyLights.Add(this);
    }

    // its insect died, and the seed stays where it was
    public void Linger() => _lingers = true;

    // it blooms, or was burned away: the rings that are out go on
    public void Stop() => _over = true;

    public override bool Step(float seconds)
    {
        if (!_lingers && !Rhodiola.Alive(_on.on)) _over = true;
        for (int i = _rings.Count - 1; i >= 0; i--)
        {
            Ring one = _rings[i];
            one.age += seconds;
            if (one.age < RingSeconds) _rings[i] = one;
            else _rings.RemoveAt(i);
        }
        if (!_over)
        {
            int beats = Mathf.FloorToInt(Beat);
            _t += seconds * _hurry;
            if (Mathf.FloorToInt(Beat) > beats) _rings.Add(new Ring { ripe = Mathf.Min(1f, _t / WholeSeconds) });
        }
        return !_over || _rings.Count > 0;
    }

    public override void Draw()
    {
        if (!_over && !_lingers) _on.Green(Green * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Repeat(Beat, 1f) / GreenShare)));
        foreach (Ring one in _rings)
        {
            float v = one.age / RingSeconds;
            GerminatePiece.Ring(_on, RingOrder, _on.Middle, Mathf.Lerp(RingFrom, RingReach * (0.263f + 0.237f * one.ripe), 1f - (1f - v) * (1f - v)), Mathf.Lerp(4f, 1f, v), v);
        }
    }

    public override void End() => BodyLights.Release(ref _on);
}
