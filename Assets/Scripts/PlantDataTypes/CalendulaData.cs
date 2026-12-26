using UnityEngine;

// the Calendula's numbers (her kit reworked by Tommy, 2026-12-01, GD - Calendula Rework Prompt): the blow, her light and
// golden wisp, and the wisp she sends with Floral Glow
[CreateAssetMenu(fileName = "CalendulaData", menuName = "Scriptable Objects/PlantData/Calendula")]
public class CalendulaData : PlantData
{
    [Header("Attack: the blow")]
    [Tooltip("the cone her flame fills, in degrees, aimed at her target and as long as her attack range")]
    public float baseConeAngle = 30f;
    [Tooltip("seconds her blown flame takes to reach the end of the cone (its particles and its damage), slower than a shot: it is blown")]
    public float blowFlameTime = 0.7f;
    [Tooltip("sparks a second that fly from her lantern to her hand while she gathers the flame")]
    public float chargeSparksPerSecond = 28f;
    [Tooltip("seconds a spark takes from the lantern to her hand")]
    public float chargeSparkTime = 0.2f;
    [Tooltip("a charge spark's size in art pixels; about a third of them are one pixel bigger")]
    public float chargeSparkPixels = 2f;
    [Tooltip("the height in world units the flame on her hand grows to once every spark has landed in it")]
    public float handFlameSize = 0.25f;
    [Tooltip("at full size the flame on her hand flickers taller and shorter by up to this share of its height")]
    public float handFlameFlicker = 0.2f;
    [Tooltip("how quickly the flame on her hand flickers")]
    public float handFlameFlickerSpeed = 8f;

    [Header("Attack: the breath of fire")]
    [Tooltip("flames a second that leave her hand while she blows")]
    public float breathFlamesPerSecond = 160f;
    [Tooltip("a flame's biggest height in world units, give or take a fifth (her old fire particles were 0.1 to 0.3)")]
    public float breathFlameSize = 0.25f;
    [Tooltip("embers a second each flame sheds behind it")]
    public float breathEmbersPerSecond = 14f;
    [Tooltip("seconds an ember hangs before it is gone")]
    public float breathEmberTime = 0.4f;
    [Tooltip("an ember's height in world units, give or take a quarter")]
    public float breathEmberSize = 0.08f;
    [Tooltip("seconds a flame takes to fade out, from three quarters of its way; once it has stopped it hangs there, rising a little, until it has")]
    public float breathFadeTime = 0.6f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 4f;
    public float path1AttackSpeedPerLevel = 0.02f;
    public float path1ConeAnglePerLevel = 3f;

    [Header("Passive: light and the golden wisp")]
    [Tooltip("her light's radius as a share of her attack range, before the path 2 levels")]
    public float baseLightShare = 1f;
    [Tooltip("the Defense her wisp gives her (and the plant her sent wisp guards): half of the 12 and 6 a level they gave as Magic Armor until 2026-12-26 (Tommy: less; the numbers are Claude's)")]
    public float baseWispDefense = 6f;
    [Tooltip("the backfire bolt's damage, Fire counter damage at the ranged insect that hit")]
    public float baseBoltDamage = 36f;
    [Tooltip("seconds between the hit and the bolt")]
    public float backfireDelay = 0.5f;
    public float boltSpeed = 9f;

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
    public float path2WispDefensePerLevel = 3f;
    public float path2BoltDamagePerLevel = 9f;
    [Tooltip("unused since 2026-12-02 (Illuminate's max level is a second golden wisp now, Tommy): it was the Fire Damage Calendula's Ember gave plants in her light")]
    public float maxLevelFireDamageBonus = 0.06f;

    [Header("Petals max level: the wisps' attacks")]
    [Tooltip("every golden wisp also unleashes normal attacks (Tommy, 2026-12-02): each attack this share of her Attack Damage, Fire, coordinated damage")]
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
