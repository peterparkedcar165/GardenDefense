using System.Collections.Generic;
using UnityEngine;

// the Iris strikes back at an insect (Tommy, 2027-01-01, GD - Iris Light Prompt: "when she strikes back, i want a sort of star on the insect
// like we have for the acorn's hit. i want it to be subtle"): a star in water blue that goes with the insect, and a few sparkles away from
// her. Tommy's numbers, IrisLight.hlsl has the star. if it kills the insect both play on where it was
public class IrisStrike : BodyShow
{
    // what IrisLight.shader draws: the sigil is 0
    public const float StarKind = 1f, ShieldKind = 2f;

    private const float Seconds = 0.16f, Strong = 0.8f, Radius = 22f, Points = 8f, Turn = 0.5f, TowardHer = 0.2f;
    private const int Square = 57, StarOrder = 20, SparkleOrder = 21, Throws = 4;
    private const float Spread = 69f, Slow = 50f, Fast = 150f, MoreUp = 16f;

    private static readonly int LookId = Shader.PropertyToID("_Look"), StarId = Shader.PropertyToID("_Star");
    private static readonly Stack<IrisStrike> spare = new Stack<IrisStrike>();
    public static Material Look { get; private set; }

    private Iris _her;
    private BodySpot _on;
    private float _since;
    private Vector2 _off;
    private bool _toRight;
    private readonly IrisSparkles _sparkles = new IrisSparkles();

    public static void Load()
    {
        if (Look == null) Look = Resources.Load<Material>("IrisLight");
        GlowArt.Sheet(IrisSparkles.Sheet);
    }

    // on: the insect's, held for it, it lets go of it
    public static void Hit(Iris her, BodySpot on)
    {
        IrisStrike hit = spare.Count > 0 ? spare.Pop() : new IrisStrike();
        hit._her = her;
        hit._on = on;
        hit._since = 0f;
        hit._sparkles.Clear();
        Vector2 away = (on.Middle - (Vector2)her.BodyCenter * GlowArt.PixelsPerTile).normalized;
        hit._toRight = away.x > 0f;
        Vector2 off = away * (-TowardHer * on.Size.x);
        hit._off = new Vector2(Mathf.Round(off.x), Mathf.Round(off.y));
        float way = Mathf.Atan2(away.y, away.x) * Mathf.Rad2Deg;
        for (int i = 0; i < Throws; i++)
            hit._sparkles.Throw(on.Middle + hit._off + Vector2.one * 0.5f, way, Spread, Random.Range(Slow, Fast), MoreUp, Random.Range(0.2f, 0.45f),
                Random.Range(0.3f, 0.8f), IrisSparkles.Water);
        BodyLights.Add(hit);
    }

    // a star on a body. middle: the pixel it is round, in the world. t: 0 to 1 over its life. look: how strong, its radius, its points and its
    // turn. colour: a sparkle's (IrisSparkles). mirrored: to the right
    public static void Star(BodySpot on, int order, Vector2 middle, int square, float t, Vector4 look, int colour, bool mirrored)
    {
        PixelLight star = on.Light(Look, true, order, middle - Vector2.one * (square / 2), Vector2.one * square, StarKind, t);
        star.look.SetVector(LookId, look);
        star.look.SetVector(StarId, new Vector4(colour / 3, mirrored ? -1f : 1f, 0f, 0f));
    }

    public override bool Step(float seconds)
    {
        _since += seconds;
        if (_her == null || !_her.IsFrozenSolid) _sparkles.Step(seconds);
        return _since < Seconds || _sparkles.Count > 0;
    }

    public override void Draw()
    {
        if (Look == null) return;
        if (_since < Seconds) Star(_on, StarOrder, _on.Middle + _off, Square, _since / Seconds, new Vector4(Strong, Radius, Points, Turn), IrisSparkles.Water, _toRight);
        _sparkles.Draw(_on, SparkleOrder);
    }

    public override void End()
    {
        _her = null;
        BodyLights.Release(ref _on);
        spare.Push(this);
    }
}
