using UnityEngine;

// the Poison effect's sound (Tommy, 2026-12-25: "there is a poison bubble linger loop, that is the sound effect loop for the
// Poison effect. please make it really low"), on the bubbles a Poisoned insect gives off (Resources/PoisonBubbles): it loops
// for as long as there are any. one loop for all of them, so a poisoned crowd is no louder than one insect. it fades out
// after the last and holds while the game is paused (SegmentedLoop). its volume is set on the prefab, 0.025 (Tommy, 2026-12-26: half of the 0.05 it had).
public class PoisonBubbleSound : MonoBehaviour
{
    [SerializeField] private SoundLoopParts sound;

    private static int bubbling;
    private static SegmentedLoop loop;

    private void OnEnable()
    {
        if (++bubbling > 1 && loop != null) return;
        if (loop == null) loop = SegmentedLoop.On(new GameObject("Poison Bubble Loop").transform);
        loop.Play(sound);
    }

    private void OnDisable()
    {
        if (--bubbling == 0 && loop != null) loop.Stop();
    }
}
