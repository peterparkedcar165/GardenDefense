using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// the settings menu on Tommy's menu panel (2026-11-30, GD - Settings Menu Prompt): tabs Audio, Display, Controls,
// Gameplay and Accessibility. in a level Resume, Restart and Main Menu under the panel (Restart and Main Menu only once
// the level has started, as before), from the main menu just Back. SettingsManager opens and closes it
public class SettingsMenu : MonoBehaviour
{
    public const int AudioTab = 0, DisplayTab = 1, ControlsTab = 2, GameplayTab = 3, AccessibilityTab = 4;
    private static readonly string[] Tabs = { "Audio", "Display", "Controls", "Gameplay", "Accessibility" };

    private SettingsManager manager;
    private MenuPanel panel;
    private GameObject resume, restart, mainMenu, back;
    private int shownButtons = -1;

    public MenuPanel Panel => panel;

    public static SettingsMenu Build(SettingsManager manager)
    {
        MenuPanel panel = MenuPanel.Create(manager.transform, "Settings Menu", 100, "Settings", Tabs);
        SettingsMenu menu = panel.gameObject.AddComponent<SettingsMenu>();
        menu.manager = manager;
        menu.panel = panel;
        menu.BuildPages();
        menu.resume = panel.AddButton("Resume", GreenFace, MenuPanel.GreenShadow, manager.Resume);
        menu.restart = panel.AddButton("Restart", YellowFace, MenuPanel.BrownShadow, manager.Restart);
        menu.mainMenu = panel.AddButton("Main Menu", YellowFace, MenuPanel.BrownShadow, manager.GoToMainMenu);
        menu.back = panel.AddButton("Back", YellowFace, MenuPanel.BrownShadow, manager.Close);
        menu.UpdateButtons();
        return menu;
    }

    private void BuildPages()
    {
        RectTransform audio = panel.Page(AudioTab);
        SliderRow(audio, "Master", SettingsManager.MasterKey, 1f);
        SliderRow(audio, "Music", SettingsManager.MusicKey, 0.1f);
        SliderRow(audio, "Game", SettingsManager.GameKey, 1f);
        SliderRow(audio, "Ambient", SettingsManager.AmbientKey, 1f);
        MenuPanel.Row(audio, "Mute in the background", "Stops every sound while another window is in front.", out RectTransform c);
        MenuToggle.Create(c, GameSettings.MuteInBackground, GameSettings.SetMuteInBackground);

        BuildDisplay(panel.Page(DisplayTab));

        RectTransform gameplay = panel.Page(GameplayTab);
        MenuPanel.Row(gameplay, "Damage numbers", null, out c);
        MenuToggle.Create(c, SettingsManager.ShowDamageIndicators, manager.OnDamageIndicatorsChanged);
        MenuPanel.Row(gameplay, "Healing numbers", null, out c);
        MenuToggle.Create(c, SettingsManager.ShowHealingIndicators, manager.OnHealingIndicatorsChanged);
        MenuPanel.Row(gameplay, "Status effect numbers", null, out c);
        MenuToggle.Create(c, SettingsManager.ShowStatusEffectIndicators, manager.OnStatusEffectIndicatorsChanged);
        MenuPanel.Row(gameplay, "Starting game speed", "The speed each level starts at.", out c);
        MenuSelector.Create(c, GameSettings.SpeedNames, GameSettings.StartSpeedIndex, GameSettings.SetStartSpeed);
        MenuPanel.Row(gameplay, "Confirm before uprooting", "Asks before the shovel removes a plant.", out c);
        MenuToggle.Create(c, GameSettings.ConfirmUproot, GameSettings.SetConfirmUproot);
        MenuPanel.Row(gameplay, "Tutorials", "Plays every tutorial again the next time it comes up.", out c);
        TextMeshProUGUI showAgain = null;
        showAgain = MenuPanel.Chip(c, "Show again", Gold, 40f, 10, () =>
        {
            // as the T debug key: every tutorial counts as unseen again
            if (SaveManager.instance == null) return;
            SaveManager.instance.saveData.seenTutorials.Clear();
            SaveManager.instance.Save();
            SetText(showAgain, "Done");
        });
        tutorialsChip = showAgain;
    }

    private TextMeshProUGUI tutorialsChip;

    // display: window mode, resolution, vsync, the frame rate limit and brightness. window mode and resolution are read
    // from the window each time the menu opens (Unity keeps them between runs)
    private static readonly string[] WindowModes = { "Fullscreen", "Borderless", "Windowed" };
    private MenuSelector windowMode, resolution;
    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();

    private void BuildDisplay(RectTransform page)
    {
        MenuPanel.Row(page, "Window mode", null, out RectTransform c);
        windowMode = MenuSelector.Create(c, WindowModes, WindowModeIndex(), SetWindowMode);
        MenuPanel.Row(page, "Resolution", null, out c);
        resolution = MenuSelector.Create(c, ResolutionNames(), CurrentResolution(), SetResolution);
        MenuPanel.Row(page, "VSync", null, out c);
        MenuToggle.Create(c, GameSettings.VSync, GameSettings.SetVSync);
        MenuPanel.Row(page, "Frame rate limit", "Used while VSync is off.", out c);
        MenuSelector.Create(c, GameSettings.FrameRateNames, GameSettings.FrameRateIndex, GameSettings.SetFrameRate);
        MenuPanel.Row(page, "Brightness", "For night levels. Only the screen changes, not how dark the level plays.", out c);
        MenuSlider.Create(c, GameSettings.Brightness, GameSettings.SetBrightness);
    }

    private static int WindowModeIndex() => Screen.fullScreenMode switch
    {
        FullScreenMode.ExclusiveFullScreen => 0,
        FullScreenMode.Windowed => 2,
        _ => 1,
    };

    private static FullScreenMode ModeAt(int index) => index switch
    {
        0 => FullScreenMode.ExclusiveFullScreen,
        2 => FullScreenMode.Windowed,
        _ => FullScreenMode.FullScreenWindow,
    };

    private void SetWindowMode(int index) => Screen.SetResolution(Screen.width, Screen.height, ModeAt(index));

    private void SetResolution(int index)
    {
        if (index < 0 || index >= resolutions.Count) return;
        Screen.SetResolution(resolutions[index].x, resolutions[index].y, Screen.fullScreenMode);
    }

    // the screen's resolutions, each size once: 16:9 first, then the rest, biggest first; the window's own size is
    // always there
    private string[] ResolutionNames()
    {
        resolutions.Clear();
        foreach (Resolution r in Screen.resolutions)
        {
            Vector2Int v = new Vector2Int(r.width, r.height);
            if (!resolutions.Contains(v)) resolutions.Add(v);
        }
        Vector2Int now = new Vector2Int(Screen.width, Screen.height);
        if (!resolutions.Contains(now)) resolutions.Add(now);
        resolutions.Sort((a, b) =>
        {
            bool wideA = a.x * 9 == a.y * 16, wideB = b.x * 9 == b.y * 16;
            if (wideA != wideB) return wideA ? -1 : 1;
            return (b.x * b.y).CompareTo(a.x * a.y);
        });
        string[] names = new string[resolutions.Count];
        for (int i = 0; i < names.Length; i++) names[i] = resolutions[i].x + " x " + resolutions[i].y;
        return names;
    }

    private int CurrentResolution()
    {
        int i = resolutions.IndexOf(new Vector2Int(Screen.width, Screen.height));
        return Mathf.Max(0, i);
    }

    private void SliderRow(RectTransform page, string label, string key, float fallback)
    {
        MenuPanel.Row(page, label, null, out RectTransform c);
        MenuSlider.Create(c, PlayerPrefs.GetFloat(key, fallback), v => manager.SetVolume(key, v));
    }

    private void OnEnable()
    {
        UpdateButtons();
        if (tutorialsChip != null) SetText(tutorialsChip, "Show again");
        if (windowMode != null) windowMode.Set(WindowModeIndex(), false);
        if (resolution != null) resolution.Choices(ResolutionNames(), CurrentResolution());
    }

    private void Update() => UpdateButtons();

    // in a level Resume, with Restart and Main Menu once it has started; elsewhere (the main menu) Back
    private void UpdateButtons()
    {
        if (panel == null || resume == null) return;
        bool inLevel = GameManager.instance != null;
        bool started = inLevel && GameManager.instance.IsGameActive;
        int shown = (inLevel ? 1 : 0) | (started ? 2 : 0);
        if (shown == shownButtons) return;
        shownButtons = shown;
        resume.SetActive(inLevel);
        restart.SetActive(started);
        mainMenu.SetActive(started);
        back.SetActive(!inLevel);
        panel.LayoutButtons();
    }
}
