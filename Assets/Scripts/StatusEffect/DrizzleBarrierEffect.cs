using UnityEngine;

// the aloe vera's max Skill level bonus: her Hydrating Tsunami's overhealing on a plant becomes this shield (Tommy,
// 2026-12-11; Soothing Rain's before), up to her data's drizzleBarrierCap
public class DrizzleBarrierEffect : ShieldEffect
{
    private const float DefaultCap = 120f;
    private const float BaseDuration = 16f;
    private readonly float _scaledDuration;
    private readonly float _cap;

    public DrizzleBarrierEffect(Entity target, AloeVera source)
        : base(target, BaseDuration * (1f + source.skillDurationMultiplier) + source.skillDurationAdder, 1, source, 0f)
    {
        _scaledDuration = BaseDuration * (1f + source.skillDurationMultiplier) + source.skillDurationAdder;
        _cap = (source.data as AloeVeraData)?.drizzleBarrierCap ?? DefaultCap;
        elementalType = ElementalType.Water;
    }

    public void RefreshDuration() => duration = _scaledDuration;

    public void AddShield(float overflow)
    {
        float added = Mathf.Min(overflow, _cap - amount);
        if (added <= 0f) return;
        amount += added;
        ShieldIndicator.Spawn(target.transform.position, added);
    }

    public override void OnTick(float deltaTime)
    {
        if (WeatherManager.instance?.temperature == TemperatureType.Hot && target is Plant plant)
            plant.temperature = Mathf.Min(plant.temperature, 10f);
    }

    protected override float ShieldCap => _cap;
    protected override string GetShieldDetails() => "Shielded and protected from hot weather.";

    public override string GetName() => "<color=#4FC3F7><b>Drizzle Barrier</b></color>";
}
