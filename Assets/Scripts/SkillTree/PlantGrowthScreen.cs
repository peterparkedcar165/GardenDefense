using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;

// the Plant Growth screen's new look (Tommy, 2026-12-24, GD - Plant Growth Roots Prompt; the mockup is the reference for every look and
// number). the rules stay SkillTreeSession's and SkillTreeManager's, only where things sit changed. built in code over the SkillTree
// scene's canvas by SkillTreeUI, which keeps the tooltip, Confirm, Reset, Undo, leaving and Escape.
// at the top a wooden bar holds every plant on a card in one row (scrolled sideways, a Sort plank, no filter); the picked plant stands
// on the ground in the middle in a side view, and its tree's steps go down through the layers of the ground, one step a layer, joined
// by roots (PlantGrowthRoots): the deeper the root, the higher the level, down to bedrock. the ground (Resources/PlantGrowth/Soil and
// its swaying grass, Grass) is baked from the mockup's own drawing, pixel for pixel (Tools/PlantGrowthSoil). the plant's card of
// facts sits at the top right over the ground and the Growth Points dock at the bottom right. the world is drawn at 4 canvas units an
// art pixel and the rest at 2, every number in canvas units at 1920 by 1080
public class PlantGrowthScreen : MonoBehaviour
{
    // the top bar
    private const float BarHeight = 306f, BarMargin = 44f, BarGap = 16f, BarShadow = 6f;
    private const float RowTop = 26f, RowHeight = 254f, RowPadTop = 14f, RowPadBottom = 6f, RowPadSide = 10f, RowFade = 40f;
    private const float SortMinWidth = 280f, MenuWidth = 300f, MenuPad = 12f, MenuRow = 44f, MenuGap = 2f;
    // the world: the ground art (480 by 604 art px: sky 80, ten layers of 48, a base of 44) at 4 units a pixel
    private const float WorldPx = 4f;
    private const int ArtWidth = 480, ArtHeight = 604, Sky = 80, LayerHeight = 48, Layers = 10;
    private const float WorldWidth = ArtWidth * WorldPx, WorldHeight = ArtHeight * WorldPx;
    // the swaying grass: 8 frames of the top 136 art rows, stacked in its sheet, at 7 a second
    private const int GrassRows = 136, GrassFrames = 8;
    private const float GrassFps = 7f;
    // the plant stands on the grass, its bottom 8 under the grass's top (world y 328), centred across
    private const float PlantFeetY = Sky * WorldPx + 8f;
    // the nodes and their rank text at 2 units an art pixel; staged roots grow down over this long
    private const float RootGrowTime = 0.45f;
    // the info card and the dock, over the world's right side
    private const float InfoRight = 40f, InfoTop = 342f, InfoWidth = 440f, InfoHeight = 238f;
    private const float DockInset = 24f, DockPlankMin = 150f, DockPlankGap = 14f;
    // the hint at the bottom of the ground, gone once it has scrolled this far
    private const float HintGone = 40f;

    private static readonly Color Cream = new Color32(0xFF, 0xF1, 0xD6, 0xFF);
    private static readonly Color Gold = new Color32(0xFF, 0xD8, 0x4A, 0xFF);
    private static readonly Color LabelOutline = new Color(0f, 0f, 0f, 0.7f);
    private static readonly Color HintBox = new Color32(14, 18, 16, 184);

    // the ten layers: name, horizon and depth (the game font has no en dash, so a plain one)
    private static readonly string[,] Strata =
    {
        { "Grass", "Turf", "0-5 cm" },
        { "Dirt", "A1 horizon", "5-15 cm" },
        { "Topsoil", "A horizon", "15-30 cm" },
        { "Subsoil", "B horizon", "30-50 cm" },
        { "Clay", "Bt horizon", "50-75 cm" },
        { "Silty loam", "BC horizon", "75-100 cm" },
        { "Gravel", "C horizon", "1-1.3 m" },
        { "Weathered rock", "C/R horizon", "1.3-1.6 m" },
        { "Fractured bedrock", "R horizon", "1.6-2 m" },
        { "Bedrock", "R horizon", "2 m +" },
    };

    private enum SortKey { Unlock, Level, Points, Element, SunCost, Name }
    private static readonly string[] SortNames = { "Unlock order", "Level", "Growth Points", "Element", "Sun cost", "Name" };
    private static readonly ElementalType[] ElementOrder =
        { ElementalType.Fire, ElementalType.Water, ElementalType.Grass, ElementalType.Wind, ElementalType.Ice, ElementalType.Poison };
    // the sort and its direction are remembered (proposal)
    private const string SortPref = "PlantGrowth.Sort", SortUpPref = "PlantGrowth.SortUp";

    private SkillTreeUI ui;
    private RectTransform root;
    private GameObject nodePrefab;
    private readonly List<PlantData> plants = new List<PlantData>();
    private SortKey sortKey;
    private bool sortUp;
    private PlantData picked;

    // the bar
    private RectTransform rowView, rowContent;
    private GlideScroll rowGlide;
    private readonly List<PlantGrowthCard> cards = new List<PlantGrowthCard>();
    private SmallPlank sortPlank, dirPlank;
    private RectTransform menu, menuBlocker;
    private readonly List<(TextMeshProUGUI text, Image tick)> menuRows = new List<(TextMeshProUGUI, Image)>();
    private float lastRowWidth = -1f;

    // the world
    private RectTransform world, ground, nodesLayer, labelsLayer;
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
    private CanvasGroup hint;

    // the info card and dock
    private Image infoWood, infoPlate;
    private RectTransform infoPlateRect;
    private TextMeshProUGUI infoName, infoMeta, infoLevel, infoExp;
    private PixelTextEffect infoNameShadow, infoMetaShadow, infoLevelShadow;
    private Image expFill;
    private float expFillWidth;
    private TextMeshProUGUI dockPoints;
    private SmallPlank undo, confirm, reset;

    public bool MenuOpen => menu != null && menu.gameObject.activeSelf;
    public IEnumerable<PlantData> Plants => plants;

    public void Build(SkillTreeUI owner, RectTransform canvasRoot, GameObject nodeButtonPrefab, IEnumerable<PlantData> shown, int afterLevel, bool afterLevelLost)
    {
        ui = owner;
        root = canvasRoot;
        nodePrefab = nodeButtonPrefab;
        plants.Clear();
        plants.AddRange(shown);
        sortKey = (SortKey)Mathf.Clamp(PlayerPrefs.GetInt(SortPref, 0), 0, SortNames.Length - 1);
        sortUp = PlayerPrefs.GetInt(SortUpPref, 0) == 1;

        BuildWorld();
        BuildBar(afterLevel, afterLevelLost);
        BuildInfo();
        BuildDock();
        BuildMenu();

        List<PlantData> order = Sorted();
        if (order.Count > 0) Pick(order[0], false);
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
        worldGlide.notch = 100f;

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
            PlantGrowthText.TopLeft(grass.rectTransform, 0f, 0f, WorldWidth, GrassRows * WorldPx);
            ShowGrassFrame(0);
        }

        // the roots, drawn here pixel by pixel
        rootsTex = new Texture2D(ArtWidth, ArtHeight, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PlantGrowthRoots" };
        rootPixels = new Color32[ArtWidth * ArtHeight];
        RawImage roots = NewRaw("Roots", ground, rootsTex);
        PlantGrowthText.TopLeft(roots.rectTransform, 0f, 0f, WorldWidth, WorldHeight);

        labelsLayer = PlantGrowthText.NewRect("Labels", ground);
        PlantGrowthText.Stretch(labelsLayer);

        // the picked plant, standing on the grass: in front of the grass, behind the nodes
        plantImage = PlantGrowthText.NewImage("Plant", ground, null, Color.white);
        RectTransform pr = plantImage.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(0f, 1f);
        pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(WorldWidth * 0.5f, -PlantFeetY);

        nodesLayer = PlantGrowthText.NewRect("Nodes", ground);
        PlantGrowthText.Stretch(nodesLayer);

        BuildScrollbar(scroll);
        BuildHint();
    }

    // the layer labels, as many as the tree has steps (every tree has 10 today)
    private void BuildLabels(int count)
    {
        for (int i = labelsLayer.childCount - 1; i >= 0; i--) Destroy(labelsLayer.GetChild(i).gameObject);
        for (int k = 0; k < Mathf.Min(count, Layers); k++)
        {
            float top = (Sky + k * LayerHeight) * WorldPx + 18f;
            Label($"Level {k + 1}", 30f, Gold, top + 16f, 1f);
            Label(Strata[k, 0], 20f, Cream, top + 56f, 1f);
            Label(Strata[k, 1] + PlantGrowthText.Dot + Strata[k, 2], 20f, Cream, top + 85f, 0.85f);
        }
        float bedrock = (Sky + Layers * LayerHeight) * WorldPx + 40f;
        Label("Bedrock", 30f, Gold, bedrock + 16f, 1f);
        Label("the roots can't go deeper", 20f, Cream, bedrock + 56f, 0.85f);
    }

    private void Label(string text, float size, Color color, float capTop, float alpha)
    {
        color.a = alpha;
        TextMeshProUGUI t = PlantGrowthText.New("Label", labelsLayer, text, size, color);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0f, 1f);
        PlantGrowthText.CapsTopLeft(t, 40f, -capTop, 700f);
        PixelTextEffect.AddOutline(t, LabelOutline);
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

    private void BuildHint()
    {
        Image box = PlantGrowthText.NewImage("Hint", world, SkillTreeStyle.Instance.white, HintBox);
        RectTransform b = box.rectTransform;
        b.anchorMin = b.anchorMax = new Vector2(0.5f, 0f);
        b.pivot = new Vector2(0.5f, 0f);
        TextMeshProUGUI t = PlantGrowthText.New("Text", b, "Scroll down: the deeper the root, the higher the level", 20f, Cream);
        float width = Mathf.Ceil(t.GetPreferredValues(t.text).x) + 38f;
        b.sizeDelta = new Vector2(width, 44f);
        b.anchoredPosition = new Vector2(0f, 26f);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        PlantGrowthText.CentreCaps(t, new Vector2(1f, 2f), width);
        t.gameObject.AddComponent<PixelTextEffect>().Color = Color.black;
        hint = box.gameObject.AddComponent<CanvasGroup>();
        hint.blocksRaycasts = false;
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

        // from the left: Back (Main Menu after a level), then the left arrow
        SmallPlank back = SmallPlank.Create(b, afterLevel > 0 ? "Main Menu" : "Back", g.danger, () => ui.OnBack());
        SmallPlank left = SmallPlank.CreateIcon(b, PlantGrowthArt.Arrow(false), g.speed, () => Step(-1));
        float x = BarMargin;
        x = PlaceLeft(back, x) + BarGap;
        x = PlaceLeft(left, x) + BarGap;
        float rowLeft = x;

        // from the right: Next Level or Restart after a level (proposal), the direction, Sort, then the right arrow
        float xr = BarMargin;
        if (afterLevel > 0)
        {
            int next = afterLevel + 1;
            if (lost) xr = PlaceRight(SmallPlank.Create(b, "Restart", g.start, () => ui.StartLevel(afterLevel)), xr) + BarGap;
            else if (GameManager.HasLevel(next)) xr = PlaceRight(SmallPlank.Create(b, "Next Level", g.start, () => ui.StartLevel(next)), xr) + BarGap;
        }
        dirPlank = SmallPlank.CreateIcon(b, PlantGrowthArt.Triangle(sortUp), g.speed, ToggleDirection);
        xr = PlaceRight(dirPlank, xr) + BarGap;
        sortPlank = SmallPlank.Create(b, "Sort: " + SortNames[(int)sortKey], g.speed, ToggleMenu, SortMinWidth);
        xr = PlaceRight(sortPlank, xr) + BarGap;
        SmallPlank right = SmallPlank.CreateIcon(b, PlantGrowthArt.Arrow(true), g.speed, () => Step(1));
        xr = PlaceRight(right, xr) + BarGap;
        ShowDirection();

        // the plant row between them: scrolled sideways, its edges fading out over 40
        rowView = PlantGrowthText.NewRect("Row", b);
        rowView.anchorMin = new Vector2(0f, 1f);
        rowView.anchorMax = new Vector2(1f, 1f);
        rowView.pivot = new Vector2(0.5f, 1f);
        rowView.offsetMin = new Vector2(rowLeft, -(RowTop + RowHeight));
        rowView.offsetMax = new Vector2(-xr, -RowTop);
        RectMask2D mask = rowView.gameObject.AddComponent<RectMask2D>();
        mask.softness = new Vector2Int((int)RowFade, 0);
        Image catcher = rowView.gameObject.AddComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f);

        rowContent = PlantGrowthText.NewRect("Cards", rowView);
        rowContent.anchorMin = rowContent.anchorMax = new Vector2(0f, 0.5f);
        rowContent.pivot = new Vector2(0f, 0.5f);
        rowContent.sizeDelta = new Vector2(2f * RowPadSide + plants.Count * PlantGrowthCard.Size.x, RowHeight);
        ScrollRect scroll = rowView.gameObject.AddComponent<ScrollRect>();
        scroll.content = rowContent;
        scroll.viewport = rowView;
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true;
        rowGlide = rowView.gameObject.AddComponent<GlideScroll>();
        rowGlide.horizontal = true;
        rowGlide.notch = 175f;
        rowGlide.trackpad = 1.25f;

        SaveManager save = SaveManager.instance;
        foreach (PlantData data in plants)
        {
            bool isNew = save != null && !save.HasSeenPlantGrowth(data.plantName);
            int gained = save != null ? save.saveData.GetNewPlantSkillPoints(data.plantName) : 0;
            cards.Add(PlantGrowthCard.Create(rowContent, data, isNew, gained, c => Pick(c.Data, true)));
        }
        LayoutRow();
    }

    private static void TopStrip(RectTransform r, float down)
    {
        r.anchorMin = new Vector2(0f, 1f);
        r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.offsetMin = new Vector2(0f, -BarHeight - down);
        r.offsetMax = new Vector2(0f, -down);
    }

    private static float PlaceLeft(SmallPlank plank, float x)
    {
        RectTransform r = plank.Rect;
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 0.5f);
        r.anchoredPosition = new Vector2(x, -BarHeight * 0.5f);
        return x + r.sizeDelta.x;
    }

    private static float PlaceRight(SmallPlank plank, float x)
    {
        RectTransform r = plank.Rect;
        r.anchorMin = r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(1f, 0.5f);
        r.anchoredPosition = new Vector2(-x, -BarHeight * 0.5f);
        return x + r.sizeDelta.x;
    }

    // the cards left to right in the sorted order; a row narrower than its view sits in the middle and doesn't scroll
    private void LayoutRow()
    {
        if (rowContent == null) return;
        List<PlantData> order = Sorted();
        float cardWidth = PlantGrowthCard.Size.x;
        float shift = (RowPadTop - RowPadBottom) * 0.5f;
        for (int i = 0; i < order.Count; i++)
        {
            PlantGrowthCard card = CardOf(order[i]);
            if (card == null) continue;
            RectTransform r = card.Rect;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(RowPadSide + (i + 0.5f) * cardWidth, -shift);
        }
        float contentWidth = 2f * RowPadSide + order.Count * cardWidth;
        rowContent.sizeDelta = new Vector2(contentWidth, RowHeight);
        float viewWidth = rowView.rect.width;
        ScrollRect scroll = rowView.GetComponent<ScrollRect>();
        if (viewWidth > 0f && contentWidth <= viewWidth)
        {
            scroll.horizontal = false;
            rowContent.anchoredPosition = new Vector2((viewWidth - contentWidth) * 0.5f, 0f);
        }
        else
        {
            scroll.horizontal = true;
            rowContent.anchoredPosition = new Vector2(Mathf.Clamp(rowContent.anchoredPosition.x, -Mathf.Max(0f, contentWidth - viewWidth), 0f), 0f);
        }
        lastRowWidth = viewWidth;
        // the picked card over its neighbours
        PlantGrowthCard pickedCard = CardOf(picked);
        if (pickedCard != null) pickedCard.transform.SetAsLastSibling();
    }

    // the picked card's middle to the row's middle, gliding
    private void CentrePicked(bool glide)
    {
        if (rowGlide == null || !rowView.GetComponent<ScrollRect>().horizontal) return;
        int index = Sorted().IndexOf(picked);
        if (index < 0) return;
        float centre = RowPadSide + (index + 0.5f) * PlantGrowthCard.Size.x;
        float offset = centre - rowView.rect.width * 0.5f;
        if (glide) rowGlide.GlideTo(offset); else rowGlide.JumpTo(offset);
    }

    private PlantGrowthCard CardOf(PlantData data)
    {
        foreach (PlantGrowthCard c in cards) if (c.Data == data) return c;
        return null;
    }

    // ---------- sorting ----------

    private List<PlantData> Sorted()
    {
        List<PlantData> list = new List<PlantData>(plants);
        list.Sort((a, b) =>
        {
            int v = Compare(a, b);
            if (v == 0) v = plants.IndexOf(a).CompareTo(plants.IndexOf(b));
            return sortUp ? -v : v;
        });
        return list;
    }

    private int Compare(PlantData a, PlantData b)
    {
        switch (sortKey)
        {
            case SortKey.Level: return LevelOf(b).CompareTo(LevelOf(a));
            case SortKey.Points: return SkillTreeSession.DisplaySkillPoints(b.plantName).CompareTo(SkillTreeSession.DisplaySkillPoints(a.plantName));
            case SortKey.Element: return ElementRank(a.elementalType).CompareTo(ElementRank(b.elementalType));
            case SortKey.SunCost: return SkillTreeManager.GetEffectiveSunCost(a).CompareTo(SkillTreeManager.GetEffectiveSunCost(b));
            case SortKey.Name: return string.Compare(DisplayName(a), DisplayName(b), System.StringComparison.OrdinalIgnoreCase);
            default: return 0;
        }
    }

    private static int ElementRank(ElementalType e)
    {
        int i = System.Array.IndexOf(ElementOrder, e);
        return i < 0 ? ElementOrder.Length : i;
    }

    private static int LevelOf(PlantData d) => SaveManager.instance != null ? SaveManager.instance.saveData.GetPlantLevel(d.plantName) : 1;
    private static string DisplayName(PlantData d) => string.IsNullOrEmpty(d.displayName) ? d.plantName : d.displayName;

    private void ToggleDirection()
    {
        sortUp = !sortUp;
        PlayerPrefs.SetInt(SortUpPref, sortUp ? 1 : 0);
        ShowDirection();
        LayoutRow();
        CentrePicked(true);
    }

    // down for the order as sorted, up for it reversed
    private void ShowDirection()
    {
        if (dirPlank != null) dirPlank.SetIcon(PlantGrowthArt.Triangle(sortUp));
    }

    private void BuildMenu()
    {
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        SkillTreeStyle s = SkillTreeStyle.Instance;
        // a click anywhere else closes it
        Image blocker = PlantGrowthText.NewImage("MenuBlocker", root, null, new Color(0f, 0f, 0f, 0f));
        blocker.raycastTarget = true;
        menuBlocker = blocker.rectTransform;
        PlantGrowthText.Stretch(menuBlocker);
        blocker.gameObject.AddComponent<ClickRelay>().onClick = CloseMenu;

        Image panel = PlantGrowthText.NewKit("SortMenu", root, kit.panelBase, s.board, Image.Type.Sliced);
        panel.raycastTarget = true;
        menu = panel.rectTransform;
        if (kit.panelShine != null) PlantGrowthText.Stretch(PlantGrowthText.NewKit("Shine", menu, kit.panelShine, Color.white, Image.Type.Sliced).rectTransform);
        float height = 2f * MenuPad + SortNames.Length * MenuRow + (SortNames.Length - 1) * MenuGap;
        menu.anchorMin = menu.anchorMax = new Vector2(0f, 1f);
        menu.pivot = new Vector2(1f, 1f);
        menu.sizeDelta = new Vector2(MenuWidth, height);
        for (int i = 0; i < SortNames.Length; i++)
        {
            int index = i;
            Image row = PlantGrowthText.NewImage("Option " + SortNames[i], menu, s.white, new Color(1f, 1f, 1f, 0f));
            row.raycastTarget = true;
            PlantGrowthText.TopLeft(row.rectTransform, MenuPad, MenuPad + i * (MenuRow + MenuGap), MenuWidth - 2f * MenuPad, MenuRow);
            TextMeshProUGUI text = PlantGrowthText.New("Text", row.rectTransform, SortNames[i], 20f, Cream);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            PlantGrowthText.CapsTopLeft(text, 12f, PlantGrowthText.CapHeight(text) * 0.5f, MenuWidth);
            text.gameObject.AddComponent<PixelTextEffect>().Color = new Color32(0x0E, 0x12, 0x10, 0xFF);
            Image tick = PlantGrowthText.NewImage("Tick", row.rectTransform, kit.toggleTick, Gold);
            if (kit.toggleTick != null) tick.rectTransform.sizeDelta = kit.toggleTick.rect.size * 2f;
            tick.rectTransform.anchorMin = tick.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            tick.rectTransform.anchoredPosition = new Vector2(12f + Mathf.Ceil(text.GetPreferredValues(text.text).x) + 14f + tick.rectTransform.sizeDelta.x * 0.5f, 0f);
            ClickRelay relay = row.gameObject.AddComponent<ClickRelay>();
            relay.onClick = () => PickSort((SortKey)index);
            relay.onHover = on => text.color = on ? new Color32(0xFF, 0xE3, 0x8A, 0xFF) : Cream;
            menuRows.Add((text, tick));
        }
        ShowMenuTicks();
        menu.gameObject.SetActive(false);
        menuBlocker.gameObject.SetActive(false);
    }

    private void ShowMenuTicks()
    {
        for (int i = 0; i < menuRows.Count; i++) menuRows[i].tick.enabled = i == (int)sortKey;
    }

    private void ToggleMenu()
    {
        if (MenuOpen) { CloseMenu(); return; }
        // under the Sort plank, its right edge at the direction plank's
        Vector3[] corners = new Vector3[4];
        dirPlank.Rect.GetWorldCorners(corners);
        Vector2 rightEdge = root.InverseTransformPoint(corners[2]);
        sortPlank.Rect.GetWorldCorners(corners);
        Vector2 bottom = root.InverseTransformPoint(corners[0]);
        Rect r = root.rect;
        menu.anchoredPosition = new Vector2(rightEdge.x - r.xMin, bottom.y - r.yMax - 12f);
        menuBlocker.gameObject.SetActive(true);
        menu.gameObject.SetActive(true);
        menuBlocker.SetAsLastSibling();
        menu.SetAsLastSibling();
    }

    public void CloseMenu()
    {
        if (menu != null) menu.gameObject.SetActive(false);
        if (menuBlocker != null) menuBlocker.gameObject.SetActive(false);
    }

    private void PickSort(SortKey key)
    {
        sortKey = key;
        PlayerPrefs.SetInt(SortPref, (int)key);
        sortPlank.SetText("Sort: " + SortNames[(int)key]);
        ShowMenuTicks();
        CloseMenu();
        LayoutRow();
        CentrePicked(true);
    }

    // ---------- picking a plant ----------

    // the planks and the arrow keys go through the sorted order, round from the end to the start
    private void Step(int by)
    {
        List<PlantData> order = Sorted();
        if (order.Count == 0) return;
        int i = Mathf.Max(0, order.IndexOf(picked));
        Pick(order[(i + by + order.Count) % order.Count], true);
    }

    private void Pick(PlantData data, bool animate)
    {
        if (data == null || data == picked) return;
        picked = data;
        foreach (PlantGrowthCard c in cards) c.SetPicked(c.Data == data);
        CentrePicked(animate);
        if (animate) worldGlide.GlideTo(0f); else worldGlide.JumpTo(0f);

        // the plant stands on the grass at 4 units an art pixel, playing its idle
        plantImage.enabled = true;
        plantImage.sprite = data.icon;
        Vector2 size = data.icon != null ? data.icon.rect.size * WorldPx : new Vector2(256f, 256f);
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
        BuildLabels(steps);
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
        card.sizeDelta = new Vector2(InfoWidth, InfoHeight);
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

        // inside it, between the plate and the bottom band: the element and sun cost left, the level right, then the exp bar
        const float side = 40f, metaCapTop = 98f, barTop = 130f, barHeight = 26f;
        infoMeta = PlantGrowthText.New("Element", card, "", 20f, Cream);
        infoMeta.rectTransform.anchorMin = infoMeta.rectTransform.anchorMax = new Vector2(0f, 1f);
        PlantGrowthText.CapsTopLeft(infoMeta, side, -metaCapTop, InfoWidth - 2f * side);
        infoMetaShadow = infoMeta.gameObject.AddComponent<PixelTextEffect>();
        infoLevel = PlantGrowthText.New("Level", card, "", 20f, Cream);
        infoLevel.rectTransform.anchorMin = infoLevel.rectTransform.anchorMax = new Vector2(1f, 1f);
        PlantGrowthText.CapsTopRight(infoLevel, -side, -metaCapTop, InfoWidth - 2f * side);
        infoLevelShadow = infoLevel.gameObject.AddComponent<PixelTextEffect>();

        float barWidth = InfoWidth - 2f * side;
        Image bar = PlantGrowthText.NewKit("ExpBar", card, kit.barFrame, Color.white, Image.Type.Sliced);
        PlantGrowthText.TopLeft(bar.rectTransform, side, barTop, barWidth, barHeight);
        expFill = PlantGrowthText.NewImage("Fill", bar.rectTransform, kit.barFill, s.expFill);
        RectTransform fill = expFill.rectTransform;
        fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0f, 0.5f);
        expFillWidth = barWidth - 4f;
        fill.anchoredPosition = new Vector2(2f, 0f);
        fill.sizeDelta = new Vector2(expFillWidth, barHeight - 4f);
        if (kit.barFillShine != null) PlantGrowthText.Stretch(PlantGrowthText.NewImage("Shine", fill, kit.barFillShine, Color.white).rectTransform);
        infoExp = PlantGrowthText.New("Exp", bar.rectTransform, "", 20f, Color.white);
        infoExp.rectTransform.anchorMin = infoExp.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        PlantGrowthText.CentreCaps(infoExp, Vector2.zero, barWidth);
        infoExp.gameObject.AddComponent<PixelTextEffect>().Color = new Color32(0x14, 0x14, 0x14, 0xFF);
    }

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
        infoMetaShadow.Color = shadow;
        infoLevelShadow.Color = shadow;

        // the plate as wide as the name with its ends clear (52 on the left, 60 on the right), never under 152; the name centred on its
        // face, art px 17 to the width less 22 across, rows 7 to 24
        infoName.text = DisplayName(picked);
        float plateWidth = Mathf.Max(152f, Mathf.Ceil(infoName.GetPreferredValues(infoName.text).x) + 112f);
        plateWidth = Mathf.Ceil(plateWidth / 2f) * 2f;
        infoPlateRect.sizeDelta = new Vector2(plateWidth, 58f);
        PlantGrowthText.CentreCaps(infoName, new Vector2((34f + plateWidth - 44f) * 0.5f - plateWidth * 0.5f, -31f), plateWidth);

        int cost = SkillTreeManager.GetEffectiveSunCost(picked);
        infoMeta.text = picked.elementalType + PlantGrowthText.Dot + cost + " Sun";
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
        bool any = SkillTreeSession.HasPending;
        undo?.SetLocked(!any);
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
            c.Refresh(data != null ? data.GetPlantLevel(c.Data.plantName) : 1, SkillTreeSession.DisplaySkillPoints(c.Data.plantName));
        if (sortKey == SortKey.Points || sortKey == SortKey.Level) LayoutRow();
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
        // the row's width follows the screen's shape
        if (rowView != null && !Mathf.Approximately(rowView.rect.width, lastRowWidth)) { LayoutRow(); CentrePicked(false); }

        Keyboard kb = Keyboard.current;
        bool settingsOpen = SettingsManager.instance != null && SettingsManager.instance.IsOpen;
        if (kb != null && !settingsOpen && !MenuOpen)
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

        if (hint != null)
        {
            float want = worldGlide != null && worldGlide.Offset >= HintGone ? 0f : 1f;
            hint.alpha = Mathf.MoveTowards(hint.alpha, want, Time.unscaledDeltaTime / 0.4f);
        }
    }

    private static float EaseOut(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }
}
