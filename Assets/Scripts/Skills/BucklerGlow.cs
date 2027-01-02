using System.Collections.Generic;
using UnityEngine;

// the Acorn Knight's buckler on the path (Tommy, 2027-01-02, GD - Acorn Knight Effects Prompt): it is golden from the moment it lies there, which
// swells and fades, and a shine runs over it every now and then
public class BucklerGlow : BodyShow
{
    private const float Strong = 0.35f, ComeSeconds = 0.3f, ShineAfter = 0.3f, ShineEvery = 1.5f, ShineSeconds = 0.45f, ShineFrom = -44f, ShineTo = 56f;
    private static readonly Stack<BucklerGlow> spare = new Stack<BucklerGlow>();

    private AcornKnightShield _buckler;
    private BodySpot _on;
    private float _age;

    public static void On(AcornKnightShield buckler)
    {
        BucklerGlow glow = spare.Count > 0 ? spare.Pop() : new BucklerGlow();
        glow._buckler = buckler;
        glow._on = BodyLights.Hold(buckler);
        glow._age = 0f;
        BodyLights.Add(glow);
    }

    public override bool Step(float seconds)
    {
        _age += seconds;
        return Rhodiola.Alive(_buckler);
    }

    public override void Draw()
    {
        if (_buckler == null) return;
        float golden = Strong * Mathf.SmoothStep(0f, 1f, _age / ComeSeconds) * (0.8f + 0.2f * Mathf.Sin(5f * _age));
        float run = _age < ShineAfter ? 1f : Mathf.Repeat(_age - ShineAfter, ShineEvery) / ShineSeconds;
        Vector2 rest = _buckler.RestsOn * GlowArt.PixelsPerTile;
        _on.Gold(golden, run < 1f ? Mathf.Lerp(ShineFrom, ShineTo, run) : null, new Vector2(Mathf.Floor(rest.x), Mathf.Floor(rest.y)));
    }

    public override void End()
    {
        _buckler = null;
        BodyLights.Release(ref _on);
        spare.Push(this);
    }
}
