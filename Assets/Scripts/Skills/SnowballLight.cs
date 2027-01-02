using System.Collections.Generic;
using UnityEngine;

// the look of his attack (Tommy's Snowball 1, saved anew on 2027-01-02, GD - Snowdrop Ice Prompt): a small shard of ice that points where it flies,
// with a snowflake of light that spins on it, a little soft snow that stays behind it and flakes off it, and as it hits a puff, a ring, a star and
// flakes. it was a ball of snow until then. SnowdropProjectile starts it and says what it hits
public class SnowballLight : IceShow
{
    private const float DustASecond = 48f, FlakesASecond = 60f, Round = 3.2f;
    private const int HitPuffs = 9, HitFlakes = 10;
    private const float HitRadius = 13f;
    private static readonly Stack<SnowballLight> spare = new Stack<SnowballLight>();

    private Transform _ball;
    private IcePiece _drawn;
    private IceCloud _dust;
    // where it was, and the way it flies
    private Vector2 _last, _way;
    private float _dustDue, _flakesDue, _age;
    // the soft snow is under it, the flakes and what goes off as it hits over it
    private int _layer, _order;

    // way: where it sets off to
    public static SnowballLight Fly(Transform ball, Vector2 way, int sortingLayer, int order)
    {
        SnowballLight light = spare.Count > 0 ? spare.Pop() : new SnowballLight();
        light._ball = ball;
        light._layer = sortingLayer;
        light._order = order;
        light._dust = SnowdropLights.Cloud(sortingLayer, order);
        light._drawn = SnowdropLights.Take(sortingLayer, order + 1);
        light._last = (Vector2)ball.position * GlowArt.PixelsPerTile;
        light._way = way.sqrMagnitude > 0.0001f ? way.normalized : Vector2.right;
        light._dustDue = light._flakesDue = light._age = 0f;
        SnowdropLights.Add(light);
        return light;
    }

    // an insect or an obstacle
    public void Hit(Vector3 spot)
    {
        Vector2 at = (Vector2)spot * GlowArt.PixelsPerTile;
        _dust.puffs.Burst(at, HitRadius, HitPuffs);
        SnowdropLights.Play(SnowdropLights.Flash.BallRing, at, _layer, _order + 2);
        SnowdropLights.Play(SnowdropLights.Flash.BallStar, at, _layer, _order + 3);
        for (int i = 0; i < HitFlakes; i++)
            SnowdropLights.Fall(at + new Vector2(Random.Range(-19f, 19f), 10f + Random.Range(-8f, 8f)), _layer, _order + 4, 0.3f);
    }

    // it is gone from the air, what came off it isn't
    public void End() => _ball = null;

    public override bool Step(float seconds)
    {
        if (_ball == null)
        {
            SnowdropLights.Give(ref _drawn);
            _dust.LetGo();
            _dust = null;
            spare.Push(this);
            return false;
        }
        Vector2 at = (Vector2)_ball.position * GlowArt.PixelsPerTile, went = at - _last;
        if (went.sqrMagnitude > 0.0001f)
        {
            Vector2 way = _way = went.normalized;
            for (_dustDue += DustASecond * seconds; _dustDue >= 1f; _dustDue--)
                _dust.puffs.Add(at - went * Random.value - way * 3f + new Vector2(Random.Range(-2f, 2f), Random.Range(-2f, 2f)),
                    way * 40f + new Vector2(0f, Random.Range(-10f, 6f)), 2f, Random.Range(2.4f, 4.4f), Random.Range(0.25f, 0.5f), 0.85f);
            for (_flakesDue += FlakesASecond * seconds; _flakesDue >= 1f; _flakesDue--)
                SnowdropLights.Fall(at - went * Random.value + Random.insideUnitCircle * Round, way * Random.Range(10f, 60f), Random.Range(0.4f, 0.9f), _layer, _order + 2);
            _last = at;
        }
        _drawn.Shot(at, _way, _age += seconds);
        return true;
    }
}
