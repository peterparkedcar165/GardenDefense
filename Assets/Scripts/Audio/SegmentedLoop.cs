using UnityEngine;

// a sound in three parts for something that lasts as long as it lasts (Tommy, 2026-12-24: the rhodiola's heal, "sometimes it
// heals for long, sometimes it heals for just half a second"): its beginning, its loop for as long as it goes on, and its
// ending. one with no ending fades out when it stops (the rhodiola's since 2026-12-27, so nothing of it is left once her beam
// is gone), and a plain loop has no beginning either (the Poison effect's, PoisonBubbleSound). the loop is scheduled on the audio clock to start the sample the beginning ends (the parts are cut from one
// recording, the loop's end crossfaded into its start), so there is no gap. stopping crossfades whatever is playing into the
// ending; stopped while the beginning is still rising, the beginning just fades out (the ending starts loud). it holds while
// the game is paused (Tommy, 2026-12-24: the rhodiola's heal beam didn't stop looping on pause): every part pauses where it
// is and goes on when the game resumes, the loop scheduled again to start as the beginning ends. one per user, made once and
// played again and again, routed through the game's sound effects mixer group like SfxPlayer's sounds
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
    // a plain loop fading in: since when, and from what volume
    private float riseStart = -1f, riseFrom;
    private float endIn = -1f;
    // held for the game's pause: since when, and how long the beginning still had to go before the loop when it was held
    private bool held;
    private float heldSince;
    private double loopLeftAtHold = -1;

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
        // a plain loop wanted again while it is still fading out goes on from where it is, it doesn't start over
        bool goesOn = !playing && sound.begin == null && fadeStart >= 0f && loop.isPlaying && loop.clip == sound.loop;
        parts = sound;
        playing = true;
        fadeStart = -1f;
        endIn = -1f;
        end.Stop();
        float volume = sound.volume;
        bool rises = sound.begin == null && sound.fadeIn > 0f;
        riseStart = rises ? Time.unscaledTime : -1f;
        riseFrom = goesOn ? loop.volume : 0f;
        if (goesOn) { if (!rises) loop.volume = volume; return; }
        double now = AudioSettings.dspTime + 0.02;
        begin.Stop();
        loop.Stop();
        loop.clip = sound.loop;
        loop.volume = rises ? 0f : volume;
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
        riseStart = -1f;
        bool early = parts != null && parts.begin != null && AudioSettings.dspTime < loopStartsAt - parts.begin.length * (1f - parts.earlyShare);
        beginFrom = begin.volume;
        loopFrom = loop.volume;
        fadeStart = Time.unscaledTime;
        if (early || parts == null || parts.end == null)
        {
            fadeLength = parts != null && parts.end == null ? parts.fadeOut : EarlyFade;
            // still waiting for the beginning to end; a loop with no ending that is already going fades out instead
            if (AudioSettings.dspTime < loopStartsAt) loop.Stop();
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
        held = false;
        loopLeftAtHold = -1;
        fadeStart = -1f;
        riseStart = -1f;
        endIn = -1f;
        begin.Stop();
        loop.Stop();
        end.Stop();
    }

    private void Update()
    {
        bool gamePaused = Time.timeScale <= 0f;
        if (gamePaused != held)
        {
            if (gamePaused) Hold(); else Release();
        }
        if (held) return;
        float now = Time.unscaledTime;
        if (endIn >= 0f && parts != null)
        {
            float t = Mathf.Clamp01((now - endIn) / EndCrossfade);
            end.volume = parts.volume * t;
            if (t >= 1f) endIn = -1f;
        }
        if (riseStart >= 0f && parts != null)
        {
            float t = Mathf.Clamp01((now - riseStart) / Mathf.Max(0.001f, parts.fadeIn));
            loop.volume = Mathf.Lerp(riseFrom, parts.volume, t);
            if (t >= 1f) riseStart = -1f;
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

    // the game paused: every part stops where it is; a loop still waiting for the beginning to end is taken off the clock
    private void Hold()
    {
        held = true;
        heldSince = Time.unscaledTime;
        double dsp = AudioSettings.dspTime;
        loopLeftAtHold = playing && dsp < loopStartsAt ? loopStartsAt - dsp : -1;
        if (loopLeftAtHold >= 0) loop.Stop();
        begin.Pause();
        loop.Pause();
        end.Pause();
    }

    // the game goes on: every part from where it stopped, the waiting loop timed again to the beginning's end, and a fade
    // in progress goes on from where it was
    private void Release()
    {
        held = false;
        float pausedFor = Time.unscaledTime - heldSince;
        if (fadeStart >= 0f) fadeStart += pausedFor;
        if (riseStart >= 0f) riseStart += pausedFor;
        if (endIn >= 0f) endIn += pausedFor;
        begin.UnPause();
        loop.UnPause();
        end.UnPause();
        if (loopLeftAtHold >= 0 && playing)
        {
            loopStartsAt = AudioSettings.dspTime + loopLeftAtHold;
            loop.PlayScheduled(loopStartsAt);
        }
        loopLeftAtHold = -1;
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
    [Tooltip("played once when it stops, crossfaded in from whatever is playing. none: it fades out")]
    public AudioClip end;
    [Tooltip("seconds it takes to fade in when it starts, with no beginning")]
    [Min(0f)] public float fadeIn = 0f;
    [Tooltip("seconds it takes to fade out when it stops, with no ending")]
    [Min(0f)] public float fadeOut = 0.15f;
    [Range(0f, 1f)] public float volume = 0.5f;
    [Tooltip("stopped within this share of the beginning (still rising), it just fades out instead of playing the ending")]
    [Range(0f, 1f)] public float earlyShare = 0.4f;
}
