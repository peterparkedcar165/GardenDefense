using UnityEngine;

[CreateAssetMenu(fileName = "TermiteData", menuName = "Scriptable Objects/InsectData/Termite")]
public class TermiteData : InsectData
{
    [Header("Termite")]
    public float bonusPerTermite = 3f;
    public float swarmRange = 3f;
    // a spawn's swarm (Tommy, 2026-12-10: swarms of 3 to 7): the spawned termite and its companions, the size picked at random
    // in this range for each spawn
    [Min(1)] public int swarmSizeMin = 3;
    [Min(1)] public int swarmSizeMax = 7;

    public int RollCompanions() => Mathf.Max(0, Random.Range(swarmSizeMin, Mathf.Max(swarmSizeMin, swarmSizeMax) + 1) - 1);
    public float AverageCompanions => Mathf.Max(0f, (swarmSizeMin + Mathf.Max(swarmSizeMin, swarmSizeMax)) * 0.5f - 1f);
}
