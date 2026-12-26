using UnityEngine;

public class Snail : Insect
{
    private SnailData SData => data as SnailData;

    private float DefenseBonusWhileShielded       => SData?.defenseBonusWhileShielded       ?? 150f;
    private float MoveSpeedBonusWhileUnshielded => SData?.moveSpeedBonusWhileUnshielded  ?? 0.5f;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
    }

    public override void UpdateStats()
    {
        bool shielded = HasEffect<ShieldEffect>();
        float defenseBonus     = shielded ? DefenseBonusWhileShielded       : 0f;
        float moveSpeedBonus = shielded ? 0f : MoveSpeedBonusWhileUnshielded;
        defenseAdder += defenseBonus;
        movementSpeedMultiplier += moveSpeedBonus;
        base.UpdateStats();
        defenseAdder -= defenseBonus;
        movementSpeedMultiplier -= moveSpeedBonus;
    }

    // a shield gives its own shell defense and slow on top of this one (ShieldEffect), so the text adds them
    // (Tommy, 2026-12-02: texts match the code)
    public override string GetAbilityDescription() =>
        $"Whenever the {ColoredName(this)} is <color=grey><b>Shielded</b></color>, it gains <color=#00CED1><b>{DefenseBonusWhileShielded + ShieldEffect.SnailShellDefense:F0} Armor</b></color> " +
        $"and loses <color=red><b>{ShieldEffect.SnailShellSpeedLoss:0.##} Movement Speed</b></color>, " +
        $"otherwise, it gains <color=green><b>{MoveSpeedBonusWhileUnshielded * 100f:F0}% Movement Speed</b></color>.\n\n" +
        $"Spawns <color=grey><b>Shielded</b></color> for <color=grey><b>{(data != null ? data.startingShield : 0f):F0}</b></color>.";
}
