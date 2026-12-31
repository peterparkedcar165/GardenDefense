using UnityEngine;
using UnityEngine.EventSystems;

public class StatsAreaHoverTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private GameObject statsPanels;

    // the pointer went while Left Alt kept the panel open (TooltipPin; Tommy, 2026-12-30), so it goes once it's let go
    private bool left;

    public void OnPointerEnter(PointerEventData eventData)
    {
        TutorialManager.instance?.NotifyEvent(TutorialEvents.HoverStatsPanel);
        left = false;
        // a kept Attack, Passive or Skill tooltip lies where this panel would
        if (statsPanels == null || TooltipPin.KeepsOther(this)) return;
        statsPanels.SetActive(true);
        TooltipPin.Offer(this, statsPanels, LetGo);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        left = true;
        Hide();
    }

    private void Hide()
    {
        if (statsPanels == null || TooltipPin.Keeps(this)) return;
        TooltipPin.Withdraw(this);
        statsPanels.SetActive(false);
    }

    private void LetGo()
    {
        if (left) Hide();
    }
}
