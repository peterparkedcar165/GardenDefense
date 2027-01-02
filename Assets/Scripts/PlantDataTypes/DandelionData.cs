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
    // chains to baseChains + path2ChainsPerLevel per Passive level more insects (Tommy: 1 + a level; on the Passive path
    // since 2026-12-04, it was the Attack path's)
    public int baseChains = 1;
    // how far a chain jumps, in tiles, fixed (Tommy: 3 since 2026-12-05, it was 2)
    public float chainJumpRange = 3f;
    // each chain deals this much less, added up: 100%, 90%, 80% ... (Tommy)
    public float chainFalloff = 0.1f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 4f;
    // Tommy, 2026-12-04: 0.1 range and 0.03 attack speed a level
    public float path1AttackRangePerLevel = 0.1f;
    public float path1AttackSpeedPerLevel = 0.03f;

    [Header("Passive: Intercept")]
    // seconds between two catches (Tommy: 6)
    public float baseInterceptCooldown = 6f;
    // how long he holds a caught projectile before it flies back. this and the numbers below are Tommy's from the Intercept
    // Motion page (2026-12-04, his fourth save: hold 1, catch 0.75 tiles, slow 0.54, turn 0.37, lowest 0.32, brake 1.2, throw
    // shape 1.85, throw x2 (x3 since his 2026-12-05 save), pull 1, circle 0), read into InterceptMotion at each catch
    public float interceptPause = 1f;
    // tiles from where it is going within which a projectile can be caught (Tommy, 2026-12-04: 1)
    public float interceptCatchDistance = 0.75f;
    // shares of the hold: carrying on and slowing down, then turning round at its lowest speed (hanging still when that is
    // 0); the rest winds up the throw (proposal)
    public float interceptSlowShare = 0.54f;
    public float interceptStillShare = 0.37f;
    // the lowest it slows to, a share of its caught speed: 0 stops it, above 0 keeps it moving, turning round in a curve
    // towards his side instead of stopping (Tommy, 2026-12-04: "it should never stop")
    public float interceptLowestSpeed = 0.32f;
    // how it slows: 1 evenly, above 1 braking hard at first then creeping, below 1 keeping its speed then stopping short
    public float interceptBrakeShape = 1.2f;
    // how the throw speeds up: 1 evenly, above 1 slow at first then a late whip, below 1 quick at first
    public float interceptThrowShape = 1.85f;
    // the throw's speed and its flight back, times its own speed
    public float interceptThrowSpeed = 3f;
    // 0 it carries straight on, 1 it curves round towards him by the time it stops, as if pulled in
    public float interceptPullToward = 1f;
    // how much it circles round him (Tommy, 2026-12-04: "a bar for how much the projectile circles around the dandelion"):
    // 0 it carries straight on, 1 its carrying on is steered fully into going round him, at its own speed
    public float interceptCircle = 0f;
    // the projectile follows his wand's point through his intercept animation, a little behind it (Tommy, 2026-12-05:
    // "follow the wand's tip's movement, but while being a little bit delayed"); off uses the carry on and turn round above
    public bool interceptFollowWand = true;
    // how far behind the wand it trails: the smoothing time of its chase, in seconds (Tommy, 2026-12-05, the Intercept Motion page: 0.6)
    public float interceptFollowLag = 0.6f;
    // 0 it's reeled in to the wand's point and follows it there; 1 it stays out where it was caught and copies the wand's
    // movement there; between, partway (Tommy, 2026-12-05, the Intercept Motion page: 0.2)
    public float interceptFollowDistance = 0.2f;
    // how big the copied movement is against the wand's own, 1 the same (Tommy, 2026-12-05, the Intercept Motion page: 2.85)
    public float interceptFollowSize = 2.85f;
    // the outline round a projectile he holds: his laser's colour (Tommy, 2026-12-04), its cyan
    public Color interceptHighlightColor = new Color32(0x2F, 0xEF, 0xDF, 0xFF);
    // the returned damage before magic power, a share of the original (Tommy, 2026-12-06: 2, 200%; it was 1)
    public float interceptBaseShare = 2f;
    // the returned damage rises by this much per point of magic power (Tommy, 2026-12-06: 2%; it was 1%)
    public float interceptMagicPowerScaling = 0.02f;

    [Header("Path 2 Scaling")]
    [UnityEngine.Serialization.FormerlySerializedAs("path1ChainsPerLevel")]
    public int path2ChainsPerLevel = 1;
    public float path2InterceptCooldownPerLevel = 0.5f;
    public float path2MagicPowerPerLevel = 10f;

    [Header("Skill: Cyclone")]
    // its time is the Skill Duration (Tommy, 2026-12-05: 12 s, + 2 s per Skill level; it was 8, + 1)
    public float cycloneChargeTime = 1f;
    // how fast the cyclone moves back along the path, a number of its own (Tommy, 2026-12-05: the value itself, not an
    // insect's speed; it was the worker ant's, 0.6)
    public float cycloneSpeed = 0.6f;
    public float cycloneRadius = 1.5f;
    // the damage of one strike of its lightning to the insect it lands on: a flat amount plus a share of magic power. half of what it
    // did a second to every insect in it, as it strikes twice a second since Tommy's lightning (2027-01-01; proposal: the same
    // damage over time as before, less on its chains)
    public float cycloneBaseDamage = 9f;
    public float cycloneMagicPowerPercent = 0.075f;
    // seconds between two strikes (Tommy, 2027-01-01: 0.5)
    public float cycloneTickInterval = 0.5f;
    // heavy insects inside are this much slower (Tommy: 40%). the pull is unused (DandelionCyclone.Pull)
    public float cycloneSlow = 0.4f;
    public float cyclonePullSpeed = 0.8f;
    // when it ends, what it carried stays put this many seconds once down, a Stun (Tommy, 2026-12-06: immobilized for an
    // extra second, not walking off right away); scaled like any immobilize, by his Immobilize Duration and its tenacity
    public float cycloneDropStun = 1f;
    [Tooltip("the dust its funnel is made of (the anemone vortex's dust, WindVortexParticle)")]
    public Material cycloneDustMaterial;

    [Header("Path 3 Scaling")]
    // the cyclone's lifetime (Skill Duration) rises this much a level (Tommy, 2026-12-05: 12 s base, + 2 a level)
    public float path3SkillDurationPerLevel = 2f;
    public float path3CycloneDamagePerLevel = 3f;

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
