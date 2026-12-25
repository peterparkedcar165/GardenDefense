using UnityEngine;

// the bulb on an insect with Germinate (Tommy, 2026-12-24, Downloads/gd_bulb_rotate): his rotating bulb, 11 frames at 130 ms,
// stuck onto its sprite while Germinate lasts and gone when it ends, as the bloom goes off (GerminateEffect). drawn 20 by 20
// game pixels with a light green outline (Tommy: Resources/Effects/GerminateBulb, his 32 px frames shrunk once to 16 by 18 by
// majority colour, so it doesn't shimmer as the insect moves, then outlined 1 px in #A6EE8C), its middle on the insect's middle
// (its aim point; a plant's visual centre) horizontally and vertically, just in front of it, at its size whatever the insect's
// scale. it turns on game time (it holds while paused), and shows only while the insect's sprite does, at its fade
public class GerminateBulb : MonoBehaviour
{
    private const float FrameTime = 0.13f;
    private const string SheetPath = "Effects/GerminateBulb";

    private static Sprite[] frames;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => frames = null;

    private SpriteRenderer sr;
    private SpriteRenderer body;
    private float clock;

    // the sheet's frames in order (GerminateBulb_0 to _10)
    private static Sprite[] Frames
    {
        get
        {
            if (frames != null) return frames;
            Sprite[] loaded = Resources.LoadAll<Sprite>(SheetPath);
            System.Array.Sort(loaded, (a, b) => Index(a.name).CompareTo(Index(b.name)));
            frames = loaded;
            return frames;
        }
    }

    private static int Index(string name)
    {
        int cut = name.LastIndexOf('_');
        return cut >= 0 && int.TryParse(name.Substring(cut + 1), out int i) ? i : 0;
    }

    // the sprite it sticks to: an insect's body (its Visual), a plant's main renderer, else the first one under it
    private static SpriteRenderer BodyOf(Entity target)
    {
        if (target is Insect insect && insect.visual != null && insect.visual.TryGetComponent(out SpriteRenderer insectBody)) return insectBody;
        if (target is Plant plant && plant.MainRenderer != null) return plant.MainRenderer;
        return target.GetComponentInChildren<SpriteRenderer>();
    }

    public static GerminateBulb Attach(Entity target)
    {
        if (target == null) return null;
        Sprite[] f = Frames;
        if (f == null || f.Length == 0) return null;
        SpriteRenderer body = BodyOf(target);
        Transform parent = body != null ? body.transform : target.transform;
        GameObject go = new GameObject("GerminateBulb");
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        // its middle on the entity's middle (Tommy, 2026-12-24: centred horizontally and vertically), one world unit a unit (an
        // insect's visual is scaled)
        Vector3 at = target is Insect bug ? bug.GetAimPoint()
            : target is Plant flower ? (Vector3)flower.VisualCenter
            : body != null ? body.bounds.center : target.transform.position;
        go.transform.position = new Vector3(at.x, at.y, parent.position.z);
        Vector3 scale = parent.lossyScale;
        go.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(scale.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(scale.y)), 1f);
        GerminateBulb bulb = go.AddComponent<GerminateBulb>();
        bulb.sr = go.AddComponent<SpriteRenderer>();
        bulb.sr.sprite = f[0];
        bulb.body = body;
        if (body != null)
        {
            bulb.sr.sortingLayerID = body.sortingLayerID;
            bulb.sr.sortingOrder = body.sortingOrder + 1;
        }
        // lit as the insect is (darker at night), with its own material, not a hit flash it may be showing right now
        if (target.NormalSpriteMaterial != null) bulb.sr.sharedMaterial = target.NormalSpriteMaterial;
        bulb.Mirror();
        return bulb;
    }

    public void Remove()
    {
        if (this != null) Destroy(gameObject);
    }

    private void Update()
    {
        Sprite[] f = Frames;
        if (f == null || f.Length == 0) return;
        clock += Time.deltaTime;
        sr.sprite = f[(int)(clock / FrameTime) % f.Length];
    }

    private void LateUpdate() => Mirror();

    // 75% opaque (Tommy, 2026-12-25)
    private const float Opacity = 0.75f;

    // seen while the insect's sprite is (fog and darkness hide insects), at its fade
    private void Mirror()
    {
        if (sr == null) return;
        if (body != null) sr.enabled = body.enabled;
        Color c = sr.color;
        c.a = Opacity * (body != null ? body.color.a : 1f);
        sr.color = c;
    }
}
