using UnityEngine;

// the Leaf Assassin's numbers (Tommy, 2026-12-29, GD - Leaf Assassin Prompt). Tommy's own: the 30 s Relocate, 120% and 20% a level
// from behind (against an insect that didn't see him at first), 6 s Invisible. the others are proposals of the prompt, for him to tune in play
[CreateAssetMenu(fileName = "LeafAssassinData", menuName = "Scriptable Objects/PlantData/LeafAssassin")]
public class LeafAssassinData : PlantData
{
    [Header("Relocate")]
    [Tooltip("seconds between two moves to another tile")]
    public float relocateCooldown = 30f;
    [Tooltip("tiles a second as he runs to it, at his Base Movement Speed; what changes his Movement Speed changes this as much")]
    public float relocateSpeed = 6f;

    [Header("On the path")]
    [Tooltip("his Movement Speed: tiles a second to an insect and home again")]
    public float baseMovementSpeed = 3f;
    [Tooltip("how far his blades reach from where he stands. the circle he hunts in round his tile is his Base Attack Range")]
    public float strikeReach = 1.25f;
    [Tooltip("how much of him is drawn while he is Invisible")]
    [Range(0f, 1f)] public float invisibleAlpha = 0.5f;

    [Tooltip("as he takes off for a leap, on the path and on his way to another tile. not as he falls after Lethal Strike")]
    public SoundEffect jumpSound;
    [Tooltip("seconds the Attack Sound starts before each of his two strikes, so its loudest part and the hit come together")]
    public float swingLead = 0.06f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 4f;
    public float path1AttackSpeedPerLevel = 0.05f;
    public float path1AttackRangePerLevel = 0.2f;
    [Tooltip("what his attacks from behind deal, in all: 1.2 is 120%")]
    public float behindDamage = 1.2f;
    public float path1BehindDamagePerLevel = 0.2f;
    public float path1CriticalChancePerLevel = 0.03f;
    [Tooltip("max level: how long a kill or an assist turns him Invisible. evading an attack too, with Slip Away (its text says 6)")]
    public float invisibleSeconds = 6f;

    [Header("Path 2 Scaling")]
    public float passiveEvasion = 0.12f;
    public float path2EvasionPerLevel = 0.02f;
    public float passiveStealth = 0.12f;
    public float path2StealthPerLevel = 0.02f;
    [Tooltip("where no light reaches him: times his passive's Evasion and Stealth, and the Critical Chance of his Attack levels")]
    public float darknessMultiplier = 2f;

    [Header("Lethal Strike (every Base Passive Cooldown)")]
    [Tooltip("a flying insect within this many tiles of his tile")]
    public float lethalRange = 4f;
    [Tooltip("times his Attack Damage, before what an attack from behind deals on top")]
    public float lethalDamage = 1.5f;
    public float path2LethalDamagePerLevel = 0.2f;
    [Tooltip("seconds each Passive level takes off Base Passive Cooldown")]
    public float path2LethalCooldownPerLevel = 1f;
    public float lethalGroundSeconds = 3f;

    [Header("Thousand Cuts (within his Attack Range, for Base Skill Duration)")]
    [Tooltip("seconds each Skill level adds to Base Skill Duration")]
    public float path3SkillDurationPerLevel = 0.5f;
    [Tooltip("seconds each Skill level takes off Relocate Cooldown")]
    public float path3RelocateCooldownPerLevel = 2f;
    public float cutInterval = 0.25f;
    [Tooltip("times his Attack Damage, before what an attack from behind deals on top")]
    public float cutDamage = 1f;
    public float path3CutDamagePerLevel = 0.1f;
    [Tooltip("max level: how many more strikes a kill during Thousand Cuts gives him")]
    public int maxedStrikesPerKill = 3;
    [Tooltip("how much of him the player sees between two strikes while he is selected, 0 otherwise; for each strike he is all there")]
    [Range(0f, 1f)] public float cuttingAlpha = 0.2f;

    [Header("Plant Growth")]
    [Tooltip("5.2 Executioner: a hit that leaves an insect under this share of its Health finishes it")]
    public float executionerHealth = 0.1f;
    [Tooltip("10.1 Shadow Clones: what a shadow's strike deals of the damage of his own")]
    public float shadowDamage = 0.5f;
    [Tooltip("10.2 Death Mark: how much of the damage the skill's strikes dealt to an insect it takes again when the skill ends")]
    public float deathMarkShare = 0.25f;

    // his idle is the Animator's (LeafAssassin_Idle); these are put over it. facing left, 64 pixels a tile
    [Header("His body")]
    [Tooltip("his run, round and round while he runs (Tommy's, 2026-12-29: fast legs, the cape at its own calmer pace)")]
    public Sprite[] runFrames;
    public float runFrameSeconds = 0.06f;
    public Sprite strikePose;
    public Sprite crouchPose;
    [Tooltip("on his tile he crouches (the prompt's pose for it) instead of playing his idle")]
    public bool crouchesAtHome = false;
    public Sprite[] takeOffFrames;
    public float takeOffFrameSeconds = 0.11f;
    [Tooltip("played round and round in the air, after the take off")]
    public Sprite[] airFrames;
    public float airFrameSeconds = 0.09f;
    [Tooltip("coming down and back to his feet, each with its own seconds below")]
    public Sprite[] landFrames;
    public float[] landFrameSeconds = { 0.07f, 0.08f, 0.09f, 0.1f, 0.18f, 0.09f };

    // Tommy's (2026-12-29: "for the skill where he appears and dashes and slashes on the targets randomly, but also for the passive
    // where he teleports to flying targets"). the times and the distances are proposals of GD - Leaf Assassin Dash and Stab Prompt
    [System.Serializable]
    public struct StabStep
    {
        [Tooltip("which picture, from 1. his strike lands as the 4th shows")]
        public int frame;
        public float seconds;
    }

    [Header("His dash and stab (Thousand Cuts and Lethal Strike)")]
    [Tooltip("as he appears behind an insect and dashes at it. each dash fades out the one before it")]
    public SoundEffect dashSound;
    [Tooltip("1 to 3 he dashes with the dagger back, 4 is the stab, 5 and 6 hold it, 7 to 9 draw it back")]
    public Sprite[] dashStabFrames;
    [Tooltip("one strike of Thousand Cuts, for a Cut Interval of 0.25; another one makes these seconds as much shorter or longer")]
    public StabStep[] cutStab;
    [Tooltip("Lethal Strike. once it is over he blinks back, or drops down there for a target that is nearer")]
    public StabStep[] lethalStab;
    [Tooltip("tiles behind the insect: where he appears, and where he is as he stabs")]
    public float dashFrom = 1.2f, dashTo = 0.55f;
    [Tooltip("Thousand Cuts only, where he dashes through the insect: tiles before it as his strike lands, and tiles past it where he starts to fade")]
    public float cutDashTo = 0.3f, cutDashPast = 1f;
    [Tooltip("Thousand Cuts only: each strike comes at a random angle, up to this many degrees up or down")]
    [Range(0f, 80f)] public float cutDashAngle = 45f;
    [Tooltip("game pixels the screen jumps as a stab lands, and the seconds it takes to settle. the Acorn Knight's shield has 4 and 0.2")]
    public float stabShakePixels = 2f, stabShakeSeconds = 0.2f;

    [Header("Small things")]
    public Sprite leaf;
    public Sprite noticeEye;
    public Sprite slashStreak;
    [Tooltip("10.2 Death Mark, on each insect his skill struck")]
    public Sprite deathMark;
}
