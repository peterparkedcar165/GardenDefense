using UnityEngine;
using UnityEngine.Audio;

// shared background sounds for a biome: looping ones, and scattered one shots played one at a time at random moments
// (ScatteredAmbience). create one asset per biome and assign it to every LevelConfig in that biome
[CreateAssetMenu(fileName = "AmbienceProfile", menuName = "Garden Defense/Ambience Profile")]
public class AmbienceProfile : ScriptableObject
{
    [Tooltip("route to the ambient mixer group so the ambient volume bar controls it")]
    public AudioMixerGroup output;
    [Tooltip("each clip loops the whole time")]
    public AmbienceEntry[] sounds;

    [Header("Scattered one shots")]
    [Tooltip("played one at a time at random moments instead of looping (the cave's water drips, Tommy 2026-11-29: 'they will be randomly scattered'): a random clip each time, never the same one twice in a row")]
    public AmbienceEntry[] scatteredSounds;
    [Tooltip("seconds between two scattered sounds, picked between these each time")]
    public float scatterMinGap = 1.5f;
    public float scatterMaxGap = 5f;
    [Range(0.5f, 2f)] public float scatterMinPitch = 0.9f;
    [Range(0.5f, 2f)] public float scatterMaxPitch = 1.1f;
    [Tooltip("each scattered sound is panned at random up to this far left or right, so it seems to come from somewhere else")]
    [Range(0f, 1f)] public float scatterPan = 0.5f;

    public bool HasScattered
    {
        get
        {
            if (scatteredSounds == null) return false;
            foreach (AmbienceEntry entry in scatteredSounds)
                if (entry != null && entry.clip != null) return true;
            return false;
        }
    }
}

[System.Serializable]
public class AmbienceEntry
{
    public AudioClip clip;
    [Tooltip("per clip volume, lower this for louder files")]
    [Range(0f, 1f)] public float volume = 1f;
}
