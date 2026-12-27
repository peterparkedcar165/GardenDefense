using UnityEngine;
using UnityEngine.UI;

// an element's icon in a corner (Tommy left it to Claude, 2026-11-29; GD - Settings Menu Prompt, always on, no setting):
// the skill frame and the element fertilizers' cards show the element's icon beside its colour, since Fire and Grass, and
// Water and Poison, look alike to many colour-blind players. Physical shows none. none on plants' portraits and plant cards
// (Tommy, 2026-11-30)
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
        Sprite sprite = element == ElementalType.Physical ? null : InsectShowcaseStyle.Instance.ElementIcon(element);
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

}
