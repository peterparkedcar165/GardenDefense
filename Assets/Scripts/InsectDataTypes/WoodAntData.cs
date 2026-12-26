using UnityEngine;
using UnityEngine.Serialization;

// the Wood Ant's own numbers (Tommy, 2026-11-30, GD - Wood Ant Prompt; every number here is Claude's placeholder, proposal)
[CreateAssetMenu(fileName = "WoodAntData", menuName = "Scriptable Objects/InsectData/WoodAnt")]
public class WoodAntData : InsectData
{
    [Header("Wood Ant")]
    [Tooltip("the acid spray it fires (WoodAntProjectile)")]
    public GameObject projectilePrefab;
    public float projectileSpeed = 6f;
    [Tooltip("seconds it stands still charging the spray (Tommy: 2 to 3)")]
    public float channelTime = 2.5f;
    [Tooltip("seconds it stays rooted after spraying before it walks on")]
    public float postFireDelay = 0.35f;

    [Header("Corrosion on the plant hit")]
    [Tooltip("seconds it lasts; a new spray on top refreshes it and keeps all the reduction so far")]
    public float corrosionDuration = 8f;
    [Tooltip("the share of the plant's Defense taken at once, on the first spray only (Tommy, 2026-11-30: 25%, was a flat 15)")]
    [FormerlySerializedAs("corrosionInitialArmorShare")] public float corrosionInitialDefenseShare = 0.25f;
    [Tooltip("Defense taken every second while it lasts (Tommy: 1)")]
    [FormerlySerializedAs("corrosionArmorPerSecond")] public float corrosionDefensePerSecond = 1f;
}
