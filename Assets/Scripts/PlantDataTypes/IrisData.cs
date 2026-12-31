using UnityEngine;

[CreateAssetMenu(fileName = "IrisData", menuName = "Scriptable Objects/PlantData/Iris")]
public class IrisData : PlantData
{
    [Tooltip("tiles she walks a second (a proposal of GD - Iris Paladin Prompt)")]
    public float baseMovementSpeed = 1.5f;
    [Tooltip("of her Max Health she regenerates a second, always, e.g. 0.01 = 1%")]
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
    [Tooltip("her shield is knocked against her when a hit lands while she guards (Tommy, 2026-12-30), played once: one sheet for each height of her breath")]
    public Sprite[] shieldShakeRest;
    public Sprite[] shieldShakeUp;
    public Sprite[] shieldShakeDown;
    [Tooltip("seconds a frame of it")]
    public float shieldShakeFrameTime = 0.02f;
    [Tooltip("tiles within which she turns to an insect that attacks nobody she guards")]
    public float guardWatchRange = 4f;
    [Tooltip("she changes sides once the enemy is more than this many degrees off, for guardTurnSeconds")]
    public float guardTurnDegrees = 45f;
    public float guardTurnSeconds = 0.5f;

    [Header("Her own tile (Tommy, 2026-12-31)")]
    [Tooltip("her emblem, flat on the tile she is planted on, under her while she is there and on its own while she is away")]
    public Sprite homeEmblem;
    [Range(0f, 1f)] public float homeEmblemOpacity = 0.5f;

    [Header("Guard, path 1 (Tommy: she takes a share of each direct hit on her plant, and hits back; the numbers are proposals)")]
    [Tooltip("of each hit on the plant, after its armor, what she takes of it as true damage, e.g. 0.4 = 40%")]
    [Range(0f, 1f)] public float baseGuardShare = 0.4f;
    public float path1GuardSharePerLevel = 0.04f;
    [Tooltip("of the whole hit, before armor, what she hits the attacker back with, e.g. 0.8 = 80%")]
    public float baseHitBack = 0.8f;
    public float path1HitBackPerLevel = 0.1f;
    [Tooltip("each time she takes damage off another plant (Tommy, 2026-12-30)")]
    public SoundEffect blockSound;
    [Tooltip("at most once every this many seconds")]
    public float blockSoundEvery = 0.1f;

    [Header("Resting (Tommy: under 25% Health she goes home and regenerates twice as fast)")]
    [Range(0f, 1f)] public float restBelowHealth = 0.25f;
    [Tooltip("where she stops resting and goes back to the plant (a proposal)")]
    [Range(0f, 1f)] public float restUntilHealth = 0.75f;
    public float restRegenFactor = 2f;

    [Header("Geyser (her skill until Tommy decides the new one)")]
    public float baseKnockUpHeight;
    public float baseGeyserDamage;
    public float waterweightDuration = 8f;
    public float waterweightArmorShred = 20f;
    public float waterweightFallDamageResistanceShred = 0.15f;

    [Header("Sun, path 2 (its cooldown is basePassiveCooldown; the numbers are proposals)")]
    public int baseSunGenerated = 8;
    public int path2SunPerLevel = 2;
    public float path2MaxHealthPerLevel = 20f;
    [Tooltip("seconds off the cooldown each time she takes damage off her plant, at most every sunCutEvery seconds")]
    public float sunCutPerShare = 1f;
    public float sunCutEvery = 1f;
    [Tooltip("max level: the same for a plant under this share of its Health")]
    public float sunCutForLow = 2f;
    [Range(0f, 1f)] public float sunCutLowHealth = 0.5f;

    [Header("Path 3 Scaling")]
    public float path3GeyserDamagePerLevel = 15f;
    public float path3KnockUpPerLevel = 1f;
    public float path3GeyserRadiusPerLevel = 0.15f;
}
