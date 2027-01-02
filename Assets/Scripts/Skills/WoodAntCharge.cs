using System.Collections.Generic;
using UnityEngine;

// the Wood Ant's spray as it builds up (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt): a ball of acid that grows and churns at the end
// of its abdomen, with bubbles, drops and fumes off it, and dots that run to whom it aims at, with a ring that closes on the spot. the ball,
// the dots and the ring are gone at once when it is cut off or the spray leaves, what came off it isn't
public class WoodAntCharge : BodyShow
{
    private const int FumesOrder = 20, BallOrder = 21, InnerOrder = 22, BubbleOrder = 23;
    private const float FullRadius = 8f * 0.84f, Least = 0.2f, Pulse = 0.1f, Round = 0.62f, SmallestPiece = 0.7f, InnerFrom = 5f, InnerSeconds = 1.4f;
    private const int RoundIt = 4, Inner = 3;
    // over plants and insects
    private const string AimLayer = "Plants";
    private const int AimOrder = 18, DotsOrder = 0, RingOrder = 1;
    private const float DotsRun = 0.35f, RingFrom = 20f, RingTo = 9f, RingWide = 2f, RingAge = 0.05f;

    private static readonly Stack<WoodAntCharge> spare = new Stack<WoodAntCharge>();
    private static readonly Vector4[] ball = new Vector4[RoundIt + 1];

    private WoodAnt _ant;
    private BodySpot _on;
    private LightSpot _aim;
    private Entity _target;
    private bool _over;
    private float _charged, _clock, _bubblesDue, _dropsDue, _fumesDue;
    private readonly ShooterBits _bubbles = new ShooterBits();
    private readonly AcidDrops _drops = new AcidDrops();
    private readonly ReactionPuffs _fumes = new ReactionPuffs();

    public static WoodAntCharge On(WoodAnt ant)
    {
        WoodAntCharge charge = spare.Count > 0 ? spare.Pop() : new WoodAntCharge();
        charge._ant = ant;
        charge._on = BodyLights.Hold(ant);
        charge._aim = BodyLights.Open(SortingLayer.NameToID(AimLayer), AimOrder);
        charge._over = false;
        charge._charged = charge._clock = charge._bubblesDue = charge._dropsDue = charge._fumesDue = 0f;
        BodyLights.Add(charge);
        return charge;
    }

    // charged: 0 to 1
    public void Show(float charged, Entity target)
    {
        _charged = Mathf.Clamp01(charged);
        _target = target;
    }

    public void Stop() => _over = true;

    private float Radius => FullRadius * Mathf.Lerp(Least, 1f, _charged) * (1f + Pulse * Mathf.Sin(_clock * Mathf.Lerp(6f, 22f, _charged)));

    public override bool Step(float seconds)
    {
        _clock += seconds;
        if (_ant == null) _over = true;
        _bubbles.Step(seconds);
        _drops.Step(seconds);
        _fumes.Step(seconds);
        if (!_over && _on.Seen) Give(seconds);
        return !_over || _bubbles.Any || _drops.Any || _fumes.Count > 0;
    }

    private void Give(float seconds)
    {
        Vector2 at = _ant.Ball;
        float radius = Radius;
        for (_bubblesDue += 8f * (0.3f + _charged) * seconds; _bubblesDue >= 1f; _bubblesDue--)
            _bubbles.Add(ShooterBits.Kind.Bubble, at + Random.insideUnitCircle * (8f * _charged + 4f), new Vector2(Random.Range(-4f, 4f), Random.Range(12f, 30f)),
                0f, Random.Range(0.3f, 1f), Random.Range(0.4f, 0.8f));
        for (_dropsDue += 6.6f * (0.2f + _charged) * seconds; _dropsDue >= 1f; _dropsDue--)
            _drops.Add(at + new Vector2(Random.Range(-0.5f, 0.5f) * radius, -0.8f * radius), new Vector2(0f, Random.Range(-20f, 0f)), Random.Range(1.1f, 2.3f),
                _ant.Feet.y * GlowArt.PixelsPerTile);
        for (_fumesDue += 6f * (0.3f + _charged) * seconds; _fumesDue >= 1f; _fumesDue--)
            _fumes.Add(at, new Vector2(Random.Range(-7f, 7f), Random.Range(12f, 30f)), 0.5f, 0f, 1.3f, Random.Range(3.5f, 8f), Random.Range(0.6f, 1.2f), Random.Range(0.45f, 0.8f));
    }

    public override void Draw()
    {
        ShooterPiece.Cloud(_on, FumesOrder, _fumes, ShooterPiece.Fumes);
        _drops.Draw(_on, BallOrder);
        _bubbles.Draw(_on, BubbleOrder);
        if (_over || _ant == null) return;

        Vector2 at = _ant.Ball;
        float radius = Radius;
        int count = 0;
        ball[count++] = new Vector4(at.x, at.y, radius, 0f);
        for (int q = 0; q < RoundIt; q++)
        {
            float angle = _clock * (2.2f + 0.7f * q) * (q % 2 == 0 ? 1f : -1f) + 1.7f * q, wide = radius * (0.5f + 0.12f * Mathf.Sin(5f * _clock + 2f * q));
            Vector2 piece = at + ShooterPiece.Way(angle) * (Round * radius);
            if (wide >= SmallestPiece) ball[count++] = new Vector4(piece.x, piece.y, wide, 0f);
        }
        ShooterPiece.Slime(_on, BallOrder, ball, count);
        if (radius > InnerFrom)
            for (int i = 0; i < Inner; i++)
            {
                // where each of them is to the side is Claude's pick, the prompt only says how they rise
                float way = Mathf.Repeat(_clock / InnerSeconds + i / (float)Inner, 1f);
                ShooterPiece.Bubble(_on, InnerOrder, at + new Vector2((i - 1) * 0.3f * radius, (way - 0.5f) * radius), i == 1 ? 2 : 1, Mathf.Sin(Mathf.PI * way));
            }

        if (!_on.Seen || !Entity.IsLiving(_target)) return;
        Vector2 spot = ShooterPiece.HitSpot(_target);
        ShooterPiece.Dots(_aim, DotsOrder, at, spot, DotsRun * _clock, _charged);
        ShooterPiece.Ring(_aim, RingOrder, spot, Mathf.Lerp(RingFrom, RingTo, _charged), RingWide, RingAge, ShooterPiece.Acid);
    }

    public override void End()
    {
        BodyLights.Release(ref _on);
        BodyLights.Close(ref _aim);
        _ant = null;
        _target = null;
        spare.Push(this);
    }
}
