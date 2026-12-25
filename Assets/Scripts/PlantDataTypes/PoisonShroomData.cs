using UnityEngine;

[CreateAssetMenu(fileName = "PoisonShroomData", menuName = "Scriptable Objects/PlantData/PoisonShroom")]
public class PoisonShroomData : PlantData
{
    [Tooltip("seconds between him unleashing his attack, with its sound (attackSound), and it hitting the target (Tommy, 2026-12-25: 0.4)")]
    public float attackHitDelay = 0.4f;
    [Tooltip("seconds Toxin lasts, started again by every new stack (Claude's number, proposal, 2026-12-25; Toxic Spore lasted 3)")]
    public float baseToxinDuration = 6f;
    [Tooltip("most Toxin stacks one insect carries from one Poison Shroom (Tommy, 2026-12-25: 5)")]
    public int maxToxinStacks = 5;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 8f;
    public float path1AttackSpeedPerLevel = 0.08f;
    public float path1AttackRangePerLevel = 0.1f;

    [Header("Path 2 Scaling (Contagion)")]
    [Tooltip("share of the insect's CURRENT health one Toxin stack deals a second (Tommy, 2026-12-25: 0.3%)")]
    public float basePercentHealthPerStack = 0.003f;
    [Tooltip("added to that share per Passive level (Claude's number, proposal)")]
    public float path2PercentHealthPerStackPerLevel = 0.001f;
    [Tooltip("how many of the nearest insects a dying insect's Toxin stacks jump to (Tommy: 2)")]
    public int contagionTargets = 2;
    [Tooltip("how far from the dying insect they can be, in tiles (Tommy: 1.5)")]
    public float baseContagionRange = 1.5f;
    [Tooltip("added to that range per Passive level (Claude's number, proposal)")]
    public float path2ContagionRangePerLevel = 0.25f;

    [Header("Path 2 Max Level (Confusion)")]
    [Tooltip("seconds an insect at the Toxin cap is Confused, walking back along its path (Tommy, 2026-12-25: 1.5)")]
    public float confusionDuration = 1.5f;
    [Tooltip("seconds before the same insect can be Confused again (Tommy: 8)")]
    public float confusionCooldown = 8f;
    [Tooltip("a boss isn't Confused but slowed by this much for as long (the prompt's, proposal: 50%)")]
    public float confusionBossSlow = 0.5f;

    [Header("Path 3 (Mind Control)")]
    [Tooltip("how many insects can be under his Mind Control at once; one more and the one turned first dies (the prompt's, proposal)")]
    public int maxControlled = 3;
    [Tooltip("Attack Damage the insect he turns gets per Skill level (Claude's number, proposal: 10%)")]
    public float path3ControlledAttackPerLevel = 0.1f;
    [Tooltip("Max Health the insect he turns gets per Skill level (Claude's number, proposal: 10%)")]
    public float path3ControlledHealthPerLevel = 0.1f;
}
