using UnityEngine;

[CreateAssetMenu(fileName = "WaterlilyData", menuName = "Scriptable Objects/PlantData/Waterlily")]
public class WaterlilyData : PlantData
{
    public float baseAoERange;
    [Tooltip("splash damage as a fraction of the bubble's own attack damage, e.g. 0.35 = 35%")]
    public float splashDamageRatio = 0.35f;
    [Tooltip("base number of nearest insects around the main target that splash hits (the main target is always hit on top)")]
    public int splashMaxExtraTargets = 2;
    [Tooltip("Soaked stack cap, flat, no per level scaling")]
    public int maxSoakStacks = 4;

    // her attack path's max level bonus (Tommy, 2026-12-22): her bubble is lobbed, as it was from 2026-11-27 to 2026-12-18
    [Header("Lobbed Bubble (attack path max level)")]
    [Tooltip("the bubble leaves her mouth and rises straight up this far before it starts coming down onto the target (her sprite top is about 0.6 above her base)")]
    public float projectileRiseHeight = 0.8f;
    [Tooltip("seconds the rise takes. it eases to a stop at the top, then the bubble heads down to the target")]
    public float projectileRiseDuration = 0.3f;
    [Tooltip("seconds the bubble takes to speed up from 0 to full projectile speed, counted from the moment it leaves her mouth (so it overlaps the rise). 0 = full speed right away")]
    public float projectileLaunchAccelDuration = 0.6f;
    [Tooltip("when the bubble's target dies or is lost, it keeps coming down onto the target's last spot and ends no higher than this above the ground, so it still hits grounded insects. most grounded insects aim at about 0.4")]
    public float projectileGroundAimHeight = 0.4f;

    // her look (Tommy, 2026-12-11, gd_waterlily_pack): 64 px frames like every plant (Tommy: "base 64x64"), the middle of
    // the pack's 128 px frames, centred on her body; the pixels below are in the pack's 128 px frame, as its README gives them
    [Header("Look")]
    [Tooltip("seconds a frame of her animations and of her bubble's (Tommy's 6_Lily.gif: 0.1)")]
    public float animationFrameTime = 0.1f;
    public int attackClipFrames = 10;
    [Tooltip("the attack frame, counted from 0, her bubble leaves her mouth on; it flies at once, showing its appear frames, one an attack frame")]
    public int attackBubbleFrame = 4;
    [Tooltip("her mouth in the pack's 128 px frame, from the top left (its README)")]
    public Vector2 mouthPixel = new Vector2(40, 73);
    public int skillClipFrames = 22;
    [Tooltip("the skill frame, counted from 0, the Bubble Prison fires on: it grows over her head from nothing to full size from the start of her cast until then (Tommy, 2026-12-22)")]
    public int skillReleaseFrame = 17;
    [Tooltip("the middle of that bubble in the pack's 128 px frame, from the top left")]
    public Vector2 skillBubblePixel = new Vector2(64, 32);
    [Tooltip("her bubble: appearing at her mouth (the first frame empty), flying (looping), popping")]
    public Sprite[] bubbleAppearFrames;
    public Sprite[] bubbleTravelFrames;
    public Sprite[] bubblePopFrames;
    [Tooltip("the Bubble Prison, Tommy's big bubble (2026-12-18), 128 px frames at 64 PPU: held (looping) while it grows over her head, flies and round each insect it traps, bursting when a prison ends. the appear frames aren't used since 2026-12-22: it grows by scale (Tommy)")]
    public Sprite[] prisonAppearFrames;
    public Sprite[] prisonHoldFrames;
    public Sprite[] prisonPopFrames;
    [Tooltip("seconds a frame of the Bubble Prison's hold frames, growing, flying and round trapped insects (Tommy, 2026-12-22: half speed, 0.2, was animationFrameTime 0.1). the pop keeps animationFrameTime")]
    public float prisonFrameTime = 0.2f;
    [Tooltip("how see through the flying Bubble Prison is, always (Tommy, 2026-12-22: 15% flat). 0 = opaque. the bubbles round trapped insects have their own bar below")]
    [Range(0f, 1f)]
    public float prisonProjectileTransparency = 0.15f;
    [Tooltip("the point of the flying Bubble Prison that sits on its spot (over her head while it grows, then on its way and on the target, its shadow under it), as a share of the drawn bubble's height from its bottom: 0 = its bottom edge, 0.5 = its middle (Tommy, 2026-12-22: towards the bottom, not the middle; 0.1 is Claude's pick)")]
    [Range(0f, 1f)]
    public float prisonAnchorFromBottom = 0.1f;
    [Tooltip("little bubbles the Bubble Prison throws out along the ground when it lands, spreading to its trap radius (Tommy, 2026-12-22: lots of water particles; 150 is Claude's pick). her bubble's hit burst, scaled up")]
    public int prisonSplashRingParticles = 150;
    [Tooltip("little bubbles that float up over the trap area when it lands, drifting as they rise (Tommy, 2026-12-22: bubbles float, they don't fall like drops; 100 is Claude's pick)")]
    public int prisonSplashFloatParticles = 100;
    [Tooltip("little bubbles round the big bubble's outline where it pops, evenly spaced, so the burst shows its roundness, drifting outward and up (Tommy, 2026-12-22; 80 is Claude's pick)")]
    public int prisonSplashOutlineParticles = 80;
    [Tooltip("played as her Bubble Prison lands, with its splash (Tommy, 2026-12-25: a water splash, cut to start at the impact)")]
    public SoundEffect prisonLandSound;
    [Tooltip("the bubble round a trapped insect is this much bigger than the insect's drawn body, its wider side: 0.15 = 15% (Tommy, 2026-12-22)")]
    public float prisonTrappedExtraSize = 0.15f;
    [Tooltip("how see through the bubbles round trapped insects are (drawn in front of them), and their pops: 0 = as drawn, 1 = invisible (Tommy, 2026-12-22). the flying Bubble Prison has its own (prisonProjectileTransparency)")]
    [Range(0f, 1f)]
    public float prisonBubbleTransparency = 0f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 5f;
    public float path1AttackRangePerLevel = 0.5f;
    [Tooltip("base attack speed added per attack path level (Tommy, 2026-11-30)")]
    public float path1AttackSpeedPerLevel = 0.03f;
    public int path1SplashTargetsPerLevel = 1;

    [Header("Path 2 Scaling")]
    public float path2AoERangePerLevel = 0.05f;
    public float baseSoakDuration = 4f;
    public float path2SoakDurationPerLevel = 0.5f;
    [Tooltip("seconds of Soaked duration per 100 Magic Power")]
    public float soakDurationMP = 1f;

    [Header("Path 3 Scaling")]
    [Tooltip("extra damage imprisoned insects take from all sources, e.g. 0.08 = +8%")]
    public float baseBubbleDamageTaken = 0.15f;
    public float path3DamageTakenPerLevel = 0.05f;
    [Tooltip("extra damage taken per 100 Magic Power, e.g. 0.05 = +5%")]
    public float bubbleDamageTakenMP = 0.05f;
    [Tooltip("seconds of Bubble Prison duration per 100 Magic Power")]
    public float bubbleDurationMP = 2f;
    public float path3SkillDurationPerLevel = 2f;
    public float path3RadiusPerLevel = 0.2f;
}
