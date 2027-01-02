using System.Collections.Generic;
using UnityEngine;

// a hit on the Iris's shield (Tommy, 2027-01-01, GD - Iris Light Prompt: "some impact on her shield when she takes damage"): the shield of
// the picture she shows lights up, a star on it, and sparkles that fly off the way she faces. Tommy's numbers, IrisLight.hlsl has the
// star and the light. one for each Iris: the next hit starts it again
public class IrisBlock : BodyShow
{
    private const float LitSeconds = 0.2f, StarSeconds = 0.08f, StarRadius = 8f, StarPoints = 12f, StarTurn = 0.3f;
    private const int StarSquare = 29, LitOrder = 2, StarOrder = 20, SparkleOrder = 21;
    private const float Out = 25f, Up = 27f;
    // for many hits on top of one another the oldest go first (Claude's number)
    private const int Throws = 10, MostSparkles = 40;
    private const float Spread = 63f, Slow = 70f, Fast = 230f, MoreUp = 20f, GoldShare = 1f / 3f;

    private static readonly Stack<IrisBlock> spare = new Stack<IrisBlock>();

    private Iris _her;
    private BodySpot _on;
    private float _since;
    private Vector2 _star;
    private readonly IrisSparkles _sparkles = new IrisSparkles();

    // running: hers, if it may still be. returns the one that runs now
    public static IrisBlock Hit(IrisBlock running, Iris her, bool toRight)
    {
        if (running == null || running._her != her)
        {
            running = spare.Count > 0 ? spare.Pop() : new IrisBlock();
            running._her = her;
            running._on = BodyLights.Hold(her);
            running._sparkles.Clear();
            BodyLights.Add(running);
        }
        // several hits in one frame are one
        else if (running._since <= 0f) return running;
        running.Begin(toRight);
        return running;
    }

    private void Begin(bool toRight)
    {
        _since = 0f;
        Vector2 feet = (Vector2)_her.Feet * GlowArt.PixelsPerTile + new Vector2(toRight ? Out : -Out, Up);
        _star = new Vector2(Mathf.Floor(feet.x), Mathf.Floor(feet.y));
        _sparkles.Keep(MostSparkles - Throws);
        for (int i = 0; i < Throws; i++)
            _sparkles.Throw(_star + Vector2.one * 0.5f, toRight ? 0f : 180f, Spread, Random.Range(Slow, Fast), MoreUp, Random.Range(0.25f, 0.6f),
                Random.Range(0.5f, 1f), Random.value < GoldShare ? IrisSparkles.Gold : IrisSparkles.Violet);
    }

    public override bool Step(float seconds)
    {
        _since += seconds;
        // her sparkles wait while she is Frozen Solid
        if (_her == null || !_her.IsFrozenSolid) _sparkles.Step(seconds);
        return _since < LitSeconds || _sparkles.Count > 0;
    }

    public override void Draw()
    {
        if (IrisStrike.Look == null) return;
        if (_since < LitSeconds) _on.OverBody(IrisStrike.Look, true, LitOrder, 0, IrisStrike.ShieldKind, _since, out _);
        if (_since < StarSeconds)
            IrisStrike.Star(_on, StarOrder, _star, StarSquare, _since / StarSeconds, new Vector4(1f, StarRadius, StarPoints, StarTurn), IrisSparkles.Violet, false);
        _sparkles.Draw(_on, SparkleOrder);
    }

    public override void End()
    {
        _her = null;
        BodyLights.Release(ref _on);
        spare.Push(this);
    }
}
