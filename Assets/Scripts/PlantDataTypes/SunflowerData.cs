using UnityEngine;

[CreateAssetMenu(fileName = "SunflowerData", menuName = "Scriptable Objects/PlantData/Sunflower")]
public class SunflowerData : PlantData
{
    public int baseSunGenerated;
    public float baseSunrayDPS;
    public float baseCooldownReductionPerHit = 0.35f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 5f;
    public float path1AttackSpeedPerLevel = 0.05f;

    [Header("Path 2 Scaling")]
    // Sun generation interval is fixed (see basePassiveCooldown on the base SO) - Path 2 only
    // grows the amount generated per production, not the cadence
    public int path2SunPerLevel = 3;
    public float path2CooldownReductionPerLevel = 0.03f;

    [Header("Path 3 Scaling")]
    public float path3SunrayDPSPerLevel = 15f;
    public float path3SkillDurationPerLevel = 0.5f;
    // the Sunray's size is its damage area's diameter (Tommy, 2026-11-26: diameter, not radius), in tiles. its beam and its rings are
    // drawn for each Skill level's area, 1.5 to 2.1 across (SunrayLight, Tommy, 2027-01-01), so other numbers here need new pictures.
    // the base PlantData.baseSkillRadius isn't used for Sunflower
    [Tooltip("the Sunray's damage area across, in tiles, at Skill level 0. its pictures are drawn for 1.5")]
    public float baseSunrayDiameter = 1.5f;
    [Tooltip("tiles the damage area's diameter grows a Skill level. its pictures are drawn for 0.1")]
    [UnityEngine.Serialization.FormerlySerializedAs("path3RadiusPerLevel")]
    public float path3DiameterPerLevel = 0.1f;

    [Header("Sunray Audio")]
    [Tooltip("played this many seconds before the sunray actually appears (not the skill activation sound)")]
    public SoundEffect sunraySpawnSound;
    [Tooltip("how long before the sunray appears its spawn sound plays")]
    public float sunraySpawnLeadTime = 0.1f;
    [Tooltip("loops for as long as the sunray is active, until sunrayEndLeadTime before it expires")]
    public SoundEffect sunrayLoopSound;
    [Tooltip("played once, sunrayEndLeadTime before the sunray expires")]
    public SoundEffect sunrayEndSound;
    [Tooltip("how long before the sunray expires the loop sound stops and the end sound plays")]
    public float sunrayEndLeadTime = 0.2f;

    // the little sun she throws up as she casts (Tommy, 2027-01-01, SunflowerSun). both play as fast as the game runs
    [Header("Little Sun Audio")]
    [Tooltip("as the ball appears in front of her")]
    public SoundEffect sunSummonSound;
    [Tooltip("swells just before her leaves go up, so it is loud as the ball leaves")]
    public SoundEffect sunThrowSound;
}
