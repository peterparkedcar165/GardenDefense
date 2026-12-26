using UnityEngine;

public class Snail : Insect
{
    private SnailData SData => data as SnailData;

    private float DefenseBonusWhileShielded       => SData?.defenseBonusWhileShielded     ?? 175f;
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

    // its shell's Defense is this one bonus (Tommy, 2026-12-26: 175; it was 225 here and 150 more from ShieldEffect). the
    // speed a shield costs it is ShieldEffect's
    public override string GetAbilityDescription() =>
        $"Whenever the {ColoredName(this)} is <color=grey><b>Shielded</b></color>, it gains <color=#00CED1><b>{DefenseBonusWhileShielded:F0} Defense</b></color> " +
        $"and loses <color=red><b>{ShieldEffect.SnailShellSpeedLoss:0.##} Movement Speed</b></color>, " +
        $"otherwise, it gains <color=green><b>{MoveSpeedBonusWhileUnshielded * 100f:F0}% Movement Speed</b></color>.\n\n" +
        $"Spawns <color=grey><b>Shielded</b></color> for <color=grey><b>{(data != null ? data.startingShield : 0f):F0}</b></color>.";
}
