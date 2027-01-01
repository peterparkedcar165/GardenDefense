using UnityEngine;

[CreateAssetMenu(fileName = "SnowdropData", menuName = "Scriptable Objects/PlantData/Snowdrop")]
public class SnowdropData : PlantData
{
    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 3f;
    public float path1AttackSpeedPerLevel  = 0.05f;
    public float path1AttackRangePerLevel  = 0.2f;

    [Header("Path 2 - Snow Mark")]
    public float snowMarkFlatDamageBase        = 12f;
    public float snowMarkFlatDamagePerLevel    = 6f;
    public float snowMarkDamagePercentBase     = 0.02f;
    public float snowMarkDamagePercentPerLevel = 0.01f;
    // Magic Power scaling: +1% per 100 Magic Power, same convention as every other MP-scaled stat
    public float snowMarkDamagePercentMP       = 0.01f;
    public float snowMarkDuration = 6f;
    // what the marking hit and the detonation do to a shield, this many times their damage, + per Passive level (Tommy,
    // 2026-12-07: 200%, +40% a level, 400% at level 5; the shield only, health takes the normal hit; names are proposals)
    public float markShieldMultiplierBase     = 2f;
    public float markShieldMultiplierPerLevel = 0.4f;

    [Header("Path 3 - Ice Beam")]
    public float iceBeamDurationPerLevel         = 1f;
    public float iceBeamAttackSpeed              = 3f;
    public float iceBeamAttackSpeedPerLevel      = 0.4f;
    // how many insects one beam hits at once at the Skill's max level (Tommy, 2027-01-01)
    public int iceBeamMostHits                   = 3;

    [Tooltip("loops while his beam is on screen (Tommy, 2026-12-28: magic ice beam loop), fading in and out with it. one loop, also with two beams")]
    public SoundLoopParts iceBeamSound;
    [Tooltip("as his bonded plant's hit sets off a Snow Mark, at the insect, once for a hit that sets off several")]
    public SoundEffect markConsumedSound;
    [Tooltip("as the player bonds him with a plant, once, when he dives into the snow and the roots come up")]
    public SoundEffect bondSound;

    // his art (Tommy, 2026-12-28, GD - Snowdrop Animations Prompt). his body's clips are in his controller; these are the frames
    // his scripts play. everything runs at 10 frames a second, only his idle at 6 (Tommy)
    [Header("Look")]
    public float animationFrameTime = 0.1f;
    // where things leave him, in pixels from the top left of his 128 px frame as he faces left: the snowball out of one hand and
    // out of the other, and the middle of the ball his beam comes from
    public Vector2 firstThrowPixel  = new Vector2(55f, 78f);
    public Vector2 secondThrowPixel = new Vector2(39f, 80f);
    public Vector2 beamBallPixel    = new Vector2(57f, 85f);

    [Header("Look - Snowball")]
    public Sprite[] snowballStart;
    public Sprite[] snowballLoop;
    public Sprite[] snowballEnd;
    public Sprite[] snowballSnow;
    public Sprite[] snowballSparkle;

    // one part of the beam: played once as it appears, over and over, and once as it goes
    [System.Serializable]
    public struct BeamPart
    {
        public Sprite[] start, loop, end;
        public bool Ready => start != null && start.Length > 0 && loop != null && loop.Length > 0 && end != null && end.Length > 0;
    }

    [Header("Look - Ice Beam")]
    public BeamPart beamOrigin;
    public BeamPart beamMiddle;
    public BeamPart beamImpact;
    public Sprite[] beamSnow;
    public Sprite beamSnowflake;
    public Sprite beamCyanBit;

    [Header("Look - Snow Mark")]
    public Sprite[] snowMarkLoop;
    // the mark's icon for wherever status icons show. nothing in the game shows them yet
    public Sprite snowMarkIcon;
}
