using UnityEngine;

// the red part of a range circle: where its plant can't target, behind obstacles and cliffs (LineOfSight;
// Tommy, 2026-11-27). a child of the circle, so it shows, hides and scales with it, drawn as a sprite like the circle
// itself, with the circle's own material and sorting. it used to be a mesh, but the sprite shader takes its colour from
// the sprite renderer, so on a mesh it often drew nothing (Tommy saw no red on placed plants). its picture is painted
// from the rays, and only again when they or the range change
public class SightShade : MonoBehaviour
{
    // well over the circle itself (0.2), so the blocked part reads clearly (Tommy, 2026-11-27: 0.32, then 0.5, then this)
    private static readonly Color32 ShadeColor = new Color32(255, 38, 38, 179);
    // texels across the circle: 256 keeps the edge smooth on ordinary ranges; a circle as wide as the map (the Leaf
    // Ranger's, Tommy 2026-12-07) gets 512, so its red parts still have the shape of what hides them
    private const int Size = 256, WideSize = 512;
    private static int SizeFor(float range) => range > Plant.WideRange ? WideSize : Size;

    // per texel: its direction as a turn (0 to 1) and how far it is from the middle (circle space: the edge is at 0.5),
    // and where it is in circle space (the middle at 0, the edge at 0.5), for painting from another spot; one set per
    // size, shared by every shade of that size, like the paint buffer
    private sealed class Tables
    {
        public float[] turn, dist, x, y;
        public Color32[] paint;
    }
    private static readonly System.Collections.Generic.Dictionary<int, Tables> _tables = new System.Collections.Generic.Dictionary<int, Tables>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _tables.Clear();

    private SpriteRenderer _renderer;
    private Texture2D _texture;
    private Sprite _sprite;
    private int _size;
    private RayFan _fan;
    private int _version = -1;
    private float _range = -1f;
    private int _blocked;

    // the circle's shade, made the first time it's needed
    public static SightShade On(Transform circle)
    {
        Transform found = circle.Find("SightShade");
        if (found != null && found.TryGetComponent(out SightShade existing) && existing._renderer != null) return existing;
        GameObject go = new GameObject("SightShade", typeof(SpriteRenderer), typeof(SightShade));
        go.layer = circle.gameObject.layer;
        go.transform.SetParent(circle, false);
        SightShade shade = go.GetComponent<SightShade>();
        shade._renderer = go.GetComponent<SpriteRenderer>();
        shade.EnsureTexture(Size);
        SpriteRenderer circleSprite = circle.GetComponent<SpriteRenderer>();
        if (circleSprite == null) circleSprite = circle.GetComponentInChildren<SpriteRenderer>(true);
        if (circleSprite != null && circleSprite != shade._renderer)
        {
            shade._renderer.sharedMaterial = circleSprite.sharedMaterial;
            shade._renderer.sortingLayerID = circleSprite.sortingLayerID;
            shade._renderer.sortingOrder = circleSprite.sortingOrder;
        }
        shade._renderer.enabled = false;
        return shade;
    }

    // its picture at this many texels across, made again when the size changes
    private void EnsureTexture(int size)
    {
        if (_texture != null && _size == size) return;
        if (_sprite != null) Destroy(_sprite);
        if (_texture != null) Destroy(_texture);
        _size = size;
        _texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "SightShade", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        // one unit across, like the circle's own sprite, which its transform scales to twice the range
        _sprite = Sprite.Create(_texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        _renderer.sprite = _sprite;
    }

    // the lines from the circle's middle (RayFan), or null for a plant that sees everything; version changes whenever
    // they're cast again
    public void Show(RayFan fan, int version, float range)
    {
        if (fan == null) { Hide(); return; }
        if (!_fromElsewhere && ReferenceEquals(fan, _fan) && version == _version && Mathf.Approximately(range, _range)) return;
        _fan = fan;
        _version = version;
        _range = range;
        _fromElsewhere = false;
        _renderer.enabled = Paint(fan, range);
    }

    // the circle seen from another spot (the fan's own middle, not the circle's): a plant that targets through this
    // circle with its own eyes, a max level Snowdrop through his bond (Tommy, 2026-12-06). centre is the circle's middle
    public void ShowFrom(RayFan fan, int version, float range, Vector2 centre)
    {
        if (fan == null) { Hide(); return; }
        if (_fromElsewhere && ReferenceEquals(fan, _fan) && version == _version && Mathf.Approximately(range, _range) && centre == _centre) return;
        _fan = fan;
        _version = version;
        _range = range;
        _centre = centre;
        _fromElsewhere = true;
        _renderer.enabled = PaintFrom(fan, range, centre);
    }

    private bool _fromElsewhere;
    private Vector2 _centre;

    public void Hide()
    {
        if (_renderer != null) _renderer.enabled = false;
        _fan = null;
        _version = -1;
    }

    // a texel is red when it's inside the circle and the fan's middle can't see the ground there. false if nothing's
    // hidden
    private bool PaintFrom(RayFan fan, float range, Vector2 centre)
    {
        EnsureTexture(SizeFor(range));
        Tables tb = TablesFor(_size);
        Color32[] paint = tb.paint;
        float toWorld = 2f * range;
        _blocked = 0;
        for (int i = 0; i < paint.Length; i++)
        {
            bool hidden = tb.dist[i] <= 0.5f && !fan.Sees(centre + new Vector2(tb.x[i], tb.y[i]) * toWorld);
            paint[i] = hidden ? ShadeColor : default;
            if (hidden) _blocked++;
        }
        if (_blocked == 0) return false;
        _texture.SetPixels32(paint);
        _texture.Apply(false);
        return true;
    }

    // a texel is red when it's inside the circle and further out than its line gets (RayFan). false if nothing's
    // hidden
    private bool Paint(RayFan fan, float range)
    {
        EnsureTexture(SizeFor(range));
        Tables tb = TablesFor(_size);
        Color32[] paint = tb.paint;
        float toWorld = 2f * range;
        _blocked = 0;
        for (int i = 0; i < paint.Length; i++)
        {
            float d = tb.dist[i];
            bool hidden = d <= 0.5f && !fan.Seen(fan.Index01(tb.turn[i]), d * toWorld);
            paint[i] = hidden ? ShadeColor : default;
            if (hidden) _blocked++;
        }
        if (_blocked == 0) return false;
        _texture.SetPixels32(paint);
        _texture.Apply(false);
        return true;
    }

    private static Tables TablesFor(int size)
    {
        if (_tables.TryGetValue(size, out Tables tb)) return tb;
        int n = size * size;
        tb = new Tables { turn = new float[n], dist = new float[n], x = new float[n], y = new float[n], paint = new Color32[n] };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size - 0.5f, v = (y + 0.5f) / size - 0.5f;
                int i = y * size + x;
                tb.x[i] = u;
                tb.y[i] = v;
                tb.dist[i] = Mathf.Sqrt(u * u + v * v);
                float turn = Mathf.Atan2(v, u) / (2f * Mathf.PI);
                tb.turn[i] = turn < 0f ? turn + 1f : turn;
            }
        }
        _tables[size] = tb;
        return tb;
    }

    private void OnDestroy()
    {
        if (_sprite != null) Destroy(_sprite);
        if (_texture != null) Destroy(_texture);
    }

#if UNITY_EDITOR
    // for LineOfSight.LogReadout (F8): the red area's own state
    public string Describe()
    {
        Transform circle = transform.parent;
        return $"red area: active {gameObject.activeInHierarchy}, renderer {(_renderer == null ? "missing" : _renderer.enabled ? "on" : "off")}, " +
               $"{_blocked} red texels of {_size * _size}, built for range {_range:F2} version {_version}, " +
               $"layer {(_renderer != null ? _renderer.sortingLayerName + " " + _renderer.sortingOrder : "-")}, " +
               $"material {(_renderer != null && _renderer.sharedMaterial != null ? _renderer.sharedMaterial.name : "none")}, " +
               $"bounds {(_renderer != null ? _renderer.bounds.center.ToString("F2") + " " + _renderer.bounds.size.ToString("F2") : "-")}; " +
               $"circle '{(circle != null ? circle.name : "-")}' active {(circle != null && circle.gameObject.activeInHierarchy)}, " +
               $"scale {(circle != null ? circle.lossyScale.ToString("F2") : "-")}";
    }
#endif
}
