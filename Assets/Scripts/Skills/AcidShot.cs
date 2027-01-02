using System.Collections.Generic;
using UnityEngine;

// the Wood Ant's spray from the moment it leaves the ant (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt): a star and drops, a long drop with a
// stream of drops and fumes behind it, and where it hits a splash, after which the one it hit sizzles for a while. WoodAntProjectile
// flies it and says what it hits. one the Dandelion holds hangs still with nothing coming off it, and has it all again on its way back
public class AcidShot : BodyShow
{
    private const int FumesOrder = 0, DropsOrder = 1, ShotOrder = 2, StarOrder = 3;
    private const int OffOrder = 20, BubbleOrder = 21, HitStarOrder = 22;
    private const float LeaveSeconds = 0.26f, LeaveOut = 6f, JoltSeconds = 0.16f, JoltFar = 2f;
    private const int LeaveDrops = 14, HitDrops = 15, HitPuffs = 7;
    private const float StreamASecond = 150f, StreamFalls = 260f, FumesASecond = 24f;
    private const float HitSeconds = 0.3f, HitBefore = 6f, SizzleSeconds = 2f, OffASecond = 12f;
    private const int LongDrop = 7;

    private static readonly Stack<AcidShot> spare = new Stack<AcidShot>();
    private static readonly Vector4[] shape = new Vector4[LongDrop];

    private LightSpot _spot;
    private SpriteRenderer _shot;
    private Transform _ground;
    private Insect _ant;
    private Vector2 _leaves, _last, _way, _hitAt;
    private float _leavesTo, _age, _hitAge, _dropsDue, _fumesDue, _bubblesDue, _offDue;
    private bool _toRight, _flies, _sizzles, _hitFromLeft;
    // the one it hit, none if it broke on something else
    private BodySpot _hit;
    private readonly AcidDrops _drops = new AcidDrops();
    private readonly ShooterBits _bubbles = new ShooterBits();
    private readonly ReactionPuffs _fumes = new ReactionPuffs(), _off = new ReactionPuffs();

    public bool held;

    // ball: the middle of the ball of acid it was, in game pixels. way: the way it is drawn to fly. toRight: the ant faces right
    public static AcidShot Fly(SpriteRenderer shot, Transform ground, Insect ant, Vector2 ball, Vector2 way, bool toRight)
    {
        AcidShot light = spare.Count > 0 ? spare.Pop() : new AcidShot();
        light._shot = shot;
        light._ground = ground;
        light._ant = ant;
        light._spot = BodyLights.Open(shot.sortingLayerID, shot.sortingOrder - 1);
        light._last = ball;
        light._way = way.sqrMagnitude > 0.0001f ? way.normalized : toRight ? Vector2.right : Vector2.left;
        light._leaves = ball + new Vector2(toRight ? LeaveOut : -LeaveOut, 0f);
        light._leavesTo = Mathf.Atan2(light._way.y, light._way.x);
        light._toRight = toRight;
        light._flies = true;
        light._sizzles = light.held = false;
        light._age = light._dropsDue = light._fumesDue = light._bubblesDue = light._offDue = 0f;
        light._hitAge = HitSeconds;
        float feet = ant != null ? ant.Feet.y * GlowArt.PixelsPerTile : ground.position.y * GlowArt.PixelsPerTile;
        for (int i = 0; i < LeaveDrops; i++)
            light._drops.Add(ball, ShooterPiece.Way(light._leavesTo + Random.Range(-40f, 40f) * Mathf.Deg2Rad) * Random.Range(60f, 220f) + new Vector2(0f, 30f), Random.Range(1.2f, 2.8f), feet);
        BodyLights.Add(light);
        return light;
    }

    // it is over. on: the one it came to, held for it, it lets go of it, or none. landed: it hurt that one. it splashes either way
    public void Hit(BodySpot on, bool landed)
    {
        _flies = false;
        _hit = on;
        _hitAge = 0f;
        _hitFromLeft = _way.x > 0f;
        Entity body = on != null && on.on != null ? on.on : null;
        Vector2 at = body != null ? ShooterPiece.HitSpot(body) : ShooterPiece.Middle(_shot != null ? (Vector2)_shot.transform.position * GlowArt.PixelsPerTile : _last);
        // to the side it came from
        _hitAt = body != null ? at + new Vector2(_hitFromLeft ? -HitBefore : HitBefore, 0f) : at;
        float feet = body != null ? body.Feet.y * GlowArt.PixelsPerTile : _ground != null ? _ground.position.y * GlowArt.PixelsPerTile : at.y - ShooterPiece.HitHeight;
        for (int i = 0; i < HitDrops; i++)
        {
            Vector2 way = ShooterPiece.Way((i + Random.value) / HitDrops * Mathf.PI * 2f) * Random.Range(50f, 144f);
            _drops.Add(_hitAt, new Vector2(way.x, way.y * 0.8f + 70f), Random.Range(1.2f, 3.4f), feet);
        }
        _sizzles = landed && body != null;
        if (!_sizzles) return;
        for (int i = 0; i < HitPuffs; i++)
        {
            Vector2 way = ShooterPiece.Way(i / (float)HitPuffs * Mathf.PI * 2f);
            _off.Add(_hitAt + way * 4f, new Vector2(way.x * 70f, way.y * 50f + 10f), 3.4f, 0f, 1f, Random.Range(7f, 13f), Random.Range(0.5f, 1f), 0.85f);
        }
    }

    public override bool Step(float seconds)
    {
        Jolt(seconds);
        _hitAge += seconds;
        _drops.Step(seconds);
        _bubbles.Step(seconds);
        _fumes.Step(seconds);
        _off.Step(seconds);
        if (_shot == null) _flies = false;
        if (_flies)
        {
            Vector2 at = (Vector2)_shot.transform.position * GlowArt.PixelsPerTile, went = at - _last;
            _last = at;
            if (!held)
            {
                if (went.sqrMagnitude > 0.0001f) _way = went.normalized;
                Give(at, went, seconds);
            }
            // he holds it over every plant and insect (InterceptPull)
            _spot.Open(_shot.sortingLayerID, _shot.sortingOrder - 1);
        }
        if (_sizzles) Sizzle(seconds);
        return _flies || _sizzles || _age < LeaveSeconds || _hitAge < HitSeconds || _drops.Any || _bubbles.Any || _fumes.Count > 0 || _off.Count > 0;
    }

    // the ant gives a start as it leaves
    private void Jolt(float seconds)
    {
        bool was = _age < JoltSeconds;
        _age += seconds;
        if (was && _ant != null) HitShake.Nudge(_ant, _age < JoltSeconds ? JoltFar * Mathf.Sin(Mathf.PI * _age / JoltSeconds) * (_toRight ? 1f : -1f) : 0f);
    }

    private void Give(Vector2 at, Vector2 went, float seconds)
    {
        Vector2 across = new Vector2(-_way.y, _way.x);
        float ground = _ground.position.y * GlowArt.PixelsPerTile;
        for (_dropsDue += StreamASecond * seconds; _dropsDue >= 1f; _dropsDue--)
            _drops.Add(at - went * Random.value + _way * Random.Range(-10f, 2f) + across * Random.Range(-4f, 4f), _way * Random.Range(40f, 190f) + new Vector2(0f, Random.Range(-30f, 60f)),
                Random.Range(1.1f, 2.7f), ground, StreamFalls);
        for (_fumesDue += FumesASecond * seconds; _fumesDue >= 1f; _fumesDue--)
            _fumes.Add(at - went * Random.value - _way * Random.Range(4f, 16f), across * Random.Range(-20f, 20f) + new Vector2(0f, Random.Range(2f, 16f)), 1f, 0f, 1.4f,
                Random.Range(4f, 8f), Random.Range(0.5f, 1f), Random.Range(0.5f, 0.85f));
    }

    private void Sizzle(float seconds)
    {
        float left = 1f - _hitAge / SizzleSeconds;
        _sizzles = left > 0f && Rhodiola.Alive(_hit.on);
        if (!_sizzles || !_hit.Seen) return;
        for (_bubblesDue += OffASecond * left * seconds; _bubblesDue >= 1f; _bubblesDue--)
            _bubbles.Add(ShooterBits.Kind.Bubble, OnBody(), new Vector2(0f, Random.Range(8f, 22f)), 0f, Random.Range(0.3f, 1f), Random.Range(0.35f, 0.7f));
        for (_offDue += OffASecond * left * seconds; _offDue >= 1f; _offDue--)
            _off.Add(OnBody(), new Vector2(0f, Random.Range(18f, 40f)), 0.5f, 0f, 1.3f, Random.Range(3.5f, 8f), Random.Range(0.5f, 1f), Random.Range(0.5f, 0.85f));
    }

    // anywhere in the oval of what is drawn of it
    private Vector2 OnBody()
    {
        Vector2 spot = Random.insideUnitCircle;
        return _hit.Middle + new Vector2(spot.x * _hit.Size.x * 0.4f, spot.y * _hit.Size.y * 0.4f);
    }

    public override void Draw()
    {
        ShooterPiece.Cloud(_spot, FumesOrder, _fumes, ShooterPiece.Fumes);
        _drops.Draw(_spot, DropsOrder);
        if (_flies && _shot != null)
        {
            Vector2 at = (Vector2)_shot.transform.position * GlowArt.PixelsPerTile, across = new Vector2(-_way.y, _way.x);
            for (int q = 0; q < LongDrop; q++)
            {
                Vector2 piece = at - _way * (3.36f * q - 4f) + across * (0.3f * q * Mathf.Sin(20f * _age - q));
                shape[q] = new Vector4(piece.x, piece.y, q == 0 ? 6f : q == 1 ? 7.2f : Mathf.Lerp(7.6f, 1.44f, q / 7f), 0f);
            }
            ShooterPiece.Slime(_spot, ShotOrder, shape, LongDrop);
        }
        if (_age < LeaveSeconds) ShooterPiece.Star(_spot, StarOrder, _leaves, 24f, 7f, _leavesTo, _age / LeaveSeconds, 1f, ShooterPiece.Acid);
        if (_hitAge < HitSeconds) ShooterPiece.Star(_hit ?? _spot, HitStarOrder, _hitAt, 24f, 8f, -0.3f, _hitAge / HitSeconds, 0f, ShooterPiece.Acid, _hitFromLeft);
        if (_hit == null) return;
        ShooterPiece.Cloud(_hit, OffOrder, _off, ShooterPiece.Fumes);
        _bubbles.Draw(_hit, BubbleOrder);
    }

    public override void End()
    {
        BodyLights.Close(ref _spot);
        BodyLights.Release(ref _hit);
        _shot = null;
        _ground = null;
        _ant = null;
        spare.Push(this);
    }
}
