using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// the psychic rings of the Poison Shroom's attack and of Mind Control (Tommy, 2026-12-26: "when the poison shroom unleashes
// his attack, this circle appears on top of him at a very small size and increases in size and lerps to opacity 0", "on the
// target, the circle appears at full size, and reduces down to 0 then the damage occurs", "both the insect's and the poison
// shroom's ring start at 50% transparency"). one ring each for the attack, SkillRings for the skill, "and on the last ring
// hit is when the skill actually hits". every number of theirs is here. a ring lies over the middle of its body and over its
// afterimage and pink edge, in front of that body only, lit like it, hidden while it is (fog, darkness) and gone with it.
// it runs on game time and waits while the Poison Shroom is Frozen Solid, as his hit does
public class MindRing : MonoBehaviour
{
    // his opens fast, then slower, from OpenFrom to OpenTo times the art's size (its ring is 50 of 64 pixels), and fades out
    private const float OpenLength = 0.6f, OpenFrom = 0.08f, OpenTo = 1.6f;
    // the insect's closes slowly, then faster, and grows stronger (its end at 100% is the prompt's proposal). an attack's takes
    // as long as his hit's delay (PoisonShroomData.attackHitDelay) instead of CloseLength
    public const float CloseLength = 0.4f;
    private const float CloseFrom = 1.3f, CloseEase = 0.55f;
    private const float StartOpacity = 0.5f, CloseOpacity = 1f;
    // the skill's rings, and the seconds between two of them
    public const int SkillRings = 3;
    public const float SkillStagger = 0.25f;
    // from the cast to the moment the last ring on the insect is closed: 0.9
    public const float SkillLength = (SkillRings - 1) * SkillStagger + CloseLength;
    // further forward than the afterimage and the pink edge, all of it next to nothing
    private const float InFront = 0.003f;

    private PoisonShroom from;
    private SpriteRenderer body, ring;
    private SortingGroup sorter;
    private bool closing;
    private float age, length;
    private int born;
    // the middle of what is drawn of its body, in the sprite's own space. as it was when the ring came up, so the frames of
    // an animation don't jolt it
    private Vector2 middle;

    // body: the renderer of whom it lies on, himself (opening) or the insect (closing)
    public static MindRing Open(PoisonShroom from, Sprite art, float delay = 0f) =>
        Make(from, from, art, false, OpenLength, delay);
    public static MindRing Close(PoisonShroom from, Insect on, Sprite art, float length, float delay = 0f) =>
        Make(from, on, art, true, length, delay);

    private static MindRing Make(PoisonShroom from, Entity on, Sprite art, bool closing, float length, float delay)
    {
        SpriteRenderer body = on != null ? on.MainRenderer : null;
        if (from == null || body == null || body.sprite == null || art == null || length <= 0f) return null;
        GameObject go = new GameObject("Mind Ring");
        go.layer = body.gameObject.layer;
        MindRing made = go.AddComponent<MindRing>();
        made.from = from;
        made.body = body;
        made.closing = closing;
        made.length = length;
        made.age = -delay;
        made.born = Time.frameCount;
        made.middle = PixelMask.DrawnBox(body.sprite).center;
        made.sorter = go.AddComponent<SortingGroup>();
        GameObject drawn = new GameObject("Ring");
        drawn.layer = go.layer;
        drawn.transform.SetParent(go.transform, false);
        made.ring = drawn.AddComponent<SpriteRenderer>();
        made.ring.sprite = art;
        // the body's own lit look, not the red flash it wears as it is hit
        made.ring.sharedMaterial = on.NormalSpriteMaterial != null ? on.NormalSpriteMaterial : body.sharedMaterial;
        made.Place();
        return made;
    }

    // for a cast that came to nothing
    public static void Stop(List<MindRing> rings)
    {
        foreach (MindRing ring in rings)
            if (ring != null) Destroy(ring.gameObject);
        rings.Clear();
    }

    private void LateUpdate()
    {
        if (body == null || from == null || !from.IsAlive) { Destroy(gameObject); return; }
        // counted from the frame after it came up, like the wait for his hit (Plant.WaitUnfrozen), so both end together
        if (Time.frameCount != born && !from.IsFrozenSolid) age += Time.deltaTime;
        if (age >= length) { Destroy(gameObject); return; }
        Place();
    }

    private void Place()
    {
        float u = Mathf.Clamp01(age / length);
        float size = closing
            ? CloseFrom * (1f - (CloseEase * u + (1f - CloseEase) * u * u))
            : OpenFrom + (OpenTo - OpenFrom) * (1f - (1f - u) * (1f - u));
        float opacity = Mathf.Lerp(StartOpacity, closing ? CloseOpacity : 0f, u);

        ring.color = new Color(1f, 1f, 1f, opacity * body.color.a);
        ring.enabled = body.enabled && age >= 0f;
        ring.forceRenderingOff = body.forceRenderingOff;

        MindAfterimage.SortInFront(sorter, body, InFront);
        Vector3 at = new Vector3(body.flipX ? -middle.x : middle.x, body.flipY ? -middle.y : middle.y, 0f);
        // as big on every body, so not its body's scale
        ring.transform.position = body.transform.TransformPoint(at);
        ring.transform.localScale = new Vector3(size, size, 1f);
    }
}
