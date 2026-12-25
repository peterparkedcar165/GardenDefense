using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// a big pixel X that closes a screen (Tommy, 2026-12-24: Plant Growth's Back became "a big X" at the top right). drawn at 4 canvas
// units an art pixel, 52 by 52: the X (PlantGrowthArt.Cross) in a button colour set's face colour over its edge in the set's shadow
// colour, with a drop shadow 4 under it. hovered the face takes the hover colour; pressed the pressed colour, and the X drops 2 onto
// its shadow
public class BigXButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public const float Px = 4f;
    private const float Drop = 4f, PressDrop = 2f;

    private GameControlsStyle.ButtonColors colors;
    private Action onClick;
    private Image fill;
    private RectTransform content;
    private bool hovered, pressed;

    public RectTransform Rect => (RectTransform)transform;

    public static BigXButton Create(Transform parent, GameControlsStyle.ButtonColors colors, Action onClick)
    {
        Sprite edge = PlantGrowthArt.Cross(true), fillSprite = PlantGrowthArt.Cross(false);
        Vector2 size = edge.rect.size * Px;
        GameObject go = new GameObject("Close", typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.sizeDelta = size;
        // the click area is the whole square, not just the X's pixels
        Image hit = go.GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        BigXButton b = go.AddComponent<BigXButton>();
        b.colors = colors;
        b.onClick = onClick;
        Color shadow = colors.shadow;
        shadow.a = 0.5f;
        Image drop = PlantGrowthText.NewImage("Shadow", r, edge, shadow);
        drop.rectTransform.sizeDelta = size;
        drop.rectTransform.anchoredPosition = new Vector2(0f, -Drop);
        b.content = PlantGrowthText.NewRect("X", r);
        PlantGrowthText.Stretch(b.content);
        Image edgeImage = PlantGrowthText.NewImage("Edge", b.content, edge, colors.shadow);
        PlantGrowthText.Stretch(edgeImage.rectTransform);
        b.fill = PlantGrowthText.NewImage("Fill", b.content, fillSprite, colors.face);
        PlantGrowthText.Stretch(b.fill.rectTransform);
        return b;
    }

    private void Show()
    {
        fill.color = pressed ? colors.facePressed : hovered ? colors.faceHover : colors.face;
        content.anchoredPosition = new Vector2(0f, pressed ? -PressDrop : 0f);
    }

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; Show(); }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; Show(); }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        pressed = true;
        Show();
    }

    public void OnPointerUp(PointerEventData eventData) { pressed = false; Show(); }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        onClick?.Invoke();
    }
}
