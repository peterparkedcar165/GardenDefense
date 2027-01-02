using UnityEngine;

[CreateAssetMenu(fileName = "IrisData", menuName = "Scriptable Objects/PlantData/Iris")]
public class IrisData : PlantData
{
    [Tooltip("tiles she walks a second, to a plant, home and round a plant alike (Tommy, 2026-12-31: 1.8, after 1.5 and 3)")]
    public float baseMovementSpeed = 1.8f;
    [Tooltip("of her Max Health she regenerates a second while she is on her own tile (Tommy, 2026-12-31), e.g. 0.04 = 4%")]
    public float homeRegenPercent = 0.04f;
    [Tooltip("the same anywhere else")]
    public float baseRegenPercent = 0.01f;

    [Header("Guarding a plant (Tommy, 2026-12-30; the numbers are proposals of GD - Iris Paladin Prompt)")]
    [Tooltip("seconds before the player can move her again: none (Tommy, 2026-12-31)")]
    public float moveCooldown = 0f;
    [Tooltip("tiles she stands from the middle of the plant's tile, towards the enemy")]
    public float guardStepIn = 0.25f;
    [Tooltip("tiles the plant is pushed the other way")]
    public float guardPushAside = 0.12f;
    [Tooltip("about how long the plant slides when she pushes it")]
    public float guardSlideSeconds = 0.2f;
    [Tooltip("her shield is knocked against her when a hit lands while she stands (Tommy, 2026-12-30 and 2026-12-31), played once: one sheet for each height of her breath")]
    public Sprite[] shieldShakeRest;
    public Sprite[] shieldShakeUp;
    public Sprite[] shieldShakeDown;
    [Tooltip("seconds a frame of it")]
    public float shieldShakeFrameTime = 0.02f;
    [Tooltip("tiles within which she turns to an insect that doesn't attack her, at home and on her way. beside a plant only those that attack it count")]
    public float guardWatchRange = 4f;
    [Tooltip("she goes round the plant once the insect that attacks it is this many degrees off, at once (Tommy, 2026-12-31, that she does; the number is Claude's)")]
    public float guardAttackerDegrees = 30f;

    [Header("Her own tile (Tommy, 2026-12-31)")]
    [Tooltip("her emblem, flat on the tile she is planted on, under her while she is there and on its own while she is away")]
    public Sprite homeEmblem;
    [Tooltip("0.5 is Tommy's: the whole sigil gets fainter under it")]
    [Range(0f, 1f)] public float homeEmblemOpacity = 0.5f;

    [Header("Attack, path 1: she has none and hits back instead (Tommy, 2026-12-31)")]
    [Tooltip("of the whole melee hit, before armor, what she hits the attacker back with for each point of her Armor, e.g. 0.03 = 3%")]
    public float hitBackPerArmor = 0.03f;
    // 8 Armor and 30 Max Health until 2027-01-01 (Tommy)
    public int path1ArmorPerLevel = 6;
    public float path1MaxHealthPerLevel = 15f;

    [Header("Resting (Tommy, 2026-12-31: under 15% of her Max Health she goes home, until she is back to 50%)")]
    [Range(0f, 1f)] public float restBelowHealth = 0.15f;
    [Range(0f, 1f)] public float restUntilHealth = 0.5f;

    [Header("Skill, path 3: Tidal Aegis, lasting baseSkillDuration (Tommy, 2026-12-31: what it does and the 35%; the other numbers are Claude's)")]
    [Tooltip("of the Iris's Max Health, the shield she and the plant she protects each get, e.g. 0.25 = 25%")]
    public float baseAegisShield = 0.25f;
    public float path3AegisShieldPerLevel = 0.05f;
    [Tooltip("seconds longer a Skill level")]
    public float path3SkillDurationPerLevel = 1f;
    [Tooltip("Fire Resistance each has while its shield holds, e.g. 0.35 = 35%")]
    public float aegisFireResistance = 0.35f;
    [Tooltip("the water bubble in front of each plant it shields (Tommy, 2026-12-31)")]
    public Sprite aegisBubble;
    [Tooltip("how wide the bubble is, in longer sides of the plant as it is drawn: 1.2 = 20% bigger (Tommy, 2026-12-31)")]
    public float aegisBubbleSize = 1.2f;
    [Tooltip("the same for as long as the shield holds (Tommy, 2026-12-31)")]
    [Range(0f, 1f)] public float aegisBubbleOpacity = 0.35f;
    [Tooltip("max level: Waterweight on whatever hits either of them")]
    public float waterweightDuration = 8f;
    public float waterweightArmorShred = 20f;
    public float waterweightFallDamageResistanceShred = 0.15f;

    [Header("Passive, path 2: Protecting a plant, and her Sun, whose cooldown is basePassiveCooldown (Tommy, 2026-12-31)")]
    [Tooltip("of each direct hit on the plant, after its armor, what she takes of it as true damage, e.g. 0.5 = 50%")]
    [Range(0f, 1f)] public float baseGuardShare = 0.5f;
    public float path2GuardSharePerLevel = 0.05f;
    [Tooltip("of her own Armor, what the plant gets on top of its own while she protects it, e.g. 0.25 = 25% (Tommy, 2027-01-01, 50% before)")]
    public float baseArmorGiven = 0.25f;
    public float path2ArmorGivenPerLevel = 0.1f;
    [Tooltip("each time she takes damage off another plant (Tommy, 2026-12-30), and each time she hits back (Tommy, 2027-01-01)")]
    public SoundEffect blockSound;
    [Tooltip("at most once every this many seconds")]
    public float blockSoundEvery = 0.1f;
    public int baseSunGenerated = 8;
    public int path2SunPerLevel = 2;
    [Tooltip("seconds off the cooldown each time she takes damage off her plant, however often that is")]
    public float sunCutPerShare = 1f;
    [Tooltip("max level: of any healing she or the plant receives, what the other gets as well, 0.25 = 25% (Tommy, 2026-12-31; 35% before)")]
    public float healShare = 0.25f;
}
