using System.Collections.Generic;
using UnityEngine;

// the Bombardier Beetle's bomb as it builds up (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt): twinkles that circle into the tip of its tail, a
// ball of light there, steam and two jets of it, and the beetle trembles. the ball is gone at once when the bomb leaves or the charge is
// cut off, what came off it isn't. the circle on the ground is BombTarget
public class BeetleCharge : BodyShow
{
    private const int SteamOrder = 20, JetOrder = 21, BallOrder = 22, TwinkleOrder = 23;
    private const float TwinklesASecond = 60f, SteamASecond = 32f, JetsASecond = 90f, Tremble = 1.2f;

    // closes in on the tail and turns on its way
    private struct Gathering { public float angle, far, turns, big, age, life; }

    private static readonly Stack<BeetleCharge> spare = new Stack<BeetleCharge>();

    private BombardierBeetle _beetle;
    private BodySpot _on;
    private bool _over;
    private float _charged, _clock, _twinklesDue, _steamDue, _jetsDue;
    private Vector2 _tail;
    private readonly List<Gathering> _lights = new List<Gathering>();
    // the one that goes up and the one that goes down
    private readonly ReactionPuffs _steam = new ReactionPuffs(), _up = new ReactionPuffs(), _down = new ReactionPuffs();

    public static BeetleCharge On(BombardierBeetle beetle)
    {
        BeetleCharge charge = spare.Count > 0 ? spare.Pop() : new BeetleCharge();
        charge._beetle = beetle;
        charge._on = BodyLights.Hold(beetle);
        charge._over = false;
        charge._tail = beetle.Tail;
        charge._charged = charge._clock = charge._twinklesDue = charge._steamDue = charge._jetsDue = 0f;
        BodyLights.Add(charge);
        return charge;
    }

    // charged: 0 to 1
    public void Show(float charged) => _charged = Mathf.Clamp01(charged);

    public void Stop()
    {
        if (_over) return;
        _over = true;
        HitShake.Nudge(_beetle, 0f);
    }

    public override bool Step(float seconds)
    {
        _clock += seconds;
        if (_beetle == null) _over = true;
        _steam.Step(seconds);
        _up.Step(seconds);
        _down.Step(seconds);
        for (int i = _lights.Count - 1; i >= 0; i--)
        {
            Gathering one = _lights[i];
            one.age += seconds;
            if (one.age < one.life) { _lights[i] = one; continue; }
            _lights[i] = _lights[_lights.Count - 1];
            _lights.RemoveAt(_lights.Count - 1);
        }
        if (!_over)
        {
            _tail = _beetle.Tail;
            HitShake.Nudge(_beetle, Mathf.Round(Tremble * _charged * Mathf.Sin(70f * _clock)));
            if (_on.Seen) Give(seconds);
        }
        return !_over || _lights.Count > 0 || _steam.Count > 0 || _up.Count > 0 || _down.Count > 0;
    }

    private void Give(float seconds)
    {
        float back = _beetle.FacesRight ? -1f : 1f;
        for (_twinklesDue += TwinklesASecond * seconds; _twinklesDue >= 1f; _twinklesDue--)
            _lights.Add(new Gathering
            {
                angle = Random.Range(0f, Mathf.PI * 2f), far = Random.Range(24f, 46f), big = Random.Range(0.4f, 1f), life = Random.Range(0.16f, 0.3f),
                // clockwise, the other way when it faces right
                turns = -back * Random.Range(0.5f, 1.5f)
            });
        for (_steamDue += SteamASecond * seconds; _steamDue >= 1f; _steamDue--)
            _steam.Add(_tail, new Vector2(back * Random.Range(6f, 40f), Random.Range(10f, 38f)), 1.6f, 0f, 1.5f, Random.Range(3.5f, 7.5f), Random.Range(0.4f, 0.9f), 0.9f);
        for (_jetsDue += JetsASecond * seconds; _jetsDue >= 1f; _jetsDue--)
        {
            bool up = Random.value < 0.5f;
            (up ? _up : _down).Add(_tail, new Vector2(back * Random.Range(40f, 110f), (up ? 1f : -1f) * Random.Range(30f, 90f)), 3f, 0f, 1.3f,
                Random.Range(3f, 6f), Random.Range(0.25f, 0.5f), 0.95f);
        }
    }

    public override void Draw()
    {
        ShooterPiece.Cloud(_on, SteamOrder, _steam, ShooterPiece.Steam);
        ShooterPiece.Cloud(_on, JetOrder, _up, ShooterPiece.Steam);
        ShooterPiece.Cloud(_on, JetOrder, _down, ShooterPiece.Steam);
        foreach (Gathering one in _lights)
        {
            float v = one.age / one.life;
            ShooterPiece.Twinkle(_on, TwinkleOrder, _tail + ShooterPiece.Way(one.angle + one.turns * v) * (one.far * (1f - v * v)), one.big, v);
        }
        if (!_over) ShooterPiece.Ball(_on, BallOrder, _tail, 9f * ShooterPiece.S(1.2f * _charged) * (1f + 0.12f * Mathf.Sin(30f * _clock)), 0.6f * _charged);
    }

    public override void End()
    {
        BodyLights.Release(ref _on);
        _beetle = null;
        spare.Push(this);
    }
}
