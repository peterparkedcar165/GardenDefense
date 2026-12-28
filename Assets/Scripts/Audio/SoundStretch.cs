using System.Collections.Generic;
using UnityEngine;

// a sound played faster or slower at the same pitch (Tommy, 2026-12-28: "make it so that the pitch doesn't change but the speed
// of the sound does"). an audio source's own pitch changes both at once, so the sound is cut into short overlapping pieces that
// are laid closer together, or further apart, each taken from where it lines up best with the piece before. made once for each
// sound and speed, then kept
public static class SoundStretch
{
    // in samples: a piece is about 0.05 seconds, a new one starts every half piece, and it may be moved by up to Reach
    private const int Piece = 2048, Step = Piece / 2, Reach = 512, EndFade = 256;

    private static readonly Dictionary<(AudioClip, int), AudioClip> made = new Dictionary<(AudioClip, int), AudioClip>();

    // the clip at this speed, or null when its samples can't be read (a streamed or compressed in memory one)
    public static AudioClip At(AudioClip clip, float speed)
    {
        int percent = Mathf.RoundToInt(speed * 100f);
        if (clip == null || percent <= 0) return null;
        if (percent == 100) return clip;
        if (made.TryGetValue((clip, percent), out AudioClip ready) && ready != null) return ready;

        if (clip.loadType != AudioClipLoadType.DecompressOnLoad || clip.samples <= 0) return null;
        float[] samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0)) return null;
        float[] stretched = Stretch(samples, clip.channels, percent / 100f);
        AudioClip result = AudioClip.Create($"{clip.name} x{percent / 100f}", stretched.Length / clip.channels, clip.channels, clip.frequency, false);
        result.SetData(stretched, 0);
        made[(clip, percent)] = result;
        return result;
    }

    // samples: every channel's, one after the other for each moment
    public static float[] Stretch(float[] samples, int channels, float speed)
    {
        int length = samples.Length / channels;
        int newLength = Mathf.Max(1, Mathf.RoundToInt(length / speed));
        float[] result = new float[newLength * channels];

        // the channels are moved together, by their sum, so left and right stay in step
        float[] sum = new float[length];
        for (int i = 0; i < length; i++)
            for (int c = 0; c < channels; c++) sum[i] += samples[i * channels + c];

        int from = 0;
        for (int start = 0; start < newLength; start += Step)
        {
            if (start > 0) from = BestStart(sum, from + Step, Mathf.RoundToInt(start * speed));
            int count = Mathf.Min(Piece, Mathf.Min(newLength - start, length - from));
            for (int i = 0; i < count; i++)
            {
                // each piece fades in over the one before and out under the next; the first one starts at full
                float weight = start == 0 && i < Step ? 1f : 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * i / Piece);
                for (int c = 0; c < channels; c++)
                    result[(start + i) * channels + c] += samples[(from + i) * channels + c] * weight;
            }
        }

        // a sped up sound may stop a little before its own quiet end: a short fade, so it doesn't click
        int fade = Mathf.Min(EndFade, newLength);
        for (int i = 0; i < fade; i++)
            for (int c = 0; c < channels; c++) result[(newLength - 1 - i) * channels + c] *= i / (float)fade;
        return result;
    }

    // where to take the next piece from: around wanted, the place that sounds most like what would have come next
    private static int BestStart(float[] sum, int next, int wanted)
    {
        int first = Mathf.Max(0, wanted - Reach), last = Mathf.Min(sum.Length - 1, wanted + Reach);
        int best = Mathf.Clamp(wanted, 0, sum.Length - 1);
        if (next >= sum.Length) return best;
        float score = 0f;
        // roughly first, then to the sample
        for (int at = first; at <= last; at += 2) Try(sum, next, at, 4, ref best, ref score);
        int rough = best;
        score = 0f;
        for (int at = Mathf.Max(first, rough - 1); at <= Mathf.Min(last, rough + 1); at++) Try(sum, next, at, 1, ref best, ref score);
        return best;
    }

    private static void Try(float[] sum, int next, int at, int skip, ref int best, ref float score)
    {
        int count = Mathf.Min(Step, sum.Length - Mathf.Max(next, at));
        float alike = 0f, loud = 1e-6f;
        for (int i = 0; i < count; i += skip)
        {
            float b = sum[at + i];
            alike += sum[next + i] * b;
            loud += b * b;
        }
        alike /= Mathf.Sqrt(loud);
        if (alike > score) { score = alike; best = at; }
    }
}
