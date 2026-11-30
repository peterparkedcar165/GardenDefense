using UnityEngine;
using UnityEngine.EventSystems;

// the start, pause and resume button's tooltip (Tommy, 2026-11-28): what pressing it does now and that
// space works it too, in the info panel's tooltip (PlantUpgradeUI.ShowSectionedTooltip) like the speed
// button's, kept up to date as the button changes. GameHUD adds it to the button
public class PauseButtonTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private bool hovered;
    // the tooltip as last made, and what it was made for
    private string title, footer;
    private readonly string[] sections = new string[1];
    private (bool started, bool paused, float speed) madeFor = (false, false, -1f);

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        Show();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        PlantUpgradeUI.instance?.HideTooltip();
    }

    private void OnDisable()
    {
        if (hovered) PlantUpgradeUI.instance?.HideTooltip();
        hovered = false;
    }

    // a click or space changes the button under the pointer; the panel lays out again only when the text
    // changed
    private void Update()
    {
        if (hovered) Show();
    }

    private void Show()
    {
        GameManager gm = GameManager.instance;
        if (gm == null || PlantUpgradeUI.instance == null) return;
        var now = (started: gm.HasStarted, paused: gm.IsPaused, speed: gm.gameSpeed);
        if (title == null || now != madeFor)
        {
            madeFor = now;
            if (!now.started)
            {
                title = "Start";
                sections[0] = "Starts the level: wave 1 comes at once.";
                footer = $"<color=grey>[Left click or {KeyBindings.Name(KeyAction.StartPause)} to start]</color>";
            }
            else if (now.paused)
            {
                title = "Resume";
                sections[0] = $"Lets the game run again, at <color=green><b>{now.speed}x</b></color> speed.";
                footer = $"<color=grey>[Left click or {KeyBindings.Name(KeyAction.StartPause)} to resume]</color>";
            }
            else
            {
                title = "Pause";
                sections[0] = "Stops the game until you resume it.";
                footer = $"<color=grey>[Left click or {KeyBindings.Name(KeyAction.StartPause)} to pause]</color>";
            }
        }
        PlantUpgradeUI.instance.ShowSectionedTooltip(title, sections, footer);
    }
}
