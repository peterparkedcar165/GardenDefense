using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

// the pickaxe in a level (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt; the look from Tommy's Nursery canvas): the 4th box
// of the right panel's tool row, a copy of the shovel's box, while the nursery has sold one (Pickaxes). green pips at the
// top for its uses left this level (empty ones grey), its Sun a use at the bottom with the sun glyph (gold, red while the
// Sun is short). picked it wears a gold outline; used up it's grey until the next level. a click picks it, the next
// click on a rock or boulder (GridTilemaps.IsRock) spends the Sun and a use and breaks it with a puff of dust
// (GridTilemaps.BreakRock, DustPuff). usable any time, waves too. the uses refill every level: each level's canvas makes
// its own. built so it can move into a tool slot later (Tommy plans up to 4)
public class PickaxeTool : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public static PickaxeTool instance;

    private static readonly Color PipOn = EncyclopediaUI.Hex("#9BE58A"), PipOff = EncyclopediaUI.Hex("#2E2E2E");
    private static readonly Color PipEdge = EncyclopediaUI.Hex("#141414"), Outline = EncyclopediaUI.Hex("#FFD84A");
    private static readonly Color UsedUp = new Color(0.45f, 0.45f, 0.45f, 1f);
    private const float PipSize = 10f, PipGap = 4f, CostSize = 18f;
    // the icons' side room when four boxes share the row (each about 52 wide), so they stay about 40 across
    private const float TightIconInset = -12f;

    private PickaxeTier tier;
    private int usesLeft;
    private Button button;
    private Image icon, sunGlyph;
    private TextMeshProUGUI cost;
    private readonly List<Image> pips = new List<Image>();
    private GameObject outline;
    private bool hovering;
    private int shownUses = -1, shownLook = -1, shownBoxes = -1;
    private readonly Dictionary<RectTransform, float> iconInsets = new Dictionary<RectTransform, float>();

    public int UsesLeft => usesLeft;

    // the row's 4th box, made from the shovel's when a level's canvas starts (PotButtonVisibility). nothing without a
    // pickaxe bought
    public static void AddTo(Transform shovelBox)
    {
        PickaxeTier owned = Pickaxes.Instance.Owned;
        if (shovelBox == null || owned == null) return;
        GameObject go = Instantiate(shovelBox.gameObject, shovelBox.parent);
        go.name = "PickaxeButton";
        go.transform.SetAsLastSibling();
        go.SetActive(true);
        ToolButtonTooltip shovelTip = go.GetComponent<ToolButtonTooltip>();
        if (shovelTip != null) Destroy(shovelTip);
        PickaxeTool tool = go.AddComponent<PickaxeTool>();
        tool.Build(owned);
    }

    private void Build(PickaxeTier owned)
    {
        instance = this;
        tier = owned;
        usesLeft = tier.usesPerLevel;

        // the copied box's click picks the pickaxe instead of the shovel
        button = GetComponent<Button>();
        if (button != null)
        {
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(Pick);
        }
        // its picture: the copied shovel's, showing the tier owned
        foreach (Transform child in transform)
            if (child.TryGetComponent(out Image image))
            {
                child.name = "PickaxeImage";
                icon = image;
                icon.sprite = tier.sprite;
                icon.preserveAspect = true;
                break;
            }

        // the uses: pips along the top, 2 units in
        RectTransform pipRow = NewChild("Uses", transform);
        pipRow.anchorMin = pipRow.anchorMax = pipRow.pivot = new Vector2(0.5f, 1f);
        float rowWidth = tier.usesPerLevel * PipSize + Mathf.Max(0, tier.usesPerLevel - 1) * PipGap;
        pipRow.sizeDelta = new Vector2(rowWidth, PipSize);
        pipRow.anchoredPosition = new Vector2(0f, -4f);
        for (int i = 0; i < tier.usesPerLevel; i++)
        {
            RectTransform pip = NewChild("Pip", pipRow);
            pip.anchorMin = pip.anchorMax = pip.pivot = new Vector2(0f, 0.5f);
            pip.sizeDelta = new Vector2(PipSize, PipSize);
            pip.anchoredPosition = new Vector2(i * (PipSize + PipGap), 0f);
            Image edge = pip.gameObject.AddComponent<Image>();
            edge.color = PipEdge;
            edge.raycastTarget = false;
            RectTransform fillRect = NewChild("Fill", pip);
            EncyclopediaUI.Stretch(fillRect, 2f, 2f, 2f, 2f);
            Image fill = fillRect.gameObject.AddComponent<Image>();
            fill.raycastTarget = false;
            pips.Add(fill);
        }

        // the Sun a use: the glyph and the number along the bottom, like the pots' cost
        RectTransform costRow = NewChild("SunCost", transform);
        costRow.anchorMin = costRow.anchorMax = costRow.pivot = new Vector2(0.5f, 0f);
        costRow.anchoredPosition = new Vector2(0f, 4f);
        costRow.sizeDelta = new Vector2(80f, 22f);
        HorizontalLayoutGroup h = costRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 4f;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        PlantInfoPanelStyle ps = PlantInfoPanelStyle.Instance;
        sunGlyph = EncyclopediaUI.Icon(costRow, "Sun", ps.sunGlyph, 14f, 14f, ps.normal.sun);
        RectTransform textRect = NewChild("Cost", costRow);
        cost = textRect.gameObject.AddComponent<TextMeshProUGUI>();
        TMP_Text potCost = transform.parent != null ? transform.parent.GetComponentInChildren<TMP_Text>(true) : null;
        if (potCost != null && potCost.font != null) cost.font = potCost.font;
        else if (InsectShowcaseStyle.Instance.font != null) cost.font = InsectShowcaseStyle.Instance.font;
        cost.fontSize = CostSize;
        cost.alignment = TextAlignmentOptions.Center;
        cost.textWrappingMode = TextWrappingModes.NoWrap;
        cost.raycastTarget = false;
        cost.text = tier.sunPerUse.ToString();

        // picked: a gold outline 2 units wide, just outside the box
        outline = NewChild("Picked", transform).gameObject;
        RectTransform o = (RectTransform)outline.transform;
        EncyclopediaUI.Stretch(o, -3f, -3f, -3f, -3f);
        Edge(o, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero);
        Edge(o, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 2f));
        Edge(o, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(2f, 0f));
        Edge(o, new Vector2(1f, 0f), Vector2.one, new Vector2(-2f, 0f), Vector2.zero);
        outline.SetActive(false);
        Refresh(true);
    }

    private static RectTransform NewChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        return r;
    }

    private static void Edge(RectTransform parent, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        RectTransform r = NewChild("Edge", parent);
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = offsetMin;
        r.offsetMax = offsetMax;
        Image image = r.gameObject.AddComponent<Image>();
        image.color = Outline;
        image.raycastTarget = false;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private static bool Picked => PlantSelector.instance != null && PlantSelector.instance.pickaxeMode;

    private void Pick()
    {
        if (PlantSelector.instance == null || usesLeft <= 0) return;
        PlantSelector.instance.SetPickaxeMode(!Picked);
    }

    private void Update()
    {
        FitRow();
        if (Picked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && CanUseNow()) TryAt(Mouse.current.position.ReadValue());
        Refresh(false);
    }

    // not over the interface, not while the loadout or a menu is up, not once the level is over
    private static bool CanUseNow()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
        if (GameManager.instance == null || GameManager.instance.IsLevelOver) return false;
        if (LoadoutSelectionUI.instance != null && LoadoutSelectionUI.instance.IsOpen) return false;
        if (FertilizerSelectionUI.instance != null && FertilizerSelectionUI.instance.IsOpen) return false;
        return true;
    }

    private void TryAt(Vector2 screen)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Tile tile = Tile.At(cam.ScreenToWorldPoint(screen));
        if (!GridTilemaps.IsRock(tile) || usesLeft <= 0) return;
        if (!GameManager.instance.SpendSun(tier.sunPerUse)) return;
        if (!GridTilemaps.BreakRock(tile)) return;
        usesLeft--;
        DustPuff.At(tile.transform.position);
        PlantSelector.instance.SetPickaxeMode(false);
        if (hovering) ShowTip();
    }

    // the uses, the cost's colour, the outline, grey once used up; only drawn again when one of them changes
    private void Refresh(bool force)
    {
        bool afford = GameManager.instance == null || GameManager.instance.SunCount >= tier.sunPerUse;
        int look = (usesLeft > 0 ? 1 : 0) | (afford ? 2 : 0) | (Picked ? 4 : 0);
        if (!force && look == shownLook && usesLeft == shownUses) return;
        shownLook = look;
        shownUses = usesLeft;
        bool spent = usesLeft <= 0;
        for (int i = 0; i < pips.Count; i++) pips[i].color = i < usesLeft ? PipOn : PipOff;
        if (icon != null) icon.color = spent ? UsedUp : Color.white;
        if (sunGlyph != null) sunGlyph.color = spent ? UsedUp : PlantInfoPanelStyle.Instance.normal.sun;
        cost.color = spent ? UsedUp : afford ? EndScreenKit.Gold : Color.red;
        outline.SetActive(Picked && !spent);
        if (button != null) button.interactable = !spent;
    }

    // four boxes share the row's width (about 52 each), so their pictures get less side room and stay about 40 across;
    // with fewer the copied boxes keep the prefab's room
    private void FitRow()
    {
        Transform row = transform.parent;
        if (row == null) return;
        int shown = 0;
        foreach (Transform box in row) if (box.gameObject.activeSelf) shown++;
        if (shown == shownBoxes) return;
        shownBoxes = shown;
        foreach (Transform box in row)
        {
            RectTransform picture = null;
            foreach (Transform child in box)
                if (child.GetComponent<Image>() != null && child.name.EndsWith("Image")) { picture = (RectTransform)child; break; }
            if (picture == null) continue;
            if (!iconInsets.ContainsKey(picture)) iconInsets[picture] = picture.sizeDelta.x;
            float inset = shown >= 4 ? Mathf.Max(iconInsets[picture], TightIconInset) : iconInsets[picture];
            picture.sizeDelta = new Vector2(inset, picture.sizeDelta.y);
        }
    }

    private string TipText()
    {
        string uses = tier.usesPerLevel == 1 ? "use" : "uses";
        return $"<b>{tier.name}</b>\n\nBreaks one rock or boulder.\n{tier.sunPerUse} Sun a use. {usesLeft} of {tier.usesPerLevel} {uses} left.\n\n" +
               "<size=80%>Uses refill every level. Works during waves too. The cleared spot becomes ground you can plant on.</size>";
    }

    private void ShowTip() => PlantUpgradeUI.instance?.ShowTooltip(TipText());

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovering = true;
        ShowTip();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovering = false;
        PlantUpgradeUI.instance?.HideTooltip();
    }
}
