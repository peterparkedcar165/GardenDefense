// Twin Pod on its plant: counts the attacks it fires (Plant.TwinPodAfterAttack, from the Shooter's and the Lobber's own
// attack, so a damage over time tick or a splash is never one), and once it has counted its number the next attack also
// fires at another insect, then the count starts over. that extra shot isn't counted. with no other insect in range the
// charge waits for the next attack that has one
public class TwinPodMulchEffect : MulchEffect
{
    private readonly TwinPodMulchData typedData;
    private int attacks;
    // twin shots fired this level
    private int twins;

    public TwinPodMulchEffect(TwinPodMulchData data, MulchItem item) : base(item)
    {
        typedData = data;
    }

    // nothing to start: its plant calls it after every attack
    public override void Activate() {}
    public override void Deactivate() {}

    private int Every => System.Math.Max(1, VI(typedData.everyAttacks));

    // the next attack also fires at another insect
    public bool Charged => attacks >= Every;

    public void CountAttack()
    {
        if (!Charged) attacks++;
    }

    public void Spend()
    {
        attacks = 0;
        twins++;
    }

    public override string GetStatus()
    {
        string next = Charged ? "Next attack: twin shot" : $"Twin shot in {Every - attacks + 1} attacks";
        return $"{next}\nTwin shots: {twins}";
    }
}
