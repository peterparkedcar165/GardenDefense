using UnityEngine;
using UnityEngine.UI;

// a plant drawn alive on a UI Image that shows its icon (Tommy, 2026-11-28): its idle animation (the plant bar, Plant
// Growth, the Encyclopedia; the loadout screen went back to still icons the same day), or exactly what a placed plant
// shows right now, its frame and the way it faces (the info panel's portrait). the frames keep the icon's pixel size and stand where the icon stands, lined up
// by their pivots the way the game draws them, so a plant drawn on a bigger canvas than its icon (the Acorn Knight's
// 192 px frames round his 64 px icon) shows at the same size. the icon's own Image stays laid out as before but is
// hidden behind the frames, lending them its colour and material (a darkened or greyed card stays so). a plant whose
// prefab doesn't animate its main renderer keeps its still icon. an insect with an idle plays it the same way (Tommy,
// 2026-12-07)
[DisallowMultipleComponent]
public class PlantPortraitAnimator : MonoBehaviour
{
    private Image _icon;
    private Image _frame;
    // the idle: an Animator playing the plant's own controller on a switched off SpriteRenderer, on unscaled time so it
    // moves on paused screens too
    private GameObject _player;
    private SpriteRenderer _playerRenderer;
    private RuntimeAnimatorController _controller;
    // a placed plant to mirror instead
    private Plant _live;
    private SpriteRenderer _liveRenderer;
    private bool _hidIcon;

    // the plant's idle on this icon Image when its prefab animates its main renderer; the still icon otherwise
    public static void ShowIdle(Image icon, PlantData data) => PlayIdle(icon, IdleController(data));

    // an insect's idle on this Image showing its sprite (Tommy, 2026-12-07: the Soldier Ant's), when its prefab has one
    // (Insect.IdleController); the still sprite otherwise. its sprite is the idle's first frame, so the frames line up on it
    public static void ShowIdle(Image icon, InsectData data) => PlayIdle(icon, IdleController(data));

    private static void PlayIdle(Image icon, RuntimeAnimatorController controller)
    {
        if (icon == null) return;
        PlantPortraitAnimator self = icon.GetComponent<PlantPortraitAnimator>();
        if (controller == null)
        {
            if (self != null) self.Clear();
            return;
        }
        if (self == null) self = icon.gameObject.AddComponent<PlantPortraitAnimator>();
        self.Bind(icon);
        self._live = null;
        self._liveRenderer = null;
        self.Play(controller);
    }

    // what a placed plant shows right now, on this icon Image: its frame, still or animated, and the way it faces
    public static void ShowLive(Image icon, Plant plant)
    {
        if (icon == null) return;
        PlantPortraitAnimator self = icon.GetComponent<PlantPortraitAnimator>();
        if (plant == null || plant.MainRenderer == null)
        {
            if (self != null) self.Clear();
            return;
        }
        if (self == null) self = icon.gameObject.AddComponent<PlantPortraitAnimator>();
        self.Bind(icon);
        self.StopPlayer();
        self._live = plant;
        self._liveRenderer = plant.MainRenderer;
        // an attack or a skill can draw past the plant's box: the portrait shows only what the icon's box holds
        if (icon.GetComponent<RectMask2D>() == null) icon.gameObject.AddComponent<RectMask2D>();
    }

    // back to the still icon
    public static void Stop(Image icon)
    {
        PlantPortraitAnimator self = icon != null ? icon.GetComponent<PlantPortraitAnimator>() : null;
        if (self != null) self.Clear();
    }

    // the controller the plant's main renderer plays in game, or null
    private static RuntimeAnimatorController IdleController(PlantData data)
    {
        Plant prefab = data != null ? data.plantPrefab : null;
        SpriteRenderer main = prefab != null ? prefab.MainRenderer : null;
        Animator animator = main != null ? main.GetComponent<Animator>() : null;
        return animator != null ? animator.runtimeAnimatorController : null;
    }

    // the controller an insect prefab plays its Idle and Walk from (Insect.ShowBody), its default state the Idle, or null
    private static RuntimeAnimatorController IdleController(InsectData data)
    {
        Insect prefab = data != null && data.insectPrefab != null ? data.insectPrefab.GetComponent<Insect>() : null;
        return prefab != null ? prefab.IdleController : null;
    }

    private void Bind(Image icon)
    {
        _icon = icon;
        if (_frame != null) return;
        GameObject go = new GameObject("Animated Plant", typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(transform, false);
        // drawn where the icon is drawn: right after its own Image, before its other children
        r.SetAsFirstSibling();
        r.anchorMin = r.anchorMax = Vector2.zero;
        _frame = go.GetComponent<Image>();
        _frame.raycastTarget = false;
        _frame.preserveAspect = false;
        _frame.enabled = false;
        LayoutElement ignore = go.AddComponent<LayoutElement>();
        ignore.ignoreLayout = true;
    }

    private void Play(RuntimeAnimatorController controller)
    {
        if (_player != null && _controller == controller) return;
        StopPlayer();
        _controller = controller;
        _player = new GameObject("Idle Player");
        _player.layer = gameObject.layer;
        _player.transform.SetParent(transform, false);
        _playerRenderer = _player.AddComponent<SpriteRenderer>();
        _playerRenderer.enabled = false;
        Animator animator = _player.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    private void StopPlayer()
    {
        if (_player != null) Destroy(_player);
        _player = null;
        _playerRenderer = null;
        _controller = null;
    }

    private void Clear()
    {
        StopPlayer();
        _live = null;
        _liveRenderer = null;
        ShowIcon();
    }

    private void OnDisable() => ShowIcon();
    private void OnDestroy() => ShowIcon();

    private void ShowIcon()
    {
        if (_frame != null) _frame.enabled = false;
        if (_hidIcon && _icon != null) _icon.enabled = _icon.sprite != null;
        _hidIcon = false;
    }

    private void LateUpdate()
    {
        Sprite shown = null;
        bool flip = false;
        Color tint = Color.white;
        if (!ReferenceEquals(_live, null))
        {
            // read again every frame: a plant can switch which renderer shows it (Iris opening and closing)
            if (_live != null) _liveRenderer = _live.MainRenderer;
            if (_live == null || _liveRenderer == null) { Clear(); return; }
            shown = _liveRenderer.sprite;
            flip = _liveRenderer.flipX;
            tint = _liveRenderer.color;
        }
        else if (_playerRenderer != null) shown = _playerRenderer.sprite;

        Sprite icon = _icon != null ? _icon.sprite : null;
        if (shown == null || icon == null || _frame == null) { ShowIcon(); return; }

        // the icon as its Image draws it: fitted into the rect (aspect kept, placed by the rect's pivot, as Image does)
        RectTransform rt = _icon.rectTransform;
        Rect area = rt.rect;
        Vector2 iconSize = icon.rect.size;
        Rect drawn = area;
        if (_icon.preserveAspect && iconSize.x > 0f && iconSize.y > 0f && area.width > 0f && area.height > 0f)
        {
            float iconRatio = iconSize.x / iconSize.y, areaRatio = area.width / area.height;
            if (iconRatio > areaRatio)
            {
                float old = drawn.height;
                drawn.height = drawn.width / iconRatio;
                drawn.y += (old - drawn.height) * rt.pivot.y;
            }
            else
            {
                float old = drawn.width;
                drawn.width = drawn.height * iconRatio;
                drawn.x += (old - drawn.width) * rt.pivot.x;
            }
        }
        float sx = drawn.width / Mathf.Max(1f, iconSize.x), sy = drawn.height / Mathf.Max(1f, iconSize.y);
        // where the icon's pivot is drawn, from the rect's bottom left corner
        Vector2 pivotAt = new Vector2(drawn.x - area.x + icon.pivot.x * sx, drawn.y - area.y + icon.pivot.y * sy);
        // facing the other way the whole picture is mirrored round the icon's middle, not round the pivot: a box cut close round
        // a plant (the Leaf Assassin's, 2026-12-29) has it off its middle, and his cape would leave the window
        if (flip) pivotAt.x = 2f * (drawn.x - area.x) + drawn.width - pivotAt.x;

        // the frame at the icon's size per world unit, its pivot on the icon's
        float density = icon.pixelsPerUnit / Mathf.Max(0.0001f, shown.pixelsPerUnit);
        Vector2 frameSize = shown.rect.size;
        RectTransform fr = _frame.rectTransform;
        fr.pivot = new Vector2(shown.pivot.x / Mathf.Max(1f, frameSize.x), shown.pivot.y / Mathf.Max(1f, frameSize.y));
        fr.anchoredPosition = pivotAt;
        fr.sizeDelta = new Vector2(frameSize.x * sx * density, frameSize.y * sy * density);
        Vector3 scale = new Vector3(flip ? -1f : 1f, 1f, 1f);
        if (fr.localScale != scale) fr.localScale = scale;

        if (_frame.sprite != shown) _frame.sprite = shown;
        Color colour = _icon.color * tint;
        if (_frame.color != colour) _frame.color = colour;
        if (_frame.material != _icon.material) _frame.material = _icon.material;
        if (!_frame.enabled) _frame.enabled = true;
        if (_icon.enabled)
        {
            _icon.enabled = false;
            _hidIcon = true;
        }
    }
}
