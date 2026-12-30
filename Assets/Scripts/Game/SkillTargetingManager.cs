using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class SkillTargetingManager : MonoBehaviour
{
    public static SkillTargetingManager instance;

    [SerializeField] private GameObject targetIndicatorPrefab;

    private bool isTargeting = false;
    private bool cancelledThisFrame = false;
    public bool IsTargeting => isTargeting;
    public bool WasCancelledThisFrame => cancelledThisFrame;
    // aiming one of this owner's skills right now (the one whose confirm is its method)
    public bool IsTargetingFor(object owner) => isTargeting && onConfirm != null && ReferenceEquals(onConfirm.Target, owner);
    // the player is aiming something of this plant's right now: a point, a plant (its skill or its bond) or a dead tile.
    // auto cast leaves such a plant alone (AutoCaster)
    public bool IsAimingFor(Plant plant) =>
        plant != null && (IsTargetingFor(plant)
        || (isPlantTargeting && (ReferenceEquals(PlantTargetingSource, plant) || (onPlantConfirm != null && ReferenceEquals(onPlantConfirm.Target, plant))))
        || (isDeadTileTargeting && onDeadTileConfirm != null && ReferenceEquals(onDeadTileConfirm.Target, plant)));
    private Action<Vector3> onConfirm;
    private GameObject indicatorInstance;

    // optional: clamp the aim point (indicator + confirm) to within a radius of a center
    private bool clampAim;
    private Vector3 clampCenter;
    private float clampRadius;

    // line-shot mode (Acorn Knight's shield throw, Holly's blizzard, etc): instead of a circle AoE
    // preview centered on the mouse, draws a thin rectangle from clampCenter out toward the aim
    // point. by default this uses the same stretched-1x1-sprite trick AcornKnight's own sword
    // hitbox visual uses, pivoted at its left edge so position is the pivot and scaling X only
    // ever extends outward from there. a caller can instead pass its own (center-pivoted) sprite
    // via lineSprite - in that case the indicator is positioned at the midpoint of the segment
    // instead, matching a normal sprite's own default pivot. fixedLineLength locks the rectangle
    // to always show that exact length regardless of how far the (already-clamped) aim point
    // currently is - only its rotation follows the mouse - for a skill whose actual effect always
    // travels the same fixed distance no matter where within range you click
    private bool lineMode;
    private const float DefaultLineIndicatorWidth = 0.08f;
    private float lineWidth = DefaultLineIndicatorWidth;
    private Sprite customLineSprite;
    private float? fixedLineLength;
    // line of sight (Tommy, 2026-11-27): a skill that stops at the first obstacle shows its line cut there, from this
    // plant's ground (from low ground any obstacle or cliff, from high ground only an obstacle on high ground)
    private Plant lineStopsFor;
    private static Sprite _lineSprite;

    private static Sprite GetLineSprite()
    {
        if (_lineSprite != null) return _lineSprite;
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        _lineSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0f, 0.5f), 1f);
        return _lineSprite;
    }

    // half circle mode (Tommy, 2026-12-11, the saguaro's home run): the half of a circle round clampCenter that faces the
    // aim, the skill's whole area, with a line and an arrowhead down its middle, the way the skill knocks insects, out to
    // the farthest any of them can be knocked
    private bool halfCircleMode;
    private static Sprite _halfCircleSprite;
    private const int HalfCircleTexels = 64;

    // a half disc one unit in radius, its flat side on the pivot (left edge, middle) and its round side facing right:
    // see through inside, a lighter rim. rotate it to face a direction, scale it by a radius
    public static Sprite HalfCircleSprite
    {
        get
        {
            if (_halfCircleSprite != null) return _halfCircleSprite;
            int r = HalfCircleTexels, w = r, h = r * 2;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f, dy = y + 0.5f - r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = 0;
                    if (d <= r) a = (byte)(d > r - 2.5f || x < 2 ? 200 : 70);
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            _halfCircleSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), r, 0, SpriteMeshType.FullRect);
            return _halfCircleSprite;
        }
    }

    private GameObject CreateHalfCircleIndicator(float radius, float arrowLength)
    {
        GameObject root = new GameObject("SkillHalfCircleIndicator");
        GameObject area = new GameObject("Area");
        area.transform.SetParent(root.transform, false);
        area.transform.localScale = new Vector3(radius, radius, 1f);
        SpriteRenderer sr = area.AddComponent<SpriteRenderer>();
        sr.sprite = HalfCircleSprite;
        sr.color = new Color(1f, 1f, 1f, 0.5f);
        sr.sortingLayerName = "Indicators";

        // the knock direction: a line from the middle out as far as the knock reaches, and an arrowhead on its tip
        const float width = 0.08f, head = 0.35f;
        float tip = arrowLength;
        AddIndicatorLine(root.transform, Vector3.zero, 0f, tip, width);
        AddIndicatorLine(root.transform, new Vector3(tip, 0f, 0f), 150f, head, width);
        AddIndicatorLine(root.transform, new Vector3(tip, 0f, 0f), -150f, head, width);
        return root;
    }

    private static void AddIndicatorLine(Transform parent, Vector3 from, float angle, float length, float width)
    {
        GameObject line = new GameObject("Line");
        line.transform.SetParent(parent, false);
        line.transform.localPosition = from;
        line.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        line.transform.localScale = new Vector3(length, width, 1f);
        SpriteRenderer sr = line.AddComponent<SpriteRenderer>();
        sr.sprite = GetLineSprite();
        sr.color = new Color(1f, 1f, 1f, 0.85f);
        sr.sortingLayerName = "Indicators";
        sr.sortingOrder = 1;
    }

    // aims a half circle of this radius round center (the aim stays within it), its arrow arrowLength long from center
    // (the radius when not given); confirm hands over the aim point, whose direction from center is the way it faces
    public void BeginHalfCircleTargeting(Vector3 center, float radius, Action<Vector3> onConfirm, float arrowLength = -1f)
    {
        BeginTargeting(radius, onConfirm, center, radius);
        if (indicatorInstance != null) Destroy(indicatorInstance);
        halfCircleMode = true;
        indicatorInstance = CreateHalfCircleIndicator(radius, arrowLength > 0f ? arrowLength : radius);
        indicatorInstance.transform.position = center;
    }

    private GameObject CreateLineIndicator(Sprite sprite)
    {
        GameObject obj = new GameObject("SkillLineIndicator");
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite != null ? sprite : GetLineSprite();
        sr.color = new Color(1f, 1f, 1f, 0.5f);
        sr.sortingLayerName = "Indicators";
        return obj;
    }

    private bool isPlantTargeting = false;
    private Action<Plant> onPlantConfirm;
    public bool IsPlantTargeting => isPlantTargeting;
    private bool cancelledPlantThisFrame = false;
    public bool WasPlantCancelledThisFrame => cancelledPlantThisFrame;
    public Plant PlantTargetingSource { get; private set; }
    // the plant being picked goes to this method: tells a plant's two picks apart (the Calendula's skill and her lock)
    public bool IsPickingPlantFor(Action<Plant> confirm) => isPlantTargeting && onPlantConfirm == confirm;

    private bool isDeadTileTargeting = false;
    private Action<Tile> onDeadTileConfirm;
    public bool IsDeadTileTargeting => isDeadTileTargeting;

    private void Awake()
    {
        instance = this;
    }

    private void Update()
    {
        if (isPlantTargeting)
        {
            if (Mouse.current.rightButton.wasPressedThisFrame || (Keyboard.current.escapeKey.wasPressedThisFrame && !TutorialManager.BlocksEscape))
            {
                CancelPlantTargeting();
                return;
            }
        }

        if (isDeadTileTargeting)
        {
            if (Mouse.current.rightButton.wasPressedThisFrame || (Keyboard.current.escapeKey.wasPressedThisFrame && !TutorialManager.BlocksEscape))
            {
                CancelDeadTileTargeting();
                return;
            }
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (!UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                {
                    Vector3 tileClickPos = GetMouseWorldPosition();
                    Vector2Int key = Tile.TileKey(tileClickPos);
                    if (Tile.allTiles.TryGetValue(key, out Tile clickedTile) && clickedTile.NextDead != null)
                        ConfirmDeadTile(clickedTile);
                }
            }
        }

        if (!isTargeting) return;

        Vector3 mouseWorld = CurrentAim;

        if (indicatorInstance != null)
        {
            if (halfCircleMode)
            {
                Vector3 toward = mouseWorld - clampCenter;
                indicatorInstance.transform.position = clampCenter;
                if (toward.sqrMagnitude > 0.0001f)
                    indicatorInstance.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(toward.y, toward.x) * Mathf.Rad2Deg);
            }
            else if (lineMode)
            {
                Vector3 delta = mouseWorld - clampCenter;
                float length = fixedLineLength ?? delta.magnitude;
                Vector3 dir = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.right;
                if (lineStopsFor != null && LineOfSight.Blocked(clampCenter, clampCenter + dir * length, lineStopsFor.OnHighground, out Vector2 blockedAt))
                    length = Vector2.Distance(clampCenter, blockedAt);
                indicatorInstance.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                if (customLineSprite != null)
                {
                    // standard center-pivoted sprite: position at the segment's midpoint, same
                    // convention Blizzard's own live visual uses
                    indicatorInstance.transform.position = clampCenter + dir * (length * 0.5f);
                }
                else
                {
                    indicatorInstance.transform.position = clampCenter;
                }
                indicatorInstance.transform.localScale = new Vector3(length, lineWidth, 1f);
            }
            else
            {
                indicatorInstance.transform.position = mouseWorld;
            }
        }

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                Cancel();
            else
                Confirm(mouseWorld);
        }
        else if (Mouse.current.rightButton.wasPressedThisFrame || (Keyboard.current.escapeKey.wasPressedThisFrame && !TutorialManager.BlocksEscape))
            Cancel();
    }

    public void CancelAll()
    {
        if (isTargeting) Cancel();
        if (isPlantTargeting) CancelPlantTargeting();
        if (isDeadTileTargeting) CancelDeadTileTargeting();
    }

    // a plant that's gone (Plant.OnDestroy) cancels any aim it started: a point aim or a dead tile aim
    // whose callback belongs to it, or a plant aim it is the source of
    public void CancelFor(Plant plant)
    {
        if (plant == null) return;
        if (isTargeting && onConfirm != null && ReferenceEquals(onConfirm.Target, plant)) Cancel();
        if (isPlantTargeting && (ReferenceEquals(PlantTargetingSource, plant)
            || (onPlantConfirm != null && ReferenceEquals(onPlantConfirm.Target, plant)))) CancelPlantTargeting();
        if (isDeadTileTargeting && onDeadTileConfirm != null && ReferenceEquals(onDeadTileConfirm.Target, plant)) CancelDeadTileTargeting();
    }

    public void BeginTargeting(float radius, Action<Vector3> onConfirm, Vector3? clampCenter = null, float clampRadius = 0f, bool asLine = false, float lineWidth = DefaultLineIndicatorWidth, Sprite lineSprite = null, float? fixedLineLength = null, Plant lineStopsAtObstaclesFor = null)
    {
        PlantSelector.instance?.ClearAll();
        if (isTargeting) Cancel();

        this.onConfirm = onConfirm;
        isTargeting = true;
        halfCircleMode = false;

        clampAim = clampCenter.HasValue;
        this.clampCenter = clampCenter ?? Vector3.zero;
        this.clampRadius = clampRadius;

        lineMode = asLine;
        this.lineWidth = lineWidth;
        customLineSprite = lineSprite;
        this.fixedLineLength = fixedLineLength;
        lineStopsFor = lineStopsAtObstaclesFor;
        if (lineMode)
            indicatorInstance = CreateLineIndicator(lineSprite);
        else if (targetIndicatorPrefab != null)
        {
            indicatorInstance = Instantiate(targetIndicatorPrefab);
            indicatorInstance.transform.localScale = Vector3.one * radius * 2f;
        }
    }

    // how wide the targeting circle BeginTargeting shows for this radius is drawn in the world: its sprite's drawn pixels
    // (PixelMask.DrawnBox, 254 of the Circle's 256) at the scale it gets there, twice the radius. twice the radius when
    // there is no circle (Tommy, 2026-12-22: the Bubble Prison, its shadow and the circle are exactly as wide)
    public float CircleWidth(float radius)
    {
        SpriteRenderer circle = targetIndicatorPrefab != null ? targetIndicatorPrefab.GetComponentInChildren<SpriteRenderer>(true) : null;
        if (circle == null || circle.sprite == null) return radius * 2f;
        float drawn = PixelMask.DrawnBox(circle.sprite).width;
        if (drawn <= 0f) return radius * 2f;
        // a renderer on a child keeps its own scale under the root's
        float own = 1f;
        for (Transform t = circle.transform; t != null && t != targetIndicatorPrefab.transform; t = t.parent) own *= Mathf.Abs(t.localScale.x);
        return radius * 2f * drawn * own;
    }

    public void BeginPlantTargeting(Action<Plant> onConfirm, Plant source = null)
    {
        PlantSelector.instance?.ClearAll();
        if (isTargeting) Cancel();
        if (isPlantTargeting) CancelPlantTargeting();
        this.onPlantConfirm = onConfirm;
        PlantTargetingSource = source;
        isPlantTargeting = true;
    }

    public void ConfirmPlantTarget(Plant plant)
    {
        isPlantTargeting = false;
        PlantTargetingSource = null;
        var cb = onPlantConfirm;
        onPlantConfirm = null;
        cb?.Invoke(plant);
    }

    public void CancelPlantTargeting()
    {
        isPlantTargeting = false;
        PlantTargetingSource = null;
        onPlantConfirm = null;
        cancelledPlantThisFrame = true;
    }

    public void BeginDeadTileTargeting(Action<Tile> onConfirm)
    {
        PlantSelector.instance?.ClearAll();
        if (isTargeting) Cancel();
        if (isPlantTargeting) CancelPlantTargeting();
        if (isDeadTileTargeting) CancelDeadTileTargeting();
        Plant.ShowDeadPlantGhosts();
        onDeadTileConfirm   = onConfirm;
        isDeadTileTargeting = true;
    }

    private void ConfirmDeadTile(Tile tile)
    {
        isDeadTileTargeting = false;
        Plant.HideDeadPlantGhosts();
        var cb = onDeadTileConfirm;
        onDeadTileConfirm = null;
        cb?.Invoke(tile);
    }

    public void CancelDeadTileTargeting()
    {
        isDeadTileTargeting = false;
        Plant.HideDeadPlantGhosts();
        onDeadTileConfirm = null;
    }

    private void Confirm(Vector3 worldPosition)
    {
        isTargeting = false;
        Destroy(indicatorInstance);
        indicatorInstance = null;
        onConfirm?.Invoke(worldPosition);
        onConfirm = null;
    }

    private void Cancel()
    {
        isTargeting = false;
        cancelledThisFrame = true;
        Destroy(indicatorInstance);
        indicatorInstance = null;
        onConfirm = null;
    }

    private void LateUpdate()
    {
        cancelledThisFrame = false;
        cancelledPlantThisFrame = false;
    }

    // where the aim is right now: the mouse, kept within the clamp if there is one
    public Vector3 CurrentAim
    {
        get
        {
            Vector3 mouseWorld = GetMouseWorldPosition();
            if (clampAim)
            {
                Vector3 off = mouseWorld - clampCenter;
                if (off.sqrMagnitude > clampRadius * clampRadius)
                    mouseWorld = clampCenter + off.normalized * clampRadius;
            }
            return mouseWorld;
        }
    }

    // the plain white line the aim lines are drawn with (1 by 1, pivot on its left edge), for a skill's own preview lines
    public static Sprite LineSprite => GetLineSprite();

    public Vector3 GetMouseWorldPosition()
    {
        Vector2 mouseScreen = Mouse.current.position.ReadValue();
        Vector3 worldPos = Camera.main.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, Camera.main.nearClipPlane));
        worldPos.z = 0f;
        return worldPos;
    }
}
