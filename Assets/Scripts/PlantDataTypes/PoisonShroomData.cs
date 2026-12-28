using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "PoisonShroomData", menuName = "Scriptable Objects/PlantData/PoisonShroom")]
public class PoisonShroomData : PlantData
{
    [Tooltip("seconds between him unleashing his attack, with its sound (attackSound), and it hitting the target (Tommy, 2026-12-25: 0.4)")]
    public float attackHitDelay = 0.4f;
    [Tooltip("seconds Neurotoxin lasts, started over by every hit, or added on with the Plant Growth choice Mind Torture (Tommy, 2026-12-25: 6)")]
    [FormerlySerializedAs("baseToxinDuration")]
    public float baseNeurotoxinDuration = 6f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 6f;
    public float path1AttackSpeedPerLevel = 0.06f;
    public float path1AttackRangePerLevel = 0.1f;

    [Header("Path 2 Scaling (Neurotoxin)")]
    [Tooltip("Magic Damage of a Neurotoxin tick, one a second (quicker with Plant Growth), whatever his Attack Damage (Tommy, 2026-12-27: 24, it was 16)")]
    public float baseNeurotoxinDamage = 24f;
    [Tooltip("added to it per Passive level (Tommy, 2026-12-27: 12, it was 8)")]
    public float path2NeurotoxinDamagePerLevel = 12f;
    [Tooltip("share of his Magic Power a tick deals on top (Tommy, 2026-12-26: it scales with magic power; 15% is Claude's number, proposal, the same as the Sunflower's Sunray and the Dandelion's Cyclone)")]
    public float neurotoxinMagicPowerScaling = 0.15f;
    [Tooltip("share of the insect's CURRENT health every Neurotoxin tick deals on top (Tommy, 2026-12-26: 1.2%)")]
    public float baseNeurotoxinHealthShare = 0.012f;
    [Tooltip("added to that share per Passive level (Tommy, 2026-12-26: 0.4%)")]
    public float path2NeurotoxinHealthSharePerLevel = 0.004f;

    [Header("Contagion (part of his Passive)")]
    [Tooltip("how many of the nearest insects a dying insect's Neurotoxin spreads to (Tommy, 2026-12-26: 1; his Passive's text says the nearest insect, so change it too if this goes up)")]
    public int contagionTargets = 1;
    [Tooltip("how far from the dying insect they can be, in tiles (Tommy: 1.5)")]
    [FormerlySerializedAs("baseContagionRange")]
    public float contagionRange = 1.5f;

    [Header("Path 2 Max Level")]
    [Tooltip("base internal cooldown of the Poison primers he puts on insects at his max Passive level, in seconds, in place of the usual 10 (Tommy, 2026-12-27: 4)")]
    public float maxPassivePrimerCooldown = 4f;

    [Header("Path 3 (Mind Control)")]
    [Tooltip("how many insects can be under Mind Control at once, every Poison Shroom's counted together; with that many the skill can't be cast (Tommy, 2026-12-28: 2; it was 3)")]
    public int maxControlled = 2;
    [Tooltip("Attack Damage the insect he turns gets per Skill level (Claude's number, proposal: 10%)")]
    public float path3ControlledAttackPerLevel = 0.1f;
    [Tooltip("Max Health the insect he turns gets whatever his Skill level (Tommy, 2026-12-27: 50%)")]
    public float baseControlledHealthBonus = 0.5f;
    [Tooltip("Max Health it gets on top per Skill level (Tommy, 2026-12-27: 25%, it was 10%)")]
    public float path3ControlledHealthPerLevel = 0.25f;
    [Tooltip("seconds each Skill level takes off his base Skill Cooldown (Tommy, 2026-12-27: 2)")]
    public float path3CooldownReductionPerLevel = 2f;
}
