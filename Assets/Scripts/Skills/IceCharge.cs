using UnityEngine;

// what gathers round him as he charges his Ice Beam (Tommy's Ice Beam 1, 2027-01-02, GD - Snowdrop Ice Prompt): flakes and sparkles drawn in over
// his head and then to the ball in his hands, rings that close in, a snowflake over him, and the light of the ball as it grows. it goes by
// how far into his wind up he is (Snowdrop.ChargeTime). one for each of them, used again for every cast
public class IceCharge : IceShow
{
    private const float OverHim = 62f, RingsAt = 60f, ToBallFrom = 0.9f, RingEvery = 0.3f, Whole = 1.3f;
    private const int Rings = 4;

    private readonly Snowdrop _by;
    private readonly SnowdropLights.Point _over = new SnowdropLights.Point(), _ball = new SnowdropLights.Point();
    private IcePiece _flake, _light;
    private float _due, _clock;
    private int _rings;
    private bool _running;

    public IceCharge(Snowdrop by) => _by = by;

    public void Begin()
    {
        _due = _clock = 0f;
        _rings = 0;
        if (_running) return;
        _running = true;
        SnowdropLights.Add(this);
    }

    public override bool Step(float seconds)
    {
        float t = _by != null && _by.IsAlive ? _by.ChargeTime : -1f;
        SpriteRenderer body = t >= 0f ? _by.MainRenderer : null;
        if (body == null)
        {
            SnowdropLights.Give(ref _flake);
            SnowdropLights.Give(ref _light);
            return _running = false;
        }
        int layer = body.sortingLayerID, order = body.sortingOrder;
        Vector2 feet = (Vector2)_by.Feet * GlowArt.PixelsPerTile;
        _over.at = feet + new Vector2(0f, OverHim - 4f * Mathf.Min(1f, t));
        _ball.at = (Vector2)_by.BallSpot * GlowArt.PixelsPerTile;
        // it all waits while he is frozen solid, as his body does
        if (_by.IsFrozenSolid) return true;
        _clock += seconds;

        if (t >= 0.05f && t <= 1.22f)
            for (_due += 70f * (0.4f + t) * seconds; _due >= 1f; _due--)
                SnowdropLights.DrawIn(t < ToBallFrom ? _over : _ball, Random.value >= 0.45f, Random.Range(23f, 46f), Random.Range(0.6f, 2f), Random.Range(0.2f, 1f),
                    Random.Range(0.3f, 0.55f), layer, order + 4);
        // the last two close in on the ball
        for (; _rings < Rings && t >= RingEvery * (_rings + 1); _rings++)
            SnowdropLights.Play(SnowdropLights.Flash.ChargeRing, _rings < 2 ? feet + new Vector2(0f, RingsAt) : _ball.at, layer, order + 2);

        if (t >= 0.1f)
        {
            float q = (t - 0.1f) / 1.2f;
            _flake ??= SnowdropLights.Take(layer, order + 1);
            _flake.Flake(feet + new Vector2(0f, OverHim), 23f * Mathf.SmoothStep(0f, 1f, 1.5f * q), 1.5f * _clock, 1.6f, 0.9f * Mathf.Clamp01((Whole - t) / 0.25f), 1f,
                Mathf.SmoothStep(0f, 1f, 2.2f * q));
        }
        if (t >= 0.95f)
        {
            _light ??= SnowdropLights.Take(layer, order + 3);
            _light.Spot(_ball.at, 8f * Mathf.SmoothStep(0f, 1f, (t - 0.95f) / 0.35f) + 5f, 0.6f);
        }
        return true;
    }
}
