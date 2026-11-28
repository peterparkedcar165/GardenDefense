using System;
using UnityEngine;
using UnityEngine.EventSystems;

// the Encyclopedia's hover and click on a card, a row, a chip: whoever builds it hands it what to do. a left click only
public class EncyclopediaPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public Action onEnter;
    public Action onExit;
    public Action onClick;
    private bool hovered;

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        onEnter?.Invoke();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!hovered) return;
        hovered = false;
        onExit?.Invoke();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        onClick?.Invoke();
    }

    private void OnDisable()
    {
        if (!hovered) return;
        hovered = false;
        onExit?.Invoke();
    }
}
