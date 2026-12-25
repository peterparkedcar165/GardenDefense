using UnityEngine;

public class LevelMusic : MonoBehaviour
{
    [SerializeField] private AudioClip music;
    [SerializeField] private float crossfadeDuration = 1f;
    [Tooltip("per track volume, lower this for louder files")]
    [SerializeField] [Range(0f, 1f)] private float volume = 1f;

    // Discoveries, Plant Growth and the Nursery share Tommy's relaxed daytime theme (2026-12-24). the first two are scenes
    // whose music player plays it; the Nursery is a panel over the main menu, so it plays it itself when it opens and hands
    // the main menu's own track back when it closes. the clip sits in Resources for that
    private const string MenuScreensTrack = "Music/menuScreensPlaceholder";
    private const float MenuScreensCrossfade = 1.5f;

    private void Start() => PlayTrack();

    // this player's track, crossfaded in (nothing happens when it's already the one playing)
    public void PlayTrack()
    {
        if (MusicManager.instance != null && music != null)
            MusicManager.instance.Play(music, crossfadeDuration, volume);
    }

    // the menu screens' track, for a screen that opens without a scene of its own (the Nursery)
    public static void PlayMenuScreensTrack()
    {
        if (MusicManager.instance == null) return;
        AudioClip clip = Resources.Load<AudioClip>(MenuScreensTrack);
        if (clip != null) MusicManager.instance.Play(clip, MenuScreensCrossfade, 1f);
    }

    // the scene's own track again, once such a screen closes over it
    public static void PlaySceneTrack()
    {
        LevelMusic here = FindAnyObjectByType<LevelMusic>();
        if (here != null) here.PlayTrack();
    }
}
