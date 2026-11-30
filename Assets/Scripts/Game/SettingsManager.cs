using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;


public class SettingsManager : MonoBehaviour
{
    public static SettingsManager instance;

    [SerializeField] private AudioMixer audioMixer;
    // the old menu (sliders, toggles, Restart and Main Menu) is still in the prefab but stays hidden: the menu is
    // SettingsMenu since 2026-11-30, built in code on Tommy's menu panel
    [SerializeField] private GameObject settingsPanel;

    private SettingsMenu menu;

    public bool IsOpen => menu != null && menu.gameObject.activeSelf;

    // the volumes' PlayerPrefs keys, also the mixer's parameter names
    public const string MasterKey = "MasterVolume", MusicKey = "MusicVolume", GameKey = "GameVolume", AmbientKey = "AmbientVolume";

    // read statically by DamageIndicator/HealIndicator/StatusIndicator.Spawn, so they don't need
    // a SettingsManager reference of their own - default true (indicators on) if no save exists
    // yet, or if this runs before SettingsManager.Start for any reason
    public static bool ShowDamageIndicators = true;
    public static bool ShowHealingIndicators = true;
    public static bool ShowStatusEffectIndicators = true;

    private void Awake()
    {
        if (instance != null) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        menu = SettingsMenu.Build(this);
    }

    private void Update()
    {
        if (menu == null) return;
        // everything below only matters on an escape press, so the checks (the scene name ones
        // make a new string each) only run on that frame
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;

        // true if targeting was active (about to be cancelled) or was already cancelled this frame.
        // covers both orderings of Update() between this script and SkillTargetingManager, so an
        // escape press that closes a skill's targeting never also opens the settings panel
        bool skillCancelled = SkillTargetingManager.instance != null &&
            (SkillTargetingManager.instance.IsTargeting || SkillTargetingManager.instance.WasCancelledThisFrame ||
             SkillTargetingManager.instance.IsPlantTargeting || SkillTargetingManager.instance.WasPlantCancelledThisFrame ||
             SkillTargetingManager.instance.IsDeadTileTargeting);
        bool loadoutOpen = LoadoutSelectionUI.instance != null && LoadoutSelectionUI.instance.IsOpen;
        bool fertilizerOpen = FertilizerSelectionUI.instance != null && FertilizerSelectionUI.instance.IsOpen;
        bool mulchOpen = MulchDebugMenu.instance != null && MulchDebugMenu.instance.IsOpen;
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        bool inEncyclopedia = sceneName == "Encyclopedia";
        bool inLevelSelector = sceneName == "LevelSelector";
        bool inShop = sceneName == "Shop";
        bool inSkillTree = sceneName == "SkillTree";
        // a level's end screen has its own buttons (Tommy, 2026-11-29): no settings over it
        bool levelOver = GameManager.instance != null && GameManager.instance.IsLevelOver;
        if (!skillCancelled && !ConfirmPopup.BlocksEscape && !KeyBindings.BlocksEscape && !NurseryMenu.BlocksEscape && !PlantStatsWindow.BlocksEscape && !loadoutOpen && !fertilizerOpen && !mulchOpen && !inEncyclopedia && !inLevelSelector && !inShop && !inSkillTree && !levelOver && !SceneTransition.IsTransitioning && !TutorialManager.BlocksEscape)
        {
            bool isOpen = !IsOpen;
            menu.gameObject.SetActive(isOpen);
            if (GameManager.instance != null)
                GameManager.instance.SetPause(isOpen);
        }
    }

    // Mute in the background (Tommy, 2026-11-30, on unless turned off): every sound silent while the game's window
    // doesn't have focus, back with it
    private void OnApplicationFocus(bool focus)
    {
        AudioListener.volume = !focus && GameSettings.MuteInBackground ? 0f : 1f;
    }

    public void Open()
    {
        if (menu == null) return;
        menu.gameObject.SetActive(true);
        if (GameManager.instance != null)
            GameManager.instance.SetPause(true);
    }

    public void Close()
    {
        if (menu == null) return;
        menu.gameObject.SetActive(false);
        // Don't touch pause state here , caller is responsible
        // (e.g. loadout/fertilizer screens manage pause themselves)
    }

    // the menu's Resume: closes it as escape would. over the loadout screen the game stays paused, as the loadout
    // screen keeps it so itself
    public void Resume()
    {
        Close();
        bool loadoutOpen = LoadoutSelectionUI.instance != null && LoadoutSelectionUI.instance.IsOpen;
        bool fertilizerOpen = FertilizerSelectionUI.instance != null && FertilizerSelectionUI.instance.IsOpen;
        if (!loadoutOpen && !fertilizerOpen && GameManager.instance != null)
            GameManager.instance.SetPause(false);
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        Close();
        if (GameManager.instance != null)
            GameManager.instance.Restart();
        else
            SceneTransition.ReloadActiveScene();
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        Close();
        LoadoutSelectionUI.instance?.Hide();
        FertilizerSelectionUI.instance?.CloseForSceneExit();
        MulchDebugMenu.instance?.CloseForSceneExit();
        SceneTransition transition = FindAnyObjectByType<SceneTransition>();
        if (transition != null)
            transition.StartCoroutine(transition.FadeToScene("MainMenu"));
        else
            SceneManager.LoadScene("MainMenu");
    }

    private void Start()
    {
        SetVolume(MasterKey, PlayerPrefs.GetFloat(MasterKey, 1f), false);
        SetVolume(MusicKey, PlayerPrefs.GetFloat(MusicKey, 0.1f), false);
        SetVolume(GameKey, PlayerPrefs.GetFloat(GameKey, 1f), false);
        SetVolume(AmbientKey, PlayerPrefs.GetFloat(AmbientKey, 1f), false);
    }

    // the indicator settings, read before any Start so the menu's toggles show them
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadIndicators()
    {
        ShowDamageIndicators       = PlayerPrefs.GetInt("ShowDamageIndicators", 1) == 1;
        ShowHealingIndicators      = PlayerPrefs.GetInt("ShowHealingIndicators", 1) == 1;
        ShowStatusEffectIndicators = PlayerPrefs.GetInt("ShowStatusEffectIndicators", 1) == 1;
    }

    public void OnDamageIndicatorsChanged(bool value)
    {
        ShowDamageIndicators = value;
        PlayerPrefs.SetInt("ShowDamageIndicators", value ? 1 : 0);
    }

    public void OnHealingIndicatorsChanged(bool value)
    {
        ShowHealingIndicators = value;
        PlayerPrefs.SetInt("ShowHealingIndicators", value ? 1 : 0);
    }

    public void OnStatusEffectIndicatorsChanged(bool value)
    {
        ShowStatusEffectIndicators = value;
        PlayerPrefs.SetInt("ShowStatusEffectIndicators", value ? 1 : 0);
    }

    // a volume slider's value (0 to 1) to the mixer and PlayerPrefs; key is both the PlayerPrefs key and the mixer's
    // parameter
    public void SetVolume(string key, float value) => SetVolume(key, value, true);

    private void SetVolume(string key, float value, bool save)
    {
        if (audioMixer != null) audioMixer.SetFloat(key, Mathf.Log10(Mathf.Max(value, 0.0001f)) * 20f);
        if (save) PlayerPrefs.SetFloat(key, value);
    }
}
