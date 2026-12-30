using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;

// the Plant Growth screen's new look (Tommy, 2026-12-24, GD - Plant Growth Roots Prompt; the mockup is the reference for every look and
// number). the rules stay SkillTreeSession's and SkillTreeManager's, only where things sit changed. built in code over the SkillTree
// scene's canvas by SkillTreeUI, which keeps the tooltip, Confirm, Reset, Undo, leaving and Escape.
// at the top a wooden bar holds every plant's square portrait in a row 5 wide, the picked one in the middle (unlock order, no sort or
// filter, the big X at the top right: Tommy, 2026-12-24); the picked plant stands
// on the ground in the middle in a side view, and its tree's steps go down through the layers of the ground, one step a layer, joined
// by roots (PlantGrowthRoots): the deeper the root, the higher the level, down to bedrock. the ground (Resources/PlantGrowth/Soil and
// its swaying grass, Grass) is baked from the mockup's own drawing, its tiles at 128 a tile (Tools/PlantGrowthSoil). the plant's card of
// facts sits at the top right over the ground and the Growth Points dock at the bottom right. the world is drawn at 4 canvas units an
// art pixel and the rest at 2, every number in canvas units at 1920 by 1080
public class PlantGrowthScreen : MonoBehaviour
{
    // the top bar
    // the bar 230 tall (Tommy, 2026-12-24: lower; was 306); the plant row fills its height
    public const float BarHeight = 230f;
    private const float BarMargin = 44f, BarGap = 16f, BarShadow = 6f;
    // the row shows 5 cards (Tommy, 2026-12-24), centred on the bar, the picked one in the middle. with more than 5 plants it loops
    // (Tommy: the last one shows left of the first), otherwise the ends are empty. it glides to a new pick with the soil's ease
    // (0.11 s); the wheel scrolls it sideways freely (SkillTreeStyle.rowScrollPerNotch, round and round when it loops; a sideways
    // trackpad its own delta times 1.25), picking nothing; and it can be dragged and flung (Tommy, 2026-12-24): let go, it slides on,
    // slowing as a ScrollRect does (its speed times 0.135 a second). its edges fade over 28, a resting card's empty room in its slot
    // (proposal)
    private const float RowTop = 0f, RowHeight = BarHeight, RowPadTop = 14f, RowPadBottom = 6f, RowFade = 28f, RowTau = 0.11f, RowTrackpad = 1.25f;
    private const float RowDeceleration = 0.135f, RowStopSpeed = 0.05f;
    private const int RowShown = 5;
    // the world: the mockup's ground (480 by 604 art px: sky 80, ten layers of 48, a base of 44) at 4 units an art pixel.
    // its tiles are drawn at 128 units a tile in the baked pngs, 2 a pixel like the plant (Tommy, 2026-12-24), the rest at 4 a pixel
    private const float WorldPx = 4f;
    private const int ArtWidth = 480, ArtHeight = 604, Sky = 80, LayerHeight = 48, Layers = 10;
    private const float WorldWidth = ArtWidth * WorldPx, WorldHeight = ArtHeight * WorldPx;
    // the swaying grass: 8 frames stacked in its sheet, each from world row 312 (the grass's top at 320 less its blades)
    // down past Level 2's wavy top, at 7 a second
    private const float GrassTop = 312f;
    private const int GrassFrames = 8;
    private const float GrassFps = 7f;
    // the plant as big as in its card's window above (Tommy, 2026-12-24): fitted into the 64 art px window at the card's 2
    // units a pixel, aspect kept, so a 64 px plant is 128 across; standing on the grass with its bottom 4 under the
    // grass's top (world y 324, its 2 bottom pixels), centred across
    private static readonly Vector2 PlantBox = new Vector2(64f, 64f) * PlantGrowthCard.Scale;
    private const float PlantFeetY = Sky * WorldPx + 4f;
    // the nodes and their rank text at 2 units an art pixel; staged roots grow down over this long
    private const float RootGrowTime = 0.45f;
    // the info card and the dock, over the world's right side
    // the info card (Tommy, 2026-12-24, laid out like his picture): the name plate, the level (size 30, its L in line with the inside of
    // the exp bar's frame, 4 in), the exp bar (36 tall so its words fit; was 26), then the base stats a row each, every other row on a
    // darker strip; no details or friendship for now
    private const float InfoRight = 40f, InfoTop = BarHeight + 36f, InfoWidth = 440f;
    private const float InfoSide = 40f, InfoLevelCapTop = 82f, InfoLevelSize = 30f, InfoLevelIn = 4f, InfoBarTop = 116f, InfoBarHeight = 36f;
    private const float InfoStatsTop = 170f, InfoRow = 40f, InfoBottom = 40f;
    private static readonly Color StatStaged = new Color32(0x8F, 0xD2, 0x5C, 0xFF);
    private const float DockInset = 24f, DockPlankMin = 150f, DockPlankGap = 14f;

    private static readonly Color Cream = new Color32(0xFF, 0xF1, 0xD6, 0xFF);
    private static readonly Color Gold = new Color32(0xFF, 0xD8, 0x4A, 0xFF);

    private SkillTreeUI ui;
    private RectTransform root;
    private GameObject nodePrefab;
    private readonly List<PlantData> plants = new List<PlantData>();
    private PlantData picked;

    // the bar
    private RectTransform rowView, rowContent;
    // the plant index at the row's middle, gliding to rowTarget (not wrapped: a looping row keeps counting past its ends)
    private float rowAt, rowTarget;
    // dragging it, and the slide after (plants a second)
    private bool rowDragging;
    private float rowVelocity, rowDragLast;
    private Canvas rowCanvas;
    private Camera canvasCamera;
    private readonly List<PlantGrowthCard> cards = new List<PlantGrowthCard>();

    // the world
    private RectTransform world, ground, nodesLayer;
    private GlideScroll worldGlide;
    private RawImage grass;
    private Texture2D grassTex, rootsTex;
    private Color32[] rootPixels;
    private Image plantImage;
    private float popStart = -10f;
    private readonly List<SkillNodeButton> nodes = new List<SkillNodeButton>();
    private int[] stepCounts = new int[0];
    private int lastPending = -1;
    private float growStart = -10f;
    private bool rootsDirty;

    // the info card and dock
    private Image infoWood, infoPlate;
    private RectTransform infoPlateRect;
    private TextMeshProUGUI infoName, infoLevel, infoExp;
    private PixelTextEffect infoNameShadow, infoLevelShadow;
    private readonly List<(TextMeshProUGUI label, TextMeshProUGUI value, PixelTextEffect labelShadow, PixelTextEffect valueShadow)> infoStats =
        new List<(TextMeshProUGUI, TextMeshProUGUI, PixelTextEffect, PixelTextEffect)>();
    private Image expFill;
    private float expFillWidth;
    private TextMeshProUGUI dockPoints;
    private SmallPlank undo, confirm, reset;

    public IEnumerable<PlantData> Plants => plants;

    public void Build(SkillTreeUI owner, RectTransform canvasRoot, GameObject nodeButtonPrefab, IEnumerable<PlantData> shown, int afterLevel, bool afterLevelLost)
    {
        ui = owner;
        root = canvasRoot;
        nodePrefab = nodeButtonPrefab;
        plants.Clear();
        plants.AddRange(shown);

        BuildWorld();
        BuildBar(afterLevel, afterLevelLost);
        BuildInfo();
        BuildDock();

        if (plants.Count > 0) Pick(plants[0], false);
        else
        {
            infoWood.gameObject.SetActive(false);
            if (plantImage != null) plantImage.enabled = false;
        }
        Refresh();
    }

    // ---------- the world ----------

    private void BuildWorld()
    {
        world = PlantGrowthText.NewRect("World", root);
        world.anchorMin = Vector2.zero;
        world.anchorMax = Vector2.one;
        world.offsetMin = Vector2.zero;
        world.offsetMax = new Vector2(0f, -BarHeight);
        world.gameObject.AddComponent<RectMask2D>();
        // takes the drags and the wheel over the whole ground, not only over its pictures
        Image catcher = world.gameObject.AddComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f);

        ground = PlantGrowthText.NewRect("Ground", world);
        ground.anchorMin = ground.anchorMax = new Vector2(0.5f, 1f);
        ground.pivot = new Vector2(0.5f, 1f);
        ground.sizeDelta = new Vector2(WorldWidth, WorldHeight);
        ground.anchoredPosition = Vector2.zero;

        ScrollRect scroll = world.gameObject.AddComponent<ScrollRect>();
        scroll.content = ground;
        scroll.viewport = world;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true;
        worldGlide = world.gameObject.AddComponent<GlideScroll>();
        worldGlide.horizontal = false;
        worldGlide.notch = SkillTreeStyle.Instance.soilScrollPerNotch;

        // the soil, baked from the mockup's drawSoil (plain earth if the bake isn't there)
        Texture2D soilTex = Resources.Load<Texture2D>("PlantGrowth/Soil");
        RawImage soil = NewRaw("Soil", ground, soilTex);
        PlantGrowthText.TopLeft(soil.rectTransform, 0f, 0f, WorldWidth, WorldHeight);
        if (soilTex == null) soil.color = new Color32(0x4A, 0x32, 0x20, 0xFF);

        // Level 1's grass over it, swaying
        grassTex = Resources.Load<Texture2D>("PlantGrowth/Grass");
        if (grassTex != null)
        {
            grass = NewRaw("Grass", ground, grassTex);
            PlantGrowthText.TopLeft(grass.rectTransform, 0f, GrassTop, WorldWidth, grassTex.height / (float)GrassFrames);
            ShowGrassFrame(0);
        }

        // the roots, drawn here pixel by pixel
        rootsTex = new Texture2D(ArtWidth, ArtHeight, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PlantGrowthRoots" };
        rootPixels = new Color32[ArtWidth * ArtHeight];
        RawImage roots = NewRaw("Roots", ground, rootsTex);
        PlantGrowthText.TopLeft(roots.rectTransform, 0f, 0f, WorldWidth, WorldHeight);

        // no layer labels on the left (Tommy, 2026-12-24: the level, the layer's name and its depth all taken out)

        // the picked plant, standing on the grass: in front of the grass, behind the nodes
        plantImage = PlantGrowthText.NewImage("Plant", ground, null, Color.white);
        RectTransform pr = plantImage.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(0f, 1f);
        pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(WorldWidth * 0.5f, -PlantFeetY);

        nodesLayer = PlantGrowthText.NewRect("Nodes", ground);
        PlantGrowthText.Stretch(nodesLayer);

        BuildScrollbar(scroll);
        // no scroll hint at the bottom (Tommy, 2026-12-24: removed)
    }

    // a slim bar at the ground's right edge: dragging it scrolls the soil too
    private void BuildScrollbar(ScrollRect scroll)
    {
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        SkillTreeStyle s = SkillTreeStyle.Instance;
        Image track = PlantGrowthText.NewKit("Scrollbar", world, kit.stripSunken, s.scrollTrack, Image.Type.Sliced);
        track.raycastTarget = true;
        RectTransform tr = track.rectTransform;
        tr.anchorMin = new Vector2(1f, 0f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(1f, 0.5f);
        tr.sizeDelta = new Vector2(12f, -16f);
        tr.anchoredPosition = new Vector2(-6f, 0f);
        RectTransform area = PlantGrowthText.NewRect("Sliding Area", tr);
        PlantGrowthText.Stretch(area);
        Image handle = PlantGrowthText.NewImage("Handle", area, s.white, s.scrollHandle);
        handle.raycastTarget = true;
        PlantGrowthText.Stretch(handle.rectTransform);
        Scrollbar bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.transition = Selectable.Transition.None;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
    }

    private static RawImage NewRaw(string name, Transform parent, Texture texture)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RawImage raw = go.GetComponent<RawImage>();
        raw.texture = texture;
        raw.raycastTarget = false;
        return raw;
    }

    private void ShowGrassFrame(int frame)
    {
        if (grass == null) return;
        float h = 1f / GrassFrames;
        grass.uvRect = new Rect(0f, 1f - (frame + 1) * h, 1f, h);
    }

    // ---------- the bar ----------

    private void BuildBar(int afterLevel, bool lost)
    {
        SkillTreeStyle s = SkillTreeStyle.Instance;
        GameControlsStyle g = GameControlsStyle.Instance;

        Image shadow = PlantGrowthText.NewKit("BarShadow", root, s.woodPanel, new Color(0f, 0f, 0f, 0.35f), Image.Type.Tiled);
        TopStrip(shadow.rectTransform, BarShadow);
        Image bar = PlantGrowthText.NewKit("Bar", root, s.woodPanel, PlantCardLook.NeutralWood, Image.Type.Tiled);
        bar.raycastTarget = true;
        TopStrip(bar.rectTransform, 0f);
        if (s.woodPanelTrim != null) PlantGrowthText.Stretch(PlantGrowthText.NewKit("Trim", bar.rectTransform, s.woodPanelTrim, Color.white, Image.Type.Tiled).rectTransform);
        RectTransform b = bar.rectTransform;

        // from the right: the big X that leaves (Tommy, 2026-12-24: Back moved to the top right as a big X; Main Menu after a level),
        // then Next Level or Restart after a level (proposal)
        BigXButton close = BigXButton.Create(b, g.danger, () => ui.OnBack());
        RectTransform cr = close.Rect;
        cr.anchorMin = cr.anchorMax = new Vector2(1f, 1f);
        cr.pivot = new Vector2(1f, 0.5f);
        cr.anchoredPosition = new Vector2(-BarMargin, -BarHeight * 0.5f);
        float xr = BarMargin + cr.sizeDelta.x + BarGap;
        if (afterLevel > 0)
        {
            int next = afterLevel + 1;
            if (lost) PlaceRight(SmallPlank.Create(b, "Restart", g.start, () => ui.StartLevel(afterLevel)), xr);
            else if (GameManager.HasLevel(next)) PlaceRight(SmallPlank.Create(b, "Next Level", g.start, () => ui.StartLevel(next)), xr);
        }

        // the plant row in the bar's middle, 5 cards wide, the arrows right beside it (proposal), its edges fading
        float rowWidth = RowShown * PlantGrowthCard.Slot;
        rowView = PlantGrowthText.NewRect("Row", b);
        rowView.anchorMin = rowView.anchorMax = new Vector2(0.5f, 1f);
        rowView.pivot = new Vector2(0.5f, 1f);
        rowView.anchoredPosition = new Vector2(0f, -RowTop);
        rowView.sizeDelta = new Vector2(rowWidth, RowHeight);
        SmallPlank left = SmallPlank.CreateIcon(b, PlantGrowthArt.Arrow(false), g.speed, () => Step(-1));
        SmallPlank right = SmallPlank.CreateIcon(b, PlantGrowthArt.Arrow(true), g.speed, () => Step(1));
        BesideRow(left, -(rowWidth * 0.5f + BarGap), 1f);
        BesideRow(right, rowWidth * 0.5f + BarGap, 0f);
        RectMask2D mask = rowView.gameObject.AddComponent<RectMask2D>();
        mask.softness = new Vector2Int((int)RowFade, 0);
        Image catcher = rowView.gameObject.AddComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f);

        rowContent = PlantGrowthText.NewRect("Cards", rowView);
        PlantGrowthText.Stretch(rowContent);
        Canvas canvas = root.GetComponentInParent<Canvas>();
        if (canvas != null) canvas = canvas.rootCanvas;
        rowCanvas = canvas;
        canvasCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        DragRelay drag = rowView.gameObject.AddComponent<DragRelay>();
        drag.onBegin = e => { rowDragging = true; rowVelocity = 0f; rowTarget = rowAt; rowDragLast = rowAt; };
        drag.onDrag = e =>
        {
            float scale = rowCanvas != null && rowCanvas.scaleFactor > 0f ? rowCanvas.scaleFactor : 1f;
            rowAt = ClampRow(rowAt - e.delta.x / scale / PlantGrowthCard.Slot);
            rowTarget = rowAt;
            PlaceCards();
        };
        drag.onEnd = e => rowDragging = false;

        SaveManager save = SaveManager.instance;
        foreach (PlantData data in plants)
        {
            bool isNew = save != null && !save.HasSeenPlantGrowth(data.plantName);
            int gained = save != null ? save.saveData.GetNewPlantSkillPoints(data.plantName) : 0;
            cards.Add(PlantGrowthCard.Create(rowContent, data, isNew, gained, c => RequestPick(c.Data)));
        }
        PlaceCards();
    }

    private static void TopStrip(RectTransform r, float down)
    {
        r.anchorMin = new Vector2(0f, 1f);
        r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.offsetMin = new Vector2(0f, -BarHeight - down);
        r.offsetMax = new Vector2(0f, -down);
    }

    // a plank x from the bar's middle, its edge there (pivot 1: its right edge, 0: its left), level with the row's middle
    private static void BesideRow(SmallPlank plank, float x, float pivotX)
    {
        RectTransform r = plank.Rect;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = new Vector2(pivotX, 0.5f);
        r.anchoredPosition = new Vector2(x, -BarHeight * 0.5f);
    }

    private static float PlaceRight(SmallPlank plank, float x)
    {
        RectTransform r = plank.Rect;
        r.anchorMin = r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(1f, 0.5f);
        r.anchoredPosition = new Vector2(-x, -BarHeight * 0.5f);
        return x + r.sizeDelta.x;
    }

    // does the row loop: more plants than it shows
    private bool RowLoops => plants.Count > RowShown;

    // each card a slot from the row's middle per plant it is from rowAt, in unlock order; a looping row takes the shorter way round,
    // so the plants past one end show beyond the other
    private void PlaceCards()
    {
        if (rowContent == null) return;
        int n = plants.Count;
        float shift = (RowPadTop - RowPadBottom) * 0.5f;
        for (int i = 0; i < n; i++)
        {
            PlantGrowthCard card = CardOf(plants[i]);
            if (card == null) continue;
            float d = i - rowAt;
            if (RowLoops) d -= n * Mathf.Round(d / n);
            RectTransform r = card.Rect;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(Mathf.Round(d * PlantGrowthCard.Slot), -shift);
        }
    }

    // the row glides (or jumps) to put the picked plant in the middle, the shorter way round when it loops
    private void CentrePicked(bool glide)
    {
        int index = plants.IndexOf(picked);
        if (index < 0) return;
        int n = plants.Count;
        float d = index - rowTarget;
        if (RowLoops) d -= n * Mathf.Round(d / n);
        rowTarget += d;
        rowVelocity = 0f;
        if (!glide) rowAt = rowTarget;
        PlaceCards();
        PlantGrowthCard pickedCard = CardOf(picked);
        if (pickedCard != null) pickedCard.transform.SetAsLastSibling();
    }

    // the wheel over the row scrolls it sideways, picking nothing (Tommy, 2026-12-24: "still be able to scroll left and right"): a
    // notch moves it rowScrollPerNotch units, a sideways trackpad its own delta times 1.25 (120 to a notch, as GlideScroll reads it).
    // a looping row goes on round; a straight one stops with its first or last plant in the middle
    private void RowWheel()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || rowView == null || rowDragging) return;
        Vector2 raw = WheelNotches.Read();
        if (raw == Vector2.zero) return;
        if (!RectTransformUtility.RectangleContainsScreenPoint(rowView, mouse.position.ReadValue(), canvasCamera)) return;
        float move = Mathf.Abs(raw.y) >= Mathf.Abs(raw.x)
            ? -raw.y * SkillTreeStyle.Instance.rowScrollPerNotch
            : raw.x * 100f * RowTrackpad;
        if (rowVelocity != 0f) { rowVelocity = 0f; rowTarget = rowAt; }
        rowTarget = ClampRow(rowTarget + move / PlantGrowthCard.Slot);
    }

    // a straight row stops with its first or last plant in the middle; a looping one goes on round
    private float ClampRow(float at) => RowLoops ? at : Mathf.Clamp(at, 0f, Mathf.Max(0, plants.Count - 1));

    private PlantGrowthCard CardOf(PlantData data)
    {
        foreach (PlantGrowthCard c in cards) if (c.Data == data) return c;
        return null;
    }

    // ---------- picking a plant ----------

    // the plant shown
    public PlantData Picked => picked;

    // the planks and the arrow keys go through the row's order, round from the end to the start
    private void Step(int by)
    {
        List<PlantData> order = plants;
        if (order.Count == 0) return;
        int i = Mathf.Max(0, order.IndexOf(picked));
        RequestPick(order[(i + by + order.Count) % order.Count]);
    }

    // another plant, once the one shown has no picks left unconfirmed (Tommy, 2026-12-24: the player must confirm before
    // moving to another plant): with some, the popup asks to confirm them first (Confirm commits them as the Confirm plank
    // does, then moves on; Cancel or escape stays)
    private void RequestPick(PlantData data)
    {
        if (data == null || data == picked) return;
        if (picked != null && SkillTreeSession.HasPendingFor(picked.plantName))
        {
            PlantData leaving = picked;
            Canvas canvas = root != null ? root.GetComponentInParent<Canvas>() : null;
            int order = canvas != null ? Mathf.Max(150, canvas.rootCanvas.sortingOrder + 10) : 150;
            ConfirmPopup.Show($"Confirm {DisplayName(leaving)}'s new growth before switching plants?", "Confirm", () =>
            {
                if (this == null || picked != leaving) return;
                ui.OnConfirm();
                Pick(data, true);
            }, order);
            return;
        }
        Pick(data, true);
    }

    private void Pick(PlantData data, bool animate)
    {
        if (data == null || data == picked) return;
        picked = data;
        foreach (PlantGrowthCard c in cards) c.SetPicked(c.Data == data);
        CentrePicked(animate);
        if (animate) worldGlide.GlideTo(0f); else worldGlide.JumpTo(0f);

        // the plant stands on the grass as big as in its card, playing its idle
        plantImage.enabled = true;
        plantImage.sprite = data.icon;
        Vector2 size = PlantBox;
        if (data.icon != null && data.icon.rect.width > 0f && data.icon.rect.height > 0f)
            size = data.icon.rect.size * Mathf.Min(PlantBox.x / data.icon.rect.width, PlantBox.y / data.icon.rect.height);
        plantImage.rectTransform.sizeDelta = size;
        PlantPortraitAnimator.ShowIdle(plantImage, data);
        popStart = animate ? Time.unscaledTime : -10f;
        plantImage.rectTransform.localScale = Vector3.one;

        BuildNodes();
        lastPending = SkillTreeSession.PendingSpent(data.plantName);
        growStart = -10f;
        rootsDirty = true;
        Refresh();
    }

    // the picked plant's nodes, each a SkillNodeButton from the shared prefab, in its layer (step N in layer N)
    private void BuildNodes()
    {
        foreach (SkillNodeButton n in nodes) if (n != null) Destroy(n.Wrapper.gameObject);
        nodes.Clear();
        SkillTreeData tree = picked.skillTree;
        int steps = tree != null ? tree.steps.Count : 0;
        if (steps != Layers)
            Debug.LogWarning($"Plant Growth: {picked.plantName}'s tree has {steps} steps, the ground has {Layers} layers; only its {Mathf.Min(steps, Layers)} are drawn");
        steps = Mathf.Min(steps, Layers);
        stepCounts = new int[steps];
        for (int s = 0; s < steps; s++)
        {
            SkillTreeStep step = tree.steps[s];
            int count = Mathf.Min(step.nodes.Count, 2);
            stepCounts[s] = count;
            for (int n = 0; n < count; n++)
            {
                GameObject obj = Instantiate(nodePrefab, nodesLayer);
                SkillNodeButton button = obj.GetComponentInChildren<SkillNodeButton>();
                if (button == null) { Destroy(obj); continue; }
                button.Init(ui, tree, picked, s, n);
                RectTransform w = button.Wrapper;
                Vector2Int art = PlantGrowthRoots.NodePosition(s, n, count);
                w.anchorMin = w.anchorMax = new Vector2(0f, 1f);
                w.pivot = new Vector2(0.5f, 0.5f);
                w.anchoredPosition = new Vector2(art.x * WorldPx, -art.y * WorldPx);
                nodes.Add(button);
            }
        }
    }

    // ---------- roots ----------

    private PlantGrowthRoots.Link LinkState(int step, int node, int above)
    {
        SkillTreeData tree = picked.skillTree;
        string name = picked.plantName;
        SkillTreeStep lowerStep = tree.steps[step];
        SkillTreeNode lower = lowerStep.nodes[node];
        if (Unchosen(lowerStep, lower)) return PlantGrowthRoots.Link.Hidden;
        SkillTreeNode upper = null;
        if (above >= 0)
        {
            SkillTreeStep upperStep = tree.steps[step - 1];
            upper = upperStep.nodes[above];
            if (Unchosen(upperStep, upper)) return PlantGrowthRoots.Link.Hidden;
        }
        bool lowerGrown = SkillTreeSession.IsConfirmed(name, lower.id);
        bool upperGrown = upper == null || SkillTreeSession.IsConfirmed(name, upper.id);
        if (lowerGrown && upperGrown) return PlantGrowthRoots.Link.Grown;
        bool lowerGrowing = !lowerGrown && SkillTreeSession.IsPending(name, lower.id);
        bool upperGrowing = upper != null && !upperGrown && SkillTreeSession.IsPending(name, upper.id);
        if (lowerGrowing && (upperGrown || upperGrowing)) return PlantGrowthRoots.Link.Growing;
        return PlantGrowthRoots.Link.NotGrown;
    }

    // the fork's node the other branch was chosen over
    private bool Unchosen(SkillTreeStep step, SkillTreeNode node) =>
        step.nodes.Count > 1 && SkillTreeSession.IsExclusiveLockedDisplay(step, picked.plantName, node);

    private void DrawRoots(float grow)
    {
        if (picked == null || picked.skillTree == null) return;
        PlantGrowthRoots.Draw(rootPixels, stepCounts, LinkState, grow);
        rootsTex.SetPixels32(rootPixels);
        rootsTex.Apply(false);
    }

    // ---------- the info card ----------

    private void BuildInfo()
    {
        SkillTreeStyle s = SkillTreeStyle.Instance;
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        infoWood = PlantGrowthText.NewKit("PlantInfo", root, s.woodPanel, PlantCardLook.NeutralWood, Image.Type.Tiled);
        RectTransform card = infoWood.rectTransform;
        card.anchorMin = card.anchorMax = new Vector2(1f, 1f);
        card.pivot = new Vector2(1f, 1f);
        card.anchoredPosition = new Vector2(-InfoRight, -InfoTop);
        card.sizeDelta = new Vector2(InfoWidth, InfoStatsTop + StatNames.Length * InfoRow + InfoBottom);
        if (s.woodPanelTrim != null) PlantGrowthText.Stretch(PlantGrowthText.NewKit("Trim", card, s.woodPanelTrim, Color.white, Image.Type.Tiled).rectTransform);

        // the name plate centred on the card's top edge, 10 over it, 58 tall
        infoPlate = PlantGrowthText.NewKit("NamePlate", card, s.namePlate, Color.white, Image.Type.Sliced);
        infoPlateRect = infoPlate.rectTransform;
        infoPlateRect.anchorMin = infoPlateRect.anchorMax = new Vector2(0.5f, 1f);
        infoPlateRect.pivot = new Vector2(0.5f, 1f);
        infoPlateRect.anchoredPosition = new Vector2(0f, 10f);
        if (s.namePlateTrim != null) PlantGrowthText.Stretch(PlantGrowthText.NewKit("Trim", infoPlateRect, s.namePlateTrim, Color.white, Image.Type.Sliced).rectTransform);
        infoName = PlantGrowthText.New("Name", infoPlateRect, "", 20f, Cream);
        infoNameShadow = infoName.gameObject.AddComponent<PixelTextEffect>();

        // under it: the level, then the exp bar
        float inner = InfoWidth - 2f * InfoSide;
        infoLevel = PlantGrowthText.New("Level", card, "", InfoLevelSize, Cream);
        infoLevel.rectTransform.anchorMin = infoLevel.rectTransform.anchorMax = new Vector2(0f, 1f);
        PlantGrowthText.CapsTopLeft(infoLevel, InfoSide + InfoLevelIn, -InfoLevelCapTop, inner - InfoLevelIn);
        infoLevelShadow = infoLevel.gameObject.AddComponent<PixelTextEffect>();

        Image bar = PlantGrowthText.NewKit("ExpBar", card, kit.barFrame, Color.white, Image.Type.Sliced);
        PlantGrowthText.TopLeft(bar.rectTransform, InfoSide, InfoBarTop, inner, InfoBarHeight);
        expFill = PlantGrowthText.NewImage("Fill", bar.rectTransform, kit.barFill, EndScreenKit.ExpBarFill);
        RectTransform fill = expFill.rectTransform;
        fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0f, 0.5f);
        expFillWidth = inner - 4f;
        fill.anchoredPosition = new Vector2(2f, 0f);
        fill.sizeDelta = new Vector2(expFillWidth, InfoBarHeight - 4f);
        if (kit.barFillShine != null) PlantGrowthText.Stretch(PlantGrowthText.NewImage("Shine", fill, kit.barFillShine, Color.white).rectTransform);
        infoExp = PlantGrowthText.New("Exp", bar.rectTransform, "", 20f, Color.white);
        infoExp.rectTransform.anchorMin = infoExp.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        PlantGrowthText.CentreCaps(infoExp, Vector2.zero, inner);
        infoExp.gameObject.AddComponent<PixelTextEffect>().Color = new Color32(0x14, 0x14, 0x14, 0xFF);

        // the base stats: icon, name on the left, the number on the right
        infoStats.Clear();
        for (int i = 0; i < StatNames.Length; i++)
        {
            float top = InfoStatsTop + i * InfoRow;
            RectTransform row = PlantGrowthText.NewRect("Stat " + StatNames[i], card);
            PlantGrowthText.TopLeft(row, InfoSide, top, inner, InfoRow);
            if (i % 2 == 1) PlantGrowthText.Stretch(PlantGrowthText.NewImage("Strip", row, null, new Color(0f, 0f, 0f, 0.16f)).rectTransform);
            Image icon = PlantGrowthText.NewImage("Icon", row, StatIcon(i), Color.white);
            icon.preserveAspect = true;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(6f, 0f);
            icon.rectTransform.sizeDelta = new Vector2(28f, 28f);
            icon.enabled = icon.sprite != null;
            TextMeshProUGUI label = PlantGrowthText.New("Name", row, StatNames[i], 20f, Cream);
            float capTop = -(InfoRow - PlantGrowthText.CapHeight(label)) * 0.5f;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0f, 1f);
            PlantGrowthText.CapsTopLeft(label, 44f, capTop, inner - 44f);
            TextMeshProUGUI value = PlantGrowthText.New("Value", row, "", 20f, Cream);
            value.rectTransform.anchorMin = value.rectTransform.anchorMax = new Vector2(1f, 1f);
            PlantGrowthText.CapsTopRight(value, -10f, capTop, inner - 44f);
            infoStats.Add((label, value, label.gameObject.AddComponent<PixelTextEffect>(), value.gameObject.AddComponent<PixelTextEffect>()));
        }
    }

    // the base stats the info card shows, as Discoveries shows them, with their icons
    private static readonly string[] StatNames = { "Health", "Attack Damage", "Attack Speed", "Attack Range", "Armor", "Magic Armor" };

    private static Sprite StatIcon(int i)
    {
        InsectShowcaseStyle k = InsectShowcaseStyle.Instance;
        switch (i)
        {
            case 0: return k.health;
            case 1: return k.attackDamage;
            case 2: return k.attackSpeed;
            case 3: return SkillTreeStyle.Instance.attackRange;
            case 4: return k.armor;
            default: return k.magicArmor;
        }
    }

    // the plant's grown base stats (Entity's GrownX: the nodes raise base stats, Tommy 2026-12-24), with no nodes, the bought ones,
    // or those and the staged picks: health and the attack stats base x (1 + percent) + flat, armors base + flat (whole numbers)
    private static float[] GrownStats(PlantData d, bool staged, bool noNodes = false)
    {
        PlantBaseStats b = d.plantPrefab != null ? d.plantPrefab.GetBaseStats() : default;
        float G(StatType t) => noNodes ? 0f : GrowthSum(d, t, staged);
        return new[]
        {
            d.baseMaxHealth + d.baseMaxHealth * G(StatType.MaxHealth),
            Mathf.Max(0f, b.attackDamage + G(StatType.AttackDamageFlat) + b.attackDamage * G(StatType.AttackDamage)),
            b.attackSpeed + G(StatType.AttackSpeedFlat) + b.attackSpeed * G(StatType.AttackSpeed),
            b.attackRange + G(StatType.AttackRangeFlat) + b.attackRange * G(StatType.AttackRange),
            (int)(d.baseArmor + G(StatType.Armor) + G(StatType.PhysicalResistance)),
            (int)(d.baseMagicArmor + G(StatType.MagicArmor) + G(StatType.MagicResistance)),
        };
    }

    // one stat's total over the plant's tree, every node's value a rank times its ranks
    private static float GrowthSum(PlantData d, StatType type, bool staged)
    {
        if (d.skillTree == null) return 0f;
        float total = 0f;
        foreach (SkillTreeStep step in d.skillTree.steps)
            foreach (SkillTreeNode node in step.nodes)
            {
                int rank = staged ? SkillTreeSession.GetDisplayRank(d.plantName, node.id) : SkillTreeManager.GetRank(d.plantName, node.id);
                if (rank <= 0) continue;
                foreach (SkillNodeEffect e in node.effects)
                    if (e.statType == type) total += e.valuePerRank * rank;
            }
        return total;
    }

    private static string StatText(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private static string DisplayName(PlantData d) => string.IsNullOrEmpty(d.displayName) ? d.plantName : d.displayName;

    private void RefreshInfo()
    {
        if (picked == null || infoWood == null) return;
        SkillTreeStyle s = SkillTreeStyle.Instance;
        Color panel = PlantData.ElementPanelColor(picked.elementalType);
        infoWood.color = panel;
        Color plate = panel * s.namePlateShade;
        plate.a = 1f;
        infoPlate.color = plate;
        Color shadow = panel * 0.38f;
        shadow.a = 1f;
        Color plateShadow = plate * 0.38f;
        plateShadow.a = 1f;
        infoNameShadow.Color = plateShadow;
        infoLevelShadow.Color = shadow;

        // the plate as wide as the name with its ends clear (52 on the left, 60 on the right), never under 152; the name centred on its
        // face, art px 17 to the width less 22 across, rows 7 to 24
        infoName.text = DisplayName(picked);
        float plateWidth = Mathf.Max(152f, Mathf.Ceil(infoName.GetPreferredValues(infoName.text).x) + 112f);
        plateWidth = Mathf.Ceil(plateWidth / 2f) * 2f;
        infoPlateRect.sizeDelta = new Vector2(plateWidth, 58f);
        PlantGrowthText.CentreCaps(infoName, new Vector2((34f + plateWidth - 44f) * 0.5f - plateWidth * 0.5f, -31f), plateWidth);

        SaveData data = SaveManager.instance != null ? SaveManager.instance.saveData : null;
        int level = data != null ? data.GetPlantLevel(picked.plantName) : 1;
        int exp = data != null ? data.GetPlantExp(picked.plantName) : 0;
        bool max = level >= PlantLevelCurve.MaxLevel;
        int next = max ? 0 : PlantLevelCurve.ExpForNextLevel(level);
        infoLevel.text = $"Level <color=#{ColorUtility.ToHtmlStringRGB(Gold)}>{level}</color>/{PlantLevelCurve.MaxLevel}";
        infoExp.text = max ? "Max level" : $"Exp {exp}/{next}";
        float share = max ? 1f : next > 0 ? Mathf.Clamp01((float)exp / next) : 0f;
        float width = Mathf.Round(expFillWidth * share / 2f) * 2f;
        expFill.rectTransform.sizeDelta = new Vector2(width, expFill.rectTransform.sizeDelta.y);
        expFill.enabled = width > 0f;

        // the stats with the staged picks in; one a node raises (bought or staged) green and bold (Tommy, 2026-12-24)
        // a plant with no attack has no Attack Damage and no Attack Speed (the Iris): the rows under them move up
        for (int i = 0, at = 0; i < infoStats.Count; i++)
        {
            RectTransform row = (RectTransform)infoStats[i].Item1.transform.parent;
            bool has = picked.HasAttack || (i != 1 && i != 2);
            row.gameObject.SetActive(has);
            if (has) row.anchoredPosition = new Vector2(row.anchoredPosition.x, -(InfoStatsTop + at++ * InfoRow));
        }
        float[] plain = GrownStats(picked, false, true), shown = GrownStats(picked, true);
        for (int i = 0; i < infoStats.Count && i < shown.Length; i++)
        {
            var row = infoStats[i];
            bool grown = Mathf.Abs(shown[i] - plain[i]) > 0.0001f;
            row.value.text = grown ? "<b>" + StatText(shown[i]) + "</b>" : StatText(shown[i]);
            row.value.color = grown ? StatStaged : Cream;
            row.labelShadow.Color = shadow;
            row.valueShadow.Color = shadow;
        }
    }

    // ---------- the dock ----------

    private void BuildDock()
    {
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        SkillTreeStyle s = SkillTreeStyle.Instance;
        GameControlsStyle g = GameControlsStyle.Instance;
        Image box = PlantGrowthText.NewKit("GrowthDock", root, kit.insetBox, s.dock, Image.Type.Sliced);
        box.raycastTarget = true;
        RectTransform dock = box.rectTransform;
        dock.anchorMin = dock.anchorMax = new Vector2(1f, 0f);
        dock.pivot = new Vector2(1f, 0f);
        dock.anchoredPosition = new Vector2(-DockInset, DockInset);
        if (SectionFrameLook.Available) SectionFrameLook.Add(box);

        undo = SmallPlank.Create(dock, "Undo", g.speed, () => ui.OnUndo(), DockPlankMin);
        confirm = SmallPlank.Create(dock, "Confirm", g.start, () => ui.OnConfirm(), DockPlankMin);
        reset = SmallPlank.Create(dock, "Reset", g.danger, () => ui.OnReset(), DockPlankMin);
        float plankWidth = Mathf.Max(undo.Rect.sizeDelta.x, confirm.Rect.sizeDelta.x, reset.Rect.sizeDelta.x);
        foreach (SmallPlank p in new[] { undo, confirm, reset }) p.SetMinWidth(plankWidth);

        const float padSide = 28f, padTop = 28f, padBottom = 30f, gap = 16f;
        float width = 2f * padSide + 3f * plankWidth + 2f * DockPlankGap;
        float capHeight = 14f;
        float height = padTop + capHeight + gap + SmallPlank.Height + padBottom;
        dock.sizeDelta = new Vector2(width, height);
        SmallPlank[] row = { undo, confirm, reset };
        for (int i = 0; i < row.Length; i++)
        {
            RectTransform r = row[i].Rect;
            r.anchorMin = r.anchorMax = Vector2.zero;
            r.pivot = Vector2.zero;
            r.anchoredPosition = new Vector2(padSide + i * (plankWidth + DockPlankGap), padBottom);
        }
        // Growth Points for the picked plant, centred over the planks
        dockPoints = PlantGrowthText.New("GrowthPoints", dock, "", 20f, Cream);
        dockPoints.rectTransform.anchorMin = dockPoints.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        PlantGrowthText.CentreCaps(dockPoints, new Vector2(0f, -(padTop + capHeight * 0.5f)), width);
        dockPoints.gameObject.AddComponent<PixelTextEffect>().Color = new Color32(0x2E, 0x1E, 0x12, 0xFF);
    }

    private void RefreshDock()
    {
        if (dockPoints != null)
        {
            int points = picked != null ? SkillTreeSession.DisplaySkillPoints(picked.plantName) : 0;
            dockPoints.text = $"Growth Points: <color=#{ColorUtility.ToHtmlStringRGB(Gold)}>{points}</color>";
        }
        // Undo for the plant shown only (Tommy, 2026-12-24); Confirm for every staged pick, which are all its now
        bool any = SkillTreeSession.HasPending;
        undo?.SetLocked(picked == null || !SkillTreeSession.HasPendingFor(picked.plantName));
        confirm?.SetLocked(!any);
        reset?.SetLocked(!any && !AnythingGrown());
    }

    // any tree with a rank bought, so Reset has something to give back
    private static bool AnythingGrown()
    {
        SaveData data = SaveManager.instance != null ? SaveManager.instance.saveData : null;
        if (data == null || data.skillPurchases == null) return false;
        foreach (SkillNodePurchase p in data.skillPurchases) if (p != null && p.rank > 0) return true;
        return false;
    }

    // ---------- refreshing ----------

    public void Refresh()
    {
        SaveData data = SaveManager.instance != null ? SaveManager.instance.saveData : null;
        foreach (PlantGrowthCard c in cards)
            c.Refresh(SkillTreeSession.DisplaySkillPoints(c.Data.plantName));
        foreach (SkillNodeButton n in nodes) if (n != null) n.Refresh();
        if (picked != null)
        {
            // a pick just staged: its root grows down
            int pending = SkillTreeSession.PendingSpent(picked.plantName);
            if (pending > lastPending && lastPending >= 0) growStart = Time.unscaledTime;
            lastPending = pending;
        }
        rootsDirty = true;
        RefreshInfo();
        RefreshDock();
    }

    private void Update()
    {
        // the row: dragged (its speed measured as it goes), sliding on after a fling, or gliding to its pick or the wheel's target
        float rowDt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
        if (rowDragging)
        {
            if (rowDt > 0f) rowVelocity = Mathf.Lerp(rowVelocity, (rowAt - rowDragLast) / rowDt, rowDt * 10f);
            rowDragLast = rowAt;
        }
        else if (rowVelocity != 0f)
        {
            float before = rowAt;
            rowAt = ClampRow(rowAt + rowVelocity * rowDt);
            rowVelocity *= Mathf.Pow(RowDeceleration, rowDt);
            if (Mathf.Abs(rowVelocity) < RowStopSpeed || Mathf.Approximately(rowAt, before)) rowVelocity = 0f;
            rowTarget = rowAt;
            PlaceCards();
        }
        else if (!Mathf.Approximately(rowAt, rowTarget))
        {
            rowAt += (rowTarget - rowAt) * (1f - Mathf.Exp(-rowDt / RowTau));
            if (Mathf.Abs(rowTarget - rowAt) < 0.002f) rowAt = rowTarget;
            PlaceCards();
        }

        Keyboard kb = Keyboard.current;
        bool settingsOpen = SettingsManager.instance != null && SettingsManager.instance.IsOpen;
        if (!settingsOpen && !ConfirmPopup.IsOpen) RowWheel();
        if (kb != null && !settingsOpen && !ConfirmPopup.IsOpen)
        {
            if (kb.leftArrowKey.wasPressedThisFrame) Step(-1);
            if (kb.rightArrowKey.wasPressedThisFrame) Step(1);
        }

        if (grass != null) ShowGrassFrame(Mathf.FloorToInt(Time.unscaledTime * GrassFps) % GrassFrames);

        // the plant pops in: squashed, a little past its size, then itself, over 0.35 s
        if (plantImage != null && popStart >= 0f)
        {
            float t = (Time.unscaledTime - popStart) / 0.35f;
            Vector3 scale;
            if (t >= 1f) { scale = Vector3.one; popStart = -10f; }
            else if (t < 0.6f) scale = Vector3.LerpUnclamped(new Vector3(0.6f, 0.2f, 1f), new Vector3(1.06f, 1.04f, 1f), EaseOut(t / 0.6f));
            else scale = Vector3.LerpUnclamped(new Vector3(1.06f, 1.04f, 1f), Vector3.one, EaseOut((t - 0.6f) / 0.4f));
            plantImage.rectTransform.localScale = scale;
        }

        // the roots, again while a staged one grows
        float grow = Mathf.Clamp01((Time.unscaledTime - growStart) / RootGrowTime);
        bool growing = grow < 1f;
        if (rootsDirty || growing)
        {
            DrawRoots(grow);
            rootsDirty = false;
        }

    }

    private static float EaseOut(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }
}
