using UnityEngine;

// a sound played once that can be cut short, for something that may be interrupted (the Snowdrop's wind up, Tommy, 2026-12-28):
// it fades out when asked, or by itself when its owner is gone, holds while the game is paused, and is gone once over. played
// through the game's sound effects mixer group like SfxPlayer's sounds. one of the effect's clips, picked at random
public class HeldSound : MonoBehaviour
{
    private const float OwnerGoneFade = 0.1f;

    private AudioSource source;
    private Transform owner;
    private bool held;
    private float volume, fadeLength, fadeLeft = -1f;

    // speed: how fast it plays, at the same pitch (SoundStretch)
    public static HeldSound Play(SoundEffect sfx, Transform owner, float speed = 1f)
    {
        if (sfx == null || sfx.clips == null) return null;
        SoundClip pick = null;
        int pool = 0;
        foreach (SoundClip c in sfx.clips)
            if (c != null && c.clip != null && Random.Range(0, ++pool) == 0) pick = c;
        if (pick == null) return null;

        HeldSound sound = new GameObject("HeldSound").AddComponent<HeldSound>();
        sound.owner = owner;
        sound.volume = pick.volume;
        AudioSource made = sound.source = sound.gameObject.AddComponent<AudioSource>();
        made.playOnAwake = false;
        AudioClip atSpeed = SoundStretch.At(pick.clip, speed);
        made.clip = atSpeed != null ? atSpeed : pick.clip;
        made.volume = pick.volume;
        made.pitch = Random.Range(pick.minPitch, pick.maxPitch);
        made.spatialBlend = 0f;
        if (GameManager.instance != null && GameManager.instance.audioSource != null)
            made.outputAudioMixerGroup = GameManager.instance.audioSource.outputAudioMixerGroup;
        made.Play();
        return sound;
    }

    public void FadeOut(float seconds)
    {
        if (fadeLeft >= 0f) return;
        fadeLength = fadeLeft = Mathf.Max(0.01f, seconds);
    }

    private void Update()
    {
        bool gamePaused = Time.timeScale <= 0f;
        if (gamePaused != held)
        {
            held = gamePaused;
            if (held) source.Pause();
            else source.UnPause();
        }
        if (held) return;
        if (owner == null) FadeOut(OwnerGoneFade);
        if (fadeLeft >= 0f)
        {
            fadeLeft -= Time.unscaledDeltaTime;
            source.volume = volume * Mathf.Clamp01(fadeLeft / fadeLength);
        }
        if (!source.isPlaying || source.volume <= 0f) Destroy(gameObject);
    }
}
