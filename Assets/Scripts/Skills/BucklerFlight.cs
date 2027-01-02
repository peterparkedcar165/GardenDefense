using System.Collections.Generic;
using UnityEngine;

// the light round the Acorn Knight's buckler in the air (Tommy, 2027-01-02, GD - Acorn Knight Effects Prompt): on its way out a golden trail, three
// shadows of light, two arcs that spin round it, twinkles and the dust under it, and on its way back to him, once it is gone from the path,
// a shadow of light by itself. what came off it is on its own. drawn right before it and right behind it
public class BucklerFlight : BodyShow
{
    // behind it from the back, then before it
    private const int DustOrder = 0, TrailOrder = 1, GhostOrder = 2, ArcsOrder = 5, TwinkleOrder = 6, GlowOrder = 7;
    private const float GhostEvery = 17f, TrailFar = 100f, TrailShort = 12f, ArcSpin = 22f, TwinklesASecond = 48f, DustASecond = 60f;
    private static readonly float[] ghostStrong = { 0.41f, 0.27f, 0.13f };
    // on its way back: pictures of its spin a second, how high it goes, and its glow
    private const float BackFrames = 24f, BackHigh = 30f, BackGlow = 20f, BackTwinkles = 90f;

    private struct Twinkle { public Vector2 at, speed; public float big, age, life; }

    private static readonly Stack<BucklerFlight> spare = new Stack<BucklerFlight>();

    private LightSpot _on;
    private readonly List<Twinkle> _twinkles = new List<Twinkle>();
    private readonly IcePuffs _dust = new IcePuffs();
    private float _clock, _twinklesDue, _dustDue;

    // on its way out
    private ShieldThrowProjectile _buckler;
    private SpriteRenderer _drawn;
    // the pictures of its spin it showed last, the newest first
    private readonly Sprite[] _spin = new Sprite[4];
    private Vector2 _at;
    // since it was thrown or last struck an insect
    private float _flown;
    // which way it flies, as it is drawn
    public Vector2 Way { get; private set; }

    // on its way back
    private AcornKnight _him;
    private Vector2 _from;
    private float _seconds;

    public static BucklerFlight Out(ShieldThrowProjectile buckler, SpriteRenderer drawn, Vector2 way)
    {
        BucklerFlight flight = New(drawn.sortingLayerID, drawn.sortingOrder);
        flight._buckler = buckler;
        flight._drawn = drawn;
        flight.Way = way;
        flight._at = (Vector2)drawn.transform.position * GlowArt.PixelsPerTile;
        flight._flown = 0f;
        for (int i = 0; i < flight._spin.Length; i++) flight._spin[i] = drawn.sprite;
        return flight;
    }

    // from: where the buckler lay, in the world. seconds: until he has it
    public static void Back(AcornKnight him, Vector2 from, float seconds, int sortingLayer, int order)
    {
        BucklerFlight flight = New(sortingLayer, order);
        flight._him = him;
        flight._from = from * GlowArt.PixelsPerTile;
        flight._seconds = seconds;
    }

    private static BucklerFlight New(int sortingLayer, int order)
    {
        BucklerFlight flight = spare.Count > 0 ? spare.Pop() : new BucklerFlight();
        flight._on = BodyLights.Open(sortingLayer, order);
        flight._clock = flight._twinklesDue = flight._dustDue = 0f;
        BodyLights.Add(flight);
        return flight;
    }

    // it struck one and flies on another way: its trail starts anew there
    public void Turned() => _flown = 0f;

    // it is down
    public void Over() => _buckler = null;

    public override bool Step(float seconds)
    {
        _clock += seconds;
        if (_buckler != null) StepOut(seconds);
        else _buckler = null;
        if (_him != null && (!_him.IsAlive || _clock >= _seconds)) _him = null;
        if (_him != null) StepBack(seconds);
        _dust.Step(seconds);
        for (int i = _twinkles.Count - 1; i >= 0; i--)
        {
            Twinkle one = _twinkles[i];
            one.age += seconds;
            one.at += one.speed * seconds;
            if (one.age < one.life) { _twinkles[i] = one; continue; }
            _twinkles[i] = _twinkles[_twinkles.Count - 1];
            _twinkles.RemoveAt(_twinkles.Count - 1);
        }
        return _buckler != null || _him != null || _twinkles.Count > 0 || _dust.Count > 0;
    }

    private void StepOut(float seconds)
    {
        Vector2 at = (Vector2)_drawn.transform.position * GlowArt.PixelsPerTile, went = at - _at;
        if (went.sqrMagnitude > 0.0001f) Way = went.normalized;
        _flown += went.magnitude;
        _at = at;
        if (_drawn.sprite != _spin[0])
        {
            for (int i = _spin.Length - 1; i > 0; i--) _spin[i] = _spin[i - 1];
            _spin[0] = _drawn.sprite;
        }
        Vector2 side = new Vector2(-Way.y, Way.x);
        for (_twinklesDue += TwinklesASecond * seconds; _twinklesDue >= 1f; _twinklesDue--)
            _twinkles.Add(new Twinkle
            {
                at = at - Way * Random.Range(6f, 26f) + side * Random.Range(-9f, 9f), speed = Way * Random.Range(-20f, 60f) + side * Random.Range(-16f, 16f),
                big = Random.Range(0.3f, 1f), life = Random.Range(0.25f, 0.6f)
            });
        // none while it is up after a flyer
        if (_buckler.UpInTheAir) { _dustDue = 0f; return; }
        Vector2 ground = (Vector2)_buckler.transform.position * GlowArt.PixelsPerTile;
        for (_dustDue += DustASecond * seconds; _dustDue >= 1f; _dustDue--)
            _dust.Add(ground - Way * Random.Range(4f, 20f), -Way * Random.Range(10f, 60f) + new Vector2(0f, Random.Range(4f, 20f)), 3f, Random.Range(3f, 6f), Random.Range(0.3f, 0.6f), 0.8f);
    }

    // where it is on its way back
    private Vector2 Returning()
    {
        float u = Mathf.SmoothStep(0f, 1f, _clock / _seconds);
        return Vector2.Lerp(_from, AcornPiece.On(_him, _him.FacesRight, -8f, 26f), u) + new Vector2(0f, BackHigh * Mathf.Sin(Mathf.PI * u));
    }

    private void StepBack(float seconds)
    {
        Vector2 at = Returning();
        for (_twinklesDue += BackTwinkles * seconds; _twinklesDue >= 1f; _twinklesDue--)
            _twinkles.Add(new Twinkle { at = at + Random.insideUnitCircle * 5f, speed = Random.insideUnitCircle * 12f, big = Random.Range(0.3f, 1f), life = Random.Range(0.25f, 0.6f) });
    }

    public override void Draw()
    {
        AcornPiece.Dust(_on, false, DustOrder, _dust, _clock);
        foreach (Twinkle one in _twinkles) AcornPiece.Twinkle(_on, false, TwinkleOrder, one.at, one.big, one.age / one.life);
        if (_buckler != null)
        {
            bool flipped = _drawn.flipX;
            AcornPiece.Trail(_on, TrailOrder, _at, Way, Mathf.Clamp(_flown - TrailShort, 0f, TrailFar));
            for (int i = 0; i < ghostStrong.Length; i++)
                if (_flown >= GhostEvery * (i + 1))
                    AcornPiece.Ghost(_on, false, GhostOrder + ghostStrong.Length - 1 - i, _spin[i + 1], _at - Way * (GhostEvery * (i + 1)), flipped, 0.9f, ghostStrong[i]);
            AcornPiece.Arcs(_on, false, ArcsOrder, _at, ArcSpin * _clock, flipped);
            AcornPiece.Arcs(_on, true, ArcsOrder, _at, ArcSpin * _clock, flipped);
        }
        else if (_him != null)
        {
            Vector2 at = Returning();
            Sprite[] spin = _him.BucklerSpin;
            AcornPiece.Spot(_on, false, GlowOrder, at, BackGlow, 0.8f);
            if (spin != null && spin.Length > 0)
                AcornPiece.Ghost(_on, true, GhostOrder, spin[Mathf.FloorToInt(_clock * BackFrames) % spin.Length], at, _him.transform.position.x * GlowArt.PixelsPerTile > _from.x, 1f, 0.9f);
        }
    }

    public override void End()
    {
        BodyLights.Close(ref _on);
        _drawn = null;
        spare.Push(this);
    }
}
