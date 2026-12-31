using UnityEngine;

[CreateAssetMenu(fileName = "IrisData", menuName = "Scriptable Objects/PlantData/Iris")]
public class IrisData : PlantData
{
    [Tooltip("tiles she walks a second: 3 since 2026-12-31 (Tommy: \"increase her walking movement speed to twice\"), 1.5 before")]
    public float baseMovementSpeed = 3f;
    [Tooltip("of her Max Health she regenerates a second while she is on her own tile (Tommy, 2026-12-31), e.g. 0.04 = 4%")]
    public float homeRegenPercent = 0.04f;
    [Tooltip("the same anywhere else")]
    public float baseRegenPercent = 0.01f;

    [Header("Guarding a plant (Tommy, 2026-12-30; the numbers are proposals of GD - Iris Paladin Prompt)")]
    [Tooltip("seconds before the player can move her again")]
    public float moveCooldown = 15f;
    [Tooltip("tiles she stands from the middle of the plant's tile, towards the enemy")]
    public float guardStepIn = 0.25f;
    [Tooltip("tiles the plant is pushed the other way")]
    public float guardPushAside = 0.12f;
    [Tooltip("about how long the plant slides when she pushes it")]
    public float guardSlideSeconds = 0.2f;
    [Tooltip("how fast she walks round the plant to its other side, of her walking speed, e.g. 0.5 = half (Claude's number)")]
    public float guardRoundSpeed = 0.5f;
    [Tooltip("her shield is knocked against her when a hit lands while she stands (Tommy, 2026-12-30 and 2026-12-31), played once: one sheet for each height of her breath")]
    public Sprite[] shieldShakeRest;
    public Sprite[] shieldShakeUp;
    public Sprite[] shieldShakeDown;
    [Tooltip("seconds a frame of it")]
    public float shieldShakeFrameTime = 0.02f;
    [Tooltip("tiles within which she turns to an insect that attacks neither her nor the plant she guards")]
    public float guardWatchRange = 4f;
    [Tooltip("she changes sides once an insect that only passes is more than this many degrees off, for guardTurnSeconds")]
    public float guardTurnDegrees = 45f;
    public float guardTurnSeconds = 0.5f;
    [Tooltip("and for one that attacks the plant once it is this many degrees off, at once (Tommy, 2026-12-31, that she does; the number is Claude's)")]
    public float guardAttackerDegrees = 30f;

    [Header("Her own tile (Tommy, 2026-12-31)")]
    [Tooltip("her emblem, flat on the tile she is planted on, under her while she is there and on its own while she is away")]
    public Sprite homeEmblem;
    [Range(0f, 1f)] public float homeEmblemOpacity = 0.5f;

    [Header("Attack, path 1: she has none and hits back instead (Tommy, 2026-12-31)")]
    [Tooltip("of the whole hit, before armor, what she hits the attacker back with for each point of her Armor, e.g. 0.01 = 1%")]
    public float hitBackPerArmor = 0.01f;
    public int path1ArmorPerLevel = 8;
    public float path1MaxHealthPerLevel = 30f;

    [Header("Resting (Tommy, 2026-12-31: under 15% of her Max Health she goes home, until she is back to 50%)")]
    [Range(0f, 1f)] public float restBelowHealth = 0.15f;
    [Range(0f, 1f)] public float restUntilHealth = 0.5f;

    [Header("Geyser (her skill until Tommy decides the new one)")]
    public float baseKnockUpHeight;
    public float baseGeyserDamage;
    public float waterweightDuration = 8f;
    public float waterweightArmorShred = 20f;
    public float waterweightFallDamageResistanceShred = 0.15f;

    [Header("Passive, path 2: Protecting a plant, and her Sun, whose cooldown is basePassiveCooldown (Tommy, 2026-12-31)")]
    [Tooltip("of each direct hit on the plant, after its armor, what she takes of it as true damage, e.g. 0.5 = 50%")]
    [Range(0f, 1f)] public float baseGuardShare = 0.5f;
    public float path2GuardSharePerLevel = 0.05f;
    [Tooltip("of her own Armor, what the plant gets on top of its own while she protects it, e.g. 0.5 = 50% (Tommy, 2026-12-31)")]
    public float baseArmorGiven = 0.5f;
    public float path2ArmorGivenPerLevel = 0.1f;
    [Tooltip("each time she takes damage off another plant (Tommy, 2026-12-30)")]
    public SoundEffect blockSound;
    [Tooltip("at most once every this many seconds")]
    public float blockSoundEvery = 0.1f;
    public int baseSunGenerated = 8;
    public int path2SunPerLevel = 2;
    [Tooltip("seconds off the cooldown each time she takes damage off her plant, however often that is")]
    public float sunCutPerShare = 1f;
    [Tooltip("max level: of any healing she or the plant receives, what the other gets as well, e.g. 0.35 = 35%")]
    public float healShare = 0.35f;

    [Header("Path 3 Scaling")]
    public float path3GeyserDamagePerLevel = 15f;
    public float path3KnockUpPerLevel = 1f;
    public float path3GeyserRadiusPerLevel = 0.15f;
}
