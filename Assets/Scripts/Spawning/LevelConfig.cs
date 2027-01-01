using UnityEngine;

[CreateAssetMenu(fileName = "LevelConfig", menuName = "Garden Defense/Level Config")]
public class LevelConfig : ScriptableObject
{
    [Header("level settings")]
    [Tooltip("used for save data (CompleteLevel calls)")]
    public int levelNumber;
    [Tooltip("the level's biome: the right panel's wood colour follows it (GameHUD). Auto goes by the level " +
        "number, in fives like the level selector: 1-5 Daytime, 6-10 Nighttime, 11-15 Desert, 16-20 Cave, " +
        "21-25 Snow, 26 on Underwater")]
    public Biome biome = Biome.Auto;
    public WeatherEntry[] weather;

    public Biome CurrentBiome => biome != Biome.Auto ? biome : Biomes.ForLevel(levelNumber);
    public TemperatureType temperature = TemperatureType.Normal;
    public int maxWaves = 40;
    public int startSunCount = 350;
    public int startHealth = 200;
    [Tooltip("highest upgrade level plants can reach in this level")]
    public int maxUpgradeLevel = 5;

    [Header("wave duration")]
    [Tooltip("duration in seconds of the very first wave")]
    public float minWaveDuration = 20f;
    [Tooltip("duration in seconds of the final wave")]
    public float maxWaveDuration = 32f;
    [Tooltip("shape of the duration ramp from wave 1 to final wave. x axis = wave progress (0 to 1), y axis = 0 to 1 (lerped between min and max)")]
    public AnimationCurve waveDurationCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Header("rest period")]
    public float restDuration = 12f;

    [Header("insect scaling")]
    [Tooltip("the per-wave health scaling stops at this multiplier; 0 or less = no cap. the +1 armor and " +
        "magic armor per wave stops at the same wave")]
    public float maxHealthMultiplier = 3f;
    // Tommy, 2027-01-01: 15% fewer insects in Levels 6 to 10 with 15% more health each, and the same sun, money and exp in all
    [Tooltip("every insect's Max Health (and starting shield) in this level, on top of the per-wave scaling and its cap. 1 = as it is")]
    public float insectHealthMultiplier = 1f;
    [Tooltip("the sun, money and exp of every kill in this level. 1 = as they are. parts of a whole are kept for the next kill")]
    public float killRewardMultiplier = 1f;

    // Tommy, 2026-12-28: "i would love everything to be done in sub groups". with two entrances a group was split over both
    [Tooltip("for a level with several entrances: a sub wave's insects all come in through the same one, and the next sub wave through the next one. off: every insect picks one at random")]
    public bool subWavesStayTogether = false;

    [Header("hand-authored waves")]
    [Tooltip("exact spawn scripting for specific wave numbers. a wave number with no entry here (or an entry with no sub-waves/trickle spawns) simply spawns nothing")]
    public WaveDefinition[] waves;

    [Header("elite waves")]
    [Tooltip("a bonus elite insect spawns every N waves (set to 0 to disable)")]
    public int eliteWaveInterval = 5;
    [Tooltip("which insect(s) spawn as the elite bonus. startDelay controls when in the wave they appear")]
    public LevelEliteEntry[] eliteInsects;

    [Header("fertilizers")]
    [Tooltip("the fertilizers this level offers before it starts; the player picks one. one whose " +
        "loadout condition fails (e.g. melt without fire, water and ice) is left off the screen. the " +
        "screen always shows 3: a short list is filled from MulchRegistry.fertilizers, never with a weather pick. " +
        "mulches aren't listed anywhere: they drop from insects (MulchRegistry)")]
    public FertilizerData[] fertilizers;

    [Header("loadout screen")]
    [Tooltip("plants marked Recommended on this level's loadout screen. Tommy picks them, from Level 6 on")]
    public PlantData[] recommendedPlants;

    [Header("ambience")]
    [Tooltip("looping background sounds, share one profile asset across a biome")]
    public AmbienceProfile ambience;

    private void OnValidate()
    {
        SyncSubWaveDurations();
        SyncMaxWaves();
    }

    // each sub-wave's duration is derived, not authored: the finish time of its own last spawn,
    // plus the pause before the next sub-wave. keeps it from silently desyncing as spawns are edited
    private void SyncSubWaveDurations()
    {
        if (waves == null) return;
        foreach (WaveDefinition wave in waves)
        {
            if (wave?.subWaves == null) continue;
            foreach (SubWaveDefinition sub in wave.subWaves)
            {
                if (sub == null) continue;

                float spawnFinish = 0f;
                if (sub.spawns != null)
                {
                    foreach (WaveSpawnEntry entry in sub.spawns)
                    {
                        if (entry == null || entry.insectData == null || entry.count <= 0) continue;
                        float entryFinish = entry.startDelay + entry.timeBetweenSpawns * Mathf.Max(0, entry.count - 1);
                        if (entryFinish > spawnFinish) spawnFinish = entryFinish;
                    }
                }
                sub.subWaveDuration = spawnFinish + sub.delayBeforeNext;
            }
        }
    }

    // keeps maxWaves synced to the highest hand-authored wave number, so the level always runs
    // through its last scripted wave. uses the highest waveNumber rather than waves.Length since
    // authoring is sparse (e.g. only wave 15 and wave 30 defined)
    private void SyncMaxWaves()
    {
        if (waves == null || waves.Length == 0) return;

        int highest = 0;
        foreach (WaveDefinition wave in waves)
        {
            if (wave != null && wave.waveNumber > highest)
                highest = wave.waveNumber;
        }
        if (highest > 0)
            maxWaves = highest;
    }
}
