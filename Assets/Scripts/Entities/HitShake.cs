using UnityEngine;
using System.Collections.Generic;

// a plant or an insect shakes from side to side as it is hit, along with the red tint (Tommy, 2026-12-26: "i would like to
// keep the red tint, but i would also like to use the shake you use, for both plants and insects", "DoT should make them
// shake a little bit only"). set off by Entity.TriggerHitFlash. a direct hit starts its shake again, and a tick never cuts
// short or weakens a direct hit's, and a hit a shield took whole shakes as well (the prompt's proposals).
// only the drawing moves: the shift is put on the body after everything has moved (this LateUpdate comes before all others,
// so the outlines, the afterimage and the pink edge that copy the body follow it) and taken off again before anything reads
// where it is, the physics too. it is on top of whatever else moves the body, and never adds up
[DefaultExecutionOrder(-10000)]
public class HitShake : MonoBehaviour
{
    // Tommy's numbers: how many pixels it goes each way, 64 to a tile whatever the art, and for how many seconds. half of the
    // 2 and 1 it began with (Tommy, 2026-12-26: "reduce the shaking on the entity hit by half, for both dot and other hits").
    // it moves in steps of half a pixel, or a tick's would round away. Speed is how fast it swings, in radians a second
    private const float HitPixels = 1f, HitTime = 0.24f;
    private const float TickPixels = 0.5f, TickTime = 0.12f;
    private const float Speed = 70f, PixelsPerTile = 64f, Step = 0.5f;

    // how far each shaking body is moved right now, for what follows a body but stays still (the health bar, PlantWidget)
    private static readonly Dictionary<Transform, float> shifts = new Dictionary<Transform, float>();
    public static float ShiftOf(Transform body) => body != null && shifts.TryGetValue(body, out float shift) ? shift : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => shifts.Clear();

    private Entity entity;
    private float age, length, far;
    // the body the shift is on, where it was and where it was put
    private Transform moved;
    private Vector3 before, after;
    // a body that is the entity itself (the Waterlily's) takes its shadow, bar and icons with it, so they are moved back
    private readonly List<Transform> held = new List<Transform>();
    private readonly List<Vector3> heldBy = new List<Vector3>();

    public static void Hit(Entity entity, bool tick)
    {
        if (!(entity is Plant) && !(entity is Insect)) return;
        if (!entity.TryGetComponent(out HitShake shake))
        {
            shake = entity.gameObject.AddComponent<HitShake>();
            shake.entity = entity;
        }
        else if (tick && shake.enabled && shake.far > TickPixels) return;
        shake.far = tick ? TickPixels : HitPixels;
        shake.length = tick ? TickTime : HitTime;
        shake.age = 0f;
        shake.enabled = true;
    }

    private void FixedUpdate() => TakeOff();
    private void Update() => TakeOff();
    private void OnDisable() => TakeOff();

    // on the red tint's clock, which runs on while the game is paused
    private void LateUpdate()
    {
        TakeOff();
        if (age >= length) { enabled = false; return; }
        float pixels = Mathf.Round(Mathf.Sin(age * Speed) * far / Step) * Step;
        age += Time.unscaledDeltaTime;
        if (pixels != 0f) PutOn(pixels / PixelsPerTile);
    }

    private Transform Body
    {
        get
        {
            if (entity is Insect insect && insect.visual != null) return insect.visual;
            SpriteRenderer sr = entity != null ? entity.MainRenderer : null;
            return sr != null ? sr.transform : null;
        }
    }

    private void PutOn(float shift)
    {
        moved = Body;
        if (moved == null) return;
        Vector3 across = Vector3.right * shift;
        before = moved.localPosition;
        moved.localPosition = before + (moved.parent != null ? moved.parent.InverseTransformVector(across) : across);
        after = moved.localPosition;
        shifts[moved] = shift;

        if (moved != transform) return;
        Vector3 back = moved.InverseTransformVector(across);
        foreach (Transform child in moved)
        {
            // its outlines are part of the drawing
            if (child.name == Entity.OutlineName) continue;
            child.localPosition -= back;
            held.Add(child);
            heldBy.Add(back);
        }
    }

    private void TakeOff()
    {
        // a body destroyed meanwhile still has to leave the list, which finds it by its reference
        if (moved is null) return;
        shifts.Remove(moved);
        // back exactly where it was, or by as much as it was moved if something else moved it since
        if (moved != null) moved.localPosition = moved.localPosition == after ? before : moved.localPosition - (after - before);
        for (int i = 0; i < held.Count; i++)
            if (held[i] != null) held[i].localPosition += heldBy[i];
        held.Clear();
        heldBy.Clear();
        moved = null;
    }
}
