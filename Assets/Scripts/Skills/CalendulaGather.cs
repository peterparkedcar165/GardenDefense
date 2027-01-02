using UnityEngine;

// the fire the Calendula gathers (Tommy, 2027-01-01, GD - Calendula Fire Prompt: "i like the golden breath the most"): the flame in her
// lantern, the stream from it to her hand, the flame on her hand that grows from it and goes out as she blows, and their light on her.
// where its pieces are is CalendulaFire.cs, where her hands are is hers (Calendula.HandPixel). it waits while she is Frozen Solid, as her
// blow does, and goes with her. one each, used again for every attack
public class CalendulaGather : BodyShow
{
    private const int LitOrder = 3, FireOrder = 30;
    // the lantern hangs at her side for the first 6 frames of her clip
    private const int LanternFrames = 6;
    private static readonly Vector2 Flow = new Vector2(0f, 46f);
    private const float Ragged = 0.6f;
    private static readonly int HandId = Shader.PropertyToID("_Hand"), LanternId = Shader.PropertyToID("_Lantern");
    private static Material litLook;

    private readonly Calendula her;
    private BodySpot _on;
    private Vector2 _from;
    // in her clip's own seconds: how far into it she is, and when she stops gathering, blows, and has blown
    private float _t, _speed, _frameRate, _gather, _blow, _breath;

    public CalendulaGather(Calendula her) => this.her = her;

    // from when her attack starts until she would have blown, whether she does or not
    public bool Burns => _on != null;

    public static void Load()
    {
        FireKind.Calendula.Load();
        GlowArt.Sheet("Calendula/CalendulaPetal");
        if (litLook == null) litLook = Resources.Load<Material>("CalendulaLit");
    }

    // speed: how much faster her clip plays than it was made. the rest in the clip's own seconds
    public void Begin(float speed, float frameRate, float gather, float blow, float breath)
    {
        _t = 0f;
        _speed = speed;
        _frameRate = frameRate;
        _gather = gather;
        _blow = blow;
        _breath = breath;
        if (_on != null) return;
        _on = BodyLights.Hold(her);
        Vector3 at = her.transform.position * GlowArt.PixelsPerTile;
        _from = new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y));
        BodyLights.Add(this);
    }

    public override bool Step(float seconds)
    {
        if (!Rhodiola.Alive(her)) return false;
        if (!her.IsFrozenSolid) _t += seconds * _speed;
        return _t < _blow + _breath;
    }

    public override void Draw()
    {
        FireKind kind = FireKind.Calendula;
        if (kind.Look == null || !Rhodiola.Alive(her)) return;
        int frame = Mathf.FloorToInt(_t * _frameRate), count = 0;
        bool hangs = frame < LanternFrames;
        Vector2 lantern = her.LanternPixel(frame) - _from, hand = her.HandPixel(frame) - _from;
        float grown = CalendulaFire.Grown(_t, _blow, _breath);

        if (litLook != null)
        {
            PixelLight lit = _on.OverBody(litLook, true, LitOrder, 1, 0f, 0f, out Vector2 low);
            if (lit != null)
            {
                Vector2 away = _from - low;
                float burns = hangs ? 0.8f * Smooth((_t + 0.05f) / 0.12f) * (1f - Smooth((_t - _gather) / 0.3f)) : 0f;
                lit.look.SetVector(HandId, new Vector4(hand.x + away.x, hand.y + 7.2f + away.y, 12.6f + 12f * grown, 0.9f * grown * (0.88f + 0.12f * Mathf.Sin(_t * 13.6f))));
                lit.look.SetVector(LanternId, new Vector4(lantern.x + away.x, lantern.y + away.y, 22f, burns));
            }
        }

        if (hangs) count = CalendulaFire.Lantern(kind.list, count, lantern, _t, _gather);
        count = CalendulaFire.Stream(kind.list, count, lantern, hand, grown, _t, _gather);
        count = CalendulaFire.Hand(kind.list, count, hand, grown, _t);
        if (!kind.Box(count, out Vector2 corner, out Vector2 size)) return;
        kind.Fill(_on.Light(kind.Look, true, FireOrder, _from + corner, size, count, _t), corner, Flow, Ragged);
    }

    private static float Smooth(float z) => Mathf.SmoothStep(0f, 1f, z);

    public override void End() => BodyLights.Release(ref _on);
}
