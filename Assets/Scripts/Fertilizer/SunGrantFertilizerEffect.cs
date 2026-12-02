// pays its sun once, on pick
public class SunGrantFertilizerEffect : FertilizerEffect
{
    private readonly SunGrantFertilizerData typedData;

    public SunGrantFertilizerEffect(SunGrantFertilizerData data) : base(data)
    {
        typedData = data;
    }

    public override void Activate()
    {
        int sun = typedData.SunToGive;
        if (sun > 0)
            GameManager.instance?.AddSun(sun);
    }

    public override void Deactivate() {}
}
