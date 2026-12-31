using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// one square of the mulch bar: an inventory slot, or one of the selected plant's mulch slots.
// inventory slots drag (onto another slot to merge or swap, onto a plant or its slots to equip)
// and open a Sell popup on right click; plant slots only show what's equipped and take drops, since equipped
// mulches can't come off. hovering either shows the mulch's tooltip. built by MulchInventoryUI
public class MulchSlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    public MulchInventoryUI ui;
    public bool isPlantSlot;
    public int index;
    public Image frame;
    public Image icon;
    [Tooltip("the frame is the info panel's slot sprite: drawn as is while empty, tinted toward the rarity when filled")]
    public bool spriteFrame;
    [Tooltip("Tommy's vine frame (2026-11-26): always its own colours, never tinted by the rarity")]
    public bool keepFrameColour;

    private bool hovered;
    // what the slot last showed, and whose slot it was (the plant, for a plant slot), so a mulch
    // that newly lands here pops in, but switching to another plant's slots doesn't
    private MulchItem shownItem;
    private Object shownOwner;
    private Coroutine popRoutine;

    // the pop when a mulch appears in a slot (Tommy, 2026-11-20): from nothing up past full size,
    // then settling back to it. real time, so it also plays while paused
    private const float PopSeconds = 0.32f;
    private const float PopPeak = 1.35f;
    // the share of the time spent growing to the peak; the rest settles back
    private const float PopRise = 0.55f;

    // an inventory slot a drop is still flying into reads as empty until it lands
    public MulchItem Item =>
        isPlantSlot ? ui.PlantSlotItem(index)
        : ui.IsIncoming(index) ? null
        : MulchManager.instance != null ? MulchManager.instance.GetSlot(index) : null;

    // draws the slot: a rarity coloured frame and the mulch's paper bag icon (MulchIcon), or a dim
    // empty square. a mulch new to this slot (picked up, moved, merged, equipped) pops in
    public void Refresh()
    {
        MulchItem item = Item;
        Object owner = isPlantSlot ? ui.ShownPlant : null;
        bool appeared = item != null && item != shownItem && owner == shownOwner;
        shownItem = item;
        shownOwner = owner;
        bool has = item != null && item.data != null;
        if (has) MulchIcon.Show(icon, item);
        else MulchIcon.Hide(icon);
        if (keepFrameColour)
            frame.color = Color.white;
        else if (has)
        {
            frame.color = spriteFrame
                ? Color.Lerp(Color.white, MulchTierColors.Get(item.rarity), 0.5f)
                : Color.Lerp(MulchTierColors.Get(item.rarity), Color.black, 0.25f);
        }
        else
        {
            frame.color = spriteFrame ? Color.white : new Color(0.32f, 0.3f, 0.26f, 0.9f);
        }
        if (hovered) ShowTooltip();
        if (appeared && has) Pop();
    }

    // the plant can't take the mulch the player hovers (MulchInventoryUI.ShowRefusal): an X over the slot, and the slot
    // flashing red in and out (Tommy, 2026-12-30). the look is Claude's pick
    private Image refusedShade, refusedCross;
    private static readonly Color RefusedRed = new Color(0.85f, 0.16f, 0.12f);

    public void ShowRefused(bool refused, float pulse)
    {
        if (!refused)
        {
            if (refusedShade == null || !refusedShade.gameObject.activeSelf) return;
            refusedShade.gameObject.SetActive(false);
            refusedCross.gameObject.SetActive(false);
            Refresh();
            return;
        }
        if (refusedShade == null) BuildRefused();
        refusedShade.gameObject.SetActive(true);
        refusedCross.gameObject.SetActive(true);
        refusedShade.color = new Color(RefusedRed.r, RefusedRed.g, RefusedRed.b, 0.5f * pulse);
        // the X never goes away altogether, so it can be read at any moment
        refusedCross.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.45f, 1f, pulse));
        frame.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.4f), pulse);
    }

    private void BuildRefused()
    {
        refusedShade = RefusedImage("Refused", null);
        RectTransform shade = refusedShade.rectTransform;
        RectTransform inside = icon.rectTransform;
        shade.anchorMin = inside.anchorMin;
        shade.anchorMax = inside.anchorMax;
        shade.pivot = inside.pivot;
        shade.offsetMin = inside.offsetMin;
        shade.offsetMax = inside.offsetMax;

        refusedCross = RefusedImage("Refused X", Cross());
        RectTransform cross = refusedCross.rectTransform;
        cross.anchorMin = cross.anchorMax = cross.pivot = new Vector2(0.5f, 0.5f);
        cross.anchoredPosition = Vector2.zero;
        // whole canvas units to each of its pixels, as many as fit in the slot
        float room = Mathf.Min(((RectTransform)transform).rect.width, ((RectTransform)transform).rect.height) * 0.8f;
        cross.sizeDelta = Vector2.one * (CrossSize * Mathf.Max(1f, Mathf.Floor(room / CrossSize)));
    }

    private Image RefusedImage(string name, Sprite sprite)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    // a pixel X, 18 pixels across: two strokes 3 thick, red with a dark edge
    private const int CrossSize = 18;
    private static Sprite crossSprite;

    private static Sprite Cross()
    {
        if (crossSprite != null) return crossSprite;
        Texture2D texture = new Texture2D(CrossSize, CrossSize, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, name = "Refused X",
        };
        bool Red(int x, int y) => x >= 2 && y >= 2 && x < CrossSize - 2 && y < CrossSize - 2
            && (Mathf.Abs(x - y) <= 1 || Mathf.Abs(x + y - (CrossSize - 1)) <= 1);
        Color32 fill = new Color32(0xF0, 0x46, 0x36, 0xFF), edge = new Color32(0x3A, 0x0E, 0x0C, 0xFF), none = new Color32(0, 0, 0, 0);
        Color32[] pixels = new Color32[CrossSize * CrossSize];
        for (int y = 0; y < CrossSize; y++)
            for (int x = 0; x < CrossSize; x++)
                pixels[y * CrossSize + x] = Red(x, y) ? fill
                    : Red(x - 1, y) || Red(x + 1, y) || Red(x, y - 1) || Red(x, y + 1) ? edge : none;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        crossSprite = Sprite.Create(texture, new Rect(0f, 0f, CrossSize, CrossSize), new Vector2(0.5f, 0.5f), 100f);
        crossSprite.hideFlags = HideFlags.HideAndDontSave;
        return crossSprite;
    }

    public void Pop()
    {
        if (!isActiveAndEnabled) return;
        if (popRoutine != null) StopCoroutine(popRoutine);
        popRoutine = StartCoroutine(PopRoutine());
    }

    private System.Collections.IEnumerator PopRoutine()
    {
        RectTransform rect = icon.rectTransform;
        float elapsed = 0f;
        while (elapsed < PopSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(elapsed / PopSeconds);
            float scale;
            if (k < PopRise)
            {
                // fast at first, slowing into the peak
                float u = k / PopRise;
                scale = PopPeak * (1f - (1f - u) * (1f - u));
            }
            else
            {
                // eases back down to full size
                float u = (k - PopRise) / (1f - PopRise);
                scale = Mathf.Lerp(PopPeak, 1f, u * u * (3f - 2f * u));
            }
            rect.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }
        rect.localScale = Vector3.one;
        popRoutine = null;
    }

    // a pop cut short (the panel closed) must not leave the icon small
    private void OnDisable()
    {
        if (hovered && !isPlantSlot && ui != null) ui.SetHoveredSlot(index, false);
        hovered = false;
        popRoutine = null;
        if (icon != null) icon.rectTransform.localScale = Vector3.one;
    }

    // a hovered bag slot also lights up the plants its mulch would merge with (MulchInventoryUI)
    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        if (!isPlantSlot) ui.SetHoveredSlot(index, true);
        ShowTooltip();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        if (!isPlantSlot) ui.SetHoveredSlot(index, false);
        MulchTooltip.Hide();
    }

    private void ShowTooltip()
    {
        MulchItem item = Item;
        if (item == null) { MulchTooltip.Hide(); return; }
        if (isPlantSlot)
        {
            MulchTooltip.Show(item, ui.PlantSlotEffect(index), null);
            return;
        }
        int price = MulchManager.instance != null ? MulchManager.instance.SellPrice(item) : 0;
        MulchTooltip.Show(item, null, $"Drag onto a plant to give it this mulch. Right click to sell for {price} Sun.");
    }

    // right click opens the Sell popup on this mulch (or closes it); the popup's button sells
    public void OnPointerClick(PointerEventData eventData)
    {
        if (isPlantSlot || eventData.button != PointerEventData.InputButton.Right) return;
        MulchTooltip.Hide();
        ui.ToggleSellPopup(index);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (isPlantSlot || eventData.button != PointerEventData.InputButton.Left || Item == null) return;
        MulchTooltip.Hide();
        ui.BeginDrag(index, eventData.position);
    }

    public void OnDrag(PointerEventData eventData) => ui.MoveDrag(eventData.position);

    public void OnEndDrag(PointerEventData eventData) => ui.EndDrag(eventData.position);

    public void OnDrop(PointerEventData eventData) => ui.DropOnSlot(this);
}
