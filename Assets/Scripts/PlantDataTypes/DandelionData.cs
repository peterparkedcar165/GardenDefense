using UnityEngine;

// the dandelion, an apprentice wizard of the wind (Tommy, 2026-12-04, GD - Dandelion Wizard Prompt): a chaining wand beam,
// the passive that catches insect projectiles and sends them back, and the cyclone. numbers not set by Tommy are Claude's
// (proposal)
[CreateAssetMenu(fileName = "DandelionData", menuName = "Scriptable Objects/PlantData/Dandelion")]
public class DandelionData : PlantData
{
    [Header("Wand Bolt")]
    [Tooltip("the dandelion seeds that come off his beam (his old pollen seed), just for show")]
    public Sprite beamSeedSprite;
    // chains to baseChains + path1ChainsPerLevel per Attack level more insects (Tommy: 1 + Attack path level)
    public int baseChains = 1;
    // how far a chain jumps, in tiles, fixed (Tommy)
    public float chainJumpRange = 2f;
    // each chain deals this much less, added up: 100%, 90%, 80% ... (Tommy)
    public float chainFalloff = 0.1f;

    [Header("Path 1 Scaling")]
    public int path1ChainsPerLevel = 1;
    public float path1AttackDamagePerLevel = 4f;

    [Header("Passive: Intercept")]
    // seconds between two catches (Tommy: 6)
    public float baseInterceptCooldown = 6f;
    // how long a caught projectile hangs where it was caught before it flies back (Tommy, 2026-12-04: 1 s)
    public float interceptPause = 1f;
    // the outline round a projectile he holds: his laser's colour (Tommy, 2026-12-04), its cyan
    public Color interceptHighlightColor = new Color32(0x2F, 0xEF, 0xDF, 0xFF);
    // the returned damage rises by this much per point of magic power (Tommy: 1%, so 100 magic power doubles it)
    public float interceptMagicPowerScaling = 0.01f;

    [Header("Path 2 Scaling")]
    public float path2InterceptCooldownPerLevel = 0.5f;
    public float path2MagicPowerPerLevel = 10f;

    [Header("Skill: Cyclone")]
    // its time is the Skill Duration (Tommy: 8 s, + 1 s per Skill level)
    public float cycloneChargeTime = 1f;
    [Tooltip("the cyclone moves at this insect's base movement speed (Tommy: the worker ant's)")]
    public InsectData cycloneSpeedOf;
    public float cycloneRadius = 1.5f;
    // its damage every second, as shares of attack damage and magic power, dealt in ticks
    public float cycloneAttackDamagePercent = 0.3f;
    public float cycloneMagicPowerPercent = 0.1f;
    public float cycloneTickInterval = 0.5f;
    // medium and heavy insects inside are this much slower; medium ones are also pulled back towards its middle at this speed
    public float cycloneSlow = 0.4f;
    public float cyclonePullSpeed = 0.8f;
    [Tooltip("the dust its funnel is made of (the anemone vortex's dust, WindVortexParticle)")]
    public Material cycloneDustMaterial;

    [Header("Path 3 Scaling")]
    public float path3SkillDurationPerLevel = 1f;
    public float path3DamagePerLevel = 0.05f;

    [Header("Wind Glints")]
    [Tooltip("the wind glints of a catch, just for show. empty uses the ground mulches' glint (MulchGlitter)")]
    public Material pulseGlitterMaterial;
    [Tooltip("each glint gets a colour between these two (Wind's #B2EBF2 and a mint white)")]
    public Color pulseGlitterColorA = new Color(0.698f, 0.922f, 0.949f);
    public Color pulseGlitterColorB = new Color(0.92f, 1f, 0.96f);
    [Tooltip("glints a catch throws out")]
    public int catchGlints = 18;
    [Tooltip("seconds a glint lasts, min and max")]
    public Vector2 pulseGlitterLifetime = new Vector2(0.5f, 0.9f);
    [Tooltip("world size of a glint, min and max")]
    public Vector2 pulseGlitterSize = new Vector2(0.07f, 0.12f);

    [Header("Beam Glints")]
    [Tooltip("glints on his wand's point as a beam leaves it and on each insect a beam hits (Tommy, 2026-12-04), in the laser's colours (its cyan and its white core): each a colour between these two")]
    public Color beamGlitterColorA = new Color32(0x2F, 0xEF, 0xDF, 0xFF);
    public Color beamGlitterColorB = new Color32(0xD3, 0xFF, 0xFE, 0xFF);
    [Tooltip("glints on his wand's point for each beam he shoots")]
    public int wandGlints = 6;
    [Tooltip("glints on each insect a beam hits, his target and each chain's")]
    public int targetGlints = 10;
    [Tooltip("how far from the wand's point a glint may start, world units")]
    public float wandGlintSpread = 0.06f;
    [Tooltip("how far from the insect's middle a glint may start, world units")]
    public float targetGlintSpread = 0.15f;
    [Tooltip("seconds a beam glint lasts, min and max")]
    public Vector2 beamGlitterLifetime = new Vector2(0.35f, 0.6f);
    [Tooltip("world size of a beam glint, min and max")]
    public Vector2 beamGlitterSize = new Vector2(0.05f, 0.09f);
}
