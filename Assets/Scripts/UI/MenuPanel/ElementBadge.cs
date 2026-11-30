using UnityEngine;
using UnityEngine.UI;

// an element's icon in a corner (Tommy left it to Claude, 2026-11-29; GD - Settings Menu Prompt, always on, no setting):
// every place that shows an element only by its colour (the plant cards' wood, the portrait and skill frames) shows the
// element's icon too, since Fire and Grass, and Water and Poison, look alike to many colour-blind players. neutral shows
// none
public static class ElementBadge
{
    private const string Name = "ElementBadge";

    private static Image Find(RectTransform parent)
    {
        Transform found = parent.Find(Name);
        Image icon = found != null ? found.GetComponent<Image>() : null;
        if (icon != null) return icon;
        GameObject go = new GameObject(Name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        icon = go.AddComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        return icon;
    }

    private static Image Set(Image icon, ElementalType element)
    {
        Sprite sprite = element == ElementalType.Neutral ? null : InsectShowcaseStyle.Instance.ElementIcon(element);
        icon.sprite = sprite;
        icon.enabled = sprite != null;
        icon.transform.SetAsLastSibling();
        return icon;
    }

    // size units across, inset units in from the parent's top left corner
    public static Image TopLeft(RectTransform parent, ElementalType element, float size, float inset)
    {
        if (parent == null) return null;
        Image icon = Find(parent);
        RectTransform r = icon.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(inset, -inset);
        r.sizeDelta = new Vector2(size, size);
        return Set(icon, element);
    }

    // on a plant card (PlantCardLook): the window's top left corner, as a share of the card so it scales with it
    public static Image OnCard(RectTransform card, PlantData data)
    {
        if (card == null) return null;
        Image icon = Find(card);
        PlantCardLook.InElementCorner(icon.rectTransform);
        return Set(icon, data != null ? data.elementalType : ElementalType.Neutral);
    }

    public static void Hide(RectTransform parent)
    {
        Transform found = parent != null ? parent.Find(Name) : null;
        Image icon = found != null ? found.GetComponent<Image>() : null;
        if (icon != null) icon.enabled = false;
    }
}
