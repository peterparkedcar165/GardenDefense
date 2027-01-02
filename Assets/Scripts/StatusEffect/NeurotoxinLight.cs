using System.Collections.Generic;
using UnityEngine;

// what the Poison Shroom's Neurotoxin looks like on an insect (Tommy, 2027-01-01, GD - Poison Shroom Mind Effects Prompt: "i would love to
// have particles for Neurotoxin"): veins over its skin, a glow, 18 spores that circle it, and with every tick a pulse and a ring. one on an
// insect however many of him poison it (the prompt's proposal), for as long as it has any Neurotoxin: adding or refreshing it never starts
// it over. the light is in MindEffects.hlsl, with Tommy's numbers
public class NeurotoxinLight : BodyShow
{
    private const float Comes = 0.3f, Goes = 0.25f, RingLength = 0.45f;
    private const int RingSquare = 79;
    // behind the insect under its glow, and in front of it
    private const int BehindOrder = 0, FrontOrder = 2, RingOrder = 3;

    // where they circle, for an insect of any size: this much of how wide it is drawn to either side, and this much of that up and down
    // (36 and 15 px on the Scout Ant, as Tommy saved it; the rest is the prompt's proposal)
    private const float Wide = 0.58f, Flat = 0.42f, Over = 2f, Bob = 4f;
    private const string SporeSheet = "PoisonShroom/NeurotoxinSpores";
    private const int SporeHangs = 1, Lights = 10;

    private readonly struct Spore
    {
        public readonly float speed, far, twinkle;
        // of the sheet: purple big, purple small, green big, green small
        public readonly int kind;
        public Spore(float speed, float far, float twinkle, bool big, bool green)
        {
            this.speed = speed;
            this.far = far;
            this.twinkle = twinkle;
            kind = (green ? 2 : 0) + (big ? 0 : 1);
        }
    }

    private static readonly Spore[] Spores =
    {
        new Spore(1.019f, 0.699f, 5.224f, false, false), new Spore(0.963f, 0.932f, 4.983f, false, false), new Spore(0.857f, 0.864f, 4.53f, false, false),
        new Spore(0.567f, 0.877f, 3.287f, true, false), new Spore(0.522f, 0.928f, 3.096f, false, false), new Spore(0.671f, 0.985f, 3.731f, false, false),
        new Spore(0.803f, 0.867f, 4.299f, true, false), new Spore(1.092f, 0.703f, 5.539f, true, false), new Spore(0.521f, 0.687f, 3.089f, true, false),
        new Spore(0.732f, 0.829f, 3.996f, true, true), new Spore(1.093f, 0.736f, 5.544f, true, true), new Spore(0.988f, 0.583f, 5.093f, true, false),
        new Spore(1.008f, 0.769f, 5.177f, false, false), new Spore(1.088f, 0.895f, 5.521f, false, true), new Spore(1.177f, 0.645f, 5.901f, true, false),
        new Spore(0.994f, 0.963f, 5.116f, false, true), new Spore(0.738f, 0.637f, 4.019f, false, true), new Spore(0.713f, 0.905f, 3.911f, false, false),
    };

    private static readonly Dictionary<Entity, NeurotoxinLight> running = new Dictionary<Entity, NeurotoxinLight>();
    private static readonly Stack<NeurotoxinLight> spare = new Stack<NeurotoxinLight>();

    private Entity _on;
    private BodySpot _spot;
    // seconds since it began, since the last tick, and since it ended; how much of it was there as it did
    private float _time, _sinceTick, _gone, _had;
    private bool _ends;

    public static void Load() => GlowArt.Sheet(SporeSheet);
    // the level is gone, and its lights with it (BodyLights)
    public static void Forget() => running.Clear();

    // Neurotoxin was put on it, again or for the first time
    public static void Hold(Entity on)
    {
        if (on == null || running.ContainsKey(on)) return;
        NeurotoxinLight light = spare.Count > 0 ? spare.Pop() : new NeurotoxinLight();
        light._on = on;
        light._spot = BodyLights.Hold(on);
        light._time = light._gone = 0f;
        light._sinceTick = float.MaxValue;
        light._ends = false;
        running[on] = light;
        BodyLights.Add(light);
    }

    // one of its ticks hurts it right now
    public static void Ticked(Entity on)
    {
        if (!ReferenceEquals(on, null) && running.TryGetValue(on, out NeurotoxinLight light)) light._sinceTick = 0f;
    }

    private float There => _ends ? _had * (1f - MindLook.Ease(_gone / Goes)) : MindLook.Ease(_time / Comes);

    public override bool Step(float seconds)
    {
        _time += seconds;
        if (_sinceTick < RingLength + 1f) _sinceTick += seconds;
        if (!_ends && (!Rhodiola.Alive(_on) || _on.GetEffect<NeurotoxinEffect>() == null))
        {
            _had = There;
            _ends = true;
            // what is put on it from now on comes up anew
            running.Remove(_on);
        }
        if (_ends) _gone += seconds;
        return !_ends || _gone < Goes;
    }

    public override void Draw()
    {
        float there = There, pulse = Pulse(_sinceTick);
        // NeurotoxinGlow in MindEffects.hlsl
        _spot.Glow(there * (0.42f + 0.12f * Mathf.Sin(_time * 3f) + pulse * 0.6f));
        _spot.Skin(_time, there, pulse);
        if (_sinceTick < RingLength)
            MindLook.Draw(_spot, MindLook.NeurotoxinRing, RingOrder, RingSquare, RingSquare, _time, _sinceTick, 0f, 1f);

        Sprite[] cells = GlowArt.Sheet(SporeSheet);
        Vector2 middle = _spot.Middle + new Vector2(0.5f, 0.5f);
        float wide = _spot.Size.x * Wide, high = wide * Flat;
        for (int q = 0; q < Spores.Length; q++)
        {
            Spore spore = Spores[q];
            int lit = Mathf.RoundToInt(Lights * there * (0.6f + 0.4f * (0.55f + 0.45f * Mathf.Sin(_time * spore.twinkle + 2f * q))));
            if (lit <= 0) continue;
            float a = q * 2.4f + _time * spore.speed, near = Mathf.Sin(a);
            Vector2 at = middle + new Vector2(Mathf.Cos(a) * wide * spore.far, Over - near * high * spore.far - Mathf.Sin(2f * _time + q) * Bob);
            _spot.Spark(cells, spore.kind * Lights + Mathf.Min(Lights, lit) - 1, at, SporeHangs, near >= 0f, near >= 0f ? FrontOrder : BehindOrder);
        }
    }

    // NeurotoxinPulse in MindEffects.hlsl
    private static float Pulse(float since)
    {
        float z = 1f - Mathf.Clamp01(since / 0.5f);
        return z * z * 0.6f;
    }

    public override void End()
    {
        BodyLights.Release(ref _spot);
        _on = null;
        spare.Push(this);
    }
}
