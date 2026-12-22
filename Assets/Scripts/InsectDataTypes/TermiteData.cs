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

    public int RollCompanions() => RollCompanions(swarmSizeMin, swarmSizeMax);
    public float AverageCompanions => AverageCompanionsFor(swarmSizeMin, swarmSizeMax);

    // a swarm size set on a spawn entry instead of this range (WaveSpawnEntry.swarmSizeMin, swarmSizeMax)
    public static int RollCompanions(int min, int max) => Mathf.Max(0, Random.Range(Mathf.Max(1, min), Mathf.Max(min, max) + 1) - 1);
    public static float AverageCompanionsFor(int min, int max) => Mathf.Max(0f, (Mathf.Max(1, min) + Mathf.Max(min, max)) * 0.5f - 1f);
}
