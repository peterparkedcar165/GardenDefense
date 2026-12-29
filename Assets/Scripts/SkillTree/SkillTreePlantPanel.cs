using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

// self-contained panel for one plant's skill tree: sprite, name, exp, level, and its node chain.
// the nodes are NOT hand-placed - this builds them at runtime from plantData.skillTree, spawning
// nodeButtonPrefab once per node, so the whole node chain (button look, spacing, fork layout)
// only ever needs editing in ONE place (this script's constants and the shared prefab) rather
// than being redone per plant. duplicating a plant's panel is then just swapping plantData
//
// the panel hides itself entirely unless the plant is unlocked (in SaveData.unlockedPlants), has been
// seen (a level started after its unlock, SaveData.seenPlants; Tommy, 2026-11-27) and has an authored
// SkillTreeData assigned, so newly added plants simply appear once all are true, with no manual scene
// work needed per plant beyond duplicating this panel. a plant new to this screen wears a NEW badge on
// its portrait until the screen is left (SkillTreeUI)
//
// look (Tommy's pixel kit, 2026-11-24; the wood, 2026-11-27): the wood skill panel as the card, its wood in the
// plant's element colour, behind the points, the portrait and the lines under it; the name on the wood name
// plate on the card's top border, as wide as the name; Tommy's portrait frame (PortraitFrameLook, as on the info
// panel); the points in a sunken box; the exp on the kit's bar; and vine links from the card through every node.
// every card as wide as the others (the widest name plate decides), the row as tall as its card. under the portrait the
// level line in a sunken box, then the exp bar; the points in a small square in the mulch slots' vine frame beside the
// portrait, the word under it; the vine out of the card starts under the wood (Tommy, 2026-11-27). colours and sprites
// in SkillTreeStyle
public class SkillTreePlantPanel : MonoBehaviour
{
    [SerializeField] private PlantData plantData;

    [Header("Refs")]
    [SerializeField] private Image plantSprite;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text expText;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text pointsText;

    [Header("Node Building")]
    [SerializeField] private Transform nodesContainer;
    // the prefab's root is now the SkillNode wrapper (SkillNode -> SkillNodeButton/Rank/Outline),
    // not the SkillNodeButton component itself - a GameObject reference here instantiates the
    // whole wrapper (and its siblings) instead of just the SkillNodeButton child's own subtree
    [SerializeField] private GameObject nodeButtonPrefab;
    [SerializeField] private float stepSpacing = 24f;
    [SerializeField] private float forkNodeSpacing = 12f;

    private readonly List<SkillNodeButton> nodeButtons = new List<SkillNodeButton>();
    private const float MinForkSpacing = 40f;
    // the node buttons step by step, for the vine links between them
    private readonly List<List<SkillNodeButton>> columns = new List<List<SkillNodeButton>>();

    // called by SkillTreeUI right after Instantiate, before this panel's own Start runs - lets a
    // spawner assign the plant instead of hand-setting it in the Inspector per duplicated panel
    public void Bind(PlantData data) => plantData = data;

    public string PlantName => plantData != null ? plantData.plantName : null;

    // the shared node prefab, which the roots screen builds its nodes from (Tommy, 2026-12-24, GD - Plant Growth Roots Prompt):
    // the rows themselves aren't made any more
    public GameObject NodeButtonPrefab => nodeButtonPrefab;

    private void Start()
    {
        if (!ShouldShow())
        {
            gameObject.SetActive(false);
            return;
        }

        SkillTreeUI.instance?.RegisterPanel(this);

        if (plantSprite != null) plantSprite.sprite = plantData.icon;
        if (nameText != null) nameText.text = string.IsNullOrEmpty(plantData.displayName) ? plantData.plantName : plantData.displayName;

        BuildNodes();
        Skin();
        Refresh();
    }

    private bool ShouldShow()
    {
        if (plantData == null || plantData.skillTree == null) return false;
        if (nodeButtonPrefab == null || nodesContainer == null) return false;
        if (SaveManager.instance == null) return false;
        // unlocked is not enough: a plant shows once a level has started since its unlock (Tommy, 2026-11-27)
        return SaveManager.instance.saveData.unlockedPlants.Contains(plantData.plantName)
            && SaveManager.instance.HasSeenPlant(plantData.plantName);
    }

    // one column per step (a plain RectTransform with a VerticalLayoutGroup, so a fork's two
    // nodes stack instead of sitting side by side), each column holding that step's node
    // button(s). this is the only place any plant's node buttons get created
    private void BuildNodes()
    {
        nodeButtons.Clear();
        columns.Clear();
        SkillTreeData tree = plantData.skillTree;

        // the chain 15% smaller as a whole (Tommy, 2026-12-08): its place on the row and the step from node to node (the
        // prefab's node box and the spacing) times Scale; each node is 64 across inside its box (SkillNodeButton.NodeSize)
        RectTransform chain = (RectTransform)nodesContainer;
        chain.anchoredPosition = new Vector2(chain.anchoredPosition.x * Scale, chain.anchoredPosition.y);
        Vector2 box = ((RectTransform)nodeButtonPrefab.transform).sizeDelta;

        HorizontalLayoutGroup rowLayout = nodesContainer.GetComponent<HorizontalLayoutGroup>();
        if (rowLayout == null) rowLayout = nodesContainer.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = (box.x + stepSpacing) * Scale - box.x;
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.childControlWidth = false;
        rowLayout.childControlHeight = false;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        // grows the row to fit the tallest column (a fork step) rather than clipping it or
        // leaving mismatched columns awkwardly off-center within a too-small fixed rect
        ContentSizeFitter rowFitter = nodesContainer.GetComponent<ContentSizeFitter>();
        if (rowFitter == null) rowFitter = nodesContainer.gameObject.AddComponent<ContentSizeFitter>();
        rowFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        rowFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        for (int stepIndex = 0; stepIndex < tree.steps.Count; stepIndex++)
        {
            SkillTreeStep step = tree.steps[stepIndex];
            List<SkillNodeButton> stepButtons = new List<SkillNodeButton>();
            columns.Add(stepButtons);

            GameObject column = new GameObject($"Step{stepIndex + 1}", typeof(RectTransform));
            column.transform.SetParent(nodesContainer, false);
            VerticalLayoutGroup colLayout = column.AddComponent<VerticalLayoutGroup>();
            // a fork's two nodes far enough apart for the upper one's rank between the frames (Tommy's gold skill
            // frame, 2026-11-25), 15% closer with the rest (2026-12-08): 64 unit frames in 75 unit boxes leave 34
            // between them, room for the rank's 12 tall capitals and 3 clear above and below
            colLayout.spacing = (box.y + Mathf.Max(forkNodeSpacing, MinForkSpacing)) * Scale - box.y;
            colLayout.childAlignment = TextAnchor.MiddleCenter;
            colLayout.childControlWidth = false;
            colLayout.childControlHeight = false;
            colLayout.childForceExpandWidth = false;
            colLayout.childForceExpandHeight = false;

            // without this the column keeps its default 100x100 RectTransform regardless of
            // whether it holds 1 or 2 nodes, so a fork's pair (which needs more height than a
            // single node) gets centered inside a box sized for one - throwing off the symmetry
            // between the top node's gap to the midline and the bottom node's gap to it
            ContentSizeFitter colFitter = column.AddComponent<ContentSizeFitter>();
            colFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            colFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int nodeIndex = 0; nodeIndex < step.nodes.Count; nodeIndex++)
            {
                GameObject nodeObj = Instantiate(nodeButtonPrefab, column.transform);
                SkillNodeButton button = nodeObj.GetComponentInChildren<SkillNodeButton>();
                button.Init(SkillTreeUI.instance, tree, plantData, stepIndex, nodeIndex);
                nodeButtons.Add(button);
                stepButtons.Add(button);
            }
        }

        // settled now, so the card and the links can measure where the nodes really are. it takes two
        // passes: the row spaces its columns by their current width before each column shrinks to its
        // node, so after one pass they're still spaced as unity's default 100 wide columns, which put the
        // first node about 115 units left of where it ends up (the card stopped mid portrait)
        RectTransform container = (RectTransform)nodesContainer;
        LayoutRebuilder.ForceRebuildLayoutImmediate(container);
        LayoutRebuilder.ForceRebuildLayoutImmediate(container);
    }

    public void Refresh()
    {
        if (plantData == null) return;
        SkillTreeStyle s = SkillTreeStyle.Instance;

        if (SaveManager.instance != null)
        {
            int level = SaveManager.instance.saveData.GetPlantLevel(plantData.plantName);
            int exp = SaveManager.instance.saveData.GetPlantExp(plantData.plantName);
            bool max = level >= PlantLevelCurve.MaxLevel;
            int next = max ? 0 : PlantLevelCurve.ExpForNextLevel(level);

            // the exp on the kit's bar: the number inside (without the word when it wouldn't fit), the
            // fill as far as the next level, full at the top level
            if (expText != null)
            {
                string numbers = max ? $"{exp}" : $"{exp}/{next}";
                string withWord = "Exp " + numbers;
                expText.text = expFill == null || expText.GetPreferredValues(withWord).x <= ExpBarWidth - 12f * Scale ? withWord : numbers;
            }
            if (expFill != null)
            {
                float share = max ? 1f : next > 0 ? Mathf.Clamp01((float)exp / next) : 0f;
                float width = Mathf.Round(expFillWidth * share / Px) * Px;
                expFill.rectTransform.sizeDelta = new Vector2(width, expFill.rectTransform.sizeDelta.y);
                expFill.enabled = width > 0f;
            }

            if (levelText != null)
                levelText.text = $"Level <color=#{ColorUtility.ToHtmlStringRGB(s.points)}>{level}</color>/{PlantLevelCurve.MaxLevel}";
        }

        if (pointsText != null)
        {
            int points = SkillTreeSession.DisplaySkillPoints(plantData.plantName);
            pointsText.text = points.ToString();
            pointsText.color = points > 0 ? s.points : s.mutedText;
        }

        foreach (SkillNodeButton button in nodeButtons)
            button.Refresh();

        // a link lights up once the node it leads into can be picked; lit ones are drawn last, so a
        // lit link covers a dark one where they meet
        foreach (Link link in links)
        {
            bool lit = link.lit();
            link.core.color = lit ? s.linkLit : s.linkDark;
            if (lit) link.core.transform.SetAsLastSibling();
        }
    }

    // ---- the look ----

    // the whole panel 15% smaller (Tommy, 2026-12-08): its art at 1.7 canvas units an art pixel (it was 2), its words,
    // gaps and places with it; the nodes are 64 by 64 (SkillNodeButton.NodeSize) and the portrait shows the plant 1:1
    // (PortraitPx), as Tommy picked
    public const float Scale = 0.85f;
    private const float Px = 2f * Scale;
    // canvas units a font pixel at size 20 (the pixel font's own grid), for placing words of any size
    private const float FontPx = 2f;
    private const float TextSize = 20f * Scale;
    private const float PointsTextSize = 40f * Scale;
    // the portrait frame at one canvas unit an art pixel (Tommy, 2026-12-08): its 64 by 64 opening shows a 64 px plant at
    // exactly its size, 1:1
    private const float PortraitPx = 1f;
    // canvas units: the exp bar (96 by 13 art px: a little bigger than the kit's 88 by 11 so the numbers fit better,
    // Tommy 2026-11-27; the words stay the panel's size), the links' core (2 art px) and with their outline (4)
    private const float ExpBarWidth = 192f * Scale;
    private const float ExpBarHeight = 26f * Scale;
    private const float LinkCore = 4f * Scale;
    private const float LinkOutline = 8f * Scale;
    // the shortest vine between the card and the first node (16 art px)
    private const float MinStem = 32f * Scale;
    // the wood card (Tommy, 2026-11-27, Downloads/gd_wood_skill_panel), in art px: its frame reaches 16 in from every
    // side before the planks, its corner flowers and leaves 43, and the contents keep 4 clear of the frame
    public const float WoodFramePx = 16f;
    public const float WoodCornerPx = 43f;
    public const float WoodGapPx = 4f;
    // its smallest size, its 9 slice borders (47 + 47 by 71 + 48): smaller, the borders would squash
    public const float WoodMinWidthPx = 94f;
    public const float WoodMinHeightPx = 119f;
    // the name plate, 29 art px tall, sits on the card's top border with its middle on the frame's: 5 px above the
    // card's top, 24 below it. its end ornaments reach 26 px in, so the name keeps that clear, and it's never under
    // 76 wide (its borders). the name's capitals start 12 px under its top, in the middle of the plate's fill
    private const float NamePlateHeightPx = 29f;
    private const float NamePlateAbovePx = 5f;
    private const float NamePlateSidePx = 26f;
    private const float NamePlateMinPx = 76f;
    private const float NameCapFromPlateTopPx = 12f;
    // the points box keeps this far from the portrait frame (canvas units)
    private const float ChipGap = 8f * Scale;
    // the points: a small square in Tommy's vine frame, the mulch slots' (PlantInfoPanelStyle.mulchSlotFrame), as big as
    // the bag's mulch slots, the number in its opening and the word Points under it (Tommy, 2026-11-27)
    private const float ChipSize = 64f * Scale;
    // under the portrait: the level line on the in game upgrade buttons' plank (PlantInfoPanelStyle.upgradeButton, its
    // trim over it, in the buttons' wood colour and words; Tommy, 2026-11-27) as wide as the exp bar, then the exp bar
    // (the level first, the exp under it). its capitals sit in the middle of the plank's wood, 6 px under its top
    private const float LevelBoxHeightFallback = 28f * Scale;
    private const float LevelCapFromTopPx = 6f;
    private const float UnderPortraitGap = 16f * Scale;
    private const float LevelToExpGap = 12f * Scale;
    // the vine out of the card starts this far inside it, under the wood, so it leaves the frame's visible edge
    private const float StemInside = 60f * Scale;
    // the rows sit this far apart (SkillTreeUI sets the layout's spacing); each row is as tall as its card
    public const float RowGap = 40f * Scale;

    private static string DisplayName(PlantData d) => string.IsNullOrEmpty(d.displayName) ? d.plantName : d.displayName;
    private static float PlateWidth(float nameWidth) => Mathf.Max(NamePlateMinPx, Mathf.Ceil(nameWidth / Px) + 2f * NamePlateSidePx) * Px;

    private struct Link
    {
        public Image core;
        public System.Func<bool> lit;
    }

    private readonly List<Link> links = new List<Link>();
    private Image expFill;
    private float expFillWidth;

    private void Skin()
    {
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        PlantInfoPanelStyle look = PlantInfoPanelStyle.Instance;
        SkillTreeStyle s = SkillTreeStyle.Instance;
        ElementalType element = plantData.elementalType;
        Color panel = PlantData.ElementPanelColor(element);
        Color shadow = PlantData.ElementTextShadowColor(element);
        RectTransform root = (RectTransform)transform;

        foreach (TMP_Text t in new[] { nameText, expText, levelText })
            if (t != null) SetText(t, TextSize, kit.text);
        if (pointsText != null) SetText(pointsText, PointsTextSize, s.points);

        // the portrait, centred where the plant's old square was (its place on the row times Scale, with the rest): Tommy's
        // portrait frame (PortraitFrameLook, Tommy 2026-11-27: the same as the info panel's), 80 art px at PortraitPx, or the
        // plant bar's bevel frame at the square's own size times Scale when that frame isn't there
        bool frameLook = PortraitFrameLook.Available;
        float framePx = PortraitPx / PortraitFrameLook.Px;
        float frameSize = PortraitFrameLook.Size * framePx;
        Rect portrait = new Rect(-50f * Scale, -50f * Scale, 100f * Scale, 100f * Scale);
        if (plantSprite != null)
        {
            RectTransform p = plantSprite.rectTransform;
            Vector2 centre = root.InverseTransformPoint(p.TransformPoint(p.rect.center));
            centre.x *= Scale;
            Vector2 size = frameLook ? Vector2.one * frameSize : p.rect.size * Scale;
            portrait = new Rect(centre - size * 0.5f, size);
            plantSprite.enabled = false;
        }
        else if (frameLook)
            portrait = new Rect(-frameSize * 0.5f, -frameSize * 0.5f, frameSize, frameSize);

        // the name plate: as wide as this plant's name with its ornaments clear. every card is as wide as the widest
        // plate of all the plants with a tree needs (Tommy, 2026-11-27: the cards all the same width, only the plate
        // changes)
        float nameWidth = nameText != null ? nameText.GetPreferredValues(nameText.text).x : 0f;
        float plateWidth = PlateWidth(nameWidth);
        float widestPlate = plateWidth;
        if (nameText != null && SkillTreeUI.instance != null)
            foreach (PlantData other in SkillTreeUI.instance.TreePlants)
                widestPlate = Mathf.Max(widestPlate, PlateWidth(nameText.GetPreferredValues(DisplayName(other)).x));

        // under the portrait: the level line in its box, then the exp bar
        bool levelPlank = look.upgradeButton != null;
        float levelBoxHeight = levelPlank ? look.upgradeButtonSize.y * Px : LevelBoxHeightFallback;
        Rect levelBox = new Rect(portrait.center.x - ExpBarWidth * 0.5f, portrait.yMin - UnderPortraitGap - levelBoxHeight, ExpBarWidth, levelBoxHeight);
        Rect expBar = new Rect(portrait.center.x - ExpBarWidth * 0.5f, levelBox.yMin - LevelToExpGap - ExpBarHeight, ExpBarWidth, ExpBarHeight);

        // the card's middle sits on the nodes' middle line (Tommy, 2026-11-24): it runs from the name plate's lower
        // edge, just over the portrait, to the frame just under the exp bar
        float top = portrait.yMax + (NamePlateHeightPx - NamePlateAbovePx + WoodGapPx) * Px;
        float bottom = expBar.yMin - (WoodFramePx + WoodGapPx) * Px;
        RectTransform nodesRect = (RectTransform)nodesContainer;
        float nodesY = root.InverseTransformPoint(nodesRect.TransformPoint(nodesRect.rect.center)).y;
        float shift = Mathf.Round((nodesY - (top + bottom) * 0.5f) / Px) * Px;
        portrait.y += shift;
        levelBox.y += shift;
        expBar.y += shift;
        top = Mathf.Round((top + shift) / Px) * Px;
        bottom = Mathf.Round((bottom + shift) / Px) * Px;

        // the points left of the frame, on its middle line
        bool hasChip = pointsText != null;
        Rect chip = new Rect(portrait.xMin - ChipGap - ChipSize, portrait.center.y - ChipSize * 0.5f, ChipSize, ChipSize);

        // as wide on both sides of the portrait (Tommy): the points on its left and the exp bar under it inside the
        // wood's frame, and the widest name plate between the top corners' flowers
        float half = Mathf.Max(portrait.width * 0.5f, ExpBarWidth * 0.5f);
        if (hasChip) half = Mathf.Max(half, portrait.center.x - chip.xMin);
        half += (WoodFramePx + WoodGapPx) * Px;
        half = Mathf.Max(half, widestPlate * 0.5f + WoodCornerPx * Px, WoodMinWidthPx * Px * 0.5f);
        half = Mathf.Ceil(half / Px) * Px;
        float left = portrait.center.x - half;
        float right = portrait.center.x + half;
        float plateTop = top + NamePlateAbovePx * Px;

        // the row as tall as its card and plate, so the rows don't overlap (Tommy, 2026-11-27); the layout puts
        // RowGap between them
        float reach = Mathf.Max(Mathf.Abs(plateTop), Mathf.Abs(bottom));
        root.sizeDelta = new Vector2(root.sizeDelta.x, Mathf.Ceil(2f * reach / Px) * Px);

        // the chain moves right when its first node would sit closer than a short vine to the card
        float firstNodeLeft = FirstNodeLeft(root);
        if (!float.IsNaN(firstNodeLeft) && firstNodeLeft < right + MinStem)
            nodesRect.anchoredPosition += new Vector2(Mathf.Ceil((right + MinStem - firstNodeLeft) / Px) * Px, 0f);
        // the card: the wood panel, its greyscale wood in the element's panel colour, Tiled so the planks repeat at
        // their own pixel size, its gold corners and leaves over it as drawn (the kit's panel if the wood is missing)
        bool wood = s.woodPanel != null;
        RectTransform card = NewImage("Card", root, wood ? s.woodPanel : kit.panelBase, panel, !wood);
        Place(card, new Rect(left, bottom, right - left, top - bottom));
        card.SetSiblingIndex(0);
        if (wood)
        {
            Image cardImage = card.GetComponent<Image>();
            cardImage.type = Image.Type.Tiled;
            cardImage.fillCenter = true;
            if (s.woodPanelTrim != null)
            {
                RectTransform cardTrim = NewImage("Trim", card, s.woodPanelTrim, Color.white, false);
                cardTrim.GetComponent<Image>().type = Image.Type.Tiled;
                Stretch(cardTrim);
            }
        }
        else Stretch(NewImage("Shine", card, kit.panelShine, Color.white, true));
        int next = 1;

        // the name plate on the card's top border, centred: its fill in a darker shade of the card's colour
        // (SkillTreeStyle.namePlateShade), its gold rim and vines over it, the name in the middle of the fill
        if (s.namePlate != null)
        {
            Color plateColor = panel * s.namePlateShade;
            plateColor.a = 1f;
            RectTransform plate = NewImage("NamePlate", root, s.namePlate, plateColor, true);
            Place(plate, new Rect(portrait.center.x - plateWidth * 0.5f, plateTop - NamePlateHeightPx * Px, plateWidth, NamePlateHeightPx * Px));
            plate.SetSiblingIndex(next++);
            if (s.namePlateTrim != null) Stretch(NewImage("Trim", plate, s.namePlateTrim, Color.white, true));
        }
        if (nameText != null)
        {
            nameText.alignment = TextAlignmentOptions.Top;
            PlaceText(nameText.rectTransform, portrait.center.x, plateTop - NameCapFromPlateTopPx * Px, TextSize, Mathf.Max(plateWidth, nameWidth + 8f * Scale));
        }

        // the portrait: the backdrop in the element's backdrop colour, the plant's still icon in the opening (an idle
        // animation here was tried and dropped, Tommy 2026-11-24), and the frame over them in the element's colour
        Rect frameOpening = new Rect(PortraitFrameLook.Opening.position * framePx, PortraitFrameLook.Opening.size * framePx);
        Rect opening = frameLook
            ? new Rect(portrait.xMin + frameOpening.x, portrait.yMax - frameOpening.y - frameOpening.height, frameOpening.width, frameOpening.height)
            : new Rect(portrait.center - portrait.size * (32f / 72f), portrait.size * (64f / 72f));
        RectTransform backdrop = NewImage("PortraitBackdrop", root, look.slotBackdrop, PlantData.ElementBackdropColor(element), false);
        if (frameLook) PortraitFrameLook.MakeBackdrop(backdrop.GetComponent<Image>());
        Place(backdrop, opening);
        backdrop.SetSiblingIndex(next++);
        GameObject windowObject = new GameObject("PortraitWindow", typeof(RectTransform), typeof(RectMask2D));
        windowObject.layer = root.gameObject.layer;
        RectTransform window = (RectTransform)windowObject.transform;
        window.SetParent(root, false);
        Place(window, opening);
        window.SetSiblingIndex(next++);
        RectTransform plantImage = NewImage("PortraitPlant", window, plantData.icon, Color.white, false);
        Image plantPicture = plantImage.GetComponent<Image>();
        plantPicture.preserveAspect = true;
        // its idle animation in the window (Tommy, 2026-11-28), when it has one
        PlantPortraitAnimator.ShowIdle(plantPicture, plantData);
        if (frameLook && plantData.icon != null)
        {
            // as big as fits the opening, bottom centred, like the info panel's portrait (PlantUpgradeUI.SetPortrait)
            Vector2 iconSize = plantData.icon.rect.size;
            float scale = Mathf.Min(opening.width / Mathf.Max(1f, iconSize.x), opening.height / Mathf.Max(1f, iconSize.y));
            Vector2 shown = new Vector2(Mathf.Round(iconSize.x * scale), Mathf.Round(iconSize.y * scale));
            Place(plantImage, new Rect(-shown.x * 0.5f, -opening.height * 0.5f, shown.x, shown.y));
        }
        else Place(plantImage, new Rect(-portrait.size * 0.45f, portrait.size * 0.9f));
        // facing right, towards its tree (Tommy, 2026-11-29): the art faces left, so it's mirrored round its centre, the
        // idle frames with it (they're the picture's child)
        plantImage.localScale = new Vector3(-1f, 1f, 1f);
        RectTransform frame = NewImage("PortraitFrame", root, look.slotFrame, PlantData.ElementColor(element), false);
        if (frameLook) PortraitFrameLook.MakeFrame(frame.GetComponent<Image>());
        Place(frame, portrait);
        // no element icon on the portrait (Tommy, 2026-11-30: removed from plants' portraits)
        frame.SetSiblingIndex(next++);

        // the points in the mulch slots' vine frame (as drawn, the sunken box without it), the number in its opening
        // and the word Points under it (over it, it would reach the top corner's leaves)
        if (hasChip)
        {
            Sprite vine = look.mulchSlotFrame;
            RectTransform box = NewImage("PointsFrame", root, vine != null ? vine : kit.stripSunken, vine != null ? Color.white : panel, vine == null);
            Place(box, chip);
            box.SetSiblingIndex(next++);
            TextMeshProUGUI word = NewText("PointsLabel", root, "Points", TextSize, s.mutedText);
            PlaceText(word.rectTransform, chip.center.x, chip.yMin - 6f * Scale, TextSize, chip.width + 48f * Scale);
            word.gameObject.AddComponent<PixelTextEffect>().Color = shadow;
            pointsText.alignment = TextAlignmentOptions.Top;
            PlaceText(pointsText.rectTransform, chip.center.x, chip.center.y + 7f * Px, PointsTextSize, chip.width);
        }

        // the level line on the upgrade buttons' plank in their wood colour, its trim over it, its words in the buttons'
        // colours (a sunken box in the card's colour without that art)
        if (levelText != null)
        {
            RectTransform box = NewImage("LevelBox", root, levelPlank ? look.upgradeButton : kit.stripSunken, levelPlank ? look.upgradeNormal.face : panel, true);
            if (levelPlank) box.GetComponent<Image>().type = Image.Type.Tiled;
            Place(box, levelBox);
            box.SetSiblingIndex(levelText.transform.GetSiblingIndex());
            if (levelPlank && look.upgradeButtonTrim != null)
            {
                RectTransform trim = NewImage("Trim", box, look.upgradeButtonTrim, Color.white, true);
                trim.GetComponent<Image>().type = Image.Type.Tiled;
                Stretch(trim);
            }
            levelText.alignment = TextAlignmentOptions.Top;
            float capTop = levelPlank ? levelBox.yMax - LevelCapFromTopPx * Px : levelBox.center.y + 7f * Scale;
            PlaceText(levelText.rectTransform, levelBox.center.x, capTop, TextSize, levelBox.width);
            if (levelPlank) levelText.color = look.upgradeNormal.text;
        }

        // the exp on the kit's bar, the number inside it in white with a dark shadow
        if (expText != null)
        {
            RectTransform bar = NewImage("ExpBar", root, kit.barFrame, Color.white, true);
            Place(bar, expBar);
            bar.SetSiblingIndex(expText.transform.GetSiblingIndex());
            RectTransform fill = NewImage("Fill", bar, kit.barFill, s.expFill, false);
            fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0f, 0.5f);
            expFillWidth = ExpBarWidth - 2f * Px;
            fill.anchoredPosition = new Vector2(Px, 0f);
            fill.sizeDelta = new Vector2(expFillWidth, ExpBarHeight - 2f * Px);
            Stretch(NewImage("Shine", fill, kit.barFillShine, Color.white, false));
            expFill = fill.GetComponent<Image>();
            expText.color = Color.white;
            expText.alignment = TextAlignmentOptions.Top;
            PlaceText(expText.rectTransform, expBar.center.x, expBar.yMax - (ExpBarHeight - 7f * Px) * 0.5f, TextSize, ExpBarWidth);
            expText.gameObject.AddComponent<PixelTextEffect>().Color = new Color32(0x14, 0x14, 0x14, 0xFF);
        }
        if (nameText != null) nameText.gameObject.AddComponent<PixelTextEffect>().Color = shadow;
        if (levelText != null) levelText.gameObject.AddComponent<PixelTextEffect>().Color = levelPlank ? look.upgradeNormal.shadow : shadow;
        if (pointsText != null) pointsText.gameObject.AddComponent<PixelTextEffect>().Color = shadow;

        // a plant new to this screen: the insects' NEW badge in the portrait's top left corner, over the frame, until
        // the screen is left (Tommy, 2026-11-27). made before CentreGroup, which moves it with the card
        if (SaveManager.instance != null && !SaveManager.instance.HasSeenPlantGrowth(plantData.plantName))
        {
            RectTransform badge = InsectShowcase.AddBadge(root, "NEW", TextSize);
            badge.anchorMin = badge.anchorMax = new Vector2(0.5f, 0.5f);
            badge.pivot = new Vector2(0f, 1f);
            badge.anchoredPosition = new Vector2(portrait.xMin + 3f * PortraitPx, portrait.yMax - 3f * PortraitPx);
        }

        // points this plant earned since Plant Growth last showed it (Tommy, 2026-11-29): a +N tag like NEW, sitting on its
        // points chip (on the portrait's top right without the chip), until the screen is left
        int gained = SaveManager.instance != null ? SaveManager.instance.saveData.GetNewPlantSkillPoints(plantData.plantName) : 0;
        if (gained > 0)
        {
            RectTransform tag = InsectShowcase.AddBadge(root, "+" + gained, TextSize);
            tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 0.5f);
            if (hasChip)
            {
                tag.pivot = new Vector2(0.5f, 0f);
                tag.anchoredPosition = new Vector2(chip.center.x, chip.yMax + 2f * Px);
            }
            else
            {
                tag.pivot = new Vector2(1f, 1f);
                tag.anchoredPosition = new Vector2(portrait.xMax - 3f * PortraitPx, portrait.yMax - 3f * PortraitPx);
            }
        }

        BuildLinks(root, right);
        CentreGroup(root, left);
    }

    // the row's group, from the card's left edge to the last nodes' right edge, centred on the row's middle: the rows
    // sit in the middle of the screen (SkillTreeUI), so the group has the same room on both sides (Tommy, 2026-11-27)
    private void CentreGroup(RectTransform root, float cardLeft)
    {
        float groupRight = cardLeft;
        foreach (List<SkillNodeButton> column in columns)
            foreach (SkillNodeButton b in column)
                groupRight = Mathf.Max(groupRight, root.InverseTransformPoint(b.Wrapper.position).x + SkillNodeButton.HalfWidth);
        float dx = Mathf.Round(-(cardLeft + groupRight) * 0.5f / Px) * Px;
        if (Mathf.Abs(dx) < Px) return;
        foreach (Transform child in root)
            if (child is RectTransform r) r.anchoredPosition += new Vector2(dx, 0f);
    }

    // the vine links: from the card to the first node, then node to node; a fork's two nodes branch
    // off and join again halfway between the columns. every piece has a 1 px dark outline, all drawn
    // first, so the pieces join cleanly
    private void BuildLinks(RectTransform root, float cardRight)
    {
        links.Clear();
        if (columns.Count == 0) return;
        RectTransform container = (RectTransform)nodesContainer;

        RectTransform outlines = NewLayer("LinkOutlines", container);
        RectTransform cores = NewLayer("LinkCores", container);
        outlines.SetAsFirstSibling();
        cores.SetSiblingIndex(1);
        float edge = SkillNodeButton.HalfWidth;

        // the stem out of the card: from well inside it, under its wood (its own layers, drawn before the card), so it
        // leaves the frame's visible edge with no gap (Tommy, 2026-11-27: it looked cut off at the card's rect)
        RectTransform stemOutlines = NewLayer("StemOutline", root);
        RectTransform stemCores = NewLayer("StemCore", root);
        stemOutlines.SetAsFirstSibling();
        stemCores.SetSiblingIndex(1);
        foreach (SkillNodeButton b in columns[0])
        {
            Vector2 at = Centre(container, b);
            Vector2 nodeLeft = root.InverseTransformPoint(container.TransformPoint(new Vector3(at.x - edge, at.y, 0f)));
            SkillNodeButton target = b;
            AddPiece(stemOutlines, stemCores, new Vector2(cardRight - StemInside, nodeLeft.y), nodeLeft, () => !target.Locked);
        }

        for (int i = 0; i + 1 < columns.Count; i++)
        {
            List<SkillNodeButton> from = columns[i];
            List<SkillNodeButton> to = columns[i + 1];
            if (from.Count == 0 || to.Count == 0) continue;
            if (from.Count == 1 && to.Count == 1)
            {
                Vector2 a = Centre(container, from[0]);
                Vector2 b = Centre(container, to[0]);
                SkillNodeButton target = to[0];
                AddPiece(outlines, cores, new Vector2(a.x + edge, a.y), new Vector2(b.x - edge, b.y), () => !target.Locked);
                continue;
            }

            // branch or join halfway across the gap, on the row's middle line
            float midX = Mathf.Round((Centre(container, from[0]).x + edge + Centre(container, to[0]).x - edge) * 0.5f / Px) * Px;
            List<SkillNodeButton> targets = to;
            System.Func<bool> anyOpen = () =>
            {
                foreach (SkillNodeButton t in targets) if (!t.Locked) return true;
                return false;
            };
            foreach (SkillNodeButton a in from)
            {
                Vector2 p = Centre(container, a);
                SkillNodeButton source = a;
                System.Func<bool> lit = from.Count == 1 ? anyOpen : () => source.Taken && anyOpen();
                AddPiece(outlines, cores, new Vector2(p.x + edge, p.y), new Vector2(midX, p.y), lit);
                if (Mathf.Abs(p.y) > 0.5f) AddPiece(outlines, cores, new Vector2(midX, p.y), new Vector2(midX, 0f), lit);
            }
            foreach (SkillNodeButton b in to)
            {
                Vector2 p = Centre(container, b);
                SkillNodeButton target = b;
                System.Func<bool> lit = () => !target.Locked;
                if (Mathf.Abs(p.y) > 0.5f) AddPiece(outlines, cores, new Vector2(midX, 0f), new Vector2(midX, p.y), lit);
                AddPiece(outlines, cores, new Vector2(midX, p.y), new Vector2(p.x - edge, p.y), lit);
            }
        }
    }

    // one straight piece of link (level or upright) from a to b, with its outline
    private void AddPiece(RectTransform outlines, RectTransform cores, Vector2 a, Vector2 b, System.Func<bool> lit)
    {
        SkillTreeStyle s = SkillTreeStyle.Instance;
        Segment(outlines, a, b, LinkOutline, s.outline);
        Image core = Segment(cores, a, b, LinkCore, s.linkDark).GetComponent<Image>();
        links.Add(new Link { core = core, lit = lit });
    }

    // both ends grown by half the thickness, so two pieces meeting at a corner close it
    private static RectTransform Segment(RectTransform parent, Vector2 a, Vector2 b, float thickness, Color color)
    {
        RectTransform r = NewImage("Link", parent, SkillTreeStyle.Instance.white, color, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        bool level = Mathf.Abs(a.y - b.y) < Mathf.Abs(a.x - b.x);
        float length = level ? Mathf.Abs(b.x - a.x) : Mathf.Abs(b.y - a.y);
        r.anchoredPosition = (a + b) * 0.5f;
        r.sizeDelta = level ? new Vector2(length + thickness, thickness) : new Vector2(thickness, length + thickness);
        return r;
    }

    private static Vector2 Centre(RectTransform container, SkillNodeButton button) =>
        container.InverseTransformPoint(button.Wrapper.position);

    // the left edge of the first node's frame, in the row's own space (NaN without nodes)
    private float FirstNodeLeft(RectTransform root)
    {
        if (columns.Count == 0 || columns[0].Count == 0) return float.NaN;
        Vector3 centre = root.InverseTransformPoint(columns[0][0].Wrapper.position);
        return centre.x - SkillNodeButton.HalfWidth;
    }

    // where a top aligned text's capitals start, in the row's space: 3 font px under its rect's top,
    // and they are 7 font px tall (1 font px = 2 canvas units at the native size 20)
    private static float CapTop(TMP_Text t)
    {
        RectTransform r = t.rectTransform;
        float rectTop = r.anchoredPosition.y + r.sizeDelta.y * (1f - r.pivot.y);
        return rectTop - 3f * FontPx * t.fontSize / 20f;
    }

    private static void SetText(TMP_Text t, float size, Color color)
    {
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        if (kit.font != null) t.font = kit.font;
        t.fontSize = size;
        t.color = color;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
    }

    // a top aligned text whose capitals start at capTop, centred on x
    private static void PlaceText(RectTransform r, float x, float capTop, float size, float width)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 1f);
        r.sizeDelta = new Vector2(width, size * 1.4f);
        r.anchoredPosition = new Vector2(x, capTop + 3f * FontPx * size / 20f);
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, string value, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        SetText(text, size, color);
        text.alignment = TextAlignmentOptions.Top;
        text.margin = Vector4.zero;
        text.text = value;
        return text;
    }

    private static RectTransform NewImage(string name, Transform parent, Sprite sprite, Color color, bool sliced)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = sliced && sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        // a sliced or tiled piece's borders and tiles at the panel's scale (its sprites are drawn 2 canvas units an art px)
        image.pixelsPerUnitMultiplier = 1f / Scale;
        image.color = color;
        image.raycastTarget = false;
        return r;
    }

    // a layer the row's layout leaves alone, its origin on the container's centre
    private static RectTransform NewLayer(string name, RectTransform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
        go.layer = parent.gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = Vector2.zero;
        return r;
    }

    // a rect in the row's space (origin on the row's centre)
    private static void Place(RectTransform r, Rect rect)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = rect.center;
        r.sizeDelta = rect.size;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
