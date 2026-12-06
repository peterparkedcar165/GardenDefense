using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;

// top-level controller for the Skill Tree screen. every plant's own SkillTreePlantPanel shows
// or hides itself and manages its own nodes - this class only owns what's global: the spendable
// points readout, the Confirm/Reset buttons, and the shared tooltip box
public class SkillTreeUI : MonoBehaviour
{
    public static SkillTreeUI instance;

    [Header("Info")]
    [SerializeField] private TMP_Text pointsText;
    [SerializeField] private GameObject tooltipPanel;
    [SerializeField] private TMP_Text tooltipText;

    [Header("Plant Panel Spawning")]
    [SerializeField] private PlantRegistry plantRegistry;
    [SerializeField] private SkillTreePlantPanel panelPrefab;
    [SerializeField] private Transform panelsContainer;

    private readonly List<SkillTreePlantPanel> panels = new List<SkillTreePlantPanel>();

    // reused every frame the tooltip follows the cursor instead of a new array each time
    private static readonly Vector3[] tooltipCorners = new Vector3[4];
    private RectTransform tooltipRect;
    private Canvas tooltipCanvas;

    // the level's number when Plant Growth is opened from its end screen (Tommy, 2026-11-29 for a win, 2026-12-01 for a
    // loss), 0 otherwise: then it gets Main Menu and Next Level (Restart after a loss) in its top corners. used once and
    // cleared, so a visit from the main menu is the usual one. from the main menu Escape goes back to it
    public static int AfterLevel;
    public static bool AfterLevelLost;

    // opened over the level's end screen (Tommy, 2026-12-06: Escape there goes back to the end screen it came from): the
    // level stays loaded under this scene, added on top of it, and Escape takes this scene away again and calls this (the
    // end screen's buttons work again). set by the end screen just before it adds the scene, used once
    public static System.Action OverLevelClosed;
    private System.Action _backToEndScreen;
    private bool OverLevel => _backToEndScreen != null;
    // over the end screen (500), under the scene fade (1000)
    private const int OverLevelOrder = 900;

    void Awake()
    {
        instance = this;
        _backToEndScreen = OverLevelClosed;
        OverLevelClosed = null;
        if (OverLevel) SitOverLevel();
        SkinScreen();
        if (AfterLevel > 0) BuildAfterLevelButtons(AfterLevel, AfterLevelLost);
        AfterLevel = 0;
        AfterLevelLost = false;
        SpawnPanels();
    }

    // picks staged but never confirmed are dropped when the screen is left, as OnBack warns,
    // instead of staying staged for the next visit
    void OnDestroy()
    {
        SkillTreeSession.ClearPending();
        // every plant shown here has now been seen on this screen, so its NEW is gone next time (Tommy, 2026-11-27).
        // names, not panels: on leaving, the panels may already be gone
        SaveManager.instance?.MarkPlantGrowthSeen(shownPlants);
        if (instance == this) instance = null;
    }

    private readonly List<string> shownPlants = new List<string>();

    private RectTransform TooltipRect
    {
        get
        {
            if (tooltipRect == null && tooltipPanel != null) tooltipRect = tooltipPanel.GetComponent<RectTransform>();
            return tooltipRect;
        }
    }

    // one panel per plant that has an authored tree - each panel then decides for itself
    // (in its own Start) whether the plant is actually unlocked and worth showing. new plants
    // getting a tree, or a save unlocking a new plant, both need zero changes here
    // the plants with a skill tree, in the registry's order: the plant cards measure every name, so they all share
    // one width (Tommy, 2026-11-27)
    public IEnumerable<PlantData> TreePlants
    {
        get
        {
            if (plantRegistry == null || plantRegistry.plants == null) yield break;
            foreach (PlantData d in plantRegistry.plants)
                if (d != null && d.skillTree != null) yield return d;
        }
    }

    private void SpawnPanels()
    {
        if (plantRegistry == null || panelPrefab == null || panelsContainer == null) return;
        // each row is as tall as its card now (SkillTreePlantPanel), so the rows only need a gap between them
        VerticalLayoutGroup rows = panelsContainer.GetComponent<VerticalLayoutGroup>();
        if (rows != null)
        {
            rows.spacing = SkillTreePlantPanel.RowGap;
            // every row in the middle of the screen; each card and node chain is centred on its row (SkillTreePlantPanel)
            rows.childAlignment = TextAnchor.UpperCenter;
        }
        foreach (PlantData data in plantRegistry.plants)
        {
            if (data == null || data.skillTree == null) continue;
            SkillTreePlantPanel panel = Instantiate(panelPrefab, panelsContainer);
            panel.Bind(data);
        }
    }

    void Start()
    {
        HideTooltip();
        RefreshAll();
    }

    void Update()
    {
        if (Keyboard.current.escapeKey.wasPressedThisFrame && !TutorialManager.BlocksEscape)
        {
            if (OverLevel) BackToEndScreen();
            else OnBack();
        }

        if (tooltipPanel != null && tooltipPanel.activeSelf)
            PositionTooltipAtCursor();
    }

    // called by each SkillTreePlantPanel once it decides it should be shown, so RefreshAll can
    // reach every visible panel without this controller needing to know the plant list itself
    public void RegisterPanel(SkillTreePlantPanel panel)
    {
        if (!panels.Contains(panel)) panels.Add(panel);
        if (panel.PlantName != null && !shownPlants.Contains(panel.PlantName)) shownPlants.Add(panel.PlantName);
    }

    public void RefreshAll()
    {
        // no Growth Points total any more (Tommy, 2026-11-29: useless, points are per plant): each panel shows its own
        // plant's balance, and a +N tag for what it earned since the last visit
        foreach (SkillTreePlantPanel panel in panels)
            if (panel != null) panel.Refresh();
        RefreshUndo();
    }

    // hooked to the Confirm button - commits every staged pick this visit into the real save
    public void OnConfirm()
    {
        SkillTreeSession.ConfirmAll();
    }

    // hooked to the Reset button - refunds everything ever spent and wipes every plant's tree,
    // staged picks included
    public void OnReset()
    {
        SkillTreeSession.ResetAll();
        RefreshAll();
    }

    // mirrors PlantUpgradeUI.ShowTooltip exactly: fixed width (set once on the panel's
    // RectTransform in the Editor, never touched here), auto-fit height only. deliberately not
    // using ContentSizeFitter/VerticalLayoutGroup - the in-level tooltip this is meant to match
    // doesn't use them either, and they fight anything that also tries to position the panel
    // (like following the cursor) or sits inside another layout-controlled container
    public void ShowTooltip(string text, ElementalType element = ElementalType.Neutral) => ShowTooltip(null, text, element);

    // the title (bold, Tommy 2026-11-24) on its own line with the kit's seam under it, then the text;
    // every piece hangs from the panel's top edge, so the pivot PositionTooltipAtCursor picks each
    // frame doesn't move them
    public void ShowTooltip(string title, string text, ElementalType element)
    {
        if (tooltipPanel == null) return;
        tooltipPanel.SetActive(true);
        // the kit panel in the hovered plant's element colour, its text shadows to match
        Color shadow = PlantData.ElementTextShadowColor(element);
        // (in the flower frame only its inside takes the colour)
        if (tooltipImage != null)
        {
            if (TooltipFrameLook.Available) TooltipFrameLook.SetInterior(tooltipImage, PlantData.ElementPanelColor(element));
            else tooltipImage.color = PlantData.ElementPanelColor(element);
        }
        if (tooltipShadow != null) tooltipShadow.Color = shadow;
        if (tooltipTitleShadow != null) tooltipTitleShadow.Color = shadow;
        if (tooltipText == null) return;

        Canvas.ForceUpdateCanvases();
        RectTransform panelRect = TooltipRect;
        float width = panelRect.rect.width - 2f * TipSide;
        float y = TipPad;

        bool hasTitle = tooltipTitle != null && !string.IsNullOrEmpty(title);
        if (tooltipTitle != null) tooltipTitle.gameObject.SetActive(hasTitle);
        if (tooltipSeam != null) tooltipSeam.gameObject.SetActive(hasTitle);
        if (hasTitle)
        {
            tooltipTitle.text = title;
            float titleHeight = Mathf.Ceil(tooltipTitle.GetPreferredValues(title, width, 0f).y);
            HangFromTop(tooltipTitle.rectTransform, y, titleHeight, TipSide);
            y += titleHeight + 6f;
            if (tooltipSeam != null) HangFromTop(tooltipSeam, y, 4f, TooltipFrameLook.Available ? 18f : 8f);
            y += 4f + 10f;
        }

        tooltipText.text = text;
        float bodyHeight = Mathf.Ceil(tooltipText.GetPreferredValues(text, width, 0f).y);
        HangFromTop(tooltipText.rectTransform, y, bodyHeight, TipSide);
        y += bodyHeight + TipPad;

        float maxHeight = Screen.height * 0.975f;
        panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Min(y, maxHeight));

        Canvas.ForceUpdateCanvases();
        PositionTooltipAtCursor();
    }

    // canvas units: the tooltip's space above the title and below the text, and at its sides (more inside
    // the flower frame, whose band is 14)
    private static float TipPad => TooltipFrameLook.Available ? 22f : 16f;
    private static float TipSide => TooltipFrameLook.Available ? 22f : 20f;

    private static void HangFromTop(RectTransform r, float top, float height, float side)
    {
        r.anchorMin = new Vector2(0f, 1f);
        r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.offsetMin = new Vector2(side, -(top + height));
        r.offsetMax = new Vector2(-side, -top);
    }

    // sets world position directly (not anchoredPosition) so this doesn't care what the
    // parent's own pivot/anchor happens to be - anchoredPosition is measured relative to the
    // anchor point, and a mismatch between the panel's anchor and its parent's pivot produces a
    // constant, position-independent offset (this was the "always ~800px off" bug)
    //
    // the pivot itself is picked per-frame from which screen quadrant the cursor is in, so the
    // panel always grows back toward the center of the screen instead of off whichever edge the
    // cursor is near - top-left quadrant puts the cursor at the panel's top-left corner (grows
    // right/down), top-right puts it at the panel's top-right corner (grows left/down), and so
    // on for the bottom two quadrants. changing pivot via script keeps the rect's current screen
    // position, so this is safe to do every frame before repositioning
    //
    // no cursor->corner gap needed - Raycast Target is off on the tooltip's graphics, so it
    // never steals the hover off whatever node triggered it even while sitting right under the
    // cursor, which is what used to cause the show/hide flicker
    private void PositionTooltipAtCursor()
    {
        if (tooltipPanel == null || Mouse.current == null) return;
        RectTransform panelRect = TooltipRect;
        RectTransform parentRect = panelRect.parent as RectTransform;
        if (parentRect == null) return;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();

        bool right = mouseScreenPos.x >= Screen.width * 0.5f;
        bool top   = mouseScreenPos.y >= Screen.height * 0.5f;
        panelRect.pivot = new Vector2(right ? 1f : 0f, top ? 1f : 0f);

        if (tooltipCanvas == null) tooltipCanvas = panelRect.GetComponentInParent<Canvas>();
        Canvas canvas = tooltipCanvas;
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;

        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(parentRect, mouseScreenPos, cam, out Vector3 worldPoint))
            panelRect.position = worldPoint;

        ClampToScreen(panelRect);
    }

    private void ClampToScreen(RectTransform panelRect)
    {
        Vector3[] corners = tooltipCorners;
        panelRect.GetWorldCorners(corners);
        float leftX   = corners[0].x;
        float bottomY = corners[0].y;
        float rightX  = corners[2].x;
        float topY    = corners[2].y;

        Vector3 correction = Vector3.zero;
        if (topY > Screen.height) correction.y = Screen.height - topY;
        else if (bottomY < 0f)    correction.y = -bottomY;

        if (rightX > Screen.width) correction.x = Screen.width - rightX;
        else if (leftX < 0f)       correction.x = -leftX;

        panelRect.position += correction;
    }

    // ---- the look (Tommy's pixel kit, 2026-11-24) ----
    // the scene's own objects keep their places; this dresses them: a kit board behind everything,
    // the scroll view's haze gone, kit scroll bars, the tooltip a kit panel, and Unspent Points,
    // Confirm and Reset in a kit box with Confirm and Reset as the game controls' planks (green and
    // red) that click the scene's own buttons. colours in SkillTreeStyle

    private const float Px = 2f;
    private Image tooltipImage;
    private PixelTextEffect tooltipShadow;
    private TMP_Text tooltipTitle;
    private PixelTextEffect tooltipTitleShadow;
    private RectTransform tooltipSeam;

    private void SkinScreen()
    {
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        SkillTreeStyle s = SkillTreeStyle.Instance;
        Canvas canvas = panelsContainer != null ? panelsContainer.GetComponentInParent<Canvas>(true) : null;
        if (canvas != null) canvas = canvas.rootCanvas;

        // the board, behind everything on the screen
        if (canvas != null)
        {
            RectTransform board = NewImage("Board", canvas.transform, kit.panelBase, s.board, true);
            Stretch(board);
            board.SetAsFirstSibling();
            Stretch(NewImage("Shine", board, kit.panelShine, Color.white, true));
        }

        ScrollRect scroll = panelsContainer != null ? panelsContainer.GetComponentInParent<ScrollRect>(true) : null;
        if (scroll != null)
        {
            // still takes the drags, just isn't seen
            Image haze = scroll.GetComponent<Image>();
            if (haze != null) haze.color = Color.clear;
            // no scroll bars (Tommy, 2026-11-27): the rows fit across the screen, so no sideways scrolling; up and down
            // still scrolls with the wheel or a drag, without a bar
            scroll.horizontal = false;
            HideScrollbar(scroll.horizontalScrollbar);
            HideScrollbar(scroll.verticalScrollbar);
            scroll.horizontalScrollbar = null;
            scroll.verticalScrollbar = null;
            // the scroll view sized the viewport round its bars (the scene keeps it 0 by 0); without them it covers
            // the whole view
            if (scroll.viewport != null)
            {
                scroll.viewport.anchorMin = Vector2.zero;
                scroll.viewport.anchorMax = Vector2.one;
                scroll.viewport.offsetMin = scroll.viewport.offsetMax = Vector2.zero;
            }
        }

        if (tooltipPanel != null)
        {
            tooltipImage = tooltipPanel.GetComponent<Image>();
            // Tommy's flower frame (2026-11-26), drawn as is, its inside in the hovered plant's element colour
            if (tooltipImage != null && TooltipFrameLook.Available)
            {
                TooltipFrameLook.Apply(tooltipImage, PlantData.ElementPanelColor(ElementalType.Neutral));
                tooltipImage.raycastTarget = false;
            }
            else if (tooltipImage != null)
            {
                SetKit(tooltipImage, kit.panelBase, PlantData.ElementPanelColor(ElementalType.Neutral), true);
                tooltipImage.raycastTarget = false;
                RectTransform shine = NewImage("Shine", tooltipPanel.transform, kit.panelShine, Color.white, true);
                Stretch(shine);
                shine.SetAsFirstSibling();
            }
            if (tooltipText != null)
            {
                if (kit.font != null) tooltipText.font = kit.font;
                tooltipText.color = kit.text;
                tooltipText.raycastTarget = false;
                tooltipText.verticalAlignment = VerticalAlignmentOptions.Top;
                tooltipShadow = tooltipText.gameObject.AddComponent<PixelTextEffect>();

                // the title line and the seam under it
                GameObject titleObject = new GameObject("TooltipTitle", typeof(RectTransform));
                titleObject.layer = tooltipPanel.layer;
                titleObject.transform.SetParent(tooltipPanel.transform, false);
                TextMeshProUGUI title = titleObject.AddComponent<TextMeshProUGUI>();
                title.font = tooltipText.font;
                title.fontSize = tooltipText.fontSize;
                title.fontStyle = FontStyles.Bold;
                title.color = kit.text;
                title.horizontalAlignment = tooltipText.horizontalAlignment;
                title.verticalAlignment = VerticalAlignmentOptions.Top;
                title.textWrappingMode = TextWrappingModes.Normal;
                title.richText = true;
                title.raycastTarget = false;
                title.margin = Vector4.zero;
                tooltipTitle = title;
                tooltipTitleShadow = titleObject.AddComponent<PixelTextEffect>();
                tooltipSeam = NewImage("Seam", tooltipPanel.transform, kit.seam, Color.white, false);
            }
        }

        SkinDock();
    }

    // Unspent Points over Undo, Confirm and Reset in the plant info panel's description box (Tommy, 2026-11-27): the inset
    // box in the dock colour with his section frame over its edge (SectionFrameLook), in the screen's bottom right corner
    // (on the root canvas, so on any screen shape), all of it 1.5 times the screen's other sizes (3 canvas units an art
    // pixel, the pixels still square): bigger planks and bigger words, the points line too
    private const float DockScale = 1.5f;
    private const float DockMargin = 12f;
    private const float DockPlankGap = 8f;
    private const float DockPlankMinWidth = 160f;

    private void SkinDock()
    {
        if (pointsText == null) return;
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        SkillTreeStyle s = SkillTreeStyle.Instance;
        Transform parent = pointsText.transform.parent;
        RectTransform confirm = parent.Find("ConfirmButton") as RectTransform;
        RectTransform reset = parent.Find("ResetButton") as RectTransform;

        // the old Growth Points total only finds the dock's buttons now; it's hidden (Tommy, 2026-11-29)
        pointsText.gameObject.SetActive(false);

        if (confirm == null || reset == null) return;

        // the group, anchored to the screen's bottom right corner on the root canvas, just over the scroll view
        Canvas canvas = parent.GetComponentInParent<Canvas>();
        RectTransform screen = canvas != null ? (RectTransform)canvas.rootCanvas.transform : (RectTransform)parent;
        GameObject groupObject = new GameObject("UnspentPointsDock", typeof(RectTransform));
        groupObject.layer = parent.gameObject.layer;
        RectTransform group = (RectTransform)groupObject.transform;
        group.SetParent(screen, false);
        if (parent.parent == screen) group.SetSiblingIndex(parent.GetSiblingIndex() + 1);
        group.anchorMin = group.anchorMax = group.pivot = new Vector2(1f, 0f);
        group.anchoredPosition = new Vector2(-DockMargin, DockMargin);
        group.localScale = new Vector3(DockScale, DockScale, 1f);

        // the box: the description sections' inset box in the dock colour, the section frame over its edge
        RectTransform box = NewImage("Box", group, kit.insetBox, s.dock, true);
        Stretch(box);
        if (SectionFrameLook.Available) SectionFrameLook.Add(box.GetComponent<Image>());

        // the planks in a row, all as wide as the widest (the old buttons' 160 at least): Undo, Confirm, Reset. Undo has
        // no button in the scene: a plank of its own in the game controls' blue, faded while there's nothing to undo
        PlankButton undo = PlankButton.Create(group, "Undo", GameControlsStyle.Instance.speed, kit.font, OnUndo);
        float plankWidth = Mathf.Max(DockPlankMinWidth, undo.NaturalWidth);
        foreach (RectTransform b in new[] { confirm, reset })
        {
            b.SetParent(group, false);
            b.sizeDelta = new Vector2(plankWidth, PlankHeight);
        }
        Plank(confirm, GameControlsStyle.Instance.start);
        Plank(reset, s.resetPlank);
        foreach (RectTransform b in new[] { confirm, reset })
        {
            PlankButton p = b.GetComponentInChildren<PlankButton>(true);
            if (p != null) plankWidth = Mathf.Max(plankWidth, p.Rect.sizeDelta.x);
        }
        plankWidth = Mathf.Ceil(plankWidth / Px) * Px;

        float pad = SectionFrameLook.Inset;
        float width = 2f * pad + 3f * plankWidth + 2f * DockPlankGap;
        float height = 2f * pad + PlankHeight;
        group.sizeDelta = new Vector2(width, height);

        RectTransform[] row = { undo.Rect, confirm, reset };
        for (int i = 0; i < row.Length; i++)
        {
            RectTransform r = row[i];
            r.anchorMin = r.anchorMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(pad + plankWidth * 0.5f + i * (plankWidth + DockPlankGap), pad + PlankHeight * 0.5f);
            r.sizeDelta = new Vector2(plankWidth, PlankHeight);
        }
        // the planks inside the scene's buttons follow their width
        foreach (RectTransform b in new[] { confirm, reset })
        {
            PlankButton p = b.GetComponentInChildren<PlankButton>(true);
            if (p != null) p.Rect.sizeDelta = new Vector2(plankWidth, p.Rect.sizeDelta.y);
        }

        undoGroup = undo.gameObject.AddComponent<CanvasGroup>();
        RefreshUndo();
    }

    private CanvasGroup undoGroup;

    // hooked to the Undo plank - un-stages the newest pick not yet confirmed
    public void OnUndo() => SkillTreeSession.UndoLast();

    private void RefreshUndo()
    {
        if (undoGroup == null) return;
        bool any = SkillTreeSession.HasPending;
        undoGroup.alpha = any ? 1f : 0.45f;
        undoGroup.interactable = any;
        undoGroup.blocksRaycasts = any;
    }

    // canvas units: the buttons' height (GameControlsStyle.buttonHeight art px)
    private static float PlankHeight => GameControlsStyle.Instance.buttonHeight * Px;

    // a button's footprint once it is a plank: its own centre and width, the plank's height
    private static Rect Bounds(RectTransform r, float height) =>
        new Rect(r.anchoredPosition.x - r.sizeDelta.x * 0.5f, r.anchoredPosition.y - height * 0.5f, r.sizeDelta.x, height);

    // the button's old look hides and a plank with the same word sits in its place, as wide as it was,
    // clicking the same button (so Confirm and Reset keep their wiring)
    private static void Plank(RectTransform buttonRect, GameControlsStyle.ButtonColors colors)
    {
        Button button = buttonRect.GetComponent<Button>();
        if (button == null || buttonRect.GetComponentInChildren<PlankButton>(true) != null) return;
        Image face = buttonRect.GetComponent<Image>();
        TMP_Text word = buttonRect.GetComponentInChildren<TMP_Text>(true);
        string text = word != null && !string.IsNullOrEmpty(word.text) ? word.text : buttonRect.name;
        if (face != null) face.enabled = false;
        if (word != null) word.gameObject.SetActive(false);
        PlankButton plank = PlankButton.Create(buttonRect, text, colors, InsectShowcaseStyle.Instance.font, () => button.onClick.Invoke());
        RectTransform r = plank.Rect;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = new Vector2(Mathf.Max(r.sizeDelta.x, Mathf.Round(buttonRect.sizeDelta.x / Px) * Px), r.sizeDelta.y);
    }

    private static void HideScrollbar(Scrollbar bar)
    {
        if (bar != null) bar.gameObject.SetActive(false);
    }

    private static void SkinScrollbar(Scrollbar bar)
    {
        if (bar == null) return;
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        SkillTreeStyle s = SkillTreeStyle.Instance;
        bar.transition = Selectable.Transition.None;
        SetKit(bar.GetComponent<Image>(), kit.stripSunken, s.scrollTrack, true);
        if (bar.handleRect != null) SetKit(bar.handleRect.GetComponent<Image>(), s.white, s.scrollHandle, false);
    }

    private static RectTransform NewImage(string name, Transform parent, Sprite sprite, Color color, bool sliced)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        SetKit(image, sprite, color, sliced);
        image.raycastTarget = false;
        return r;
    }

    private static void SetKit(Image image, Sprite sprite, Color color, bool sliced)
    {
        if (image == null) return;
        if (sprite != null)
        {
            image.sprite = sprite;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f;
        }
        image.color = color;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    public void HideTooltip()
    {
        if (tooltipPanel != null) tooltipPanel.SetActive(false);
    }

    // Main Menu (yellow) at the top left and Next Level (blue) at the top right, 330 by 60, their tops at 46
    private void BuildAfterLevelButtons(int level, bool lost)
    {
        // this screen's own canvas, the one its plant panels are on: any canvas could be one that lives on across scenes
        // (settings, the loadout, the fade), which would keep the buttons after Plant Growth is left (Tommy, 2026-11-29)
        Canvas canvas = panelsContainer != null ? panelsContainer.GetComponentInParent<Canvas>() : null;
        if (canvas == null)
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.gameObject.scene == gameObject.scene) { canvas = c; break; }
        if (canvas == null) return;
        RectTransform root = (RectTransform)canvas.rootCanvas.transform;
        PlankButton menu = EncyclopediaUI.Plank(root, "Main Menu", EndScreenKit.YellowFace, EncyclopediaUI.Hex("#4A2814"),
            EndScreenKit.ButtonWidth / 1.5f, 1.5f, OnBack);
        Corner(menu.Rect, 0f, 40f);
        // after a loss: Restart, the lost level again from its loadout, as Victory's Restart
        if (lost)
        {
            PlankButton again = EncyclopediaUI.Plank(root, "Restart", EndScreenKit.GreenFace, EncyclopediaUI.Hex("#1D3D12"),
                EndScreenKit.ButtonWidth / 1.5f, 1.5f, () => StartLevel(level));
            Corner(again.Rect, 1f, -40f);
            return;
        }
        int next = level + 1;
        if (!GameManager.HasLevel(next)) return;
        PlankButton go = EncyclopediaUI.Plank(root, "Next Level", EndScreenKit.BlueFace, EncyclopediaUI.Hex("#12305A"),
            EndScreenKit.ButtonWidth / 1.5f, 1.5f, () => StartLevel(next));
        Corner(go.Rect, 1f, -40f);
    }

    private static void Corner(RectTransform r, float side, float x)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(side, 1f);
        r.anchoredPosition = new Vector2(x, -46f);
        r.sizeDelta = new Vector2(EndScreenKit.ButtonWidth / 1.5f, EndScreenKit.ButtonHeight / 1.5f);
    }

    // over the level: drawn over its end screen and under the scene fade, this scene's camera after the level's (so it looks
    // as it does on its own), one audio listener and one event system, the level's
    private void SitOverLevel()
    {
        Scene mine = gameObject.scene;
        bool otherEvents = false;
        foreach (EventSystem events in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
            if (events.gameObject.scene != mine) otherEvents = true;
        float top = float.MinValue;
        foreach (Camera cam in Camera.allCameras)
            if (cam.gameObject.scene != mine) top = Mathf.Max(top, cam.depth);
        foreach (GameObject root in mine.GetRootGameObjects())
        {
            foreach (Canvas c in root.GetComponentsInChildren<Canvas>(true))
                if (c.isRootCanvas) c.sortingOrder = OverLevelOrder;
            foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            if (otherEvents)
                foreach (EventSystem events in root.GetComponentsInChildren<EventSystem>(true)) events.gameObject.SetActive(false);
            if (top > float.MinValue)
                foreach (Camera cam in root.GetComponentsInChildren<Camera>(true)) cam.depth = top + 1f;
        }
    }

    // back to the end screen under it, behind the scene fade: this scene goes and the end screen is as it was
    private void BackToEndScreen()
    {
        if (SceneTransition.IsTransitioning) return;
        if (SkillTreeSession.HasPending)
            Debug.Log("Skill Tree: leaving with unconfirmed picks - they will be lost.");
        System.Action back = _backToEndScreen;
        Scene mine = gameObject.scene;
        System.Action close = () => { SceneManager.UnloadSceneAsync(mine); back?.Invoke(); };
        SceneTransition t = FindAnyObjectByType<SceneTransition>();
        if (t != null) t.StartCoroutine(t.FadeThrough(close));
        else close();
    }

    // the same as Victory's Next Level: the level after the won one (or the lost one again), from its loadout. over the
    // level it leaves the level as Victory does (GameManager, which also starts time again)
    private void StartLevel(int level)
    {
        if (SceneTransition.IsTransitioning) return;
        if (OverLevel && GameManager.instance != null)
        {
            GameManager.instance.StartLevel(level);
            return;
        }
        if (SaveManager.instance != null) SaveManager.instance.selectedLevel = level;
        LoadoutSelectionUI.instance?.ResetUnlockedScroll();
        SceneTransition t = FindAnyObjectByType<SceneTransition>();
        if (t != null) t.StartCoroutine(t.FadeToScene("Level" + level));
        else UnityEngine.SceneManagement.SceneManager.LoadScene("Level" + level);
    }

    public void OnBack()
    {
        if (SkillTreeSession.HasPending)
            Debug.Log("Skill Tree: leaving with unconfirmed picks - they will be lost.");
        if (SceneTransition.IsTransitioning) return;
        // over the level: left as Victory's Main Menu leaves it (GameManager, which also starts time again)
        if (OverLevel && GameManager.instance != null)
        {
            GameManager.instance.LeaveLevelTo("MainMenu");
            return;
        }
        SceneTransition t = FindAnyObjectByType<SceneTransition>();
        if (t != null) t.StartCoroutine(t.FadeToScene("MainMenu"));
    }
}
