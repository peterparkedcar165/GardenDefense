using System.Collections.Generic;
using UnityEngine;

// the light where the Acorn Knight hits (Tommy, 2027-01-01, GD - Acorn Knight Hits Prompt: "acorn knight and the impact particles for when he
// hits with his sword and the shield bash"): a star and sparks. one of these for each insect a strike lands on, for his shield as he
// bashes, and for each other insect the bash throws back. the star and the sparks are worked out by AcornHits.hlsl, with Tommy's numbers.
// the star goes with the insect, the sparks are on their own once they are out. over the body it is on, under what stands in front of it
public class AcornHit : BodyShow
{
    private const int StarOrder = 20, SparkOrder = 21, SparkSquare = 17;
    private const float Falls = 180f, Slows = 3f;

    // the sword. turn: which way the star's first point looks, and way: where the blade goes, for a hit to his left, counter clockwise
    // from the right
    private const float StarRadius = 22f, StarPoints = 6f, StarSeconds = 0.2f, UpStrike = 0.85f, DownTurn = -2.58f, UpTurn = 1.78f;
    private const int StarSquare = 57, DownSparks = 10, UpSparks = 8;
    private const float SecondSize = 0.8f, OtherSize = 0.7f, DownWay = -125f, UpWay = 125f, SwordSpread = 35f, SwordSpeed = 160f, StartsOut = 4f;

    // the bash. the star's long point depends on its turn being minus pi exactly
    private const float BashRadius = 35f, BashPoints = 7f, BashTurn = -3.14159265f, BashSeconds = 0.22f;
    private const int BashSquare = 83, BashSparks = 8, OtherSparks = 2;
    private const float ShieldOut = 52f, ShieldUp = 22f, BashSpread = 74f, BashSpeed = 230f, OtherSpread = 57f, OtherSpeed = 184f;

    private struct Spark { public Vector2 at, speed; public float age, life; }

    private static readonly int LookId = Shader.PropertyToID("_Look"), MirrorId = Shader.PropertyToID("_Mirror");
    private static readonly Stack<AcornHit> spare = new Stack<AcornHit>();
    private static Material lightLook;

    private BodySpot _on;
    private readonly List<Spark> _sparks = new List<Spark>();
    // its star, without one while its square is 0. moved: how far from the middle of the body, for the one at his shield from where he stood
    private int _square;
    private float _time, _seconds, _radius, _points, _turn, _lean;
    private bool _mirrored;
    private Vector2? _fixed;

    public static void Load()
    {
        if (lightLook == null) lightLook = Resources.Load<Material>("AcornHits");
    }

    // a strike of his sword landed on this body, the how manieth of the strike. on: held for it, it lets go of it
    public static void Sword(BodySpot on, int which, bool down, bool toRight)
    {
        float size = which == 0 ? 1f : which == 1 ? SecondSize : OtherSize;
        AcornHit hit = New(on);
        hit.Star(StarSquare, StarSeconds, StarRadius * size * (down ? 1f : UpStrike), StarPoints, down ? DownTurn : UpTurn, 0f, toRight);
        hit.Throw(Mathf.RoundToInt((down ? DownSparks : UpSparks) * size), on.Middle, down ? DownWay : UpWay, SwordSpread, 17f / 35f, SwordSpeed, StartsOut, toRight);
    }

    // his shield lands, whether there is an insect before it or not. feet: his, in the world
    public static void Shield(Entity him, Vector2 feet, bool toRight)
    {
        AcornHit hit = New(BodyLights.Hold(him));
        Vector2 at = feet * GlowArt.PixelsPerTile + new Vector2(toRight ? ShieldOut : -ShieldOut, ShieldUp);
        at = new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y));
        hit.Star(BashSquare, BashSeconds, BashRadius, BashPoints, BashTurn, 1f, toRight);
        hit._fixed = at;
        hit.Throw(BashSparks, at, 180f, BashSpread, 0.5f, BashSpeed, 0f, toRight);
    }

    // another insect the bash landed on, thrown straight away from him
    public static void Bashed(BodySpot on, Vector2 from)
    {
        AcornHit hit = New(on);
        Vector2 away = on.Middle - from * GlowArt.PixelsPerTile;
        hit.Throw(OtherSparks, on.Middle, Mathf.Atan2(away.y, away.x) * Mathf.Rad2Deg, OtherSpread, 1f, OtherSpeed, 0f, false);
    }

    private static AcornHit New(BodySpot on)
    {
        AcornHit hit = spare.Count > 0 ? spare.Pop() : new AcornHit();
        hit._on = on;
        hit._time = 0f;
        hit._square = 0;
        hit._fixed = null;
        hit._sparks.Clear();
        BodyLights.Add(hit);
        return hit;
    }

    private void Star(int square, float seconds, float radius, float points, float turn, float lean, bool mirrored)
    {
        _square = square;
        _seconds = seconds;
        _radius = radius;
        _points = points;
        _turn = turn;
        _lean = lean;
        _mirrored = mirrored;
    }

    // way, spread: in degrees, half of them only so much of the spread off their way. mirrored: to his right
    private void Throw(int count, Vector2 middle, float way, float spread, float halfOnly, float speed, float startsOut, bool mirrored)
    {
        for (int i = 0; i < count; i++)
        {
            float off = spread * (i % 2 == 0 ? halfOnly : 1f), a = (way + Random.Range(-off, off)) * Mathf.Deg2Rad;
            Vector2 goes = new Vector2((mirrored ? -1f : 1f) * Mathf.Cos(a), Mathf.Sin(a));
            _sparks.Add(new Spark { at = middle + new Vector2(0.5f, 0.5f) + goes * startsOut, speed = goes * (speed * Random.Range(0.45f, 1.25f)), life = Random.Range(0.18f, 0.5f) });
        }
    }

    public override bool Step(float seconds)
    {
        _time += seconds;
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            Spark one = _sparks[i];
            one.age += seconds;
            one.speed.y -= Falls * seconds;
            one.speed *= Mathf.Max(0f, 1f - Slows * seconds);
            one.at += one.speed * seconds;
            if (one.age < one.life) { _sparks[i] = one; continue; }
            _sparks[i] = _sparks[_sparks.Count - 1];
            _sparks.RemoveAt(_sparks.Count - 1);
        }
        return _square > 0 && _time < _seconds || _sparks.Count > 0;
    }

    public override void Draw()
    {
        if (lightLook == null) return;
        if (_square > 0 && _time < _seconds)
        {
            Vector2 corner = (_fixed ?? _on.Middle) - Vector2.one * (_square / 2);
            PixelLight star = _on.Light(lightLook, true, StarOrder, corner, Vector2.one * _square, 0f, _time / _seconds);
            star.look.SetVector(LookId, new Vector4(_radius, _points, _turn, _lean));
            star.look.SetFloat(MirrorId, _mirrored ? 1f : 0f);
        }
        foreach (Spark one in _sparks)
        {
            Vector2 pixel = new Vector2(Mathf.Floor(one.at.x), Mathf.Floor(one.at.y));
            PixelLight spark = _on.Light(lightLook, true, SparkOrder, pixel - Vector2.one * (SparkSquare / 2), Vector2.one * SparkSquare, 1f,
                Mathf.SmoothStep(0f, 1f, (1f - one.age / one.life) / 0.55f));
            spark.look.SetVector(LookId, new Vector4(one.at.x - pixel.x, one.at.y - pixel.y, one.speed.x, one.speed.y));
        }
    }

    public override void End()
    {
        BodyLights.Release(ref _on);
        spare.Push(this);
    }
}
