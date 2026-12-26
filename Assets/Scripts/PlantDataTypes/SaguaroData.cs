using UnityEngine;
using UnityEngine.Serialization;

// the saguaro's kit (Tommy, 2026-12-03, his saguaro rework prompt): club swing, the passive that takes his
// neighbours' physical damage, and home run. numbers not set by Tommy are Claude's (proposal)
[CreateAssetMenu(fileName = "SaguaroData", menuName = "Scriptable Objects/PlantData/Saguaro")]
public class SaguaroData : PlantData
{
    [Header("Club Swing")]
    // every hit deals attack damage plus this share of his defense
    [FormerlySerializedAs("baseArmorScalingPercent")] public float baseDefenseScalingPercent = 0.35f;
    // each hit stuns this long (Tommy: 0.1 s)
    public float swingStunDuration = 0.1f;

    [Header("Path 1 Scaling")]
    [FormerlySerializedAs("path1ArmorScalingPerLevel")] public float path1DefenseScalingPerLevel = 0.05f;
    [FormerlySerializedAs("path1ArmorPerLevel")] public float path1DefensePerLevel = 8f;
    // level 5 (Tommy): an extra hit of this share of his defense, and this share of what his attacks deal as a shield on
    // himself, up to this share of his max health
    [FormerlySerializedAs("path1MaxArmorHitPercent")] public float path1MaxDefenseHitPercent = 0.15f;
    public float path1MaxShieldPercent = 0.1f;
    public float path1MaxShieldCapPercent = 0.35f;

    [Header("Passive")]
    // he taunts the insects in his attack range every tauntInterval seconds while his health is above tauntMinHealth
    // of his max, each taunt lasting tauntDuration (proposal)
    public float tauntInterval = 4f;
    public float tauntDuration = 2f;
    public float tauntMinHealth = 0.25f;
    // taking physical damage cuts this much off his attack cooldown (Tommy: 0.1 s)
    public float cooldownCutOnHit = 0.1f;
    // and hits back at whoever dealt it for this share of his defense as poison damage (proposal)
    [FormerlySerializedAs("baseRetaliationArmorPercent")] public float baseRetaliationDefensePercent = 0.2f;

    [Header("Path 2 Scaling")]
    public float path2HealthPerLevel = 70f;
    public float path2RetaliationPerLevel = 0.04f;

    [Header("Home Run")]
    // the slam, then the swing: shares of attack damage and of defense (proposal)
    public float slamDamagePercent = 1f;
    [FormerlySerializedAs("slamArmorPercent")] public float slamDefensePercent = 0.5f;
    public float swingDamagePercent = 1.5f;
    [FormerlySerializedAs("swingArmorPercent")] public float swingDefensePercent = 0.75f;
    // seconds an insect stays up after the slam (Tommy, 2026-12-04: 1.5 s, was 2); the launch speed
    // is worked out from it (Saguaro.KnockUpForce), and tenacity shortens it. it lands hard: fall damage and its stun
    public float knockUpAirTime = 1.5f;
    // seconds from the slam to the swing (Tommy, 2026-12-04: 0.8 s, was 1), just past the top of the knock up
    public float swingDelay = 0.8f;
    // the swing knocks every walking insect up again (Tommy, 2026-12-04: hit like a baseball by a bat): from wherever
    // it is in the air, it flies this many seconds in an arc to its landing tile and lands hard (proposal)
    public float batAirTime = 1.2f;
    // tiles the swing knocks an insect away (Tommy, 2026-12-04: 12, was 3)
    public float knockbackTiles = 12f;

    [Header("Path 3 Scaling")]
    // added to both hits' share of attack damage per level
    public float path3DamagePerLevel = 0.1f;
    public float path3KnockbackPerLevel = 0.25f;
}
