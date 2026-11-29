using UnityEngine;

public class LevelMusic : MonoBehaviour
{
    [SerializeField] private AudioClip music;
    [SerializeField] private float crossfadeDuration = 1f;
    [Tooltip("per track volume, lower this for louder files")]
    [SerializeField] [Range(0f, 1f)] private float volume = 1f;

    // a level opens on this track while the loadout and fertilizer are picked, and its own music starts once the
    // fertilizer is picked (Tommy, 2026-11-29). one track for every level, set on the MusicPlayer prefab; the main
    // menu's player ignores it
    [Header("Loadout and fertilizer pick")]
    [Tooltip("plays in a level until the fertilizer is picked, then the level's own music takes over")]
    [SerializeField] private AudioClip preLevelMusic;
    [SerializeField] [Range(0f, 1f)] private float preLevelVolume = 1f;

    private static LevelMusic current;

    private void Awake() => current = this;

    private void OnDestroy()
    {
        if (current == this) current = null;
    }

    private void Start()
    {
        if (MusicManager.instance == null) return;
        // only level scenes have a GameManager, and a level starts on its loadout and fertilizer pick. with no pick
        // track set yet the music that was playing carries on until the pick ends
        if (GameManager.instance != null)
        {
            if (preLevelMusic != null) MusicManager.instance.Play(preLevelMusic, crossfadeDuration, preLevelVolume);
        }
        else PlayOwn();
    }

    private void PlayOwn()
    {
        if (music != null) MusicManager.instance.Play(music, crossfadeDuration, volume);
    }

    // the fertilizer picked (or none to pick): the level's own music crossfades in
    public static void StartLevelMusic()
    {
        if (current != null && MusicManager.instance != null) current.PlayOwn();
    }
}
