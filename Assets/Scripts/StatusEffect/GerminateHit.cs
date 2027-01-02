using System.Collections.Generic;
using UnityEngine;

// an insect a bloom of Germinate hits (Tommy, 2027-01-02, GD - Germinate Prompt): a star that goes with it and five leaves that fall off it. they
// are over the bloom, and over an insect that flies too, which is over the bloom itself
public class GerminateHit : BodyShow
{
    private const float StarSeconds = 0.28f, Falls = 160f, Drag = 2f;
    private const int StarOrder = 20, LeafOrder = 21, Leaves = 5;

    private struct Leaf { public Vector2 at, speed; public float start, turns, age, life; public int shape; }

    private static readonly Stack<GerminateHit> spare = new Stack<GerminateHit>();

    private BodySpot _on;
    // for one on the ground, whose own light is under the bloom
    private LightSpot _over;
    private float _age;
    private readonly List<Leaf> _leaves = new List<Leaf>();

    // on: held for it before the hit, it lets go of it
    public static void On(BodySpot on, bool flies)
    {
        GerminateHit hit = spare.Count > 0 ? spare.Pop() : new GerminateHit();
        hit._on = on;
        hit._over = flies ? null : BodyLights.Open(SortingLayer.NameToID(GerminateLight.Layer), GerminateLight.HitOrder);
        hit._age = 0f;
        for (int i = 0; i < Leaves; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), v = Random.Range(45f, 130f);
            hit._leaves.Add(new Leaf
            {
                at = on.Middle + new Vector2(0.5f, 0.5f), speed = new Vector2(Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.85f + 40f), shape = Random.Range(0, 3),
                start = Random.Range(0f, 4f), turns = Random.Range(3f, 8f) * (Random.value < 0.5f ? -1f : 1f), life = Random.Range(0.3f, 0.7f)
            });
        }
        BodyLights.Add(hit);
    }

    public override bool Step(float seconds)
    {
        _age += seconds;
        for (int i = _leaves.Count - 1; i >= 0; i--)
        {
            Leaf one = _leaves[i];
            one.age += seconds;
            one.speed.y -= Falls * seconds;
            one.speed *= Mathf.Max(0f, 1f - Drag * seconds);
            one.at += one.speed * seconds;
            if (one.age < one.life) _leaves[i] = one;
            else _leaves.RemoveAt(i);
        }
        return _age < StarSeconds || _leaves.Count > 0;
    }

    public override void Draw()
    {
        if (!_on.Seen) return;
        LightSpot spot = _over ?? _on;
        if (_age < StarSeconds) GerminatePiece.Star(spot, StarOrder, _on.Middle, 23f, 6f, 0.3f, _age / StarSeconds);
        foreach (Leaf one in _leaves)
            GerminatePiece.Leaf(spot, LeafOrder, one.shape, Mathf.FloorToInt(one.start + one.turns * one.age), one.at, Mathf.Min(1f, (1f - one.age / one.life) / 0.15f), false);
    }

    public override void End()
    {
        BodyLights.Release(ref _on);
        BodyLights.Close(ref _over);
        spare.Push(this);
    }
}
