using UnityEngine;

// a plant past its comfort on a Hot or Cold level (Tommy, 2026-12-10, GD - Temperature Rework Prompt): Overheated above
// it, Frostbitten below it. both scale evenly with how far past comfort the plant is and are full at 20 degrees past.
// Plant.UpdateTemperature puts one on, tells it every frame how far past (SetDegreesPast) and takes it off back in comfort,
// so it never stacks and never runs out; the level's climate, so no ward blocks or reflects it (StatusEffect.climate)
public abstract class ClimateEffect : StatusEffect
{
    public const float FullAt = 20f;

    // how far past comfort, in tenths of a degree, so the stats are worked out again ten times a degree, not every frame
    protected float degreesPast;

    protected ClimateEffect(Entity target, ElementalType element)
        : base(target, float.MaxValue, 1, null)
    {
        effectType = Type.negative;
        elementalType = element;
        durationIsFinal = true;
        climate = true;
    }

    public float DegreesPast => degreesPast;

    public void SetDegreesPast(float degrees)
    {
        float d = Mathf.Clamp(Mathf.Round(degrees * 10f) / 10f, 0f, FullAt);
        if (Mathf.Approximately(d, degreesPast)) return;
        degreesPast = d;
        Apply(d);
    }

    // the share of the full penalty at this many degrees past comfort
    protected static float Share(float degrees) => Mathf.Clamp01(degrees / FullAt);

    protected abstract void Apply(float degrees);

    public override void OnApply() { }
    public override void OnExpire() => Apply(0f);

    // the plant's comfort, for the texts
    protected string ComfortText()
    {
        Plant plant = target as Plant;
        return plant == null ? "" : $"Comfort: <color=green><b>{plant.comfortMin:0}°</b></color> to <color=green><b>{plant.comfortMax:0}°</b></color>. ";
    }
}
