using UnityEngine;

// the Leaf Assassin's numbers (Tommy, 2026-12-29, GD - Leaf Assassin Prompt). Tommy's own: the 30 s Relocate, 120% and 20% a level
// against an insect that doesn't see him, 6 s Invisible. the others are proposals of the prompt, for him to tune in play
[CreateAssetMenu(fileName = "LeafAssassinData", menuName = "Scriptable Objects/PlantData/LeafAssassin")]
public class LeafAssassinData : PlantData
{
    [Header("Relocate")]
    [Tooltip("seconds between two moves to another tile")]
    public float relocateCooldown = 30f;
    [Tooltip("tiles a second as he runs to it, at his Base Movement Speed; what changes his Movement Speed changes this as much")]
    public float relocateSpeed = 9f;

    [Header("On the path")]
    [Tooltip("his Movement Speed: tiles a second to an insect and home again")]
    public float baseMovementSpeed = 4f;
    [Tooltip("he fights ground insects within this many tiles of his tile; his range circle shows it")]
    public float coverRange = 3f;
    [Tooltip("how much of him is drawn while he is Invisible")]
    [Range(0f, 1f)] public float invisibleAlpha = 0.35f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 4f;
    public float path1AttackSpeedPerLevel = 0.05f;
    [Tooltip("the damage an insect that doesn't see him takes, in all: 1.2 is 120%")]
    public float unseenDamage = 1.2f;
    public float path1UnseenDamagePerLevel = 0.2f;
    [Tooltip("max level: how long a kill turns him Invisible")]
    public float invisibleSeconds = 6f;

    [Header("Path 2 Scaling")]
    public float passiveEvasion = 0.1f;
    public float path2EvasionPerLevel = 0.04f;
    public float passiveStealth = 0.2f;
    public float path2StealthPerLevel = 0.06f;

    [Header("Lethal Strike (every Base Passive Cooldown)")]
    [Tooltip("a flying insect within this many tiles of his tile")]
    public float lethalRange = 4f;
    [Tooltip("times his Attack Damage, before what an insect that doesn't see him takes on top")]
    public float lethalDamage = 3f;
    public float path2LethalDamagePerLevel = 0.4f;
    public float lethalGroundSeconds = 3f;

    [Header("Thousand Cuts (within Base Skill Radius)")]
    public int cuts = 8;
    public int path3CutsPerLevel = 1;
    public float cutInterval = 0.25f;
    [Tooltip("times his Attack Damage, before what an insect that doesn't see him takes on top")]
    public float cutDamage = 1.5f;
    [Tooltip("max level: how many strikes his kills can add")]
    public int cutsKillBonus = 5;
    [Tooltip("how much of him the player sees in it while he is selected, 0 otherwise")]
    [Range(0f, 1f)] public float cuttingAlpha = 0.2f;

    [Header("Plant Growth")]
    [Tooltip("5.2 Executioner: a hit that leaves an insect under this share of its Health finishes it")]
    public float executionerHealth = 0.1f;
    [Tooltip("10.1 Falling Leaves: seconds each of the skill's strikes stuns")]
    public float fallingLeavesStun = 0.5f;

    // his idle is the Animator's (LeafAssassin_Idle); these are put over it. facing left, 64 pixels a tile
    [Header("His body")]
    [Tooltip("his run, round and round while he runs (Tommy's, 2026-12-29: fast legs, the cape at its own calmer pace)")]
    public Sprite[] runFrames;
    public float runFrameSeconds = 0.06f;
    [Tooltip("his dash and stab (Tommy's, 2026-12-29): 1 to 3 the dagger back, 4 to 7 out, 8 and 9 back again. when each shows is in LeafAssassin")]
    public Sprite[] stabFrames;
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

    [Header("Small things")]
    public Sprite leaf;
    public Sprite noticeEye;
    public Sprite slashStreak;
}
