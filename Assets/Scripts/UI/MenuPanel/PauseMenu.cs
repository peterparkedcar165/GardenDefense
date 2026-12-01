using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static EncyclopediaUI;
using static EndScreenKit;

// the Esc screen in a level (Tommy, 2026-11-30: "pressing the ESC button should only show Resume Restart Settings
// Discoveries Main Menu"): the level, paused, under the menu panel's dark green veil, and those five plank buttons (the
// settings menu's, 330 by 60) in a column in the middle of the screen, 20 apart (Claude's layout, proposal). Restart and
// Main Menu only once the level has started, as the settings menu had them. SettingsManager opens and closes it; its
// Settings and Discoveries come back to it
public class PauseMenu : MonoBehaviour
{
    private const float Gap = 20f;

    private RectTransform screen;
    private GameObject restart, mainMenu;
    private readonly List<RectTransform> buttons = new List<RectTransform>();
    private int shownButtons = -1;

    // a closed Esc screen, its canvas a child of the manager (so it lives as long as the manager does)
    public static PauseMenu Build(SettingsManager manager)
    {
        RectTransform root = NewCanvas("Pause Menu", 100, out RectTransform screen);
        root.SetParent(manager.transform, false);
        Image veil = Img(root, "Veil", null, MenuPanel.Veil);
        Stretch(veil.rectTransform);
        veil.raycastTarget = true;
        veil.transform.SetAsFirstSibling();

        PauseMenu menu = root.gameObject.AddComponent<PauseMenu>();
        menu.screen = screen;
        menu.Add("Resume", GreenFace, MenuPanel.GreenShadow, manager.Resume);
        menu.restart = menu.Add("Restart", YellowFace, MenuPanel.BrownShadow, manager.Restart);
        menu.Add("Settings", YellowFace, MenuPanel.BrownShadow, manager.OpenSettings);
        menu.Add("Discoveries", YellowFace, MenuPanel.BrownShadow, manager.OpenDiscoveries);
        menu.mainMenu = menu.Add("Main Menu", YellowFace, MenuPanel.BrownShadow, manager.GoToMainMenu);
        menu.UpdateButtons();
        root.gameObject.SetActive(false);
        return menu;
    }

    private GameObject Add(string word, Color face, Color shadow, Action onClick)
    {
        RectTransform holder = NewRect(word, screen);
        Centred(holder, 960f, 0f, ButtonWidth, ButtonHeight);
        Button(holder, word, face, shadow, ButtonWidth / 2f, 0f, onClick);
        buttons.Add(holder);
        return holder.gameObject;
    }

    private void OnEnable() => UpdateButtons();

    private void Update() => UpdateButtons();

    // Restart and Main Menu once the level has started; the planks shown centred down the screen
    private void UpdateButtons()
    {
        if (restart == null) return;
        bool started = GameManager.instance != null && GameManager.instance.IsGameActive;
        int shown = started ? 1 : 0;
        if (shown == shownButtons) return;
        shownButtons = shown;
        restart.SetActive(started);
        mainMenu.SetActive(started);

        int count = 0;
        foreach (RectTransform b in buttons) if (b.gameObject.activeSelf) count++;
        float y = Mathf.Round(540f - (count * ButtonHeight + Mathf.Max(0, count - 1) * Gap) / 2f);
        foreach (RectTransform b in buttons)
        {
            if (!b.gameObject.activeSelf) continue;
            Centred(b, 960f, y, ButtonWidth, ButtonHeight);
            y += ButtonHeight + Gap;
        }
    }
}
