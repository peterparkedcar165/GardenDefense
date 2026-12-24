using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// the Auto Cast button (Tommy, 2026-12-24, GD - Auto Cast Prompt): top right of the screen, left of the Sun count, outside
// the right panel. a small plank in the game controls' kit, a copy of the speed button (its look is GameControlButton's),
// reading AUTO, lit green while on and dim while off (GameControlsStyle.autoOn and autoOff; the prompt's pick, Tommy may
// give it an icon later). a click or its key (Toggle Auto Cast, R unless rebound) flips GameSettings.AutoCast, paused or
// not; its tooltip says what it does and its key. GameHUD makes it once, on the level canvas, which hides it outside levels
public class AutoCastButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    // art pixels: the plank's narrowest width (its 20 px ornaments at each end, the word between; wider when the word
    // needs it) and the room left between it and the right panel's left edge (proposal)
    private const int WidthPixels = 64;
    private const int GapPixels = 4;
    private const float Px = 2f;
    private const string Word = "AUTO";

    private GameControlButton look;
    private RectTransform rect, panel, sunIcon;
    private bool hovered, shown, shownOn;
    private Vector2 placedFor = new Vector2(-1f, -1f);
    private readonly string[] sections = new string[1];
    private static readonly Vector3[] corners = new Vector3[4];

    // a copy of template (the speed button) on the sun display's canvas, kept beside sunIcon and the right panel
    public static AutoCastButton Attach(GameControlButton template, RectTransform sunDisplay, RectTransform sunIcon, RectTransform panel)
    {
        if (template == null || sunDisplay == null || sunDisplay.parent == null) return null;
        GameObject go = Instantiate(template.gameObject, sunDisplay.parent, false);
        go.name = "AutoCastButton";
        // the copy keeps none of the speed button's own parts: its right click, its tooltip, its clicks
        foreach (SpeedButtonRightClick part in go.GetComponents<SpeedButtonRightClick>()) Destroy(part);
        foreach (SpeedButtonTooltip part in go.GetComponents<SpeedButtonTooltip>()) Destroy(part);
        Button button = go.GetComponent<Button>();
        if (button != null)
        {
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(Toggle);
        }

        AutoCastButton auto = go.AddComponent<AutoCastButton>();
        auto.look = go.GetComponent<GameControlButton>();
        auto.rect = (RectTransform)go.transform;
        auto.sunIcon = sunIcon != null ? sunIcon : sunDisplay;
        auto.panel = panel;
        auto.rect.anchorMin = auto.rect.anchorMax = new Vector2(1f, 0.5f);
        auto.rect.pivot = new Vector2(1f, 0.5f);
        // as wide as the word and the plank's ornaments at each end need (GameControlsStyle.buttonSidePad), WidthPixels at
        // least. set before the look, which centres the word on the width it finds
        int width = WidthPixels;
        TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.text = Word;
            if (PixelLayout.Ink(label, Px, out _, out float ink))
                width = Mathf.Max(WidthPixels, Mathf.CeilToInt(ink) + 2 * GameControlsStyle.Instance.buttonSidePad + 2);
        }
        auto.rect.sizeDelta = new Vector2(width * Px, auto.rect.sizeDelta.y);
        auto.Refresh(true);
        return auto;
    }

    public static void Toggle() => GameSettings.SetAutoCast(!GameSettings.AutoCast);

    // its key works in a level with no menu over it, paused or not
    private static bool KeyWorks =>
        GameManager.instance != null && GameManager.instance.IsGameActive && GameManager.instance.MenusClosed;

    private void Update()
    {
        if (KeyWorks && KeyBindings.Pressed(KeyAction.ToggleAutoCast)) Toggle();
    }

    private void LateUpdate()
    {
        Place();
        Refresh(false);
        // its key held down shows the plank pressed, like the speed button's
        if (look != null) look.SetKeyHeld(KeyWorks && KeyBindings.Held(KeyAction.ToggleAutoCast));
    }

    // its right edge GapPixels left of the right panel, its middle level with the sun icon's, on whole art pixels.
    // measured again only when the screen size changes
    private void Place()
    {
        RectTransform parent = rect.parent as RectTransform;
        if (parent == null) return;
        Vector2 size = parent.rect.size;
        if (size == placedFor) return;
        placedFor = size;
        Vector2 anchor = new Vector2(parent.rect.xMax, parent.rect.center.y);
        float right = panel != null ? Corner(parent, panel, 0).x : anchor.x - 462f;
        float middle = (Corner(parent, sunIcon, 0).y + Corner(parent, sunIcon, 1).y) * 0.5f;
        float x = right - GapPixels * Px - anchor.x, y = middle - anchor.y;
        rect.anchoredPosition = new Vector2(Mathf.Round(x / Px) * Px, Mathf.Round(y / Px) * Px);
    }

    // a corner of of (0 bottom left, 1 top left, 2 top right, 3 bottom right) in space's own units
    private static Vector2 Corner(RectTransform space, RectTransform of, int index)
    {
        of.GetWorldCorners(corners);
        return space.InverseTransformPoint(corners[index]);
    }

    // its look, again only when the setting changed
    private void Refresh(bool force)
    {
        bool on = GameSettings.AutoCast;
        if (!force && shown && on == shownOn) return;
        shown = true;
        shownOn = on;
        GameControlsStyle style = GameControlsStyle.Instance;
        if (look != null) look.SetWordOnly(on ? style.autoOn : style.autoOff, Word);
        if (hovered) ShowTooltip();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        ShowTooltip();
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

    // in the info panel's tooltip, like the start and speed buttons' (the prompt's words)
    private void ShowTooltip()
    {
        if (PlantUpgradeUI.instance == null) return;
        bool on = GameSettings.AutoCast;
        sections[0] = on
            ? "Plants cast their skills by themselves. You can still cast any skill yourself."
            : "Plants only cast when you tell them to.";
        string how = KeyBindings.Get(KeyAction.ToggleAutoCast) == Key.None
            ? "Left click" : $"Left click or {KeyBindings.Name(KeyAction.ToggleAutoCast)}";
        PlantUpgradeUI.instance.ShowSectionedTooltip(on ? "Auto Cast: On" : "Auto Cast: Off", sections,
            $"<color=grey>[{how} to turn it {(on ? "off" : "on")}]</color>");
    }
}
