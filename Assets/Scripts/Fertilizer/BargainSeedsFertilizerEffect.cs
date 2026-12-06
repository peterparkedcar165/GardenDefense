// the discount belongs to a wave number (GameManager.currentWave), so the rest period after a wave
// still counts as that wave: one cheap plant per wave, and a new one the moment the next wave
// starts. the placement phase before wave 1 counts as wave 0
public class BargainSeedsFertilizerEffect : FertilizerEffect
{
    private readonly BargainSeedsFertilizerData typedData;
    private int usedOnWave = -1;
    // the plant that got this wave's discount
    private Plant discounted;

    public BargainSeedsFertilizerEffect(BargainSeedsFertilizerData data) : base(data)
    {
        typedData = data;
    }

    private static int CurrentWave => GameManager.instance != null ? GameManager.instance.currentWave : 0;
    private bool Available => usedOnWave != CurrentWave;

    public override void Activate()
    {
        usedOnWave = -1;
        discounted = null;
    }

    public override void Deactivate() {}

    public override float PlacementDiscount => Available ? typedData.discountShare : 0f;

    public override string GetStatus() => Available ? "Discount ready this wave" : "Discount used this wave";

    public override void OnPlantBought(Plant plant)
    {
        if (!Available) return;
        usedOnWave = CurrentWave;
        discounted = plant;
    }

    // the discounted plant uprooted in the setup phase gets back what it cost (the price after the discount),
    // so its purchase is undone and the discount comes back too: the next plant placed gets it as the wave's
    // first (Tommy, 2026-11-28). uprooted later (half back) it stays used
    public override void OnPlantUprooted(Plant plant, bool fullRefund)
    {
        if (!fullRefund || plant == null || plant != discounted || usedOnWave != CurrentWave) return;
        usedOnWave = -1;
        discounted = null;
    }
}
