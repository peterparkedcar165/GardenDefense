using System.Collections;
using UnityEngine;

// its plant climbs on its own clock, kept in Plant.mulchCarry so a death and a revival that brings
// the mulch back carries it over (DeadPlantRecord copies it). only a living plant's clock runs. the
// defense itself is a defenseAdder delta, checked every frame. the climb shows in the mulch's tooltip
// (GetStatus; Tommy, 2026-11-22: it was a status effect on the plant before)
public class SeasonedOakMulchEffect : MulchEffect
{
    private const string GainedKey = "seasonedOak.gained";
    private const string TimerKey = "seasonedOak.timer";

    private readonly SeasonedOakMulchData typedData;
    private float appliedDefense;
    private Coroutine routine;

    public SeasonedOakMulchEffect(SeasonedOakMulchData data, MulchItem item) : base(item)
    {
        typedData = data;
    }

    public override void Activate()
    {
        StopOnOwner(ref routine);
        routine = StartOnOwner(Run());
    }

    public override void Deactivate()
    {
        StopOnOwner(ref routine);
        if (Owner != null) Owner.defenseAdder -= appliedDefense;
        appliedDefense = 0f;
    }

    // the defense bonus now, and the next step while it's still climbing
    public override string GetStatus()
    {
        if (Owner == null) return null;
        float gained = Owner.mulchCarry.TryGetValue(GainedKey, out float savedGain) ? savedGain : 0f;
        float defense = typedData.DefenseWithGain(Rarity, gained);
        float max = typedData.maxDefense.Get(Rarity);
        string now = defense < 0f ? $"{defense:0.#}" : $"+{defense:0.#}";
        if (defense >= max) return $"Defense bonus: {now}, fully seasoned";
        float timer = Owner.mulchCarry.TryGetValue(TimerKey, out float savedTimer) ? savedTimer : 0f;
        float next = Mathf.Max(0f, typedData.stepInterval - timer);
        return $"Defense bonus: {now}\n+{typedData.defensePerStep.Get(Rarity):0.#} in {next:0}s, up to +{max:0.#}";
    }

    private IEnumerator Run()
    {
        while (true)
        {
            Step(Time.deltaTime);
            yield return null;
        }
    }

    // the defense gained so far is what's kept (Tommy, 2026-11-21): a merge to a higher rarity carries
    // on from it at the new step and up to the new cap, instead of recounting the steps
    private void Step(float deltaTime)
    {
        if (!OwnerAlive) return;
        float maxGain = typedData.MaxGain(Rarity);
        float perStep = typedData.defensePerStep.Get(Rarity);
        float gained = Owner.mulchCarry.TryGetValue(GainedKey, out float savedGain) ? savedGain : 0f;
        if (gained < maxGain && typedData.stepInterval > 0f && perStep > 0f)
        {
            float timer = (Owner.mulchCarry.TryGetValue(TimerKey, out float savedTimer) ? savedTimer : 0f) + deltaTime;
            while (timer >= typedData.stepInterval && gained < maxGain)
            {
                timer -= typedData.stepInterval;
                gained = Mathf.Min(maxGain, gained + perStep);
            }
            Owner.mulchCarry[GainedKey] = gained;
            Owner.mulchCarry[TimerKey] = gained < maxGain ? timer : 0f;
        }

        float wanted = typedData.DefenseWithGain(Rarity, gained);
        if (!Mathf.Approximately(appliedDefense, wanted))
        {
            Owner.defenseAdder += wanted - appliedDefense;
            appliedDefense = wanted;
        }
    }

}
