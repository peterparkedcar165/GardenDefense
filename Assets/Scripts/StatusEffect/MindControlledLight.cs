using System.Collections.Generic;
using UnityEngine;

// what an insect under Mind Control looks like (Tommy, 2027-01-01, GD - Poison Shroom Mind Effects Prompt), on top of its purple tint: a glow,
// a small spiral that turns and bobs over its head, a wave from its mind every 2 seconds and a few sparkles that rise round it. for as
// long as the control lasts, coming and going in a quarter of a second (the prompt's proposal). the light is in MindEffects.hlsl, with
// Tommy's numbers
public class MindControlledLight : BodyShow
{
    private const float Fades = 0.25f, WaveEvery = 2f, WaveLength = 0.8f;
    private const int WaveSquare = 51, SpiralSquare = 29;
    // where its head is, for any insect (the prompt's proposal): this much of how wide it is drawn toward its front, the spiral so many
    // game pixels over its top, and the wave this much of how high it is under it
    private const float HeadAcross = 0.2f, SpiralOver = 2f, WaveDown = 0.27f;
    private const int SparklesBehind = 1, WaveOrder = 6, SpiralOrder = 7, SparklesFront = 8;

    // its sparkles: once out they are on their own
    private const float ASecond = 2f, Wide = 24f, Under = 14f, Over = 10f, Sway = 1.2f;
    private struct Sparkle { public Vector2 at; public float speed, age, life, phase, sways; public int kind; public bool front; }

    private static readonly Dictionary<Entity, MindControlledLight> running = new Dictionary<Entity, MindControlledLight>();

    private readonly List<Sparkle> _sparkles = new List<Sparkle>();
    private Entity _on;
    private BodySpot _spot;
    private float _time, _there, _due;
    private bool _ends;

    // the level is gone, and its lights with it (BodyLights)
    public static void Forget() => running.Clear();

    // it is his from now on
    public static void Hold(Entity on)
    {
        if (on == null || running.ContainsKey(on)) return;
        MindControlledLight light = new MindControlledLight { _on = on, _spot = BodyLights.Hold(on) };
        running[on] = light;
        BodyLights.Add(light);
    }

    public override bool Step(float seconds)
    {
        _time += seconds;
        if (!_ends && (!Rhodiola.Alive(_on) || _on.GetEffect<MindControlledEffect>() == null))
        {
            _ends = true;
            running.Remove(_on);
        }
        _there = Mathf.Clamp01(_there + (_ends ? -seconds : seconds) / Fades);
        for (int i = _sparkles.Count - 1; i >= 0; i--)
        {
            Sparkle one = _sparkles[i];
            one.age += seconds;
            one.at.y += one.speed * seconds;
            one.phase += one.sways * seconds;
            if (one.age < one.life) { _sparkles[i] = one; continue; }
            _sparkles[i] = _sparkles[_sparkles.Count - 1];
            _sparkles.RemoveAt(_sparkles.Count - 1);
        }
        if (!_ends)
            for (_due += ASecond * seconds; _due >= 1f; _due -= 1f)
                _sparkles.Add(new Sparkle
                {
                    at = _spot.Middle + new Vector2(0.5f + Random.Range(-Wide, Wide), 0.5f + Random.Range(-Under, Over)), speed = Random.Range(8f, 22f),
                    life = Random.Range(0.7f, 1.4f), phase = Random.value, sways = Random.Range(0.5f, 1f), kind = MindLook.Kind(), front = Random.value < 0.5f,
                });
        return !_ends || _there > 0f || _sparkles.Count > 0;
    }

    public override void Draw()
    {
        foreach (Sparkle one in _sparkles)
        {
            float v = one.age / one.life;
            Vector2 at = one.at + new Vector2(Sway * Mathf.Sin(one.phase * 2f * Mathf.PI), 0f);
            MindLook.Sparkle(_spot, one.kind, 10f * MindLook.Ease(v / 0.2f) * MindLook.Ease((1f - v) / 0.5f), at, one.front, one.front ? SparklesFront : SparklesBehind);
        }
        if (_there <= 0f) return;
        // MindControlledGlow and MindControlledBob in MindEffects.hlsl
        _spot.Glow(_there * 0.8f * (0.72f + 0.28f * Mathf.Sin(_time * 2.6f)));
        Vector2 size = _spot.Size;
        float across = Mathf.Round(_spot.Faces * HeadAcross * size.x), bob = Mathf.Floor(1.7f + 1.2f * Mathf.Sin(_time * 2.4f));
        float wave = Mathf.Repeat(_time, WaveEvery);
        if (wave < WaveLength)
            Fade(MindLook.Draw(_spot, MindLook.ControlledWave, WaveOrder, WaveSquare, WaveSquare, _time, wave, 0f, 1f, new Vector2(across, Mathf.Round(size.y * (0.5f - WaveDown)))));
        Fade(MindLook.Draw(_spot, MindLook.ControlledSpiral, SpiralOrder, SpiralSquare, SpiralSquare, _time, 0f, 0f, 1f, new Vector2(across, Mathf.Round(size.y * 0.5f) + SpiralOver + bob)));
    }

    private void Fade(PixelLight light)
    {
        if (light != null) light.drawn.color = new Color(1f, 1f, 1f, _there);
    }

    public override void End() => BodyLights.Release(ref _spot);
}
