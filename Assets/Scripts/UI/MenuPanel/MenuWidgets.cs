using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// the settings rows' controls (Tommy, 2026-11-30, GD - Settings Menu Prompt), each built into a row's control box

// a slider: the plant info panel's bar (240 by 22, fill #5ED45E), the info panel's button as its knob (36 by 36, #FFB973)
// sitting on the fill's end, and the value as a percent in a 70 wide box to the right. click or drag anywhere on it
public class MenuSlider : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    private const float BarW = 240f, BarH = 22f, Knob = 36f;
    // the knob's left edge travels 0 to 204, so it stays inside the bar
    private const float Travel = BarW - Knob;

    private KitBar bar;
    private RectTransform knob;
    private TextMeshProUGUI valueText;
    private Action<float> onChanged;

    public float Value { get; private set; }

    public static MenuSlider Create(RectTransform control, float value, Action<float> onChanged)
    {
        RectTransform root = NewRect("Slider", control);
        Fixed(root, BarW, Knob);
        Image hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        MenuSlider slider = root.gameObject.AddComponent<MenuSlider>();
        slider.bar = new KitBar(root, BarW, BarH, Hex("#5ED45E"), 0f);
        TopLeft(slider.bar.root, 0f, (Knob - BarH) / 2f, BarW, BarH);
        Image k = Img(slider.bar.root, "Knob", PlantInfoPanelStyle.Instance.button, Hex("#FFB973"));
        slider.knob = k.rectTransform;
        slider.valueText = Label(control, "", 20f, Cream, null, TextAlignmentOptions.TopRight);
        Fixed(Holder(slider.valueText), 70f, 26f);
        slider.onChanged = onChanged;
        slider.Set(value, false);
        return slider;
    }

    public void Set(float value, bool notify)
    {
        Value = Mathf.Clamp01(Mathf.Round(value * 100f) / 100f);
        bar.Set(Value);
        TopLeft(knob, Mathf.Round(Value * Travel), -(Knob - BarH) / 2f, Knob, Knob);
        SetText(valueText, Mathf.RoundToInt(Value * 100f) + "%");
        if (notify) onChanged?.Invoke(Value);
    }

    public void OnPointerDown(PointerEventData e) => Drag(e);
    public void OnDrag(PointerEventData e) => Drag(e);

    private void Drag(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(bar.root, e.position, e.pressEventCamera, out Vector2 local)) return;
        // the knob's middle follows the pointer
        float v = (local.x - Knob / 2f) / Travel;
        if (!Mathf.Approximately(Mathf.Round(Mathf.Clamp01(v) * 100f) / 100f, Value)) Set(v, true);
    }
}

// a toggle: the info panel's slot (36 square, #965C3E) with the bloom pip in it while on, then On or Off
public class MenuToggle : MonoBehaviour
{
    private Image pip;
    private TextMeshProUGUI word;
    private Action<bool> onChanged;

    public bool On { get; private set; }

    public static MenuToggle Create(RectTransform control, bool on, Action<bool> onChanged)
    {
        RectTransform root = EncyclopediaUI.Row(control, 12f, TextAnchor.MiddleLeft);
        root.name = "Toggle";
        Image hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        MenuToggle toggle = root.gameObject.AddComponent<MenuToggle>();
        Image box = Icon(root, "Box", MenuPanelStyle.Instance.slot, 36f, 36f, Hex("#965C3E"));
        box.enabled = true;
        if (box.sprite == null) box.color = Hex("#5A3420");
        toggle.pip = Img(box.rectTransform, "Pip", PlantInfoPanelStyle.Instance.pipFilled, Color.white);
        TopLeft(toggle.pip.rectTransform, 3f, 3f, 30f, 30f);
        toggle.word = Label(root, "", 20f, Cream, null, TextAlignmentOptions.TopLeft);
        Fixed(Holder(toggle.word), 44f, 26f);
        Button button = root.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => toggle.Set(!toggle.On, true));
        toggle.onChanged = onChanged;
        toggle.Set(on, false);
        return toggle;
    }

    public void Set(bool on, bool notify)
    {
        On = on;
        pip.enabled = on && pip.sprite != null;
        SetText(word, on ? "On" : "Off");
        if (notify) onChanged?.Invoke(on);
    }
}

// a selector: the targeting widget's arrows (24 by 36) either side of a value box (the sunken strip in #6E3E26, 240 by
// 36); the arrows step through the choices and wrap round
public class MenuSelector : MonoBehaviour
{
    private string[] choices;
    private TextMeshProUGUI valueText;
    private Action<int> onChanged;

    public int Index { get; private set; }

    public static MenuSelector Create(RectTransform control, string[] choices, int index, Action<int> onChanged)
    {
        RectTransform root = EncyclopediaUI.Row(control, 10f, TextAnchor.MiddleRight);
        root.name = "Selector";
        MenuSelector selector = root.gameObject.AddComponent<MenuSelector>();
        selector.choices = choices;
        selector.onChanged = onChanged;
        Arrow(root, false, () => selector.Step(-1));
        RectTransform box = NewRect("Value", root);
        Fixed(box, 240f, 36f);
        MenuPanel.Strip(box, Hex("#6E3E26"));
        selector.valueText = Label(box, "", 20f, Cream, null, TextAlignmentOptions.Center);
        TopLeft(Holder(selector.valueText), 0f, 5f, 240f, 26f);
        Arrow(root, true, () => selector.Step(1));
        selector.Set(index, false);
        return selector;
    }

    private static void Arrow(RectTransform parent, bool right, Action onClick)
    {
        MenuPanelStyle style = MenuPanelStyle.Instance;
        Image face = Icon(parent, right ? "Next" : "Previous", style.arrowButton, 24f, 36f);
        face.enabled = true;
        face.raycastTarget = true;
        if (face.sprite == null) face.color = Hex("#A8763E");
        Image glyph = Img(face.rectTransform, "Glyph", right ? style.glyphRight : style.glyphLeft, Color.white);
        TopLeft(glyph.rectTransform, 8f, 11f, 8f, 14f);
        Button button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        if (style.arrowButtonPressed != null)
        {
            button.transition = Selectable.Transition.SpriteSwap;
            SpriteState s = button.spriteState;
            s.pressedSprite = style.arrowButtonPressed;
            button.spriteState = s;
        }
        else button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick());
    }

    public void Choices(string[] newChoices, int index)
    {
        choices = newChoices;
        Set(index, false);
    }

    private void Step(int by)
    {
        if (choices == null || choices.Length == 0) return;
        Set((Index + by + choices.Length) % choices.Length, true);
    }

    public void Set(int index, bool notify)
    {
        Index = choices == null || choices.Length == 0 ? 0 : Mathf.Clamp(index, 0, choices.Length - 1);
        SetText(valueText, choices != null && choices.Length > 0 ? choices[Index] : "");
        if (notify) onChanged?.Invoke(Index);
    }
}
