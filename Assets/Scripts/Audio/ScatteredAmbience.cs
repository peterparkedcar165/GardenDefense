using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// an ambience profile's scattered one shots (Tommy, 2026-11-29: the cave's water drips "will be randomly scattered"): one
// clip at a time at a random moment, a random one each time but never the same twice in a row, each with its own pitch
// and stereo pan, through the profile's mixer group so the ambient volume bar controls them. timed in real time, like
// the looping ambience beside it, which keeps playing on a paused screen too. a few voices, so a drip still ringing out
// isn't cut off by the next
public class ScatteredAmbience : MonoBehaviour
{
    private const int VoiceCount = 3;

    private AmbienceProfile _profile;
    private readonly List<AudioSource> _voices = new List<AudioSource>();
    private int _nextVoice;
    private int _lastClip = -1;
    private Coroutine _routine;
    private readonly List<int> _choices = new List<int>();

    // the profile's scattered sounds playing on host, or null when it has none
    public static ScatteredAmbience Begin(GameObject host, AmbienceProfile profile)
    {
        if (host == null || profile == null || !profile.HasScattered) return null;
        ScatteredAmbience self = host.AddComponent<ScatteredAmbience>();
        self._profile = profile;
        for (int i = 0; i < VoiceCount; i++)
        {
            AudioSource voice = host.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.loop = false;
            voice.spatialBlend = 0f;
            voice.outputAudioMixerGroup = profile.output;
            self._voices.Add(voice);
        }
        self.SetPlaying(true);
        return self;
    }

    // on: a sound every so often; off: no new ones (one already playing rings out)
    public void SetPlaying(bool on)
    {
        if (on == (_routine != null)) return;
        if (on) _routine = StartCoroutine(Run());
        else
        {
            StopCoroutine(_routine);
            _routine = null;
        }
    }

    private void OnDisable() => _routine = null;

    private IEnumerator Run()
    {
        while (true)
        {
            float min = Mathf.Max(0.05f, _profile.scatterMinGap);
            yield return new WaitForSecondsRealtime(Random.Range(min, Mathf.Max(min, _profile.scatterMaxGap)));
            PlayOne();
        }
    }

    private void PlayOne()
    {
        AmbienceEntry[] entries = _profile.scatteredSounds;
        if (entries == null) return;
        // a random clip, never the one just played when there is another to pick
        _choices.Clear();
        for (int i = 0; i < entries.Length; i++)
            if (entries[i] != null && entries[i].clip != null && i != _lastClip) _choices.Add(i);
        if (_choices.Count == 0 && _lastClip >= 0 && _lastClip < entries.Length && entries[_lastClip] != null && entries[_lastClip].clip != null)
            _choices.Add(_lastClip);
        if (_choices.Count == 0) return;
        int pick = _choices[Random.Range(0, _choices.Count)];
        _lastClip = pick;

        AudioSource voice = _voices[_nextVoice];
        _nextVoice = (_nextVoice + 1) % _voices.Count;
        voice.clip = entries[pick].clip;
        voice.volume = entries[pick].volume;
        voice.pitch = Random.Range(_profile.scatterMinPitch, Mathf.Max(_profile.scatterMinPitch, _profile.scatterMaxPitch));
        voice.panStereo = Random.Range(-_profile.scatterPan, _profile.scatterPan);
        voice.Play();
    }
}
