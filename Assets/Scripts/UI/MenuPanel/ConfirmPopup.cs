using System;
using UnityEngine;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// a yes or no question over everything (Tommy, 2026-11-30, GD - Settings Menu Prompt: Confirm before uprooting): the
// screen under the menus' dark veil, a wood panel with the question, the yes button and Cancel under it. escape or Cancel
// says no. the game keeps running behind it
public class ConfirmPopup : MonoBehaviour
{
    private static ConfirmPopup open;
    private static int closedFrame = -1;
    private Action onYes;

    public static bool IsOpen => open != null;

    // true while one is open and on the frame one closed, so the escape that closed it opens nothing else
    public static bool BlocksEscape => open != null || closedFrame == Time.frameCount;

    // order: its canvas's sorting order, over the screen asking (Plant Growth over a level sits at 900)
    public static void Show(string question, string yes, Action onYes, int order = 150)
    {
        if (open != null) open.Close();
        RectTransform root = NewCanvas("Confirm Popup", order, out RectTransform screen);
        ConfirmPopup popup = root.gameObject.AddComponent<ConfirmPopup>();
        popup.onYes = onYes;
        open = popup;

        UnityEngine.UI.Image veil = Img(root, "Veil", null, MenuPanel.Veil);
        Stretch(veil.rectTransform);
        veil.raycastTarget = true;
        veil.transform.SetAsFirstSibling();

        const float w = 760f, h = 180f, gap = 16f;
        float top = Mathf.Round((1080f - (h + gap + ButtonHeight)) / 2f);
        Panel(screen, 960f - w / 2f, top, w, h);
        float size = Width(question, 30f) <= w - 120f ? 30f : 20f;
        TextMeshProUGUI text = Label(screen, question, size, Cream, null, TextAlignmentOptions.Top);
        Centred(Holder(text), 960f, top + Mathf.Round((h - size * 1.3f) / 2f), w - 80f, Mathf.Ceil(size * 1.3f));

        float y = top + h + gap;
        Button(screen, yes, YellowFace, MenuPanel.BrownShadow, 960f - ButtonWidth / 2f - 15f, y, popup.Yes);
        Button(screen, "Cancel", GreenFace, MenuPanel.GreenShadow, 960f + ButtonWidth / 2f + 15f, y, popup.Close);
    }

    private void Update()
    {
        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
    }

    private void Yes()
    {
        Action act = onYes;
        Close();
        act?.Invoke();
    }

    private void Close()
    {
        if (open == this) open = null;
        closedFrame = Time.frameCount;
        Destroy(gameObject);
    }
}
