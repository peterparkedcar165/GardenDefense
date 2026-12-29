using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// the small plank (Tommy, 2026-12-24, GD - Plant Growth Roots Prompt: every Plant Growth button is the small plank): the in level
// upgrade buttons' art (PlantInfoPanelStyle.upgradeButton and its trim, Tommy's grass button since 2026-12-29, repeated to the
// plank's size, at least 56 by 19 art px) at 2 canvas units an art pixel, the base
// tinted with one of the GameControlsStyle colour sets and the trim as drawn. hovered and pressed it takes the set's faces, and its
// label (or icon) sits centred on the plank's face, 8 art px in from each end and rows 3 to 15, and drops 2 while pressed. one that can't
// be used now wears the grey locked set and takes no clicks. it is as wide as its label with 44 to spare on each side, or its
// minimum width, whichever is more
public class SmallPlank : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public const float Px = 2f;
    public const float Height = 19f * Px;
    public const float SidePad = 44f;
    public const float LabelSize = 20f;
    // the face, in art px: 8 in from each end (the frame is the same on both), rows 3 to 15 from the top
    private const float FaceLeft = 8f, FaceRight = 8f, FaceTop = 3f, FaceBottom = 15f;
    // how far the label drops while pressed, canvas units
    private const float PressDrop = 2f;

    private Image face;
    private RectTransform content;
    private TextMeshProUGUI label;
    private PixelTextEffect labelShadow;
    private Image icon, iconShadow;
    private GameControlsStyle.ButtonColors colors;
    private bool locked, hovered, pressed;
    private float minWidth;
    private Action onClick;

    public RectTransform Rect => (RectTransform)transform;
    public TextMeshProUGUI Label => label;
    public bool Locked => locked;

    // a plank with a word on it
    public static SmallPlank Create(Transform parent, string text, GameControlsStyle.ButtonColors colors, Action onClick, float minWidth = 0f)
    {
        SmallPlank plank = Build(parent, colors, onClick, minWidth);
        plank.label = PlantGrowthText.New("Label", plank.content, text, LabelSize, colors.text);
        plank.label.alignment = TextAlignmentOptions.Top;
        plank.labelShadow = plank.label.gameObject.AddComponent<PixelTextEffect>();
        plank.labelShadow.Color = colors.shadow;
        plank.FitWidth();
        return plank;
    }

    // a plank with a little picture on it instead (the arrows), drawn at 2 canvas units an art pixel with its shadow a pixel under it
    public static SmallPlank CreateIcon(Transform parent, Sprite sprite, GameControlsStyle.ButtonColors colors, Action onClick, float minWidth = 0f)
    {
        SmallPlank plank = Build(parent, colors, onClick, minWidth);
        Vector2 size = sprite != null ? sprite.rect.size * Px : new Vector2(8f, 14f);
        plank.iconShadow = PlantGrowthText.NewImage("IconShadow", plank.content, sprite, colors.shadow);
        plank.iconShadow.rectTransform.sizeDelta = size;
        plank.iconShadow.rectTransform.anchoredPosition = new Vector2(0f, -Px);
        plank.icon = PlantGrowthText.NewImage("Icon", plank.content, sprite, colors.text);
        plank.icon.rectTransform.sizeDelta = size;
        plank.FitWidth();
        return plank;
    }

    private static SmallPlank Build(Transform parent, GameControlsStyle.ButtonColors colors, Action onClick, float minWidth)
    {
        PlantInfoPanelStyle look = PlantInfoPanelStyle.Instance;
        GameObject go = new GameObject("SmallPlank", typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.sizeDelta = new Vector2(Mathf.Max(minWidth, 56f * Px), Height);
        SmallPlank plank = go.AddComponent<SmallPlank>();
        plank.colors = colors;
        plank.onClick = onClick;
        plank.minWidth = minWidth;

        plank.face = go.GetComponent<Image>();
        plank.face.sprite = look.upgradeButton;
        plank.face.type = Image.Type.Tiled;
        plank.face.pixelsPerUnitMultiplier = 1f;
        plank.face.raycastTarget = true;
        if (look.upgradeButtonTrim != null)
        {
            Image trim = PlantGrowthText.NewImage("Trim", r, look.upgradeButtonTrim, Color.white);
            trim.type = Image.Type.Tiled;
            trim.pixelsPerUnitMultiplier = 1f;
            PlantGrowthText.Stretch(trim.rectTransform);
        }

        // the face's middle: the label and icon hang from it
        GameObject c = new GameObject("Content", typeof(RectTransform));
        c.layer = go.layer;
        plank.content = (RectTransform)c.transform;
        plank.content.SetParent(r, false);
        plank.content.anchorMin = new Vector2(0f, 1f);
        plank.content.anchorMax = new Vector2(1f, 1f);
        plank.content.pivot = new Vector2(0.5f, 1f);
        plank.content.sizeDelta = Vector2.zero;
        plank.Apply();
        return plank;
    }

    // the label's capitals (or the icon) centred on the face, both ways
    private void Place()
    {
        float width = Rect.sizeDelta.x;
        float centreX = (FaceLeft * Px + (width - FaceRight * Px)) * 0.5f - width * 0.5f;
        float centreY = -(FaceTop + FaceBottom) * 0.5f * Px - (pressed && !locked ? PressDrop : 0f);
        if (label != null) PlantGrowthText.CentreCaps(label, new Vector2(centreX, centreY), width);
        if (icon != null)
        {
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            icon.rectTransform.anchoredPosition = new Vector2(centreX, centreY);
            iconShadow.rectTransform.anchorMin = iconShadow.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            iconShadow.rectTransform.anchoredPosition = new Vector2(centreX, centreY - Px);
        }
    }

    // as wide as the label with SidePad on each side, on whole art pixels, never under the plank's own 56 or the minimum
    public void FitWidth()
    {
        float natural = 56f * Px;
        if (label != null) natural = Mathf.Max(natural, label.GetPreferredValues(label.text).x + 2f * SidePad);
        if (icon != null) natural = Mathf.Max(natural, icon.rectTransform.sizeDelta.x + 2f * SidePad);
        float width = Mathf.Ceil(Mathf.Max(natural, minWidth) / Px) * Px;
        Rect.sizeDelta = new Vector2(width, Height);
        Place();
    }

    public void SetText(string text)
    {
        if (label == null) return;
        label.text = text;
        FitWidth();
    }

    public void SetIcon(Sprite sprite)
    {
        if (icon == null) return;
        icon.sprite = sprite;
        iconShadow.sprite = sprite;
        Vector2 size = sprite != null ? sprite.rect.size * Px : icon.rectTransform.sizeDelta;
        icon.rectTransform.sizeDelta = size;
        iconShadow.rectTransform.sizeDelta = size;
        FitWidth();
    }

    public void SetMinWidth(float width)
    {
        minWidth = width;
        FitWidth();
    }

    public void SetColors(GameControlsStyle.ButtonColors set)
    {
        colors = set;
        Apply();
    }

    // can't be used now: the grey locked plank, no clicks
    public void SetLocked(bool value)
    {
        if (locked == value) return;
        locked = value;
        if (locked) pressed = false;
        Apply();
    }

    private void Apply()
    {
        GameControlsStyle.ButtonColors set = locked ? GameControlsStyle.Instance.locked : colors;
        if (face != null) face.color = locked ? set.face : pressed ? set.facePressed : hovered ? set.faceHover : set.face;
        if (label != null) label.color = set.text;
        if (labelShadow != null) labelShadow.Color = set.shadow;
        if (icon != null) icon.color = set.text;
        if (iconShadow != null) iconShadow.color = set.shadow;
        Place();
    }

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; Apply(); }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; Apply(); }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        pressed = true;
        Apply();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pressed = false;
        Apply();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || locked) return;
        onClick?.Invoke();
    }
}
