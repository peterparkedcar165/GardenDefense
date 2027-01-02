using System.Collections.Generic;
using UnityEngine;

// the cast of Mind Control (Tommy, 2027-01-01, GD - Poison Shroom Mind Effects Prompt, in the place of its rings of 2026-12-26): threads from
// him to the insect, a spiral behind it, three rings that close on it, and its body warped and purple, until it is his at HisAt; on him the
// glow, his eyes and three rings that open. Hive Mind's second insect gets all of what is on the insect as well. one whose cast is broken
// off is let go of in LetsGo seconds, its thread with it (the prompt's proposal). the threads, the spiral and the rings on the insect go by
// its head (BodySpot.Head, GD - Poison Shroom Head Prompt, 2027-01-02). the light is in MindEffects.hlsl, with Tommy's numbers
public class MindCast : BodyShow
{
    // seconds from the cast until the insect is his (MIND_HIS there), and until all of it is over
    public const float HisAt = 0.9f;
    private const float Ends = 1.45f, LetsGo = 0.2f, TintComes = 0.25f;
    private const int Rings = 3, ClosingSquare = 93, OpeningSquare = 95, SpiralSquare = 57;
    private const float OverHisMiddle = 4f;
    // in game pixels: where the threads leave him and reach the insect, toward the other and over his middle and its head, and the room round them
    private const float FromHim = 14f, FromHimUp = 2f, ToIt = 6f, ToItUp = 4f, ThreadRoom = 16f;
    private const int SpiralOrder = 5, ThreadOrder = 3, RingOrder = 4;

    private class Target
    {
        public Insect insect;
        public BodySpot spot;
        public bool dropped;
        public float since;
    }

    private static readonly Stack<MindCast> spare = new Stack<MindCast>();

    private PoisonShroom _from;
    private BodySpot _him;
    private readonly List<Target> _targets = new List<Target>();
    private float _time;

    public static MindCast Begin(PoisonShroom from, List<Insect> insects)
    {
        MindCast cast = spare.Count > 0 ? spare.Pop() : new MindCast();
        cast._from = from;
        cast._him = BodyLights.Hold(from);
        cast._time = 0f;
        foreach (Insect insect in insects) cast._targets.Add(new Target { insect = insect, spot = BodyLights.Hold(insect) });
        BodyLights.Add(cast);
        return cast;
    }

    // it came to nothing on this one
    public void Drop(Insect insect)
    {
        foreach (Target target in _targets)
            if (ReferenceEquals(target.insect, insect)) target.dropped = true;
    }

    public override bool Step(float seconds)
    {
        bool he = _from != null && _from.IsAlive;
        // it waits with him, and no longer once the insect is his
        if (!he || !_from.IsFrozenSolid || _time >= HisAt) _time += seconds;
        bool any = false;
        foreach (Target target in _targets)
        {
            if (!he && _time < HisAt) target.dropped = true;
            if (target.dropped) target.since += seconds;
            any |= target.dropped ? target.since < LetsGo : _time < Ends;
        }
        return any;
    }

    public override void Draw()
    {
        if (_from != null && _from.IsAlive)
        {
            float held = 0f;
            foreach (Target target in _targets) held = Mathf.Max(held, Left(target));
            _him.Glow(held * Mathf.Min(1f, _time / 0.12f) * (1f - MindLook.Ease((_time - 0.95f) / 0.45f)));
            for (int i = 0; i < Rings; i++)
                Fade(MindLook.Draw(_him, MindLook.CastOpening, RingOrder, OpeningSquare, OpeningSquare, _time, i, 0f, 1f, new Vector2(0f, OverHisMiddle)), held);
        }
        foreach (Target target in _targets)
        {
            float left = Left(target);
            if (left <= 0f) continue;
            BodySpot spot = target.spot;
            float grip = _time < HisAt ? MindLook.Ease(_time / 0.5f) : 1f - MindLook.Ease((_time - HisAt) / 0.5f);
            Fade(MindLook.Draw(spot, MindLook.CastSpiral, SpiralOrder, SpiralSquare, SpiralSquare, _time, 0f, 0f, 1f, MindLook.AtHead(spot), false), left);
            spot.Glow(grip * left);
            if (grip > 0f) spot.Grip(grip * left, _time, (_time < HisAt ? 0.75f : 0.8f) * grip * left);
            // the tint it wears as his fades in
            if (_time >= HisAt) spot.TintShare((_time - HisAt) / TintComes);
            Fade(Thread(spot), left);
            for (int i = 0; i < Rings; i++)
                Fade(MindLook.Draw(spot, MindLook.CastClosing, RingOrder, ClosingSquare, ClosingSquare, _time, i, 0f, 1f, MindLook.AtHead(spot)), left);
        }
    }

    private static float Left(Target target) => target.dropped ? Mathf.Clamp01(1f - target.since / LetsGo) : 1f;

    // one that is hidden with its body stays hidden
    private static void Fade(PixelLight light, float left)
    {
        if (light != null) light.drawn.color = new Color(1f, 1f, 1f, left);
    }

    // drawn with what is on the insect, over its body
    private PixelLight Thread(BodySpot spot)
    {
        Vector2 half = new Vector2(0.5f, 0.5f), his = _him.Middle + half, its = spot.Head + half, way = (its - his).normalized;
        Vector2 from = his + way * FromHim + Vector2.up * FromHimUp, to = its - way * ToIt + Vector2.up * ToItUp;
        Vector2 low = Whole(Vector2.Min(from, to)) - Vector2.one * ThreadRoom, high = Whole(Vector2.Max(from, to)) + Vector2.one * (ThreadRoom + 1f);
        return MindLook.Thread(spot, ThreadOrder, low, high - low, from - low, to - low, _time);
    }

    private static Vector2 Whole(Vector2 at) => new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y));

    // MindCastEyes in MindEffects.hlsl: how bright his eyes are, so many seconds after the cast
    public static float Eyes(float since) => Mathf.Clamp01(since / 0.12f) * (1f - MindLook.Ease((since - 0.8f) / 0.3f));

    public override void End()
    {
        foreach (Target target in _targets) BodyLights.Release(ref target.spot);
        _targets.Clear();
        BodyLights.Release(ref _him);
        _from = null;
        spare.Push(this);
    }
}
