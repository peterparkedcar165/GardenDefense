using UnityEngine;

[CreateAssetMenu(fileName = "BargainSeedsFertilizer", menuName = "Scriptable Objects/Fertilizer/Bargain Seeds")]
public class BargainSeedsFertilizerData : FertilizerData
{
    // its paper bag icon's symbol, the mulches' categories (proposal, Tommy, 2026-11-24: a cheaper plant is sun saved)
    protected override MulchSymbol DefaultSymbol => MulchSymbol.Sun;

    // half price (Tommy, 2026-12-06: 50%, so the dearest plant is the one worth placing first; it was a flat 15, then 25,
    // Sun off)
    [Tooltip("share of its price taken off the first plant placed each wave, 0.5 is half price")]
    [Range(0f, 1f)] public float discountShare = 0.5f;

    public override FertilizerEffect CreateEffect() => new BargainSeedsFertilizerEffect(this);

    public override string GetDescription() =>
        $"The first plant placed each wave costs {Green($"{discountShare * 100f:0.#}%")} less {SunLabel}.";
}
