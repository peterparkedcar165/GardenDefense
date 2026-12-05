using UnityEngine;

[CreateAssetMenu(fileName = "MarketDayFertilizer", menuName = "Scriptable Objects/Fertilizer/Market Day")]
public class MarketDayFertilizerData : FertilizerData
{
    // its paper bag icon's symbol, the mulches' categories (proposal, Tommy, 2026-11-24: it changes what sun buys)
    protected override MulchSymbol DefaultSymbol => MulchSymbol.Sun;

    [Tooltip("path upgrades cost this much less, e.g. 0.25 = 25% cheaper")]
    public float upgradeCostReduction = 0.15f;
    [Tooltip("placing a plant costs this much more, e.g. 0.25 = 25% more")]
    // 10% (Tommy, 2026-12-05; it was 15%)
    public float placementCostIncrease = 0.1f;

    public override FertilizerEffect CreateEffect() => new MarketDayFertilizerEffect(this);

    public override string GetDescription() =>
        $"Increase plant cost by {Red(Pct(placementCostIncrease))}, but reduce upgrade cost by {Green(Pct(upgradeCostReduction))}.";
}
