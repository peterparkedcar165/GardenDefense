using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "PoisonShroomData", menuName = "Scriptable Objects/PlantData/PoisonShroom")]
public class PoisonShroomData : PlantData
{
    [Tooltip("seconds between him unleashing his attack, with its sound (attackSound), and it hitting the target (Tommy, 2026-12-25: 0.4)")]
    public float attackHitDelay = 0.4f;
    [Tooltip("seconds Neurotoxin lasts, started over by every hit (Tommy, 2026-12-25: 6)")]
    [FormerlySerializedAs("baseToxinDuration")]
    public float baseNeurotoxinDuration = 6f;
    [Tooltip("a Neurotoxin tick, one a second, deals his Attack Damage divided by this, whatever the duration (Tommy, 2026-12-25: 6)")]
    public float neurotoxinDamageDivisor = 6f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 4f;
    public float path1AttackSpeedPerLevel = 0.08f;
    public float path1AttackRangePerLevel = 0.1f;

    [Header("Path 2 Scaling (Neurotoxin's Current Health damage)")]
    [Tooltip("share of the insect's CURRENT health every Neurotoxin tick deals on top (Claude's number, proposal, 2026-12-25: 1.5%, what his Toxin dealt at 5 stacks of Tommy's 0.3%)")]
    public float baseNeurotoxinHealthShare = 0.015f;
    [Tooltip("added to that share per Passive level (Claude's number, proposal: 0.5%, the same way)")]
    public float path2NeurotoxinHealthSharePerLevel = 0.005f;

    [Header("Path 2 Max Level (Contagion)")]
    [Tooltip("how many of the nearest insects a dying insect's Neurotoxin spreads to (Tommy, 2026-12-26: 1; his max Passive text says the nearest insect, so change it too if this goes up)")]
    public int contagionTargets = 1;
    [Tooltip("how far from the dying insect they can be, in tiles (Tommy: 1.5)")]
    [FormerlySerializedAs("baseContagionRange")]
    public float contagionRange = 1.5f;

    [Header("Path 3 (Mind Control)")]
    [Tooltip("how many insects can be under his Mind Control at once; one more and the one turned first dies (the prompt's, proposal)")]
    public int maxControlled = 3;
    [Tooltip("Attack Damage the insect he turns gets per Skill level (Claude's number, proposal: 10%)")]
    public float path3ControlledAttackPerLevel = 0.1f;
    [Tooltip("Max Health the insect he turns gets per Skill level (Claude's number, proposal: 10%)")]
    public float path3ControlledHealthPerLevel = 0.1f;
}
