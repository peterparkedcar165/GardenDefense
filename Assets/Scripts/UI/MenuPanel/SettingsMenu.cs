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

        RectTransform gameplay = panel.Page(GameplayTab);
        MenuPanel.Row(gameplay, "Damage numbers", null, out RectTransform c);
        MenuToggle.Create(c, SettingsManager.ShowDamageIndicators, manager.OnDamageIndicatorsChanged);
        MenuPanel.Row(gameplay, "Healing numbers", null, out c);
        MenuToggle.Create(c, SettingsManager.ShowHealingIndicators, manager.OnHealingIndicatorsChanged);
        MenuPanel.Row(gameplay, "Status effect numbers", null, out c);
        MenuToggle.Create(c, SettingsManager.ShowStatusEffectIndicators, manager.OnStatusEffectIndicatorsChanged);
    }

    private void SliderRow(RectTransform page, string label, string key, float fallback)
    {
        MenuPanel.Row(page, label, null, out RectTransform c);
        MenuSlider.Create(c, PlayerPrefs.GetFloat(key, fallback), v => manager.SetVolume(key, v));
    }

    private void OnEnable() => UpdateButtons();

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
