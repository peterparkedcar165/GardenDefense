using UnityEngine;

// a sound in three parts for something that lasts as long as it lasts (Tommy, 2026-12-24: the rhodiola's heal, "sometimes it
// heals for long, sometimes it heals for just half a second"): its beginning, its loop for as long as it goes on, and its
// ending. the loop is scheduled on the audio clock to start the sample the beginning ends (the parts are cut from one
// recording, the loop's end crossfaded into its start), so there is no gap. stopping crossfades whatever is playing into the
// ending; stopped while the beginning is still rising, the beginning just fades out (the ending starts loud). one per user,
// made once and played again and again, routed through the game's sound effects mixer group like SfxPlayer's sounds
public class SegmentedLoop : MonoBehaviour
{
    // how long whatever is playing takes to give way to the ending, and the beginning to fade out when stopped early
    private const float EndCrossfade = 0.08f, EarlyFade = 0.15f;

    private AudioSource begin, loop, end;
    private SoundLoopParts parts;
    private bool playing;
    private double loopStartsAt;
    // fading out: the sources going quiet, from what volume, and since when
    private float fadeStart = -1f, fadeLength;
    private float beginFrom, loopFrom;
    private float endIn = -1f;

    public bool IsPlaying => playing;

    // one for this transform, made the first time
    public static SegmentedLoop On(Transform owner)
    {
        Transform found = owner.Find("SegmentedLoop");
        if (found != null && found.TryGetComponent(out SegmentedLoop existing)) return existing;
        GameObject go = new GameObject("SegmentedLoop");
        go.transform.SetParent(owner, false);
        SegmentedLoop player = go.AddComponent<SegmentedLoop>();
        player.begin = player.NewSource();
        player.loop = player.NewSource();
        player.loop.loop = true;
        player.end = player.NewSource();
        return player;
    }

    private AudioSource NewSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        if (GameManager.instance != null && GameManager.instance.audioSource != null)
            source.outputAudioMixerGroup = GameManager.instance.audioSource.outputAudioMixerGroup;
        return source;
    }

    // from the beginning (a heal starting again while its ending plays cuts the ending)
    public void Play(SoundLoopParts sound)
    {
        if (sound == null || sound.loop == null) return;
        parts = sound;
        playing = true;
        fadeStart = -1f;
        endIn = -1f;
        end.Stop();
        float volume = sound.volume;
        double now = AudioSettings.dspTime + 0.02;
        begin.Stop();
        loop.Stop();
        loop.clip = sound.loop;
        loop.volume = volume;
        if (sound.begin != null)
        {
            begin.clip = sound.begin;
            begin.volume = volume;
            begin.PlayScheduled(now);
            loopStartsAt = now + (double)sound.begin.samples / sound.begin.frequency;
        }
        else loopStartsAt = now;
        loop.PlayScheduled(loopStartsAt);
    }

    // the ending, or a short fade when the beginning hasn't risen yet
    public void Stop()
    {
        if (!playing) return;
        playing = false;
        bool early = parts != null && parts.begin != null && AudioSettings.dspTime < loopStartsAt - parts.begin.length * (1f - parts.earlyShare);
        beginFrom = begin.volume;
        loopFrom = loop.volume;
        fadeStart = Time.unscaledTime;
        if (early || parts == null || parts.end == null)
        {
            fadeLength = EarlyFade;
            loop.Stop();
            return;
        }
        fadeLength = EndCrossfade;
        end.clip = parts.end;
        end.volume = 0f;
        end.Play();
        endIn = Time.unscaledTime;
    }

    // at once, no ending (its owner switched off)
    public void Silence()
    {
        playing = false;
        fadeStart = -1f;
        endIn = -1f;
        begin.Stop();
        loop.Stop();
        end.Stop();
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (endIn >= 0f && parts != null)
        {
            float t = Mathf.Clamp01((now - endIn) / EndCrossfade);
            end.volume = parts.volume * t;
            if (t >= 1f) endIn = -1f;
        }
        if (fadeStart < 0f) return;
        float k = Mathf.Clamp01((now - fadeStart) / Mathf.Max(0.001f, fadeLength));
        begin.volume = beginFrom * (1f - k);
        loop.volume = loopFrom * (1f - k);
        if (k >= 1f)
        {
            begin.Stop();
            loop.Stop();
            fadeStart = -1f;
        }
    }

    private void OnDisable() => Silence();
}

// the three parts of a SegmentedLoop and their volume, set on a plant's data
[System.Serializable]
public class SoundLoopParts
{
    [Tooltip("played once at the start, rising into the loop")]
    public AudioClip begin;
    [Tooltip("loops for as long as it goes on; it starts the sample the beginning ends")]
    public AudioClip loop;
    [Tooltip("played once when it stops, crossfaded in from whatever is playing")]
    public AudioClip end;
    [Range(0f, 1f)] public float volume = 0.5f;
    [Tooltip("stopped within this share of the beginning (still rising), it just fades out instead of playing the ending")]
    [Range(0f, 1f)] public float earlyShare = 0.4f;
}
