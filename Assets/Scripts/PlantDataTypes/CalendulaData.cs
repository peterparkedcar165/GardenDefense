using UnityEngine;

// the Calendula's numbers (her kit reworked by Tommy, 2026-12-01, GD - Calendula Rework Prompt): the blow, her light and
// golden wisp, and the wisp she sends with Floral Glow
[CreateAssetMenu(fileName = "CalendulaData", menuName = "Scriptable Objects/PlantData/Calendula")]
public class CalendulaData : PlantData
{
    [Header("Attack: the blow")]
    [Tooltip("the cone her flame fills, in degrees, aimed at her target and as long as her attack range")]
    public float baseConeAngle = 30f;
    [Tooltip("seconds a flame of her breath takes to the end of its way: lower is faster")]
    public float blowFlameTime = 0.4f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 4f;
    public float path1AttackSpeedPerLevel = 0.02f;
    public float path1ConeAnglePerLevel = 3f;

    [Header("Passive: light and the golden wisp")]
    [Tooltip("her light's radius as a share of her attack range, before the path 2 levels")]
    public float baseLightShare = 1f;
    [Tooltip("the Magic Armor her wisp gives her (and the plant her sent wisp guards)")]
    public float baseWispMagicArmor = 12f;
    [Tooltip("the backfire bolt's damage, Fire Magic counter damage at the insect that hit with direct Magic damage")]
    public float baseBoltDamage = 36f;
    [Tooltip("seconds between the hit and the bolt")]
    public float backfireDelay = 0.5f;
    [Tooltip("tiles a second what her wisps shoot flies, 300 pixels (Tommy, 2027-01-01; 9 before)")]
    public float boltSpeed = 4.69f;

    [Header("Golden wisps: the embers they shed")]
    [Tooltip("embers a second a wisp sheds while it circles a plant")]
    public float wispEmbersPerSecond = 10f;
    [Tooltip("embers a second a wisp sheds while it flies to the plant it will guard")]
    public float wispEmbersFlyingPerSecond = 30f;
    [Tooltip("seconds an ember lasts")]
    public float wispEmberTime = 0.6f;
    [Tooltip("an ember's size in art pixels; about a third of them are one pixel bigger")]
    public float wispEmberPixels = 2f;

    [Header("Path 2 Scaling")]
    public float path2AttackRangePerLevel = 0.2f;
    public float path2LightSharePerLevel = 0.05f;
    public float path2WispMagicArmorPerLevel = 6f;
    public float path2BoltDamagePerLevel = 9f;
    [Tooltip("unused since 2026-12-02 (Illuminate's max level is a second golden wisp now, Tommy): it was the Fire Damage Calendula's Ember gave plants in her light")]
    public float maxLevelFireDamageBonus = 0.06f;

    [Header("Petals max level: the wisps' attacks")]
    [Tooltip("every golden wisp also unleashes normal attacks (Tommy, 2026-12-02): each attack this share of her Attack Damage, Fire Magic, coordinated damage")]
    public float wispAttackDamageShare = 0.5f;
    [Tooltip("how often a wisp attacks, as a share of her Attack Speed (Tommy: 100%, as often as she does)")]
    public float wispAttackSpeedShare = 1f;

    [Header("Path 3 Scaling")]
    public float path3SkillDurationPerLevel = 2f;
    public float floralGlowBaseDamageScaling = 0.25f;
    public float floralGlowDamageScalingPerLevel = 0.05f;
    [Tooltip("Attack Speed the guarded plant gains while her sent wisp guards it")]
    public float guardBaseAttackSpeedBonus = 0.1f;
    public float path3GuardAttackSpeedPerLevel = 0.05f;
    [Tooltip("unused since 2026-12-02 (Floral Glow's max level sends a second golden wisp now, Tommy): it was the Attack Speed it gave")]
    public float floralGlowMaxLevelAttackSpeedBonus = 0.15f;
    [Tooltip("how fast her sent wisp flies to the plant it will guard")]
    public float floralGlowProjectileSpeed = 8f;
}
