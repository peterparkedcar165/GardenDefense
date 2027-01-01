using UnityEngine;

// the bulb on an insect with Germinate (Tommy, 2026-12-24, Downloads/gd_bulb_rotate): his rotating bulb, 11 frames at 130 ms,
// stuck onto its sprite while Germinate lasts and gone when it ends, as the bloom goes off (GerminateEffect). drawn 20 by 20
// game pixels with a light green outline (Tommy: Resources/Effects/GerminateBulb, his 32 px frames shrunk once to 16 by 18 by
// majority colour, so it doesn't shimmer as the insect moves, then outlined 1 px in #A6EE8C), its middle on the insect's middle
// (its aim point; a plant's visual centre) horizontally and vertically, just in front of it, at its size whatever the insect's
// scale. it turns on game time (it holds while paused), and shows only while the insect's sprite does, at its fade. if the
// insect dies with it on, it stays behind where the insect died and blooms there on time (Linger)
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
        SpriteRenderer drawn = StickTo(target, "GerminateBulb", OrderAbove, out SpriteRenderer body);
        GerminateBulb bulb = drawn.gameObject.AddComponent<GerminateBulb>();
        bulb.sr = drawn;
        bulb.sr.sprite = f[0];
        bulb.body = body;
        bulb.Mirror();
        return bulb;
    }

    // over the Snowdrop's Snow Mark, which sits in the same place (Tommy, 2026-12-28; SnowMarkLook), and over the flames of a Burn
    // ("renders under germinate since germinate is transparent", Tommy, 2027-01-01; BurnFlames, one step over the body)
    private const int OrderAbove = 3;

    // an empty sprite on the entity's middle, this many steps over its body, for the bulb and the Snow Mark
    public static SpriteRenderer StickTo(Entity target, string name, int orderAbove, out SpriteRenderer body)
    {
        body = BodyOf(target);
        Transform parent = body != null ? body.transform : target.transform;
        GameObject go = new GameObject(name);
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
        SpriteRenderer drawn = go.AddComponent<SpriteRenderer>();
        if (body != null)
        {
            drawn.sortingLayerID = body.sortingLayerID;
            drawn.sortingOrder = body.sortingOrder + orderAbove;
        }
        // lit as the insect is (darker at night), with its own material, not a hit flash it may be showing right now
        if (target.NormalSpriteMaterial != null) drawn.sharedMaterial = target.NormalSpriteMaterial;
        return drawn;
    }

    public void Remove()
    {
        if (this != null) Destroy(gameObject);
    }

    // left behind by an insect that died with it on (GerminateEffect.OnTargetDied): it stays where it was, at its size and
    // still turning, and blooms when its time is up, on game time. without a bulb to show (no sheet) an unseen timer does it
    private bool lingering;
    private float lingerLeft;
    private System.Action bloom;

    public static void Linger(GerminateBulb bulb, Vector3 at, float seconds, System.Action bloom)
    {
        GerminateBulb seed = bulb;
        if (seed == null)
        {
            seed = new GameObject("GerminateSeed").AddComponent<GerminateBulb>();
            seed.transform.position = at;
        }
        else
        {
            seed.transform.SetParent(null, true);
            seed.transform.rotation = Quaternion.identity;
            seed.transform.localScale = Vector3.one;
        }
        // its own now: seen even where the insect was hidden (fog, darkness), no longer at the corpse's fade
        seed.body = null;
        if (seed.sr != null) seed.sr.enabled = true;
        seed.lingering = true;
        seed.lingerLeft = seconds;
        seed.bloom = bloom;
        seed.Mirror();
    }

    private void Update()
    {
        if (lingering)
        {
            lingerLeft -= Time.deltaTime;
            if (lingerLeft <= 0f)
            {
                lingering = false;
                System.Action go = bloom;
                bloom = null;
                Destroy(gameObject);
                go?.Invoke();
                return;
            }
        }
        Sprite[] f = Frames;
        if (sr == null || f == null || f.Length == 0) return;
        clock += Time.deltaTime;
        sr.sprite = f[(int)(clock / FrameTime) % f.Length];
    }

    private void LateUpdate() => Mirror();

    // 50% opaque (Tommy, 2026-12-25; it was 75%)
    private const float Opacity = 0.5f;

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
