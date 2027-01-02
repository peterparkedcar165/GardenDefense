using System.Collections.Generic;
using UnityEngine;

// what the Snowdrop's Ice Beam looks like (Tommy's Ice Beam 1, 2027-01-02, GD - Snowdrop Ice Prompt; three drawn parts before), told every frame
// by IceBeam where it runs: the beam from the ball in his hands to where it stops, with flakes, sparkles and mist along it, and on every
// insect it hits, and on the obstacle that stops it, snowflakes that fly off, spray, rings and a star that flickers. gone at once when
// it ends, what came off it goes on by itself. over him and the insects. SnowdropLights runs it
public class IceBeamLook : IceShow
{
    private const float OutSeconds = 0.1f;
    // what comes off it is for this much of it, in game pixels: with more as many more, but never more than so many times
    private const float For = 200f, MostTimes = 3f;
    private const float BlowASecond = 160f, FallASecond = 80f, MistASecond = 20f;
    private const float ThrownASecond = 22f, SprayASecond = 30f, RingEvery = 0.32f, RingSeconds = 0.34f, FlickersASecond = 18f;
    // over his body's own sorting order
    private const int MistOrder = 1, BeamOrder = 2, SprayOrder = 3, RingOrder = 4, StarOrder = 5, BitOrder = 6;

    // where it hits: an insect, or the obstacle it stops at (on is null)
    private class Spot
    {
        public Insect on;
        public bool hit;
        public Vector2 at;
        public IcePiece star, ring, lastRing;
        public IceCloud spray;
        public float age, thrownDue, sprayDue, flicker, big, turn, bright;
    }

    private readonly Plant _owner;
    private readonly float _showsAfter;
    private readonly List<Spot> _spots = new List<Spot>();
    private readonly Stack<Spot> _spare = new Stack<Spot>();
    private IcePiece _beam;
    private IceCloud _mist;
    private bool _on, _running;
    private float _age, _blowDue, _fallDue, _mistDue;
    private Vector2 _from, _way = Vector2.left;
    private float _length;
    private int _layer, _order;

    // his hits wait for it (Snowdrop.AttackHeld)
    public bool Shows => _on && _age >= _showsAfter;

    public static IceBeamLook Create(Plant owner) => owner != null ? new IceBeamLook(owner) : null;

    private IceBeamLook(Plant owner)
    {
        _owner = owner;
        _showsAfter = Mathf.Max(0.01f, (owner.data as SnowdropData)?.animationFrameTime ?? 0.1f);
    }

    // the beam runs from here, this way, this far, hits these insects and ends on an obstacle or not. every frame while it has a target
    public void Shine(Vector3 from, Vector2 way, float length, List<Insect> hits, bool onObstacle)
    {
        _from = (Vector2)from * GlowArt.PixelsPerTile;
        _way = way;
        _length = length * GlowArt.PixelsPerTile;
        if (!_on)
        {
            _on = true;
            _age = _blowDue = _fallDue = _mistDue = 0f;
            SpriteRenderer body = _owner.MainRenderer;
            _layer = body != null ? body.sortingLayerID : 0;
            _order = body != null ? body.sortingOrder : 0;
        }
        foreach (Spot spot in _spots) spot.hit = false;
        foreach (Insect insect in hits) Hit(insect, _from + way * Vector2.Dot((Vector2)insect.GetAimPoint() * GlowArt.PixelsPerTile - _from, way));
        if (onObstacle) Hit(null, _from + way * _length);
        for (int i = _spots.Count - 1; i >= 0; i--)
            if (!_spots[i].hit) Leave(i);
        if (_running) return;
        _running = true;
        SnowdropLights.Add(this);
    }

    private void Hit(Insect insect, Vector2 at)
    {
        Spot own = null;
        foreach (Spot spot in _spots)
            if (ReferenceEquals(spot.on, insect)) { own = spot; break; }
        if (own == null)
        {
            own = _spare.Count > 0 ? _spare.Pop() : new Spot();
            own.on = insect;
            own.age = own.thrownDue = own.sprayDue = own.flicker = 0f;
            _spots.Add(own);
        }
        own.hit = true;
        own.at = at;
    }

    // the beam isn't on it any more
    private void Leave(int which)
    {
        Spot spot = _spots[which];
        SnowdropLights.Give(ref spot.star);
        SnowdropLights.Give(ref spot.ring);
        SnowdropLights.Give(ref spot.lastRing);
        spot.spray?.LetGo();
        spot.spray = null;
        spot.on = null;
        _spots.RemoveAt(which);
        _spare.Push(spot);
    }

    // no target any more
    public void Finish()
    {
        _on = false;
        SnowdropLights.Give(ref _beam);
        _mist?.LetGo();
        _mist = null;
        for (int i = _spots.Count - 1; i >= 0; i--) Leave(i);
    }

    // after he has moved and turned this frame
    public override bool Step(float seconds)
    {
        if (_on && _owner == null) Finish();
        if (!_on) return _running = false;
        float out01 = Mathf.Clamp01(_age / OutSeconds);
        out01 = 1f - (1f - out01) * (1f - out01);
        _beam ??= SnowdropLights.Take(_layer, _order + BeamOrder);
        _beam.Beam(_from, _from + _way * _length, out01, _age);
        Shed(Seen(_length * out01), seconds);
        // it has to get there first
        if (out01 >= 1f)
            foreach (Spot spot in _spots) Show(spot, seconds);
        _age += seconds;
        return true;
    }

    // how much of it can be seen: one that goes on without end leaves the map, and nothing has to come off it out there
    private float Seen(float length)
    {
        Camera view = Camera.main;
        if (view == null) return length;
        Vector2 half = new Vector2(view.orthographicSize * view.aspect, view.orthographicSize) * GlowArt.PixelsPerTile, middle = (Vector2)view.transform.position * GlowArt.PixelsPerTile;
        for (int i = 0; i < 2; i++)
        {
            if (Mathf.Abs(_way[i]) < 0.0001f) continue;
            float edge = (middle[i] + Mathf.Sign(_way[i]) * half[i] - _from[i]) / _way[i];
            if (edge > 0f) length = Mathf.Min(length, edge);
        }
        return length;
    }

    private void Shed(float length, float seconds)
    {
        float share = Mathf.Min(MostTimes, length / For) * seconds;
        Vector2 across = new Vector2(-_way.y, _way.x);
        for (_blowDue += BlowASecond * share; _blowDue >= 1f; _blowDue--)
            SnowdropLights.Blow(Random.value >= 0.3f, _from + _way * (Random.Range(0f, 0.9f) * length) + across * (Random.Range(2f, 11f) * (Random.value < 0.5f ? -1f : 1f)),
                _way * Random.Range(120f, 260f) + new Vector2(0f, Random.Range(-10f, 6f)), Random.Range(0.3f, 1f), Random.Range(0.2f, 0.5f), _layer, _order + BitOrder);
        for (_fallDue += FallASecond * share; _fallDue >= 1f; _fallDue--)
            SnowdropLights.Fall(_from + _way * (Random.value * length) + new Vector2(Random.Range(-2f, 2f), Random.Range(-6f, 6f)), _layer, _order + BitOrder);
        _mist ??= SnowdropLights.Cloud(_layer, _order + MistOrder);
        _mist.way = _way;
        for (_mistDue += MistASecond * share; _mistDue >= 1f; _mistDue--)
            _mist.puffs.Add(_from + _way * (Random.value * length) + new Vector2(0f, -5f), _way * 20f + new Vector2(0f, -Random.Range(14f, 34f)), 1.6f, Random.Range(4f, 8f),
                Random.Range(0.5f, 0.95f), 0.55f);
    }

    private void Show(Spot spot, float seconds)
    {
        int order = _order;
        float angle = Mathf.Atan2(_way.y, _way.x);
        // back along the beam
        for (spot.thrownDue += ThrownASecond * seconds; spot.thrownDue >= 1f; spot.thrownDue--)
        {
            float a = angle + Mathf.PI + Random.Range(-1.35f, 1.35f), fast = Random.Range(40f, 150f);
            SnowdropLights.Throw(spot.at - _way * 8f, new Vector2(Mathf.Cos(a) * fast, Mathf.Sin(a) * fast * 0.8f + 26f), 1.5f, 58f, Random.Range(0.53f, 1.08f),
                Random.Range(0.7f, 1.4f), _layer, order + BitOrder);
        }
        // and on along it
        spot.spray ??= SnowdropLights.Cloud(_layer, order + SprayOrder);
        for (spot.sprayDue += SprayASecond * seconds; spot.sprayDue >= 1f; spot.sprayDue--)
        {
            float a = angle + Random.Range(-1.1f, 1.1f), fast = Random.Range(50f, 130f);
            spot.spray.puffs.Add(spot.at + new Vector2(0f, Random.Range(-4f, 4f)), new Vector2(Mathf.Cos(a) * fast, Mathf.Sin(a) * fast + 10f), 3f, Random.Range(4f, 8f),
                Random.Range(0.25f, 0.5f), 0.9f);
        }

        float since = Mathf.Repeat(spot.age, RingEvery);
        spot.ring ??= SnowdropLights.Take(_layer, order + RingOrder);
        Ring(spot.ring, spot.at, since);
        // the one before is still there for a moment
        spot.lastRing ??= SnowdropLights.Take(_layer, order + RingOrder);
        if (spot.age >= RingEvery && since + RingEvery < RingSeconds) Ring(spot.lastRing, spot.at, since + RingEvery);
        else spot.lastRing.Hide();

        spot.flicker -= seconds;
        if (spot.flicker <= 0f)
        {
            spot.flicker = Mathf.Max(0f, spot.flicker + 1f / FlickersASecond);
            spot.big = 20f * (0.85f + 0.25f * Random.value);
            spot.turn = Random.Range(0f, Mathf.PI * 2f);
            spot.bright = 0.16f + 0.2f * Random.value;
        }
        spot.star ??= SnowdropLights.Take(_layer, order + StarOrder);
        spot.star.Star(spot.at, spot.big, 6f, spot.turn, spot.bright);
        spot.age += seconds;
    }

    private static void Ring(IcePiece ring, Vector2 at, float since)
    {
        float v = since / RingSeconds;
        ring.Ring(at, 4.8f + 15.2f * (1f - (1f - v) * (1f - v)), Mathf.Lerp(3.5f, 1.1f, v), v);
    }
}
