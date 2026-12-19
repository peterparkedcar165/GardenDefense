using UnityEngine;
using UnityEngine.EventSystems;

// the speed button's tooltip (Tommy, 2026-11-28), like the targeting button's: every game speed, the one
// running marked, and the clicks and keys under them, in the info panel's tooltip
// (PlantUpgradeUI.ShowSectionedTooltip) while the pointer is over the button, kept up to date as the speed
// changes. GameHUD adds it to the speed button
public class SpeedButtonTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const string Title = "Game Speed";
    // the keys are the player's own (KeyBindings), Num + and Num - unless rebound
    private static string Footer => "<color=grey>[Left click for the next speed]\n[Right click for the one before]\n" +
        $"[{KeyBindings.Name(KeyAction.Faster)} and {KeyBindings.Name(KeyAction.Slower)} to speed up and slow down]</color>";

    private bool hovered;
    // the list as last made, and the speed it marks
    private readonly string[] sections = new string[1];
    private float madeFor = -1f;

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

    // a click or a numpad key changes the speed under the pointer; the panel lays out again only when the
    // text changed
    private void Update()
    {
        if (hovered) Show();
    }

    private void Show()
    {
        GameManager gm = GameManager.instance;
        if (gm == null || PlantUpgradeUI.instance == null) return;
        if (sections[0] == null || madeFor != gm.gameSpeed)
        {
            madeFor = gm.gameSpeed;
            var lines = new System.Text.StringBuilder();
            foreach (float speed in gm.Speeds)
            {
                if (lines.Length > 0) lines.Append('\n');
                // the button's own label: 0.5x, 1x, 2x, 3x, 4x
                string name = speed + "x";
                if (Mathf.Approximately(speed, gm.gameSpeed))
                    lines.Append($"<color=green><b>> {name}</b></color>: {Meaning(speed)}");
                else
                    lines.Append($"<b>{name}</b>: <color=#BBBBBB>{Meaning(speed)}</color>");
            }
            sections[0] = lines.ToString();
        }
        PlantUpgradeUI.instance.ShowSectionedTooltip(Title, sections, Footer);
    }

    private static string Meaning(float speed)
    {
        if (Mathf.Approximately(speed, 1f)) return "normal speed";
        if (Mathf.Approximately(speed, 0.5f)) return "half speed";
        if (Mathf.Approximately(speed, 2f)) return "twice as fast";
        if (Mathf.Approximately(speed, 3f)) return "three times as fast";
        if (Mathf.Approximately(speed, 4f)) return "four times as fast";
        return speed > 1f ? speed + " times as fast" : speed + " of the normal speed";
    }
}
