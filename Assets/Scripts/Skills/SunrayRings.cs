using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// drawn oval rings that pulse out all the way up the sunray, growing and fading away (Tommy, 2027-01-01, GD - Sunray Rings Prompt:
// "could you instead draw an oval ring that disappears rather than using particles?"). the rings of flames at its foot are
// SunrayFlames. an object of its own beside the sunray: its rings stay centred on a beam that homes, and the ones already out finish
// by themselves once the beam shrinks or is gone (proposals of the prompt). each ring is two drawings of his, the far half behind
// the beam and the near half over it, always on the same frame
public class SunrayRings : MonoBehaviour
{
    // his numbers, from the bars of his page, as fields on the Sunray prefab. pixels are 64 a tile. the ring's shape (27 x 16 to
    // 76 x 50 pixels) and its 3 pixel line are in the art. half as fast since the first look in the game, 4 pulses a second and 0.35 s
    // before (Tommy, 2027-01-01: "the animation should be half as fast, but also the time between each ring's spawn should be doubled")
    [System.Serializable]
    public class Numbers
    {
        [Tooltip("pixels from one ring to the next up the beam, and from the Sunray's spot to the lowest one. it grows with the area")]
        public float distance = 90f;
        [Tooltip("pulses a second, the first one as the beam appears")]
        public float pulsesPerSecond = 2f;
        [Tooltip("seconds from one ring going off to the next one above it. 0 = all at the same moment")]
        public float secondsBetweenRings = 0f;
        [Tooltip("seconds a ring takes to grow to its edge, at an even speed")]
        public float secondsToEdge = 0.7f;
        [Tooltip("the last part of the way, over which a ring fades from opaque to gone")]
        public float fadeShare = 0.5f;
    }

    private const float PixelsPerTile = 64f;
    // the area his numbers were picked on, Skill level 0: 48 pixels, in tiles
    private const float BaseArea = 0.75f;
    // how far in front of the beam's foot the near halves sort, and how far behind it the far halves. the flames over the beam sort
    // twice as far in front (SunrayFlames), so they are drawn over the rings
    private const float Beside = 0.005f;

    private static Sprite[] farFrames, nearFrames;
    private Numbers numbers;
    private Transform sunray;
    private SpriteRenderer beam;
    // the far and the near halves. each is a group, so the whole set sorts at the beam's foot and not by each ring's own height
    private Transform far, near;
    private readonly List<SpriteRenderer> farHalves = new List<SpriteRenderer>(), nearHalves = new List<SpriteRenderer>();
    private float scale, tallest, age, stoppedAt = float.PositiveInfinity;
    private int shown;

    // tallest: how far up the beam goes, in tiles
    public static SunrayRings Begin(Transform sunray, SpriteRenderer beam, Numbers numbers, float area, float tallest)
    {
        if (numbers == null || numbers.distance <= 0f || numbers.pulsesPerSecond <= 0f || numbers.secondsToEdge <= 0f || area <= 0f) return null;
        if (farFrames == null || farFrames.Length == 0) farFrames = Frames("SunrayRingFar");
        if (nearFrames == null || nearFrames.Length == 0) nearFrames = Frames("SunrayRingNear");
        if (beam == null || farFrames.Length == 0 || nearFrames.Length != farFrames.Length) return null;

        GameObject go = new GameObject("Sunray Rings");
        go.transform.position = sunray.position;
        SunrayRings rings = go.AddComponent<SunrayRings>();
        rings.numbers = numbers;
        rings.sunray = sunray;
        rings.beam = beam;
        rings.scale = area / BaseArea;
        rings.tallest = tallest;
        float foot = beam.transform.position.y - sunray.position.y;
        rings.far = Group(go.transform, "Far halves", beam, foot + Beside);
        rings.near = Group(go.transform, "Near halves", beam, foot - Beside);
        rings.Show();
        return rings;
    }

    private static Sprite[] Frames(string sheet)
    {
        Sprite[] frames = Resources.LoadAll<Sprite>(sheet);
        System.Array.Sort(frames, (a, b) => a.rect.x.CompareTo(b.rect.x));
        return frames;
    }

    private static Transform Group(Transform under, string name, SpriteRenderer beam, float height)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.transform.localPosition = new Vector3(0f, height, 0f);
        SortingGroup group = go.AddComponent<SortingGroup>();
        group.sortingLayerID = beam.sortingLayerID;
        group.sortingOrder = beam.sortingOrder;
        return go.transform;
    }

    // no new pulses. the rings already out finish, and this is gone with the last of them
    public void Stop() => stoppedAt = Mathf.Min(stoppedAt, age);

    // on game time, after the sunray has moved
    private void LateUpdate()
    {
        age += Time.deltaTime;
        if (sunray != null) transform.position = sunray.position;
        Show();
        if (shown == 0 && age > stoppedAt) Destroy(gameObject);
    }

    // every ring that is out now. where and how far along each one is follows from the time alone, so nothing is kept of a ring
    private void Show()
    {
        int before = shown;
        shown = 0;
        float step = numbers.distance / PixelsPerTile * scale;
        for (int ring = 0, rings = RingsInView(step); ring < rings; ring++)
        {
            float time = age - ring * numbers.secondsBetweenRings;
            for (int pulse = Mathf.Max(0, Mathf.CeilToInt((time - numbers.secondsToEdge) * numbers.pulsesPerSecond)); pulse / numbers.pulsesPerSecond <= time; pulse++)
            {
                float lived = time - pulse / numbers.pulsesPerSecond;
                if (age - lived > stoppedAt) continue;
                Draw((ring + 1) * step, Mathf.Clamp01(lived / numbers.secondsToEdge));
            }
        }
        for (int i = shown; i < before; i++) farHalves[i].enabled = nearHalves[i].enabled = false;
    }

    // up the beam as far as the camera sees, and one more
    private int RingsInView(float step)
    {
        Camera view = Camera.main;
        float up = tallest;
        if (view != null) up = Mathf.Min(up, view.transform.position.y + view.orthographicSize - transform.position.y + step);
        return Mathf.Max(0, Mathf.FloorToInt(up / step));
    }

    private void Draw(float height, float way)
    {
        if (shown == farHalves.Count)
        {
            farHalves.Add(Half(far));
            nearHalves.Add(Half(near));
        }
        int frame = Mathf.Min(farFrames.Length - 1, (int)(way * farFrames.Length));
        Color colour = new Color(1f, 1f, 1f, numbers.fadeShare > 0f ? Mathf.Clamp01((1f - way) / numbers.fadeShare) : 1f);
        Put(farHalves[shown], farFrames[frame], height - far.localPosition.y, colour);
        Put(nearHalves[shown], nearFrames[frame], height - near.localPosition.y, colour);
        shown++;
    }

    private SpriteRenderer Half(Transform group)
    {
        SpriteRenderer half = new GameObject("Ring").AddComponent<SpriteRenderer>();
        half.transform.SetParent(group, false);
        half.transform.localScale = Vector3.one * scale;
        if (beam != null)
        {
            half.gameObject.layer = beam.gameObject.layer;
            half.sharedMaterial = beam.sharedMaterial;
            half.sortingLayerID = beam.sortingLayerID;
        }
        return half;
    }

    private static void Put(SpriteRenderer half, Sprite sprite, float height, Color colour)
    {
        half.sprite = sprite;
        half.color = colour;
        half.transform.localPosition = new Vector3(0f, height, 0f);
        half.enabled = true;
    }
}
