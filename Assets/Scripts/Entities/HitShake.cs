using UnityEngine;
using System.Collections.Generic;

// a plant or an insect shakes from side to side as it is hit, along with the red tint (Tommy, 2026-12-26: "i would like to
// keep the red tint, but i would also like to use the shake you use, for both plants and insects", "DoT should make them
// shake a little bit only"), and harder or softer by the damage (Tommy, 2027-01-02: "i'd love to make the shake be softer and harder
// based on the type/amount of damage taken", PixelsOf). set off by Entity.TriggerHitFlash. a hit as strong as the shake is right now
// starts it again, a weaker one or a tick never cuts it short, and a hit a shield took whole shakes as well (the prompt's proposals).
// only the drawing moves: the shift is put on the body after everything has moved (this LateUpdate comes before all others,
// so the outlines, the afterimage and the pink edge that copy the body follow it) and taken off again before anything reads
// where it is, the physics too. it is on top of whatever else moves the body, and never adds up
[DefaultExecutionOrder(-10000)]
public class HitShake : MonoBehaviour
{
    // how many pixels it goes each way, 64 to a tile whatever the art. a hit that takes a tenth of its full health goes 1, which is what
    // every hit was before (Tommy, 2026-12-26: "reduce the shaking on the entity hit by half, for both dot and other hits", to 1 and
    // 0.5), down to half of that for a scratch and up with the share of its full health, to the most at 40%. a physical hit is harder, a
    // magic one softer, a critical one harder still; a tick of damage over time is half a hit, and never goes far (Claude's numbers)
    private const float Least = 0.5f, PerHealth = 5f, FullShare = 0.4f, Most = 3f, MostTick = 1f;
    private const float PhysicalShare = 1.25f, MagicShare = 0.75f, CritShare = 1.5f, TickShare = 0.5f;
    // for how many seconds: 0.24 at 1 pixel, as it was, and longer the harder it is, 0.4 at the most. a tick's stays Tommy's 0.12. what
    // is over 1 pixel dies down to that by the end (Claude's numbers)
    private const float HitTime = 0.16f, TimePerPixel = 0.08f, TickTime = 0.12f, Settled = 1f;
    // it moves in steps of half a pixel, or a tick's would round away. Speed is how fast it swings, in radians a second
    private const float Speed = 70f, PixelsPerTile = 64f, Step = 0.5f;

    // how far each shaking body is moved right now, for what follows a body but stays still (the health bar, PlantWidget)
    private static readonly Dictionary<Transform, float> shifts = new Dictionary<Transform, float>();
    public static float ShiftOf(Transform body) => body != null && shifts.TryGetValue(body, out float shift) ? shift : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => shifts.Clear();

    private Entity entity;
    private float age, length, far;
    // how far something else moves it to the side right now (Nudge)
    private float nudge;
    // the body the shift is on, where it was and where it was put
    private Transform moved;
    private Vector3 before, after;
    // a body that is the entity itself (the Waterlily's) takes its shadow, bar and icons with it, so they are moved back
    private readonly List<Transform> held = new List<Transform>();
    private readonly List<Vector3> heldBy = new List<Vector3>();

    // how hard a hit shakes what it lands on. damage: what it took in the end, its shields' part too
    public static float PixelsOf(Entity entity, float damage, DamageType type, bool tick, bool crit)
    {
        float share = Mathf.Min(FullShare, Mathf.Max(0f, damage) / Mathf.Max(1f, entity.maxHealth));
        float pixels = Least + PerHealth * share;
        if (type == DamageType.Physical) pixels *= PhysicalShare;
        else if (type == DamageType.Magic) pixels *= MagicShare;
        if (crit) pixels *= CritShare;
        return tick ? Mathf.Clamp(pixels * TickShare, Least, MostTick) : Mathf.Clamp(pixels, Least, Most);
    }

    // how far it goes right now
    private float Far => Mathf.Lerp(far, Mathf.Min(far, Settled), length > 0f ? age / length : 1f);

    public static void Hit(Entity entity, bool tick, float pixels)
    {
        if (!(entity is Plant) && !(entity is Insect)) return;
        if (!entity.TryGetComponent(out HitShake shake))
        {
            shake = entity.gameObject.AddComponent<HitShake>();
            shake.entity = entity;
        }
        else if (shake.enabled && shake.age < shake.length)
        {
            float now = shake.Far;
            if (now > pixels || (tick && now >= pixels && shake.length - shake.age > TickTime)) return;
        }
        shake.far = pixels;
        shake.length = tick ? TickTime : HitTime + TimePerPixel * pixels;
        shake.age = 0f;
        shake.enabled = true;
    }

    // moves the drawing of a body to the side, in pixels to the right, until it is told otherwise, on top of a hit's shake: the Bombardier Beetle trembles as it
    // charges, and it and the Wood Ant give a start as they shoot (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt)
    public static void Nudge(Entity entity, float pixels)
    {
        if (entity == null) return;
        if (!entity.TryGetComponent(out HitShake shake))
        {
            if (pixels == 0f) return;
            shake = entity.gameObject.AddComponent<HitShake>();
            shake.entity = entity;
        }
        shake.nudge = pixels;
        if (pixels != 0f) shake.enabled = true;
    }

    private void FixedUpdate() => TakeOff();
    private void Update() => TakeOff();
    private void OnDisable() => TakeOff();

    // on the red tint's clock, which runs on while the game is paused
    private void LateUpdate()
    {
        TakeOff();
        bool shakes = age < length;
        if (!shakes && nudge == 0f) { enabled = false; return; }
        float pixels = nudge;
        if (shakes)
        {
            pixels += Mathf.Round(Mathf.Sin(age * Speed) * Far / Step) * Step;
            age += Time.unscaledDeltaTime;
        }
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
