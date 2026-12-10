using System.Collections.Generic;
using UnityEngine;

// frozen solid (Tommy, 2026-12-10, GD - Temperature Rework Prompt): a plant whose temperature reaches the bottom (-10)
// freezes until it is warmed back above 0 (Plant.UpdateTemperature). a stun that also stops its skill (a hard crowd
// control, so Plant.IsStunned and IsSilenced), every plant included, Ice ones too; its cooldowns keep ticking; no cold
// damage while frozen (FrostbittenEffect). not the Ice reaction's Freeze. it pauses rather than cancels: every animator on
// the plant stops on its frame and goes on from there on thaw, its timed attack steps wait with it (Plant.WaitUnfrozen),
// and so does a channel in progress. the level's climate, so no ward blocks it
public class FrozenSolidEffect : HardCrowdControl
{
    public const float ThawAbove = 0f;
    // the icy look on the plant's body while frozen (Claude's pick)
    private static readonly Color IceTint = new Color(0.6f, 0.85f, 1f, 1f);

    private readonly List<Animator> animators = new List<Animator>();
    private readonly List<float> speeds = new List<float>();
    private SpriteRenderer body;
    private Color bodyColor;

    public FrozenSolidEffect(Entity target) : base(target, float.MaxValue, 1, null)
    {
        duration = float.MaxValue;
        effectType = Type.negative;
        elementalType = ElementalType.Ice;
        durationIsFinal = true;
        climate = true;
    }

    public override void OnApply()
    {
        base.OnApply();
        foreach (Animator a in target.GetComponentsInChildren<Animator>())
        {
            animators.Add(a);
            speeds.Add(a.speed);
            a.speed = 0f;
        }
        body = (target as Plant)?.MainRenderer;
        if (body != null)
        {
            bodyColor = body.color;
            body.color = bodyColor * IceTint;
        }
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Frozen Solid", new Color(0f, 1f, 1f));
    }

    public override void OnTick(float deltaTime)
    {
        // a channel in progress keeps its time for after the thaw
        ChannelingEffect channel = target.GetEffect<ChannelingEffect>();
        if (channel != null) channel.duration += deltaTime;
        // an animator something set going again while frozen: that speed is the one it gets back on thaw
        for (int i = 0; i < animators.Count; i++)
        {
            Animator a = animators[i];
            if (a == null || a.speed == 0f) continue;
            speeds[i] = a.speed;
            a.speed = 0f;
        }
    }

    public override void OnExpire()
    {
        base.OnExpire();
        for (int i = 0; i < animators.Count; i++)
            if (animators[i] != null) animators[i].speed = speeds[i];
        animators.Clear();
        speeds.Clear();
        if (body != null) body.color = bodyColor;
    }

    public override string GetName() => "<color=#00FFFF><b>Frozen Solid</b></color>";
    public override string GetDescription() =>
        $"Frozen at <color=#00FFFF><b>{Plant.TemperatureFloor:0}°</b></color>: can't attack or cast its skill, its cooldowns still tick, " +
        $"and every attack and animation waits where it was. No cold damage while frozen. Thaws above <color=green><b>{ThawAbove:0}°</b></color>.";
}
