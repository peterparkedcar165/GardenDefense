using UnityEngine;

// fertile start: offered on every level, always first in its list (Tommy, 2026-11-21). the sun
// lands the moment the fertilizer is picked
[CreateAssetMenu(fileName = "SunGrantFertilizer", menuName = "Scriptable Objects/Fertilizer/Sun Grant")]
public class SunGrantFertilizerData : FertilizerData
{
    // its paper bag icon's symbol, the mulches' categories (proposal, Tommy, 2026-11-24: sun at the start)
    protected override MulchSymbol DefaultSymbol => MulchSymbol.Sun;

    [Tooltip("Sun given the moment this fertilizer is picked, at least")]
    public int sunAmount = 60;
    [Tooltip("or this share of the level's starting Sun, whichever is higher (Tommy, 2026-12-02: 60 Sun or 20%)")]
    public float startSunShare = 0.2f;

    // the Sun it gives on this level: the flat amount or the share of the level's starting Sun, whichever is higher. the
    // description always names that flat number, never the share (Tommy); with no level (Discoveries), the flat amount
    public int SunToGive
    {
        get
        {
            LevelConfig config = ProceduralLevel.CurrentConfig;
            int share = config != null ? Mathf.RoundToInt(config.startSunCount * Mathf.Max(0f, startSunShare)) : 0;
            return Mathf.Max(sunAmount, share);
        }
    }

    public override FertilizerEffect CreateEffect() => new SunGrantFertilizerEffect(this);

    public override string GetDescription() =>
        $"Start the level with {Green(SunToGive.ToString())} additional {SunLabel}.";
}
