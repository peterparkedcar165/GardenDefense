using System;
using UnityEngine;
using UnityEngine.EventSystems;

// hands a UI object's drag to whoever built it (Plant Growth's plant row, 2026-12-24: dragged and flung sideways). a drag that
// starts on a child (a card) comes here too, and the child's click is called off once the drag begins
public class DragRelay : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public Action<PointerEventData> onBegin, onDrag, onEnd;

    public void OnBeginDrag(PointerEventData eventData) => onBegin?.Invoke(eventData);
    public void OnDrag(PointerEventData eventData) => onDrag?.Invoke(eventData);
    public void OnEndDrag(PointerEventData eventData) => onEnd?.Invoke(eventData);
}
