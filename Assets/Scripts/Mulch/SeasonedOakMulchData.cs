using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "SeasonedOakMulch", menuName = "Scriptable Objects/Mulch/Seasoned Oak")]
public class SeasonedOakMulchData : MulchData
{
    [Tooltip("Defense this plant starts at, on top of its own")]
    [FormerlySerializedAs("startArmor")] public TierValue startDefense = new TierValue(-30f, -30f, -30f);
    [Tooltip("Defense gained each step")]
    [FormerlySerializedAs("armorPerStep")] public TierValue defensePerStep = TierValue.Scaled(1f);
    [Tooltip("seconds alive between steps")]
    public float stepInterval = 4f;
    [Tooltip("the climb stops when the total bonus (the start plus everything gained) reaches this")]
    [FormerlySerializedAs("maxArmor")] public TierValue maxDefense = new TierValue(30f, 45f, 60f);

    public override MulchEffect CreateEffect(MulchItem item) => new SeasonedOakMulchEffect(this, item);

    public override string GetDescription(MulchItem item)
    {
        MulchTier r = item.rarity;
        string defense = Kw("Defense", DefenseColor);
        float start = startDefense.Get(r);
        string opening = start < 0f ? $"Reduce {defense} by {Red((-start).ToString("0.#"))}, but gain"
            : start > 0f ? $"Increase {defense} by {Green(start.ToString("0.#"))}, and gain"
            : "Gain";
        return $"{opening} {Green(defensePerStep.Get(r).ToString("0.#"))} {defense} every {Green(stepInterval.ToString("0.#"))} seconds, " +
            $"until the total bonus reaches {Green(maxDefense.Get(r).ToString("0.#"))}.";
    }

    // defense it can gain at a rarity before the total bonus hits the cap
    public float MaxGain(MulchTier r) => Mathf.Max(0f, maxDefense.Get(r) - startDefense.Get(r));

    // the total bonus with this much defense gained so far
    public float DefenseWithGain(MulchTier r, float gained) => Mathf.Min(maxDefense.Get(r), startDefense.Get(r) + gained);
}
