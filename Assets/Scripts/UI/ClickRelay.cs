using UnityEngine;
using UnityEngine.EventSystems;

// a plain click (and hover) on a UI graphic, for the sort menu's rows and the click away catcher
public class ClickRelay : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public System.Action onClick;
    public System.Action<bool> onHover;
    public void OnPointerClick(PointerEventData eventData) { if (eventData.button == PointerEventData.InputButton.Left) onClick?.Invoke(); }
    public void OnPointerEnter(PointerEventData eventData) => onHover?.Invoke(true);
    public void OnPointerExit(PointerEventData eventData) => onHover?.Invoke(false);
}
