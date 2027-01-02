using System.Collections.Generic;
using UnityEngine;

// the circle on the ground where a Bombardier Beetle's bomb will hit, as far as it hurts, and a ring in it that closes as the bomb comes (Tommy,
// 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt), from the start of the charge until it lands. under plants and insects. it shows even if its beetle is
// hidden (the prompt's proposal: the player can't answer what he can't see)
public class BombTarget : BodyShow
{
    private const string GroundLayer = "Non-Colliders_Ground";
    // over the acid on the ground
    private const int GroundOrder = 25;
    private const float ComesUp = 0.3f, Turns = 0.5f, RingFrom = 64f, RingTo = 6f, RingWide = 2.2f, RingAge = 0.05f;

    private static readonly Stack<BombTarget> spare = new Stack<BombTarget>();

    private LightSpot _ground;
    // whose it is, the beetle or the bomb: it goes with it
    private Component _by;
    private Vector2 _at;
    private float _radius, _share, _age;
    private bool _over;

    public static BombTarget Begin()
    {
        BombTarget target = spare.Count > 0 ? spare.Pop() : new BombTarget();
        target._ground = BodyLights.Open(SortingLayer.NameToID(GroundLayer), GroundOrder);
        target._over = false;
        target._age = 0f;
        BodyLights.Add(target);
        return target;
    }

    // at and radius: in tiles. share: how much of the charge and the flight is over, 0 to 1
    public void Show(Component by, Vector2 at, float radius, float share)
    {
        _by = by;
        _at = at * GlowArt.PixelsPerTile;
        _radius = radius * GlowArt.PixelsPerTile;
        _share = Mathf.Clamp01(share);
    }

    public void Stop() => _over = true;

    public override bool Step(float seconds)
    {
        _age += seconds;
        return !_over && _by != null;
    }

    public override void Draw()
    {
        ShooterPiece.Circle(_ground, 0, _at, _radius, Turns * _age, ShooterPiece.S(_age / ComesUp));
        ShooterPiece.Ring(_ground, 1, _at, Mathf.Lerp(RingFrom, RingTo, _share), RingWide, RingAge, ShooterPiece.Fire);
    }

    public override void End()
    {
        BodyLights.Close(ref _ground);
        _by = null;
        spare.Push(this);
    }
}
