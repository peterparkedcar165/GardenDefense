using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class PathHoverTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public enum PathType { Path1, Path2, Path3 }
    public PathType pathType;

    private bool isHovering = false;

    private void Update()
    {
        // kept open with Left Alt it stays up to date, Shift's details too, though the pointer is elsewhere
        PlantUpgradeUI ui = PlantUpgradeUI.instance;
        if (ui == null || (!isHovering && !ui.KeepsPath((int)pathType + 1))) return;

        Plant plant = ui.GetSelectedPlant();
        if (plant == null) return;

        bool details = Keyboard.current.shiftKey.isPressed;
        string description = "";
        if (pathType == PathType.Path1)
            description = plant.GetPath1Description(details);
        else if (pathType == PathType.Path2)
            description = plant.GetPath2Description(details);
        else if (pathType == PathType.Path3)
            description = plant.GetPath3Description(details);

        // the plant and the path, for a bar the path shows (Rhodiola's Golden Sap on her Passive)
        ui.ShowTooltip(description, plant, (int)pathType + 1, isHovering);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovering = true;
        TutorialManager.instance?.NotifyEvent(TutorialEvents.HoverPlantPath);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;
        PlantUpgradeUI.instance?.HideTooltip();
    }
}
