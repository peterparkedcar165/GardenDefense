using UnityEngine;

// the red part of a range circle: where its plant can't target, behind obstacles and cliffs (LineOfSight; Tommy, 2026-11-27).
// a child of the circle, so it shows, hides and scales with it, drawn on a sprite like the circle itself (a sprite shader on a
// mesh often drew nothing: Tommy saw no red on placed plants). since 2026-12-24 (Tommy: a huge range's circle got pixelated)
// it is no longer a picture painted 512 texels across however wide the circle: its shader (Resources/RangeCircle/SightShade)
// decides every screen pixel on the game's pixel grid from the lines' reaches (RayFan), handed over in a small float texture
// only when they're cast again, so it is as crisp as the art at any range and nothing is painted on the CPU
public class SightShade : MonoBehaviour
{
    // well over the circle itself (0.2), so the blocked part reads clearly (Tommy, 2026-11-27: 0.32, then 0.5, then this)
    private static readonly Color32 ShadeColor = new Color32(255, 38, 38, 179);
    // the lines' texture holds this many reaches a row (a map wide circle's 23000 lines take 6 rows)
    private const int RaysWidth = 4096;

    private static readonly int RaysId = Shader.PropertyToID("_Rays");
    private static readonly int RaysInfoId = Shader.PropertyToID("_RaysInfo");
    private static readonly int FanId = Shader.PropertyToID("_Fan");
    private static readonly int CircleId = Shader.PropertyToID("_Circle");
    private static readonly int GroundId = Shader.PropertyToID("_Ground");
    private static readonly int GroundInfoId = Shader.PropertyToID("_GroundInfo");
    private static readonly int PixelsId = Shader.PropertyToID("_PixelsPerUnit");

    // the one sprite every shade draws on: white, one unit across like the circle's own, which its transform scales to twice
    // the range; and whether the reaches can be full floats (else half floats)
    private static Sprite square;
    private static int floatRays = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        square = null;
        floatRays = -1;
    }

    private SpriteRenderer _renderer;
    private Material _material;
    private Texture2D _rays;
    private float[] _floats;
    private ushort[] _halves;
    // what it shows: the lines, their version, the circle's radius, and whether they start somewhere other than its middle
    private RayFan _fan;
    private int _version = -1;
    private float _range = -1f;
    private bool _fromElsewhere;
    private Vector2 _centre;
    // the lines last handed to the shader
    private RayFan _uploadedFan;
    private int _uploadedVersion = -1;
    private int _blocked;
    // or, for a plant that walks in its range, the pixels it can't walk on (ShowGround)
    private WalkShape _ground;
    private int _groundMade = -1;
    private Texture2D _groundPicture;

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
        shade._renderer.sprite = Square;
        shade._renderer.color = ShadeColor;
        Shader shader = RangeCircleLook.SightShader;
        if (shader != null)
        {
            shade._material = new Material(shader) { name = "Sight Shade" };
            shade._material.SetFloat(PixelsId, LightMask.PixelsPerUnit);
            shade._renderer.sharedMaterial = shade._material;
        }
        SpriteRenderer circleSprite = circle.GetComponent<SpriteRenderer>();
        if (circleSprite == null) circleSprite = circle.GetComponentInChildren<SpriteRenderer>(true);
        if (circleSprite != null && circleSprite != shade._renderer)
        {
            // just over the circle's own fill, inside the circle's sorting group (Plant.SortOnItsOwn)
            shade._renderer.sortingLayerID = circleSprite.sortingLayerID;
            shade._renderer.sortingOrder = circleSprite.sortingOrder + 1;
        }
        shade._renderer.enabled = false;
        return shade;
    }

    private static Sprite Square
    {
        get
        {
            if (square != null) return square;
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                name = "SightShade Square", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            Color32[] white = new Color32[16];
            for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(white);
            tex.Apply(false, true);
            square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
            square.name = "SightShade Square";
            square.hideFlags = HideFlags.DontSave;
            return square;
        }
    }

    // the lines from the circle's middle (RayFan), or null for a plant that sees everything; version changes whenever they're
    // cast again
    public void Show(RayFan fan, int version, float range)
    {
        if (fan == null || _material == null) { Hide(); return; }
        if (!_fromElsewhere && ReferenceEquals(fan, _fan) && version == _version && Mathf.Approximately(range, _range)) return;
        _fan = fan;
        _version = version;
        _range = range;
        _fromElsewhere = false;
        LeaveGround();
        Upload(fan, version);
        _blocked = fan.HiddenWithin(range);
        _renderer.enabled = _blocked > 0;
        Place();
    }

    // the circle seen from another spot (the fan's own middle, not the circle's): a plant that targets through this circle with
    // its own eyes, a max level Snowdrop through his bond (Tommy, 2026-12-06). centre is the circle's middle; the fan reaches
    // past the whole circle (Plant.UpdateSightShade casts it so)
    public void ShowFrom(RayFan fan, int version, float range, Vector2 centre)
    {
        if (fan == null || _material == null) { Hide(); return; }
        if (_fromElsewhere && ReferenceEquals(fan, _fan) && version == _version && Mathf.Approximately(range, _range) && centre == _centre) return;
        _fan = fan;
        _version = version;
        _range = range;
        _centre = centre;
        _fromElsewhere = true;
        LeaveGround();
        Upload(fan, version);
        _blocked = fan.HiddenWithin(fan.Reach);
        _renderer.enabled = _blocked > 0;
        Place();
    }

    // the circle of a plant that walks in its range, the Iris: red where she can't walk, by the drawn shapes (Tommy, 2026-12-31)
    public void ShowGround(WalkShape ground, float range)
    {
        if (ground == null || _material == null) { Hide(); return; }
        if (ReferenceEquals(ground, _ground) && ground.Made == _groundMade && Mathf.Approximately(range, _range)) return;
        if (!ReferenceEquals(ground, _ground) || ground.Made != _groundMade)
        {
            if (_groundPicture == null || _groundPicture.width != ground.Side)
            {
                if (_groundPicture != null) Destroy(_groundPicture);
                _groundPicture = new Texture2D(ground.Side, ground.Side, TextureFormat.R8, false, true)
                {
                    name = "SightShade Ground", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
                };
            }
            _groundPicture.SetPixelData(ground.Red, 0);
            _groundPicture.Apply(false, false);
            _material.SetTexture(GroundId, _groundPicture);
            _material.SetVector(GroundInfoId, new Vector4(ground.Corner.x, ground.Corner.y, (float)ground.Side / LightMask.PixelsPerUnit, 1f));
        }
        _ground = ground;
        _groundMade = ground.Made;
        _range = range;
        _fan = null;
        _version = -1;
        _renderer.enabled = ground.Any;
        Place();
    }

    private void LeaveGround()
    {
        if (_ground == null) return;
        _ground = null;
        _material.SetVector(GroundInfoId, Vector4.zero);
    }

    public void Hide()
    {
        if (_renderer != null) _renderer.enabled = false;
        _fan = null;
        _version = -1;
        if (_material != null) LeaveGround();
    }

    // the lines' reaches into the texture, one a texel, row after row
    private void Upload(RayFan fan, int version)
    {
        if (ReferenceEquals(fan, _uploadedFan) && version == _uploadedVersion) return;
        _uploadedFan = fan;
        _uploadedVersion = version;
        if (floatRays < 0) floatRays = SystemInfo.SupportsTextureFormat(TextureFormat.RFloat) ? 1 : 0;
        int count = fan.Count;
        int w = Mathf.Min(count, RaysWidth), h = (count + w - 1) / w, n = w * h;
        if (_rays == null || _rays.width != w || _rays.height != h)
        {
            if (_rays != null) Destroy(_rays);
            _rays = new Texture2D(w, h, floatRays == 1 ? TextureFormat.RFloat : TextureFormat.RHalf, false, true)
            {
                name = "SightShade Rays", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
        }
        if (floatRays == 1)
        {
            if (_floats == null || _floats.Length != n) _floats = new float[n];
            for (int i = 0; i < count; i++) _floats[i] = fan.FirstHidden(i);
            for (int i = count; i < n; i++) _floats[i] = 0f;
            _rays.SetPixelData(_floats, 0);
        }
        else
        {
            if (_halves == null || _halves.Length != n) _halves = new ushort[n];
            for (int i = 0; i < count; i++) _halves[i] = Mathf.FloatToHalf(fan.FirstHidden(i));
            for (int i = count; i < n; i++) _halves[i] = 0;
            _rays.SetPixelData(_halves, 0);
        }
        _rays.Apply(false, false);
        _material.SetTexture(RaysId, _rays);
        _material.SetVector(RaysInfoId, new Vector4(w, h, count, 0f));
    }

    // where the circle and the lines are in the world, kept up while it shows (the placing preview's circle moves): the lines
    // start from the circle's middle, or from their own when seen from elsewhere
    private void Place()
    {
        if (_material == null || (_fan == null && _ground == null)) return;
        Transform circle = transform.parent;
        Vector2 middle = circle != null ? (Vector2)circle.position : (Vector2)transform.position;
        Vector2 from = _fromElsewhere && _fan != null ? _fan.Origin : middle;
        _material.SetVector(CircleId, new Vector4(middle.x, middle.y, _range, 0f));
        if (_fan != null) _material.SetVector(FanId, new Vector4(from.x, from.y, _fan.Reach, 0f));
    }

    private void LateUpdate()
    {
        if (_renderer != null && _renderer.enabled) Place();
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
        if (_rays != null) Destroy(_rays);
        if (_groundPicture != null) Destroy(_groundPicture);
    }

#if UNITY_EDITOR
    // for LineOfSight.LogReadout (F8): the red area's own state
    public string Describe()
    {
        Transform circle = transform.parent;
        return $"red area: active {gameObject.activeInHierarchy}, renderer {(_renderer == null ? "missing" : _renderer.enabled ? "on" : "off")}, " +
               $"{_blocked} lines stopped short, {(_rays != null ? _rays.width + "x" + _rays.height : "no")} reach texture, " +
               $"radius {_range:F2} version {_version}{(_fromElsewhere ? " seen from elsewhere" : "")}, " +
               $"layer {(_renderer != null ? _renderer.sortingLayerName + " " + _renderer.sortingOrder : "-")}, " +
               $"material {(_renderer != null && _renderer.sharedMaterial != null ? _renderer.sharedMaterial.name : "none")}; " +
               $"circle '{(circle != null ? circle.name : "-")}' active {(circle != null && circle.gameObject.activeInHierarchy)}, " +
               $"scale {(circle != null ? circle.lossyScale.ToString("F2") : "-")}";
    }
#endif
}
