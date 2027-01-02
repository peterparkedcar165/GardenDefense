using System.Collections.Generic;
using UnityEngine;

// what the Poison Shroom's attack looks like (Tommy, 2027-01-01, GD - Poison Shroom Confusion Prompt: "the attack is a purple psychic
// attack on the target, similar to Confusion in pokemon"; "honestly love the Confusion attack"): his mind takes hold of the insect, its
// body warps and turns purple with a glow round it, two rings close on it and sparkles are drawn in, and a burst as the hit lands. on
// him the glow, and two rings that open. only for the eye: the insect walks on and bites as ever ("actually let's remove the airborne
// effect from the attack"). the two more insects of Crowd Control get one smaller ring, a smaller burst and a weaker glow, without the
// warp and the sparkles ("maybe we could have a smaller circle on them?"; the rest of it is the prompt's proposal). the rings, the burst and
// the sparkles are round its head (BodySpot.Head, GD - Poison Shroom Head Prompt, 2027-01-02). all its light is in
// MindLight.hlsl, with Tommy's numbers. the wait until the hit is his own (PoisonShroomData.attackHitDelay), and holds with him while he
// is Frozen Solid
public class MindAttack : BodyShow
{
    // seconds it takes to let go again after the hit, and how long the burst takes
    private const float LetsGo = 0.45f, BurstLength = 0.38f;
    private const float CrowdSize = 0.6f;
    private const int Closing = 2, Opening = 2, ClosingSquare = 93, OpeningSquare = 107, BurstSquare = 101;
    private const float OverHisMiddle = 4f, HisGlowComes = 0.12f, HisGlowStays = 0.3f, HisGlowGoes = 0.45f;
    // on the insect, in front of its copy
    private const int RingOrder = 3, BurstOrder = 4, SparkleOrder = 5;

    // the sparkles that are drawn in, evenly until 0.29 s, and those thrown out at the hit
    private const int In = 19, Out = 34;
    private const float InOver = 0.29f, OutFrom = 6f, OutDrag = 3.2f;

    private enum State { Coming, Landed, Over }

    // one insect he attacks
    private class Target
    {
        public Insect insect;
        public BodySpot spot;
        public float size;
        // the one he attacked, not one of the crowd, and one the hit landed on in the place of another, which only gets the burst
        public bool main, burstOnly;
        public State state;
        public float since;
    }

    private struct InSparkle { public float born, life, angle, far, turns; public int kind; }
    private struct OutSparkle { public Vector2 at, speed; public float age, life; public int kind; }

    private static readonly Stack<MindAttack> spare = new Stack<MindAttack>();
    private static readonly Stack<Target> spareTargets = new Stack<Target>();

    private PoisonShroom _from;
    private BodySpot _him;
    private readonly List<Target> _targets = new List<Target>();
    private readonly InSparkle[] _in = new InSparkle[In];
    private readonly OutSparkle[] _out = new OutSparkle[Out];
    private BodySpot _outOn;
    private float _time, _hit, _hisTime;
    private bool _over;

    // hit: seconds until the hit lands. crowd: null without Crowd Control
    public static MindAttack Begin(PoisonShroom from, Insect insect, List<Insect> crowd, float hit)
    {
        MindAttack attack = spare.Count > 0 ? spare.Pop() : new MindAttack();
        attack._from = from;
        attack._him = BodyLights.Hold(from);
        attack._hit = Mathf.Max(0.01f, hit);
        attack._time = attack._hisTime = 0f;
        attack._over = false;
        attack.Aim(insect, 1f, true);
        if (crowd != null) foreach (Insect other in crowd) attack.Aim(other, CrowdSize, false);
        for (int i = 0; i < In; i++)
        {
            float born = InOver * i / (In - 1);
            attack._in[i] = new InSparkle
            {
                born = born, life = Mathf.Max(0.06f, (attack._hit - born) * Random.Range(0.75f, 1f)), angle = Random.value * 2f * Mathf.PI,
                far = Random.Range(30f, 60f), turns = Random.Range(0.8f, 1.7f), kind = MindLook.Kind(),
            };
        }
        BodyLights.Add(attack);
        return attack;
    }

    private Target Aim(Insect insect, float size, bool main)
    {
        Target target = spareTargets.Count > 0 ? spareTargets.Pop() : new Target();
        target.insect = insect;
        target.spot = BodyLights.Hold(insect);
        target.size = size;
        target.main = main;
        target.burstOnly = false;
        target.state = State.Coming;
        target.since = 0f;
        _targets.Add(target);
        return target;
    }

    // his hit lands on it right now, before its damage, which may be the end of it
    public void Land(Insect insect)
    {
        Target target = null;
        foreach (Target one in _targets)
            if (one.insect == insect && one.state == State.Coming) { target = one; break; }
        if (target == null)
        {
            target = Aim(insect, 1f, false);
            target.burstOnly = true;
        }
        target.state = State.Landed;
        target.since = 0f;
        if (!target.main || _outOn != null) return;
        _outOn = BodyLights.Hold(insect);
        Vector2 middle = target.spot.Head + new Vector2(0.5f, 0.5f);
        for (int i = 0; i < Out; i++)
        {
            float a = Random.value * 2f * Mathf.PI;
            Vector2 way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            _out[i] = new OutSparkle { at = middle + way * OutFrom, speed = way * Random.Range(50f, 170f), life = Random.Range(0.35f, 0.9f), kind = MindLook.Kind() };
        }
    }

    // the moment of the hit is over: whoever it didn't land on is let go of
    public void Over() => _over = true;

    public override bool Step(float seconds)
    {
        bool he = _from != null && _from.IsAlive, waits = he && _from.IsFrozenSolid;
        if (!he) _over = true;
        if (!waits) { _time = Mathf.Min(_time + seconds, _over ? float.MaxValue : _hit); _hisTime += seconds; }

        // it stays for as long as his hit is still to come (PoisonShroom.HitAfterDelay goes on telling it)
        bool any = !_over || he && _hisTime < Mathf.Max(HisGlowStays + HisGlowGoes, 0.62f);
        foreach (Target target in _targets)
        {
            if (target.state == State.Landed) target.since += seconds;
            // it is gone before the hit, or he is: all of it stops
            else if (target.state == State.Coming && (_over || !PoisonShroom.Exposed(target.insect))) target.state = State.Over;
            any |= target.state == State.Coming || target.state == State.Landed && target.since < LetsGo;
        }
        if (_outOn != null)
            for (int i = 0; i < Out; i++)
            {
                OutSparkle one = _out[i];
                if (one.age >= one.life) continue;
                one.age += seconds;
                one.speed *= Mathf.Max(0f, 1f - OutDrag * seconds);
                one.at += one.speed * seconds;
                _out[i] = one;
                any |= one.age < one.life;
            }
        return any;
    }

    public override void Draw()
    {
        if (_from != null && _from.IsAlive)
        {
            _him.Glow(Mathf.Min(1f, _hisTime / HisGlowComes) * (1f - MindLook.Ease((_hisTime - HisGlowStays) / HisGlowGoes)));
            for (int i = 0; i < Opening; i++)
                MindLook.Draw(_him, MindLook.RingOpening, RingOrder, OpeningSquare, OpeningSquare, _hisTime, i, 0f, 0f, new Vector2(0f, OverHisMiddle));
        }
        foreach (Target target in _targets) Draw(target);
        if (_outOn == null) return;
        for (int i = 0; i < Out; i++)
        {
            OutSparkle one = _out[i];
            if (one.age < one.life) MindLook.Sparkle(_outOn, one.kind, 10f * MindLook.Ease((1f - one.age / one.life) / 0.6f), one.at, true, SparkleOrder);
        }
    }

    private void Draw(Target target)
    {
        if (target.state == State.Over) return;
        bool landed = target.state == State.Landed;
        BodySpot spot = target.spot;
        if (landed && target.since < BurstLength)
            MindLook.Draw(spot, MindLook.Burst, BurstOrder, BurstSquare, BurstSquare, target.since, 0f, 0f, target.size, MindLook.AtHead(spot));
        if (target.burstOnly) return;

        float grip = landed ? 1f - MindLook.Ease(target.since / LetsGo) : MindLook.Ease(_time / _hit);
        float purple = 0.8f * Mathf.Max(grip * 0.85f, landed ? 1f - MindLook.Ease(target.since / LetsGo) : 0f);
        float much = target.main ? 1f : CrowdSize;
        if (grip > 0f)
        {
            spot.Glow(grip * much);
            spot.Grip(target.main ? grip : 0f, landed ? _hit + target.since : _time, purple * much);
        }
        if (landed) return;
        for (int i = 0; i < (target.main ? Closing : 1); i++)
            MindLook.Draw(spot, MindLook.RingClosing, RingOrder, ClosingSquare, ClosingSquare, _time, i, _hit, target.size, MindLook.AtHead(spot));
        if (!target.main) return;
        Vector2 middle = spot.Head + new Vector2(0.5f, 0.5f);
        foreach (InSparkle one in _in)
        {
            float v = (_time - one.born) / one.life;
            if (v < 0f || v >= 1f) continue;
            float far = one.far * (1f - v * v), a = one.angle + v * one.turns;
            MindLook.Sparkle(spot, one.kind, 9.5f * MindLook.Ease(v / 0.25f), middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * far, true, SparkleOrder);
        }
    }

    public override void End()
    {
        foreach (Target target in _targets)
        {
            BodyLights.Release(ref target.spot);
            target.insect = null;
            spareTargets.Push(target);
        }
        _targets.Clear();
        BodyLights.Release(ref _him);
        BodyLights.Release(ref _outOn);
        _from = null;
        spare.Push(this);
    }
}
