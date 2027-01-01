using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// rings of gold flames that pulse out from the foot of the sunray to the edge of what it burns (Tommy, 2027-01-01, GD - Sunray
// Flames Prompt: "the particles appear at the middle, and then spread outwards up until they reach the end of the radius and
// disappear", "make the particles spawn in a circular pulsing manner rather than just random scatter"). an object of its own beside
// the sunray, and a flame that is out needs nothing from it any more: it goes its way from where it started and fades by itself,
// whether the beam moves on, shrinks or is gone (Tommy, 2027-01-01: "make sure that the particles are independent from the sunray
// itself, so they disappear on their own rather than relying on the sunray")
public class SunrayFlames : MonoBehaviour
{
    // his numbers, from the bars of his page, as fields on the Sunray prefab. pixels are 64 a tile
    [System.Serializable]
    public class Numbers
    {
        [Tooltip("flames in a ring, evenly spaced")]
        public int flamesInRing = 28;
        [Tooltip("rings a second, the first one as the beam appears")]
        public float ringsPerSecond = 5f;
        [Tooltip("seconds a flame takes from the inner shape to the edge, at an even speed")]
        public float secondsToEdge = 0.4f;
        [Tooltip("a flame's size, 1 = its 32 pixel picture")]
        public float size = 1f;
        [Tooltip("how much bigger or smaller than that a flame may be, 0.1 = 10%")]
        public float sizeVariation = 0.1f;
        [Tooltip("its size as it starts, and as it reaches the edge (evenly in between)")]
        public float sizeAtStart = 0.9f;
        public float sizeAtEdge = 0.45f;
        [Tooltip("the flat oval the flames start on, in pixels, round the Sunray's spot. it grows with the beam's width")]
        public float innerWidth = 24f;
        public float innerHeight = 8f;
        [Tooltip("how far out they go, in pixels, for the 48 pixel area of Skill level 0. it grows with the area")]
        public float reach = 50f;
        [Tooltip("the last part of the way, over which a flame fades from opaque to gone")]
        public float fadeShare = 0.3f;
        [Tooltip("seconds each of its 9 frames shows")]
        public float frameSeconds = 0.13f;
    }

    private const float PixelsPerTile = 64f;
    // the sunray his numbers were picked on, Skill level 0: an area of 48 pixels and a beam of 32, in tiles
    private const float BaseArea = 0.75f, BaseBeam = 0.5f;

    // the flames of one ring, used again for a later ring once they are all at the edge
    private class Ring
    {
        public float born;
        public bool turned;
        public Vector3 spot;   // where the sunray was as it appeared
        public readonly List<SpriteRenderer> flames = new List<SpriteRenderer>();
        public readonly List<int> firstFrame = new List<int>();
        public readonly List<float> size = new List<float>();
    }

    private static Sprite[] frames;
    private Numbers numbers;
    private Transform sunray;
    private SpriteRenderer beam;
    // the flames that move down the screen: a group that sorts a hair below the beam's foot, so they are over the beam from the moment
    // they appear, and a plant standing further down is still in front of them
    private Transform front;
    private float frontDrop;
    private Vector2 inner;
    private float outer, age;
    private int made;
    private bool stopped;
    private readonly List<Ring> live = new List<Ring>(), spare = new List<Ring>();

    // beamWidth: the beam's width in tiles
    public static SunrayFlames Begin(Transform sunray, SpriteRenderer beam, Numbers numbers, float area, float beamWidth)
    {
        if (numbers == null || numbers.flamesInRing <= 0 || numbers.ringsPerSecond <= 0f || numbers.secondsToEdge <= 0f) return null;
        if (frames == null || frames.Length == 0)
        {
            frames = Resources.LoadAll<Sprite>("SunrayFlame");
            System.Array.Sort(frames, (a, b) => a.rect.x.CompareTo(b.rect.x));
        }
        if (beam == null || frames.Length == 0) return null;

        GameObject go = new GameObject("Sunray Flames");
        go.transform.position = sunray.position;
        SunrayFlames flames = go.AddComponent<SunrayFlames>();
        flames.numbers = numbers;
        flames.sunray = sunray;
        flames.beam = beam;
        flames.inner = new Vector2(numbers.innerWidth, numbers.innerHeight) * (0.5f / PixelsPerTile * beamWidth / BaseBeam);
        flames.outer = numbers.reach / PixelsPerTile * area / BaseArea;
        GameObject over = new GameObject("In front");
        over.transform.SetParent(go.transform, false);
        flames.frontDrop = Mathf.Min(0f, beam.transform.position.y - sunray.position.y) - 0.01f;
        over.transform.localPosition = new Vector3(0f, flames.frontDrop, 0f);
        SortingGroup group = over.AddComponent<SortingGroup>();
        group.sortingLayerID = beam.sortingLayerID;
        group.sortingOrder = beam.sortingOrder;
        flames.front = over.transform;
        flames.Show();
        return flames;
    }

    // no new rings. the flames already out go on to the edge, and this is gone with the last of them
    public void Stop() => stopped = true;

    // after the sunray has moved, so a new ring starts where one that homes is now
    private void LateUpdate()
    {
        age += Time.deltaTime;
        if (sunray != null) transform.position = sunray.position;
        Show();
        if (stopped && live.Count == 0) Destroy(gameObject);
    }

    private void Show()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            if (age - live[i].born < numbers.secondsToEdge) continue;
            foreach (SpriteRenderer flame in live[i].flames) flame.enabled = false;
            spare.Add(live[i]);
            live.RemoveAt(i);
        }
        // each ring is due at its own time, whatever the frame rate. one that would be at the edge already is left out
        while (!stopped && made / numbers.ringsPerSecond <= age)
        {
            float born = made / numbers.ringsPerSecond;
            if (age - born < numbers.secondsToEdge) live.Add(NewRing(born, made % 2 == 1));
            made++;
        }
        foreach (Ring ring in live) Place(ring);
    }

    private Ring NewRing(float born, bool turned)
    {
        Ring ring;
        if (spare.Count > 0)
        {
            ring = spare[spare.Count - 1];
            spare.RemoveAt(spare.Count - 1);
        }
        else
        {
            ring = new Ring();
            for (int i = 0; i < numbers.flamesInRing; i++)
            {
                SpriteRenderer flame = new GameObject("Flame").AddComponent<SpriteRenderer>();
                flame.gameObject.layer = beam != null ? beam.gameObject.layer : 0;
                flame.sharedMaterial = beam != null ? beam.sharedMaterial : flame.sharedMaterial;
                if (beam != null) flame.sortingLayerID = beam.sortingLayerID;
                flame.transform.SetParent(transform, false);
                ring.flames.Add(flame);
                ring.firstFrame.Add(0);
                ring.size.Add(1f);
            }
        }
        ring.born = born;
        ring.turned = turned;
        ring.spot = transform.position;
        for (int i = 0; i < ring.flames.Count; i++)
        {
            ring.firstFrame[i] = Random.Range(0, frames.Length);
            ring.size[i] = numbers.size * (1f + Random.Range(-numbers.sizeVariation, numbers.sizeVariation));
            // over the beam if it moves down the screen, behind it if it moves up. set here, once, when it appears
            ring.flames[i].transform.SetParent(Way(ring, i).y < 0f ? front : transform, false);
            ring.flames[i].enabled = true;
        }
        return ring;
    }

    // every other ring is turned by half the space between two flames (a proposal of the prompt)
    private static Vector2 Way(Ring ring, int i)
    {
        float angle = (i + (ring.turned ? 0.5f : 0f)) / ring.flames.Count * Mathf.PI * 2f;
        float up = Mathf.Sin(angle);
        return new Vector2(Mathf.Cos(angle), Mathf.Abs(up) < 0.0001f ? 0f : up);
    }

    private void Place(Ring ring)
    {
        float lived = age - ring.born, way = Mathf.Clamp01(lived / numbers.secondsToEdge);
        float scale = Mathf.Lerp(numbers.sizeAtStart, numbers.sizeAtEdge, way);
        Color colour = new Color(1f, 1f, 1f, numbers.fadeShare > 0f ? Mathf.Clamp01((1f - way) / numbers.fadeShare) : 1f);
        int step = numbers.frameSeconds > 0f ? (int)(lived / numbers.frameSeconds) : 0;
        // this object is where the sunray is, the ring stays where it started
        Vector2 back = ring.spot - transform.position;
        for (int i = 0; i < ring.flames.Count; i++)
        {
            SpriteRenderer flame = ring.flames[i];
            Vector2 to = Way(ring, i);
            Vector2 at = back + Vector2.Lerp(Vector2.Scale(to, inner), to * outer, way);
            bool over = to.y < 0f;
            // it always stands upright. the lower on the screen is in front: the ones behind the beam sort by where they stand, as
            // plants do, the ones over it by their order inside their group
            flame.transform.localPosition = new Vector3(at.x, over ? at.y - frontDrop : at.y, 0f);
            flame.transform.localScale = Vector3.one * (ring.size[i] * scale);
            flame.sortingOrder = over ? Mathf.RoundToInt(-at.y * PixelsPerTile) : beam != null ? beam.sortingOrder : flame.sortingOrder;
            flame.sprite = frames[(ring.firstFrame[i] + step) % frames.Length];
            flame.color = colour;
        }
    }
}
