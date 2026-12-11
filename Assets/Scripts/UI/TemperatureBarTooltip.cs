using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// the plant info panel's temperature bar (Tommy, 2026-12-10): while the pointer is over it the panel's tooltip shows the
// plant's temperature, how it feels, its comfort and what the temperature does to it (PlantUpgradeUI.ShowTemperatureTooltip),
// kept up to date every frame
public class TemperatureBarTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public PlantUpgradeUI ui;
    private bool hovered;

    // the bar's root takes the pointer: its own graphic, or a see through one added for it
    public static TemperatureBarTooltip On(RectTransform root, PlantUpgradeUI ui)
    {
        TemperatureBarTooltip tip = root.GetComponent<TemperatureBarTooltip>();
        if (tip == null) tip = root.gameObject.AddComponent<TemperatureBarTooltip>();
        tip.ui = ui;
        Graphic graphic = root.GetComponent<Graphic>();
        if (graphic == null)
        {
            Image hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            graphic = hit;
        }
        graphic.raycastTarget = true;
        return tip;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        if (ui != null) ui.ShowTemperatureTooltip();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        if (ui != null) ui.HideTooltip();
    }

    private void Update()
    {
        if (hovered && ui != null) ui.ShowTemperatureTooltip();
    }

    private void OnDisable()
    {
        if (hovered && ui != null) ui.HideTooltip();
        hovered = false;
    }
}
