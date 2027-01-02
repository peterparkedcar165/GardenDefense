using System.Collections.Generic;
using UnityEngine;

// the Bombardier Beetle's bomb from the moment it leaves its tail (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt): a star, sparks and smoke, a ball
// of fire with a trail of fire, smoke, sparks and hot drops, and where it lands a blast whose wave shows how far it hurts, with flames that
// shoot out, smoke, dust and a star on everything it hit. BombardierBeetleProjectile flies it and says where it lands and what it hits
public class BombLight : BodyShow
{
    private const int SmokeOrder = 0, DustOrder = 1, TrailOrder = 2, BallOrder = 3, HotOrder = 4, SparkOrder = 5, WaveOrder = 6, StarOrder = 7, HitOrder = 22;
    private const float LeaveSeconds = 0.24f, LeaveTo = 1.9f, JoltSeconds = 0.16f, JoltFar = 2f;
    private const int LeaveSparks = 12, LeavePuffs = 7;
    private const float TrailASecond = 94f, SmokeASecond = 24f, SparksASecond = 22f, HotASecond = 26f;
    private const float BlastSeconds = 0.3f, WaveSeconds = 0.46f, StarSeconds = 0.28f, BlastUp = 10f, WaveUp = 2f;
    private const int Flames = 9, FlamePieces = 5, BlastPuffs = 14, DustPuffs = 18;
    private const float PieceLater = 0.06f, PieceSmaller = 0.87f;
    // many beetles at once shake the screen no more than this often, and only for what the camera sees (the prompt's proposal)
    private const float ShakePixels = 3f, ShakeSeconds = 0.22f, ShakeEvery = 0.3f;
    private static float lastShake = -1f;

    private struct Struck { public BodySpot on; public int which; }

    private static readonly Stack<BombLight> spare = new Stack<BombLight>();
    private static readonly Vector4[] ball = new Vector4[3];

    private LightSpot _spot;
    private SpriteRenderer _shot;
    private Insect _beetle;
    private Vector2 _leaves, _last, _way, _blast;
    private float _age, _blastAge, _reach, _trailDue, _smokeDue, _sparksDue, _hotDue;
    private bool _toRight, _flies, _blastRight;
    private readonly List<Struck> _struck = new List<Struck>();
    private readonly FireFlames _fire = new FireFlames();
    private readonly FireSparks _sparks = new FireSparks();
    private readonly ShooterBits _hot = new ShooterBits();
    private readonly ReactionPuffs _smoke = new ReactionPuffs(), _dust = new ReactionPuffs();

    // tail: in game pixels. toRight: the beetle faces right
    public static BombLight Fly(SpriteRenderer shot, Insect beetle, Vector2 tail, Vector2 way, bool toRight)
    {
        BombLight light = spare.Count > 0 ? spare.Pop() : new BombLight();
        light._shot = shot;
        light._beetle = beetle;
        light._spot = BodyLights.Open(shot.sortingLayerID, shot.sortingOrder - 1);
        light._leaves = light._last = tail;
        light._way = way.sqrMagnitude > 0.0001f ? way.normalized : toRight ? Vector2.right : Vector2.left;
        light._toRight = toRight;
        light._flies = true;
        light._age = light._trailDue = light._smokeDue = light._sparksDue = light._hotDue = 0f;
        light._blastAge = WaveSeconds;
        for (int i = 0; i < LeaveSparks; i++) light._sparks.Throw(tail, ShooterPiece.Turned(LeaveTo, toRight) + Random.Range(-40f, 40f) * Mathf.Deg2Rad, 200f);
        light.Smoke(tail, LeavePuffs, 21f, 70f, 6f, 11f, 0.6f, 1.2f, 0.85f);
        BodyLights.Add(light);
        return light;
    }

    private void Smoke(Vector2 at, int puffs, float slowest, float fastest, float smallest, float biggest, float shortest, float longest, float strong)
    {
        for (int i = 0; i < puffs; i++)
        {
            Vector2 way = ShooterPiece.Way((i + Random.value) / puffs * Mathf.PI * 2f) * Random.Range(slowest, fastest);
            _smoke.Add(at, new Vector2(way.x, way.y * 0.6f + 14f), 2.6f, 0f, 1f, Random.Range(smallest, biggest), Random.Range(shortest, longest), strong);
        }
    }

    // it lands. ground and reach: in tiles
    public void Blast(Vector2 ground, float reach)
    {
        _flies = false;
        _blastAge = 0f;
        _blastRight = _way.x > 0f;
        _reach = reach * GlowArt.PixelsPerTile;
        _blast = ShooterPiece.Middle(ground * GlowArt.PixelsPerTile);
        Vector2 at = _blast + new Vector2(0f, BlastUp);
        for (int i = 0; i < Flames; i++)
        {
            Vector2 way = ShooterPiece.Way(i / (float)Flames * Mathf.PI * 2f + Random.Range(-9f, 9f) * Mathf.Deg2Rad) * Random.Range(150f, 230f);
            float radius = Random.Range(7f, 10f), life = Random.Range(0.35f, 0.5f);
            for (int piece = 0; piece < FlamePieces; piece++, radius *= PieceSmaller)
                _fire.Add(at, new Vector2(way.x, way.y * 0.75f + 20f), 2.6f, 60f, radius, life, piece * PieceLater);
        }
        Smoke(at + new Vector2(0f, 4f), BlastPuffs, 27f, 90f, 10f, 18f, 1.3f, 1.3f, 0.8f);
        for (int i = 0; i < DustPuffs; i++)
        {
            Vector2 way = ShooterPiece.Way(i / (float)DustPuffs * Mathf.PI * 2f);
            _dust.Add(at + new Vector2(way.x * 9f, way.y * 5f), new Vector2(way.x * 190f, way.y * 120f + 6f), 3.6f, 0f, 1f, Random.Range(4f, 8.5f), Random.Range(0.4f, 0.8f), 0.95f);
        }
        float since = Time.time - lastShake;
        if (!ShooterPiece.InView(_blast, _reach) || since >= 0f && since < ShakeEvery) return;
        lastShake = Time.time;
        ScreenShake.Bump(ShakePixels, ShakeSeconds);
    }

    // one it hit. on: held for it, it lets go of it
    public void Hit(BodySpot on) => _struck.Add(new Struck { on = on, which = _struck.Count });

    public override bool Step(float seconds)
    {
        bool jolts = _age < JoltSeconds;
        _age += seconds;
        if (jolts && _beetle != null) HitShake.Nudge(_beetle, _age < JoltSeconds ? JoltFar * Mathf.Sin(Mathf.PI * _age / JoltSeconds) * (_toRight ? 1f : -1f) : 0f);
        _blastAge += seconds;
        _fire.Step(seconds);
        _sparks.Step(seconds);
        _hot.Step(seconds);
        _smoke.Step(seconds);
        _dust.Step(seconds);
        if (_shot == null) _flies = false;
        if (_flies)
        {
            Vector2 at = (Vector2)_shot.transform.position * GlowArt.PixelsPerTile, went = at - _last;
            _last = at;
            if (went.sqrMagnitude > 0.0001f) _way = went.normalized;
            Give(at, went, seconds);
            // the Dandelion holds it over every plant and insect (InterceptPull)
            _spot.Open(_shot.sortingLayerID, _shot.sortingOrder - 1);
        }
        return _flies || _age < LeaveSeconds || _blastAge < WaveSeconds || _fire.Any || _sparks.Any || _hot.Any || _smoke.Count > 0 || _dust.Count > 0;
    }

    private void Give(Vector2 at, Vector2 went, float seconds)
    {
        for (_trailDue += TrailASecond * seconds; _trailDue >= 1f; _trailDue--)
            _fire.Add(at - went * Random.value + Random.insideUnitCircle * 3f, _way * Random.Range(-18f, 10f) + new Vector2(0f, Random.Range(-8f, 22f)), 1f, 0f,
                Random.Range(4.8f, 8.8f), Random.Range(0.125f, 0.31f));
        for (_smokeDue += SmokeASecond * seconds; _smokeDue >= 1f; _smokeDue--)
            _smoke.Add(at - went * Random.value, new Vector2(0f, Random.Range(4f, 20f)), 1f, 0f, 1.5f, Random.Range(4f, 9f), Random.Range(0.6f, 1.2f), Random.Range(0.5f, 0.85f));
        for (_sparksDue += SparksASecond * seconds; _sparksDue >= 1f; _sparksDue--)
            _sparks.Throw(at - went * Random.value, Random.Range(0f, Mathf.PI * 2f), 90f, 160f, 0.7f);
        for (_hotDue += HotASecond * seconds; _hotDue >= 1f; _hotDue--)
            _hot.Add(ShooterBits.Kind.Hot, at - went * Random.value, new Vector2(Random.Range(-14f, 14f), Random.Range(-30f, 0f)), 240f, Random.Range(0.4f, 1f), Random.Range(0.4f, 0.8f));
    }

    public override void Draw()
    {
        ShooterPiece.Cloud(_spot, SmokeOrder, _smoke, ShooterPiece.Smoke);
        ShooterPiece.Cloud(_spot, DustOrder, _dust, ShooterPiece.Dust);
        _fire.Draw(_spot, TrailOrder);
        _hot.Draw(_spot, HotOrder);
        _sparks.Draw(_spot, SparkOrder);
        if (_flies && _shot != null)
        {
            Vector2 at = (Vector2)_shot.transform.position * GlowArt.PixelsPerTile;
            Vector2 second = at + ShooterPiece.Way(17f * _age) * 4f, third = at + ShooterPiece.Way(13f * _age + 2f) * 4.8f;
            ball[0] = new Vector4(at.x, at.y, 12f, 1f);
            ball[1] = new Vector4(second.x, second.y, 8f, 1f);
            ball[2] = new Vector4(third.x, third.y, 7.2f, 1f);
            ShooterPiece.Blaze(_spot, BallOrder, ball, 3);
        }
        if (_age < LeaveSeconds) ShooterPiece.Star(_spot, StarOrder, _leaves, 26f, 8f, LeaveTo, _age / LeaveSeconds, 0f, ShooterPiece.Fire, _toRight);
        if (_blastAge < WaveSeconds)
        {
            float v = _blastAge / WaveSeconds;
            ShooterPiece.Ring(_spot, WaveOrder, _blast + new Vector2(0f, WaveUp), Mathf.Lerp(10f, _reach, ShooterPiece.Out(v)), Mathf.Lerp(10f, 1.8f, v), v, ShooterPiece.Fire);
        }
        if (_blastAge < BlastSeconds) ShooterPiece.Star(_spot, StarOrder, _blast + new Vector2(0f, BlastUp), 32f, 10f, -0.1f, _blastAge / BlastSeconds, 0f, ShooterPiece.Fire, _blastRight);
        if (_blastAge < StarSeconds)
            foreach (Struck one in _struck)
                ShooterPiece.Star(one.on, HitOrder, one.on.Middle, 20f, 6f, -(0.3f + one.which), _blastAge / StarSeconds, 0f, ShooterPiece.Fire, _blastRight);
    }

    public override void End()
    {
        BodyLights.Close(ref _spot);
        foreach (Struck one in _struck)
        {
            BodySpot on = one.on;
            BodyLights.Release(ref on);
        }
        _struck.Clear();
        _shot = null;
        _beetle = null;
        spare.Push(this);
    }
}
