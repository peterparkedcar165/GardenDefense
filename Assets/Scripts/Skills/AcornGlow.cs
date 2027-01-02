using System.Collections.Generic;
using UnityEngine;

// what goes on on the Acorn Knight himself (Tommy, 2027-01-02, GD - Acorn Knight Effects Prompt): light that gathers at his shield before a bash and
// in his hand before the throw, while he turns golden, the shine that runs over him in Guard Stance, and the gold as he has his buckler
// back. one for each of them, there while any of it is
public class AcornGlow : BodyShow
{
    private const int LightOrder = 23;
    // how golden a bash makes him, and a throw, which takes this long. the light stops this long before the buckler leaves his hand
    private const float BashGold = 0.6f, ThrowGold = 0.35f, ThrowSeconds = 0.35f, StopsBefore = 0.03f;
    // his guard: when its star comes, and how often a shine runs over him, how long and from where to where
    private const float RaisedAfter = 0.17f, ShineEvery = 1.3f, ShineSeconds = 0.45f, ShineFrom = -67f, ShineTo = 43f;
    private const float BackGold = 0.8f, BackSeconds = 0.35f;
    // a wind up that never lands is over this long after it should have
    private const float TooLate = 0.3f;

    private enum Winds { Nothing, Bash, Throw }

    // closes in on a spot and turns on its way
    private struct Gathering { public Vector2 into; public float angle, far, turns, big, age, life; }

    private static readonly Stack<AcornGlow> spare = new Stack<AcornGlow>();

    private AcornKnight _him;
    private BodySpot _on;
    private readonly List<Gathering> _lights = new List<Gathering>();
    private Winds _winds;
    private float _time, _whole, _due;
    private bool _guards, _raised;
    private float _guarded, _back;

    public static AcornGlow On(AcornKnight him)
    {
        AcornGlow glow = spare.Count > 0 ? spare.Pop() : new AcornGlow();
        glow._him = him;
        glow._on = BodyLights.Hold(him);
        glow._winds = Winds.Nothing;
        glow._guards = false;
        glow._back = BackSeconds;
        BodyLights.Add(glow);
        return glow;
    }

    // seconds: until the bash lands or the buckler leaves his hand, while he isn't Frozen Solid
    public void WindUp(bool bash, float seconds)
    {
        _winds = bash ? Winds.Bash : Winds.Throw;
        _whole = Mathf.Max(0.01f, seconds);
        _time = _due = 0f;
    }

    public void LetGo() => _winds = Winds.Nothing;

    public void Guard(bool up)
    {
        _guards = up;
        _raised = false;
        _guarded = 0f;
    }

    public void Regained() => _back = 0f;

    public override bool Step(float seconds)
    {
        bool alive = Rhodiola.Alive(_him);
        if (!alive)
        {
            _winds = Winds.Nothing;
            _guards = false;
            _back = BackSeconds;
        }
        if (_winds != Winds.Nothing && !_him.IsFrozenSolid)
        {
            _time += seconds;
            Gather(seconds);
            if (_time > _whole + TooLate) _winds = Winds.Nothing;
        }
        if (_guards)
        {
            _guarded += seconds;
            if (!_raised && _guarded >= RaisedAfter)
            {
                _raised = true;
                AcornHit.GuardUp(_him, _him.FacesRight);
            }
        }
        _back += seconds;
        for (int i = _lights.Count - 1; i >= 0; i--)
        {
            Gathering one = _lights[i];
            one.age += seconds;
            if (one.age < one.life) { _lights[i] = one; continue; }
            _lights[i] = _lights[_lights.Count - 1];
            _lights.RemoveAt(_lights.Count - 1);
        }
        return _winds != Winds.Nothing || _guards || _back < BackSeconds || _lights.Count > 0;
    }

    private void Gather(float seconds)
    {
        bool bash = _winds == Winds.Bash, toRight = _him.FacesRight;
        if (_time > _whole - (bash ? 0f : StopsBefore)) return;
        Vector2 into = bash ? AcornHit.ShieldMiddle(_him, toRight) * GlowArt.PixelsPerTile : AcornPiece.On(_him, toRight, -12f, 24f) + new Vector2(0.5f, 0.5f);
        for (_due += (bash ? 70f : 80f) * seconds; _due >= 1f; _due--)
        {
            Gathering one = new Gathering { into = into, angle = Random.Range(0f, Mathf.PI * 2f), big = Random.Range(0.3f, 1f) };
            one.far = bash ? Random.Range(24f, 48f) : Random.Range(22f, 46f);
            // clockwise, the other way when he faces right
            one.turns = (bash ? Random.Range(0.6f, 1.6f) : Random.Range(0.6f, 1.8f)) * (toRight ? 1f : -1f);
            one.life = bash ? Random.Range(0.14f, 0.24f) : Random.Range(0.16f, 0.28f);
            _lights.Add(one);
        }
    }

    public override void Draw()
    {
        float golden = _winds switch
        {
            Winds.Bash => BashGold * Mathf.SmoothStep(0f, 1f, _time / _whole),
            Winds.Throw => ThrowGold * Mathf.SmoothStep(0f, 1f, _time / ThrowSeconds),
            _ => 0f
        };
        if (_back < BackSeconds) golden = Mathf.Max(golden, BackGold * (1f - _back / BackSeconds));
        float run = Mathf.Repeat(_guarded, ShineEvery) / ShineSeconds;
        float? shine = _guards && run < 1f ? Mathf.Lerp(ShineFrom, ShineTo, run) : null;
        if (_him != null && (golden > 0f || shine.HasValue)) _on.Gold(golden, shine, AcornPiece.On(_him, false, 0f, 0f));
        foreach (Gathering one in _lights)
        {
            float v = one.age / one.life, a = one.angle + one.turns * v, far = one.far * (1f - v * v);
            AcornPiece.Twinkle(_on, true, LightOrder, one.into + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * far, one.big, v);
        }
    }

    public override void End()
    {
        if (!ReferenceEquals(_him, null)) _him.GlowIsOver();
        _him = null;
        BodyLights.Release(ref _on);
        spare.Push(this);
    }
}
