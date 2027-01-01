using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{

    public static GameManager instance;
    public int SunCount;
    // cumulative totals for the current playthrough, read by the in-game info panel (G)
    public int totalSunGenerated;
    public int totalSunSpent;
    public int playerHealth;
    [SerializeField] private GameObject germinateBloomPrefab;
    [System.NonSerialized] public int playerMaxHealth = 200;
    public float BonusSunGain;
    public AudioSource audioSource;
    public AudioClip buttonClick, plantPlace, plantSelect;
    private bool paused = false;
    public float gameSpeed = 1f;
    // 3x between 2x and 4x (Tommy, 2026-12-19); 4x is for testing only, the released game tops out at 3x (Open Loops).
    // the starting speed setting names them in this order (GameSettings.SpeedNames)
    private float[] speeds = { 0.5f, 1f, 2f, 3f, 4f };
    private int speedIndex = 1; // starts at 1x
    public int currentWave = 0;

    protected void Awake()
    {
        instance = this;
        GerminateEffect.bloomPrefab = germinateBloomPrefab;
    }

    public void AddSun(int amount)
    {
        // solar loan: sun still owed is paid out of what comes in first
        int gained = FertilizerManager.PayDebtFrom(Mathf.RoundToInt(amount * (1 + BonusSunGain)));
        SunCount += gained;
        totalSunGenerated += gained;
        UpdateSun();
    }

    public bool SpendSun(int amount)
    {
        if (SunCount >= amount)
        {
            SunCount -= amount;
            totalSunSpent += amount;
            Debug.Log("Successfully spent: " + amount + " of suns");
            UpdateSun();
            return true;
        }
        Debug.Log("Not enough sun!");
        return false;
    }

    public void UpdateSun() => GameHUD.instance?.SetSun(SunCount);

    public void UpdateHealth()
    {
        if (playerHealth < 0) playerHealth = 0;
        GameHUD.instance?.SetHealth(playerHealth);
    }

    public void Damage(int damage)
    {
        playerHealth -= damage;
        Debug.Log("Player health: " + playerHealth);
        UpdateHealth();
        if (playerHealth <= 0)
        {
            GameOver();
        }
    }

    // set at 0 health. the game then stays stopped: unpausing, the speed buttons or closing the
    // settings panel no longer start time again (restart or leave the level instead)
    private bool gameOver;

    private void GameOver()
    {
        // once: a later leak (or a loss after the level was won) opens no second screen
        if (gameOver) return;
        Debug.Log("Game Over");
        gameOver = true;
        Time.timeScale = 0; // pauses game
        // the plants keep 25% of their exp, saved now, and the Game Over screen shows it (Tommy, 2026-11-29, GD - End
        // Screens Prompt)
        GameOverScreen.Show(ProceduralLevel.LoseLevel());
    }

    // a level over, won or lost: time stays stopped behind its end screen
    public bool IsLevelOver => gameOver;

    // a won level: time stops behind the Victory screen, as on a game over
    public void StopForVictory()
    {
        gameOver = true;
        Time.timeScale = 0f;
    }

    // the Garden Health bonus on a won level's exp (Tommy, 2026-11-29): +100% for a perfect garden, none below it (-50%
    // under 100 until 2027-01-01, Tommy: "remove the exp penalty for when garden health is under 100"). perfect is 200 or more whatever the maximum (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt: "perfect is
    // >200"), so the Garden Health bought in the nursery (225, 250) is a cushion. 180 since 2026-12-09 (Tommy: "let's make
    // the perfect score be 180 health rather than 200"), so a fresh garden can lose 20 and stay perfect. a level starting
    // under 180 is perfect when whole
    public const int PerfectGardenHealth = 180;
    public float GardenHealthExpShare =>
        playerHealth >= Mathf.Min(PerfectGardenHealth, playerMaxHealth) ? 1f : 0f;

    // leaving a level from its end screens: its menus closed, the fade on real time, time running again as the next
    // scene loads
    public void LeaveLevelTo(string scene)
    {
        paused = false;
        LoadoutSelectionUI.instance?.Hide();
        FertilizerSelectionUI.instance?.CloseForSceneExit();
        MulchDebugMenu.instance?.CloseForSceneExit();
        SceneTransition transition = FindAnyObjectByType<SceneTransition>();
        if (transition != null) transition.StartCoroutine(transition.FadeToScene(scene, () => Time.timeScale = 1f));
        else
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
        }
    }

    // the level after this one (Victory and Plant Growth's Next Level), when there is one in the build
    public static bool HasLevel(int level) => level > 0 && Application.CanStreamedLevelBeLoaded("Level" + level);

    public void StartLevel(int level)
    {
        if (SaveManager.instance != null) SaveManager.instance.selectedLevel = level;
        LoadoutSelectionUI.instance?.ResetUnlockedScroll();
        LeaveLevelTo("Level" + level);
    }

    public void PlaySound(AudioClip clip)
    {
        audioSource.PlayOneShot(clip);
    }

    // space works the start / pause / resume button like a click (Tommy, 2026-11-21): while it's
    // down the button shows pressed, and letting go presses it. a press that started while a menu
    // was open is ignored, and one released after a menu opened only lets the button back up
    private bool spaceHeld;

    // numpad plus or minus held down: the speed button shows pressed meanwhile
    private bool speedKeyHeld;

    // the canvas outlives this manager, so a level left with space (or a speed key) still down mustn't
    // leave the button stuck pressed
    private void OnDisable()
    {
        if (speedKeyHeld)
        {
            speedKeyHeld = false;
            GameHUD.instance?.HoldSpeedButton(false);
        }
        if (!spaceHeld) return;
        spaceHeld = false;
        GameHUD.instance?.HoldPauseButton(false);
    }

    // no menu covering the level (the settings, fertilizer pick, test menu, loadout; a confirm popup or a plant's Stats)
    public bool MenusClosed => SpaceAllowed && !ConfirmPopup.IsOpen && !PlantStatsWindow.IsOpen;

    private bool SpaceAllowed =>
        (SettingsManager.instance == null || !SettingsManager.instance.IsOpen)
        && (FertilizerSelectionUI.instance == null || !FertilizerSelectionUI.instance.IsOpen)
        && (MulchDebugMenu.instance == null || !MulchDebugMenu.instance.IsOpen)
        && (LoadoutSelectionUI.instance == null || !LoadoutSelectionUI.instance.IsOpen);

    private void Update()
    {
        // Space doesn't even press the pause button while a tutorial holds the pause
        // the start and pause key, Space unless rebound (KeyBindings)
        if (KeyBindings.Pressed(KeyAction.StartPause) && SpaceAllowed && !TutorialBlocksPause)
        {
            spaceHeld = true;
            GameHUD.instance?.HoldPauseButton(true);
        }
        if (spaceHeld && (KeyBindings.Released(KeyAction.StartPause) || !KeyBindings.Held(KeyAction.StartPause)))
        {
            spaceHeld = false;
            GameHUD.instance?.HoldPauseButton(false);
            if (SpaceAllowed) TogglePause();
        }

        // Enter is also the UI's Submit, which clicks the button last clicked while it stays selected (the speed button, an
        // upgrade): in a level, with no menu, popup or tutorial up, no button stays selected, so Enter only calls the next
        // wave (Tommy, 2026-12-19). a menu or popup that is open keeps its own
        UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
        if (IsGameActive && !gameOver && events != null && events.currentSelectedGameObject != null && MenusClosed
            && (TutorialManager.instance == null || !TutorialManager.instance.IsAnyTutorialActive))
            events.SetSelectedGameObject(null);

        // numpad plus and minus make the game faster and slower (Tommy, 2026-11-28), the speed button looking
        // pressed while either is held. only the numpad's own keys unless rebound (the main keyboard's Alt+- and
        // Alt+= are save cheats, SaveManager)
        bool speedKeys = IsGameActive && SpaceAllowed;
        if (speedKeys && KeyBindings.Pressed(KeyAction.Faster)) FasterSpeed();
        if (speedKeys && KeyBindings.Pressed(KeyAction.Slower)) SlowerSpeed();
        bool speedKeyDown = speedKeys && (KeyBindings.Held(KeyAction.Faster) || KeyBindings.Held(KeyAction.Slower));
        if (speedKeyDown != speedKeyHeld)
        {
            speedKeyHeld = speedKeyDown;
            GameHUD.instance?.HoldSpeedButton(speedKeyDown);
        }

        // the cheat M grants 99999 sun while in a level: M alone in the editor and development builds (Tommy, 2026-12-24),
        // Alt+M in a release build as every cheat (DebugKeys, Tommy 2026-12-19), so a player never gets it from one key
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool sunCheat = DebugKeys.PressedAltOrNot(Key.M);
#else
        bool sunCheat = DebugKeys.Pressed(Key.M);
#endif
        if (IsGameActive && sunCheat)
        {
            SunCount += 99999;
            UpdateSun();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // dev shortcut Alt+N opens the mulch, fertilizer and weather test menu while in a level. checked
        // here, not in MulchDebugMenu, because that script sits on its own panel, which is switched off
        // (so its Update doesn't run) whenever the panel is closed
        if (IsGameActive && DebugKeys.Pressed(Key.N)
            && MulchDebugMenu.instance != null && !MulchDebugMenu.instance.IsOpen)
            MulchDebugMenu.instance.Show();
#endif
    }

    // true once the player has ever unpaused - the level sits paused at wave 0 waiting for this,
    // so Space or the Pause/Resume button (labelled START until then) doubles as the start action
    public bool HasStarted { get; private set; }

    // paused by the start, pause and resume button or space (the level also sits paused before Start)
    public bool IsPaused => paused;

    // the player can't pause or resume while any tutorial is up (Tommy, 2026-11-29): only the tutorial resumes the game,
    // when it finishes (its onComplete) or, in the skill tutorial, when the skill is cast (AcornKnight.OnTargetConfirmed).
    // the one exception is Level1StartLevel's last page, which waits for this very action (Start, see
    // TutorialContent.Level1StartLevel) and is announced on the way
    public bool TutorialBlocksPause => TutorialManager.instance != null && TutorialManager.instance.IsAnyTutorialActive
        && !TutorialManager.instance.IsWaitingForEvent(TutorialEvents.ClickStartLevelButton);

    public void TogglePause()
    {
        if (TutorialBlocksPause) return;
        TutorialManager.instance?.NotifyEvent(TutorialEvents.ClickStartLevelButton);
        SetPause(!paused);
    }

    public void SetPause(bool value)
    {
        paused = value;
        if (!paused) HasStarted = true;
        Time.timeScale = paused || gameOver ? 0f : gameSpeed;
        GameHUD.instance?.SetPauseButton(paused, HasStarted);
    }

    // the game speeds the speed button and the numpad keys step through, slowest first (its tooltip lists them)
    public System.Collections.Generic.IReadOnlyList<float> Speeds => speeds;

    // the speed button: a left click goes to the next speed, a right click (SpeedButtonRightClick) back, both
    // wrapping round
    public void ToggleSpeed() => SetSpeedIndex((speedIndex + 1) % speeds.Length);
    public void DecreaseSpeed() => SetSpeedIndex((speedIndex - 1 + speeds.Length) % speeds.Length);

    // numpad plus and minus: one speed faster or slower, stopping at the fastest and the slowest (a key that means
    // faster never drops to the slowest)
    public void FasterSpeed() => SetSpeedIndex(Mathf.Min(speedIndex + 1, speeds.Length - 1));
    public void SlowerSpeed() => SetSpeedIndex(Mathf.Max(speedIndex - 1, 0));

    private void SetSpeedIndex(int index)
    {
        speedIndex = index;
        gameSpeed = speeds[speedIndex];
        if (!paused && !gameOver) Time.timeScale = gameSpeed;
        GameHUD.instance?.SetSpeedButton(gameSpeed);
    }

    public bool IsGameActive { get; private set; }

    public void InitiateLevel(int sunCount, int health)
    {
        IsGameActive = true;
        HasStarted = false;
        gameOver = false;
        SunCount = sunCount;
        totalSunGenerated = 0;
        totalSunSpent = 0;
        playerMaxHealth = health;
        playerHealth = playerMaxHealth;
        UpdateSun();
        UpdateHealth();
        // the settings' starting game speed (Tommy, 2026-11-30, GD - Settings Menu Prompt), 1x unless changed
        SetSpeedIndex(Mathf.Clamp(GameSettings.StartSpeedIndex, 0, speeds.Length - 1));
        PersistentCanvas.instance?.Show();
        PlantBar.instance?.Clear();
        SetPause(true);
        LoadoutSelectionUI.instance?.Show();
    }

    public void OnLoadoutConfirmed()
    {
        PlantBar.instance?.Build();
        FertilizerSelectionUI.instance?.Show();
    }

    // Game Over's Restart: the level played again behind the scene fade, its end screen fading out with the rest
    // (Tommy, 2026-11-29); time stays stopped until it reloads
    public void RestartLevelFaded()
    {
        paused = false;
        SceneTransition transition = FindAnyObjectByType<SceneTransition>();
        if (transition != null) transition.StartCoroutine(transition.FadeToReload(() => Time.timeScale = 1f));
        else Restart();
    }

    public void Restart()
    {
        Debug.Log($"[Restart] Sun: {SunCount} | Health: {playerHealth}");
        Time.timeScale = 1f;
        paused = false;
        SceneTransition.ReloadActiveScene();
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        paused = false;
        LoadoutSelectionUI.instance?.Hide();
        FertilizerSelectionUI.instance?.CloseForSceneExit();
        MulchDebugMenu.instance?.CloseForSceneExit();
        SceneManager.LoadScene("MainMenu");
    }

}
