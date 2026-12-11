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

    [Header("Bubble Projectile")]
    [Tooltip("the bubble leaves from the waterlily and rises straight up this far before it starts coming down onto the target (her sprite top is about 0.6 above her base)")]
    public float projectileRiseHeight = 0.8f;
    [Tooltip("seconds the rise takes. it eases to a stop at the top, then the bubble heads down to the target")]
    public float projectileRiseDuration = 0.3f;
    [Tooltip("seconds the bubble takes to speed up from 0 to full projectile speed, counted from the moment it spawns (so it overlaps the rise). 0 = full speed right away")]
    public float projectileLaunchAccelDuration = 0.6f;
    [Tooltip("when the bubble's target dies or is lost, it keeps coming down onto the target's last spot and ends no higher than this above the ground, so it still hits grounded insects. most grounded insects aim at about 0.4")]
    public float projectileGroundAimHeight = 0.4f;

    // her look (Tommy, 2026-12-11, gd_waterlily_pack): 64 px frames like every plant (Tommy: "base 64x64"), the middle of
    // the pack's 128 px frames, centred on her body; the pixels below are in the pack's 128 px frame, as its README gives them
    [Header("Look")]
    [Tooltip("seconds a frame of her animations and of her bubble's (Tommy's 6_Lily.gif: 0.1)")]
    public float animationFrameTime = 0.1f;
    public int attackClipFrames = 10;
    [Tooltip("the attack frame, counted from 0, her bubble appears at her mouth on; it shows its appear frames, one an attack frame, then flies")]
    public int attackBubbleFrame = 4;
    [Tooltip("her mouth in the pack's 128 px frame, from the top left (its README)")]
    public Vector2 mouthPixel = new Vector2(40, 73);
    public int skillClipFrames = 22;
    [Tooltip("the skill frame, counted from 0, the Bubble Prison sets off on, from the bubble formed over her head")]
    public int skillReleaseFrame = 17;
    [Tooltip("the middle of that bubble in the pack's 128 px frame, from the top left")]
    public Vector2 skillBubblePixel = new Vector2(64, 32);
    [Tooltip("her bubble: appearing at her mouth (the first frame empty), flying (looping), popping")]
    public Sprite[] bubbleAppearFrames;
    public Sprite[] bubbleTravelFrames;
    public Sprite[] bubblePopFrames;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 5f;
    public float path1AttackRangePerLevel = 0.5f;
    [Tooltip("base attack speed added per attack path level (Tommy, 2026-11-30)")]
    public float path1AttackSpeedPerLevel = 0.03f;
    public int path1SplashTargetsPerLevel = 1;
    [Tooltip("attack path max bonus: damaging an insect already at max Soaked stacks stuns it for this long")]
    public float maxSoakStunDuration = 0.5f;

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
