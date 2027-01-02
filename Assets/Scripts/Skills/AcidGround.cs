using System.Collections.Generic;
using UnityEngine;

// the marks the drops of the Wood Ants' acid leave on the ground (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt), all those of a
// level together, under plants and insects
public class AcidGround : BodyShow
{
    private const string GroundLayer = "Non-Colliders_Ground";
    // over the puddles, the frost and Germinate's flower
    private const int GroundOrder = 24;
    private const float Seconds = 1.4f, OpensFrom = 0.6f, OpensBy = 0.125f, FadesFrom = 0.5f;

    private struct Stain { public Vector2 at; public float radius, age; }

    private static AcidGround current;
    public static void Forget() => current = null;

    private LightSpot _ground;
    private readonly List<Stain> _stains = new List<Stain>();

    public static void Mark(Vector2 at, float radius)
    {
        if (current == null)
        {
            LightSpot ground = BodyLights.Open(SortingLayer.NameToID(GroundLayer), GroundOrder);
            current = new AcidGround { _ground = ground };
            BodyLights.Add(current);
        }
        current._stains.Add(new Stain { at = at, radius = radius });
    }

    public override bool Step(float seconds)
    {
        int kept = 0;
        for (int i = 0; i < _stains.Count; i++)
        {
            Stain one = _stains[i];
            one.age += seconds;
            if (one.age < Seconds) _stains[kept++] = one;
        }
        _stains.RemoveRange(kept, _stains.Count - kept);
        return kept > 0;
    }

    public override void Draw()
    {
        foreach (Stain one in _stains)
        {
            float v = one.age / Seconds;
            ShooterPiece.Mark(_ground, 0, one.at, one.radius * Mathf.Lerp(OpensFrom, 1f, ShooterPiece.S(v / OpensBy)), Mathf.Clamp01((1f - v) / (1f - FadesFrom)));
        }
    }

    public override void End()
    {
        BodyLights.Close(ref _ground);
        if (current == this) current = null;
    }
}
