using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class CursorIcon : MonoBehaviour
{
    public static CursorIcon instance;
    private Plant cachedPlant;
    private SpriteRenderer cachedRenderer;
    private SpriteRenderer cachedPotRenderer;
    private SpriteRenderer cachedWaterPotRenderer;
    // the plant being transplanted and its renderer, for the transplant preview
    private Plant cachedTransplant;
    private SpriteRenderer cachedTransplantRenderer;

    [SerializeField] private Image icon;
    [SerializeField] private Sprite shovelSprite;
    [SerializeField] private float alpha = 0.5f;
    // the picked plant hanging on the pointer wherever it can't be placed (Tommy, 2026-12-30: "a very transparent sprite of
    // the plant that follows the cursor"); 0.2 is Claude's number
    [SerializeField] private float pointerAlpha = 0.2f;
    [SerializeField] private Canvas canvas;
    [SerializeField] private GameObject rangePreviewPrefab;
    private Transform rangePreviewCircle;
    private Transform darkRangePreviewCircle;
    // the preview circle's renderer and its own alpha, which a plant's RangeCircleAlpha replaces while it is placed
    private SpriteRenderer rangePreviewSprite;
    private float rangePreviewAlpha;
    private Camera  cam;

    private RectTransform rectTransform;
    private RectTransform canvasRect;

    void Awake()
    {
        if (instance != null) return;
        instance = this;
        rectTransform = icon.GetComponent<RectTransform>();
        canvasRect = canvas.GetComponent<RectTransform>();
        icon.enabled = false;
        // it follows the pointer now, so it must never be what the pointer is over
        icon.raycastTarget = false;
        cam = Camera.main;
        if (rangePreviewPrefab != null)
        {
            GameObject obj = Instantiate(rangePreviewPrefab);
            DontDestroyOnLoad(obj);
            rangePreviewCircle = obj.transform;
            rangePreviewCircle.gameObject.SetActive(false);
            rangePreviewSprite = rangePreviewCircle.GetComponentInChildren<SpriteRenderer>(true);
            if (rangePreviewSprite != null) rangePreviewAlpha = rangePreviewSprite.color.a;
            // drawn per pixel, crisp at any range, and sorted on its own like a placed plant's, so its red part sits over its
            // fill (Tommy, 2026-12-24)
            RangeCircleLook.UseDisc(rangePreviewSprite);
            Plant.SortOnItsOwn(rangePreviewCircle);

            // same gold recolor Plant.cs uses for its own placed-plant dark circle, so the
            // placement preview reads as the same "reduced range at night" indicator
            GameObject darkObj = Instantiate(rangePreviewPrefab);
            DontDestroyOnLoad(darkObj);
            darkRangePreviewCircle = darkObj.transform;
            SpriteRenderer darkSr = darkRangePreviewCircle.GetComponentInChildren<SpriteRenderer>();
            if (darkSr != null) darkSr.color = new Color(1f, 0.85f, 0f, darkSr.color.a);
            RangeCircleLook.UseDisc(darkSr);
            darkRangePreviewCircle.gameObject.SetActive(false);
        }
    }

    public void OnSelectionChanged()
    {
        if (PlantSelector.instance.SelectedPlant != null)
        {
            cachedPlant = PlantSelector.instance.SelectedPlant.GetComponent<Plant>();
            cachedRenderer = cachedPlant.GetComponentInChildren<SpriteRenderer>();
        }
        else
        {
            cachedPlant = null;
            cachedRenderer = null;
        }
        cachedPotRenderer      = null;
        cachedWaterPotRenderer = null;
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        Vector2 mousePosition = Mouse.current.position.ReadValue();
        Vector2 worldPosition = cam.ScreenToWorldPoint(mousePosition);

        if (PlantSelector.instance.SelectedPlant != null)
        {
            Tile tile = TileFor(cachedPlant, worldPosition);

            bool tutorialBlocked = tile != null && cachedPlant != null && cachedPlant.data != null && cachedPlant.data.plantName == "AcornKnight"
                && TutorialManager.instance != null && TutorialManager.instance.BlocksAcornKnightPlacement(tile.tileType);

            if (tile != null && cachedPlant != null && cachedRenderer != null && !tutorialBlocked && System.Array.IndexOf(cachedPlant.allowedTiles, tile.tileType) != -1)
            {
                Vector2 visualOffset = cachedRenderer.bounds.center - cachedPlant.transform.position;
                Vector2 tileScreenPos = cam.WorldToScreenPoint((Vector2)tile.transform.position + visualOffset);
                Show(cachedRenderer.sprite, tileScreenPos);
                MatchSizeToRenderer(cachedRenderer);
                ShowRangePreview(tile);
            }
            else
            {
                ShowOnPointer(cachedPlant, cachedRenderer, worldPosition);
                HideRangePreview();
            }
        }
        else if (PlantSelector.instance.transplantMode)
        {
            // same preview as placing a brand-new plant (ghost sprite + range circle), just
            // sourced from the live instance being relocated instead of a loadout-bar prefab
            Plant transplanting = PlantSelector.instance.transplantingPlant;
            // looked up again only when the plant being moved changes (or its renderer went away)
            if (transplanting != cachedTransplant || cachedTransplantRenderer == null
                || !cachedTransplantRenderer.gameObject.activeInHierarchy)
            {
                cachedTransplant = transplanting;
                cachedTransplantRenderer = transplanting != null ? transplanting.GetComponentInChildren<SpriteRenderer>() : null;
            }
            SpriteRenderer transplantRenderer = cachedTransplantRenderer;

            Tile tile = TileFor(transplanting, worldPosition);

            if (tile != null && transplanting != null && transplantRenderer != null && transplanting.CanMoveTo(tile))
            {
                Vector2 visualOffset = transplantRenderer.bounds.center - transplanting.transform.position;
                Vector2 tileScreenPos = cam.WorldToScreenPoint((Vector2)tile.transform.position + visualOffset);
                Show(transplantRenderer.sprite, tileScreenPos);
                MatchSizeToRenderer(transplantRenderer);
                cachedPlant = transplanting;
                ShowRangePreview(tile);
            }
            else
            {
                ShowOnPointer(transplanting, transplantRenderer, worldPosition);
                HideRangePreview();
            }
        }
        else if (PlantSelector.instance.flowerPotMode)
        {
            if (cachedPotRenderer == null && PlantSelector.instance.flowerPotPrefab != null)
                cachedPotRenderer = PlantSelector.instance.flowerPotPrefab.GetComponentInChildren<SpriteRenderer>();

            Collider2D hit = Physics2D.OverlapPoint(worldPosition);
            Tile tile = hit != null ? hit.GetComponent<Tile>() : null;
            if (tile != null && tile.isOccupied) tile = null;

            if (tile != null && tile.tileType != TileType.Water && tile.tileType != TileType.Path && tile.tileType != TileType.Potted && tile.tileType != TileType.Obstacle && tile.tileType != TileType.Heat && cachedPotRenderer != null)
            {
                Vector2 tileScreenPos = cam.WorldToScreenPoint(tile.transform.position);
                Show(cachedPotRenderer.sprite, tileScreenPos);
                MatchSizeToRenderer(cachedPotRenderer);
            }
            else
            {
                icon.enabled = false;
            }
            HideRangePreview();
        }
        else if (PlantSelector.instance.waterPotMode)
        {
            if (cachedWaterPotRenderer == null && PlantSelector.instance.waterPotPrefab != null)
                cachedWaterPotRenderer = PlantSelector.instance.waterPotPrefab.GetComponentInChildren<SpriteRenderer>();

            Collider2D hit = Physics2D.OverlapPoint(worldPosition);
            Tile tile = hit != null ? hit.GetComponent<Tile>() : null;
            if (tile != null && tile.isOccupied) tile = null;

            if (tile != null && tile.tileType != TileType.Water && tile.tileType != TileType.Path && tile.tileType != TileType.Potted && tile.tileType != TileType.WaterPotted && tile.tileType != TileType.Obstacle && tile.tileType != TileType.Heat && cachedWaterPotRenderer != null)
            {
                Vector2 tileScreenPos = cam.WorldToScreenPoint(tile.transform.position);
                Show(cachedWaterPotRenderer.sprite, tileScreenPos);
                MatchSizeToRenderer(cachedWaterPotRenderer);
            }
            else
            {
                icon.enabled = false;
            }
            HideRangePreview();
        }
        else if (PlantSelector.instance.uprootMode)
        {
            Collider2D hit = Physics2D.OverlapPoint(worldPosition);

            // the plant itself, or the Iris beside the one she guards (ClickSpot, which stands where she does)
            if (hit != null && (hit.GetComponent<Plant>() != null || hit.GetComponent<ClickSpot>() != null))
            {
                Vector2 plantScreenPos = cam.WorldToScreenPoint(hit.transform.position);
                Show(shovelSprite, plantScreenPos);
                MatchSizeToSprite(shovelSprite);
            }
            else
            {
                // unity null check, not ??: in the editor a missing GetComponent is a fake null
                // object that ?? treats as found, so the parent was never checked there
                Tile tile = null;
                if (hit != null)
                {
                    tile = hit.GetComponent<Tile>();
                    if (tile == null) tile = hit.GetComponentInParent<Tile>();
                }
                if (tile != null && (tile.sharer != null || tile.keptFor != null || tile.flowerPot != null || tile.waterPot != null))
                {
                    Vector2 tileScreenPos = cam.WorldToScreenPoint(tile.transform.position);
                    Show(shovelSprite, tileScreenPos);
                    MatchSizeToSprite(shovelSprite);
                }
                else
                {
                    icon.enabled = false;
                }
            }
            HideRangePreview();
        }
        else if (PlantSelector.instance.pickaxeMode)
        {
            // the pickaxe (Tommy, 2026-11-30) over a rock it can break, at its own size like the shovel
            PickaxeTier owned = Pickaxes.Instance.Owned;
            Sprite pick = owned != null ? owned.sprite : null;
            Tile tile = Tile.At(worldPosition);
            if (pick != null && tile != null && GridTilemaps.IsRock(tile))
            {
                Show(pick, cam.WorldToScreenPoint(tile.transform.position));
                MatchSizeToSprite(pick);
            }
            else
            {
                icon.enabled = false;
            }
            HideRangePreview();
        }
        else
        {
            icon.enabled = false;
            HideRangePreview();
        }
    }

    // the tile the picked plant would go on: the one whose collider is under the pointer, or for the Leaf Assassin any with
    // room for him, another plant on it or not
    private static Tile TileFor(Plant plant, Vector2 worldPosition)
    {
        if (plant != null && plant.SharesTile)
        {
            Tile shared = Tile.At(worldPosition);
            return shared != null && shared.HasRoomFor(plant) ? shared : null;
        }
        Collider2D hit = Physics2D.OverlapPoint(worldPosition);
        Tile tile = hit != null ? hit.GetComponent<Tile>() : null;
        // the Iris's own tile while she is away can be pointed at, but is still hers
        return tile != null && !tile.isOccupied ? tile : null;
    }

    private void ShowRangePreview(Tile tile)
    {
        if (rangePreviewCircle == null || cachedPlant == null || cachedPlant.data == null) return;
        if (!cachedPlant.ShowRangeCircle) { HideRangePreview(); return; }
        // the plant predicts its own placed range: skill tree, both kinds of fertilizer, highground
        // and the melee clamp, with the same formula its real stats use
        float range = cachedPlant.PreviewAttackRange(tile.isHighground);
        // a range wider than the map shows as far as the map goes (the Leaf Assassin's, Plant.RangeCircleRadius)
        range = Plant.RangeCircleRadius(tile.transform.position, range);
        rangePreviewCircle.gameObject.SetActive(true);
        rangePreviewCircle.position = new Vector3(tile.transform.position.x, tile.transform.position.y, rangePreviewCircle.position.z);
        rangePreviewCircle.localScale = new Vector3(range * 2f, range * 2f, 1f);
        if (rangePreviewSprite != null)
        {
            Color c = rangePreviewSprite.color;
            c.a = cachedPlant.RangeCircleAlpha >= 0f ? cachedPlant.RangeCircleAlpha : rangePreviewAlpha;
            rangePreviewSprite.color = c;
        }
        ShowPreviewSight(tile, range);

        // same half-range darkness indicator placed plants show while selected (see Plant.cs's
        // own circleRadius/darkCircleRadius pair) - otherwise the player only discovers the
        // range cut after the plant is already down
        bool showDark = darkRangePreviewCircle != null && cachedPlant.ShowDarkCircle
            && DarknessManager.instance != null && DarknessManager.instance.isDark;
        if (showDark)
        {
            darkRangePreviewCircle.gameObject.SetActive(true);
            darkRangePreviewCircle.position = rangePreviewCircle.position;
            darkRangePreviewCircle.localScale = new Vector3(range, range, 1f);
        }
        else if (darkRangePreviewCircle != null)
        {
            darkRangePreviewCircle.gameObject.SetActive(false);
        }
    }

    // the red part of the preview circle: where the plant couldn't target from this tile (line of sight,
    // Tommy 2026-11-27). the lines (RayFan, on the same grid as the placed plant's) are cast once per tile hovered,
    // one a pixel apart round the range: plenty for the circle's picture and quick enough to follow the cursor
    private RayFan _previewFan;
    private Tile _previewRaysTile;
    private int _previewRaysVersion;
    private SightShade _previewShade;
    private WalkShape _previewWalk;

    private void ShowPreviewSight(Tile tile, float range)
    {
        if (_previewShade == null) _previewShade = SightShade.On(rangePreviewCircle);
        if (cachedPlant.WalksItsRange)
        {
            _previewWalk = WalkShape.Round(tile, range, _previewWalk);
            _previewShade.ShowGround(_previewWalk, range);
            return;
        }
        if (!cachedPlant.NeedsLineOfSight) { _previewShade.Hide(); return; }
        if (_previewFan == null || _previewRaysTile != tile || !_previewFan.Fits(tile.transform.position, tile.isHighground, range))
        {
            // a circle as wide as the map takes a line every 4 pixels at its edge (a pixel and a half 10 units out), quick
            // enough to follow the cursor; the placed plant casts one every half pixel
            float raysPerPixel = range > Plant.WideRange ? 0.25f : 1f;
            _previewFan = LineOfSight.Cast(tile.transform.position, tile.isHighground, range + 0.5f, _previewFan, raysPerPixel);
            _previewRaysTile = tile;
            _previewRaysVersion++;
        }
        _previewShade.Show(_previewFan, _previewRaysVersion, range);
#if UNITY_EDITOR
        // Alt+F8 while placing or moving a plant: the preview's line of sight readout in the console (DebugKeys)
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.F8))
        {
            LineOfSight.LogReadout($"preview of {cachedPlant.name}", tile.transform.position, tile.isHighground, range, _previewFan, tile);
            Debug.Log($"[LineOfSight] preview: version {_previewRaysVersion}; " + _previewShade.Describe());
        }
#endif
    }

    private void HideRangePreview()
    {
        if (rangePreviewCircle != null) rangePreviewCircle.gameObject.SetActive(false);
        if (darkRangePreviewCircle != null) darkRangePreviewCircle.gameObject.SetActive(false);
    }

    // the picked plant, very faint, standing on the pointer the way it would stand on a tile, so over a tile it can go on it
    // seems to snap into place: there the preview above takes over (Tommy, 2026-12-30). the plant being moved does the same
    // (Claude's reading)
    private void ShowOnPointer(Plant plant, SpriteRenderer sr, Vector2 pointer)
    {
        if (plant == null || sr == null || sr.sprite == null)
        {
            icon.enabled = false;
            return;
        }
        Vector2 visualOffset = sr.bounds.center - plant.transform.position;
        Show(sr.sprite, cam.WorldToScreenPoint(pointer + visualOffset));
        MatchSizeToRenderer(sr);
        icon.color = new Color(1f, 1f, 1f, pointerAlpha);
    }

    private void Show(Sprite sprite, Vector2 screenPos)
    {
        icon.enabled = true;
        icon.sprite = sprite;
        icon.color = new Color(1f, 1f, 1f, alpha);
        RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, screenPos, canvas.worldCamera, out Vector3 worldPos);
        rectTransform.position = worldPos;
    }

    private void MatchSizeToRenderer(SpriteRenderer sr) => MatchSizeToWorld(sr.bounds.size);

    // the shovel (Tommy's 64 px pixel art, 2026-11-27) at its own size in the world: one tile, the same pixels as the map
    private void MatchSizeToSprite(Sprite sprite)
    {
        if (sprite != null) MatchSizeToWorld(sprite.bounds.size);
    }

    private void MatchSizeToWorld(Vector2 worldSize)
    {
        Vector2 screenP1 = cam.WorldToScreenPoint(Vector3.zero);
        Vector2 screenP2 = cam.WorldToScreenPoint(new Vector3(worldSize.x, worldSize.y, 0f));
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenP1, canvas.worldCamera, out Vector2 cp1);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenP2, canvas.worldCamera, out Vector2 cp2);
        rectTransform.sizeDelta = cp2 - cp1;
    }
}
