using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// the small flames that rise all round whatever burns (Tommy, 2027-01-01, GD - Burn Flame Prompt: "instead of just one burning sprite
// on top of the entity, let's make multiple burning particles around it, moving upwards"). every flame is this object's, not the
// target's: once it is out it needs nothing from it, it rises where it appeared and fades by itself, whether the target walks on,
// stops burning or is gone (Tommy: "make it so that these are also independent on the insect they are on"). all the flames of a level
// are in here and used again. the numbers are on BurnFlameStyle
public class BurnFlames : MonoBehaviour
{
    private const float PixelsPerTile = 64f;

    private class Flame
    {
        public SpriteRenderer drawn;
        public Vector3 from;
        public float age, size;
        public int firstFrame;
    }

    private static BurnFlames instance;
    private static Sprite[] frames;
    // the flames over a target stand on the Snow Mark's order, which is one over the body, and there is no free order between the two (the
    // bulb and the health bar are right above). their material draws one step earlier, so they are still under the mark
    private static Material under;
    private readonly List<Flame> live = new List<Flame>(), spare = new List<Flame>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        frames = null;
        under = null;
    }

    // one target's burning: where its flames start and how many there are. a Burn keeps one and feeds it time while it lasts
    public class Fire
    {
        private readonly SpriteRenderer body;
        private readonly SortingGroup group;
        // the middle of what is drawn of it, from its body's own place, and half the oval its flames start in
        private readonly Vector2 middle, oval;
        private readonly float aSecond;
        // the part of a flame still owed. a Burn that lands again goes on at a random part, so it neither skips nor doubles any
        private float due;

        public Fire(Entity target)
        {
            body = target.MainRenderer;
            if (body == null) return;
            group = target.GetComponent<SortingGroup>();
            due = Random.value;
            // what is drawn of it, without the empty border of its frame, on the art it rests in, so it doesn't change with every
            // frame of an animation
            Rect box = PixelMask.DrawnBox(RestArt(target, body));
            Vector2 scale = new Vector2(Mathf.Abs(body.transform.lossyScale.x), Mathf.Abs(body.transform.lossyScale.y));
            Vector2 size = box.size * scale;
            BurnFlameStyle style = BurnFlameStyle.Instance;
            middle = box.center * scale;
            oval = new Vector2(size.x * style.ovalWidth, size.y * style.ovalHeight) * 0.5f;
            aSecond = style.flamesASecond * (size.x + size.y) * PixelsPerTile / Mathf.Max(1f, style.forPixels);
        }

        // no new flames while it can't be seen (fog, darkness)
        private bool Seen => body != null && body.enabled && !body.forceRenderingOff && body.gameObject.activeInHierarchy && body.color.a > 0f;

        public void Burn(float seconds)
        {
            if (!Seen) return;
            due += seconds * aSecond;
            for (; due >= 1f; due -= 1f) Light();
        }

        // one flame, anywhere in the oval but its very middle, evenly over its surface. it begins on any of its 9 frames, never always on
    // the sheet's first (Tommy, 2027-01-01: "spawn with their first frame being randomized"; Add, flame.firstFrame)
        private void Light()
        {
            BurnFlameStyle style = BurnFlameStyle.Instance;
            float angle = Random.value * Mathf.PI * 2f, clear = style.clearMiddle * style.clearMiddle;
            float reach = Mathf.Sqrt(Mathf.Lerp(clear, 1f, Random.value));
            Vector2 at = new Vector2(Mathf.Cos(angle) * oval.x, Mathf.Sin(angle) * oval.y) * reach;
            bool turned = body.flipX != body.transform.lossyScale.x < 0f;
            Vector3 from = body.transform.position + new Vector3((turned ? -middle.x : middle.x) + at.x, middle.y + at.y, 0f)
                + Vector3.left * HitShake.ShiftOf(body.transform);
            // behind it if it starts in the upper half, in front of it in the lower half, under the Snow Mark and Germinate's bulb ("renders
            // under germinate since germinate is transparent", Tommy, 2027-01-01; SnowMarkLook, GerminateBulb). set here, once, when it
            // appears. under the tree tops it stays under them
            bool over = at.y <= 0f;
            if (group != null && group.enabled) Add(from, group.sortingLayerID, group.sortingOrder, false, body.gameObject.layer);
            else Add(from, body.sortingLayerID, body.sortingOrder + (over ? 1 : -1), over, body.gameObject.layer);
        }
    }

    private static Sprite RestArt(Entity target, SpriteRenderer body)
    {
        GameObject prefab = target is Plant plant ? plant.selfPrefab : target is Insect insect && insect.data != null ? insect.data.insectPrefab : null;
        Transform same = prefab == null ? null : body.transform == target.transform ? prefab.transform : prefab.transform.Find(body.name);
        return same != null && same.TryGetComponent(out SpriteRenderer rests) && rests.sprite != null ? rests.sprite : body.sprite;
    }

    private static void Add(Vector3 from, int layer, int order, bool over, int objectLayer)
    {
        if (frames == null || frames.Length == 0)
        {
            frames = Resources.LoadAll<Sprite>("Effects/BurnFlame");
            System.Array.Sort(frames, (a, b) => a.rect.x.CompareTo(b.rect.x));
        }
        if (frames.Length == 0) return;
        if (instance == null) instance = new GameObject("Burn Flames").AddComponent<BurnFlames>();
        BurnFlameStyle style = BurnFlameStyle.Instance;

        Flame flame;
        if (instance.spare.Count > 0)
        {
            flame = instance.spare[instance.spare.Count - 1];
            instance.spare.RemoveAt(instance.spare.Count - 1);
        }
        else
        {
            flame = new Flame { drawn = new GameObject("Flame").AddComponent<SpriteRenderer>() };
            flame.drawn.transform.SetParent(instance.transform, false);
        }
        if (style.material != null)
        {
            if (under == null) under = new Material(style.material) { renderQueue = style.material.renderQueue - 1 };
            flame.drawn.sharedMaterial = over ? under : style.material;
        }
        flame.from = from;
        flame.age = 0f;
        flame.size = style.size * (1f + Random.Range(-style.sizeVariation, style.sizeVariation));
        flame.firstFrame = Random.Range(0, frames.Length);
        flame.drawn.gameObject.layer = objectLayer;
        flame.drawn.sortingLayerID = layer;
        flame.drawn.sortingOrder = order;
        flame.drawn.enabled = true;
        instance.live.Add(flame);
        Place(flame, style);
    }

    // on game time, so they hold while the game is paused
    private void Update()
    {
        BurnFlameStyle style = BurnFlameStyle.Instance;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Flame flame = live[i];
            flame.age += Time.deltaTime;
            if (flame.age < style.seconds) { Place(flame, style); continue; }
            flame.drawn.enabled = false;
            spare.Add(flame);
            live[i] = live[live.Count - 1];
            live.RemoveAt(live.Count - 1);
        }
    }

    private static void Place(Flame flame, BurnFlameStyle style)
    {
        float way = Mathf.Clamp01(flame.age / Mathf.Max(0.01f, style.seconds));
        Transform at = flame.drawn.transform;
        at.position = flame.from + Vector3.up * (style.rise / PixelsPerTile * way);
        at.localScale = Vector3.one * (flame.size * Mathf.Lerp(1f, style.sizeAtEnd, way));
        float comes = style.fadeIn > 0f ? Mathf.Clamp01(way / style.fadeIn) : 1f, goes = style.fadeOut > 0f ? Mathf.Clamp01((1f - way) / style.fadeOut) : 1f;
        flame.drawn.color = new Color(1f, 1f, 1f, comes * goes);
        int step = style.frameSeconds > 0f ? (int)(flame.age / style.frameSeconds) : 0;
        flame.drawn.sprite = frames[(flame.firstFrame + step) % frames.Length];
    }
}
