using UnityEngine;

// the Leaf Assassin's numbers (Tommy, 2026-12-29, GD - Leaf Assassin Prompt). Tommy's own: the 30 s Relocate, 120% and 20% a level
// against an insect that doesn't see him, 6 s Invisible. the others are proposals of the prompt, for him to tune in play
[CreateAssetMenu(fileName = "LeafAssassinData", menuName = "Scriptable Objects/PlantData/LeafAssassin")]
public class LeafAssassinData : PlantData
{
    [Header("Relocate")]
    [Tooltip("seconds between two moves to another tile")]
    public float relocateCooldown = 30f;
    [Tooltip("tiles a second as he runs to it")]
    public float relocateSpeed = 9f;

    [Header("On the path")]
    [Tooltip("he fights ground insects within this many tiles of his tile; his range circle shows it")]
    public float coverRange = 3f;
    [Tooltip("tiles a second to an insect and home again")]
    public float pathSpeed = 4f;
    [Tooltip("how much of him is drawn while he is Invisible")]
    [Range(0f, 1f)] public float invisibleAlpha = 0.35f;

    // his idle is the Animator's (LeafAssassin_Idle); these are put over it. facing left, 64 pixels a tile
    [Header("His body")]
    public Sprite runPose;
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

    [Header("Small things")]
    public Sprite leaf;
    public Sprite noticeEye;
}
