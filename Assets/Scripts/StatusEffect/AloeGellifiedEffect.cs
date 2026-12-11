using UnityEngine;

// a plant or friendly minion standing in an aloe vera's puddle (Tommy, 2026-12-11: her own effect, not Hydrated; it heals
// and cools, no Heat Resistance). only her puddles give it (AloePuddle): every 0.1 s to everything in one, lasting
// 0.15 s, so it ends just after the target steps out or the puddle dries up. while it lasts it heals her puddle healing a
// second (Regenerative, in 0.5 s ticks on the shared over time timing) and cools a plant her puddle cooling a second,
// down to 10 (never warming a cold one). a renewal keeps the one instance, its tick and its place, with the newest numbers.
// source stackable (Tommy, 2026-12-11): one from each aloe vera, so several of hers count once but two aloe veras add up
public class AloeGellifiedEffect : StatusEffect
{
    public const float Lasts = 0.15f;
    public const float RenewEvery = 0.1f;
    public const string TextColor = "#7CD992";
    private const float TickInterval = 0.5f;
    private const float CoolsDownTo = 10f;
    private static readonly EffectTag[] RegenTags = { EffectTag.Regenerative };

    private float _healPerSecond;
    private float _coolingPerSecond;
    private readonly OverTimeTicker _ticks = new OverTimeTicker(TickInterval);

    public float HealPerSecond => _healPerSecond;
    public float CoolingPerSecond => _coolingPerSecond;

    public AloeGellifiedEffect(Entity target, Entity source, float healPerSecond, float coolingPerSecond)
        : base(target, Lasts, 1, source)
    {
        effectType = Type.positive;
        elementalType = ElementalType.Water;
        durationIsFinal = true;
        tags = RegenTags;
        sourceStackable = true;
        _healPerSecond = healPerSecond;
        _coolingPerSecond = coolingPerSecond;
    }

    // her puddle gives it again: another 0.15 s, with the numbers of her puddle that covers the target best now
    public void Renew(float healPerSecond, float coolingPerSecond)
    {
        duration = Lasts;
        _healPerSecond = healPerSecond;
        _coolingPerSecond = coolingPerSecond;
    }

    public override void OnApply() { }
    public override void OnExpire() { }

    public override void OnReapply(StatusEffect previous)
    {
        if (previous is AloeGellifiedEffect old) _ticks.CarryFrom(old._ticks);
    }

    public override void OnTick(float deltaTime)
    {
        if (target is Plant plant && plant.temperature > CoolsDownTo)
            plant.temperature = Mathf.Max(plant.temperature - _coolingPerSecond * deltaTime, CoolsDownTo);

        int due = _ticks.Advance(deltaTime);
        for (int i = 0; i < due; i++) HealTarget(_healPerSecond * TickInterval);
    }

    public override void OnNaturalExpire()
    {
        float share = _ticks.LeftoverShare(duration);
        if (share > 0.0001f) HealTarget(_healPerSecond * TickInterval * share);
    }

    public override string GetName() => $"<color={TextColor}><b>Aloe Gellified</b></color>";
    public override string GetDescription() =>
        $"In an Aloe Vera's puddle: healing <color=green><b>{_healPerSecond:0.#}</b></color> Health a second" +
        (target is Plant ? $" and cooling <color=#4FC3F7><b>{_coolingPerSecond:0.#}°</b></color> a second, down to <color=green><b>{CoolsDownTo:0}°</b></color>." : ".");
}
