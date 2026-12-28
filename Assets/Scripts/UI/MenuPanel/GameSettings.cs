using System;
using UnityEngine;

// the settings menu's own settings beyond the volumes and the indicator numbers (Tommy, 2026-11-30, GD - Settings Menu
// Prompt), kept in PlayerPrefs. read anywhere; Changed fires after any of them changes. window mode and resolution are
// not here: Unity keeps those itself between runs
public static class GameSettings
{
    public static event Action Changed;

    // audio
    public static bool MuteInBackground { get; private set; } = true;

    // display
    public static bool VSync { get; private set; } = true;
    public static readonly int[] FrameRates = { 30, 60, 120, 144, -1 };
    public static readonly string[] FrameRateNames = { "30", "60", "120", "144", "No limit" };
    public static int FrameRateIndex { get; private set; } = 1;
    // 0 to 1, 0.5 leaves the screen as it is
    public static float Brightness { get; private set; } = 0.5f;

    // gameplay
    public static readonly string[] SpeedNames = { "0.5x", "1x", "2x", "3x", "4x" };
    // into GameManager's speeds (0.5, 1, 2, 3, 4)
    public static int StartSpeedIndex { get; private set; } = 1;
    // the starting speed is saved under its own key since 3x came in (2026-12-19): the old key's index 3 was 4x, so a
    // setting saved before then is moved over once, 4x staying 4x
    private const string StartSpeedKey = "StartingGameSpeed2";
    private const string OldStartSpeedKey = "StartingGameSpeed";
    public static bool ConfirmUproot { get; private set; }
    public static bool PauseOnLostFocus { get; private set; } = true;
    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): plants cast their skills by themselves (AutoCaster). on for a
    // new player, kept between levels and sessions; the Auto Cast button and its key flip it. casting by hand works either way
    public static bool AutoCast { get; private set; } = true;

    // accessibility
    public static bool ColourBlind { get; private set; }
    // the thin line round every plant and insect (FriendFoeOutlines), on for a new player
    public static bool FriendFoeOutlines { get; private set; } = true;
    public static bool LargeText { get; private set; }
    public static bool ReduceFlashing { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        MuteInBackground = PlayerPrefs.GetInt("MuteInBackground", 1) == 1;
        VSync = PlayerPrefs.GetInt("VSync", 1) == 1;
        FrameRateIndex = Mathf.Clamp(PlayerPrefs.GetInt("FrameRateLimit", 1), 0, FrameRates.Length - 1);
        Brightness = Mathf.Clamp01(PlayerPrefs.GetFloat("Brightness", 0.5f));
        if (!PlayerPrefs.HasKey(StartSpeedKey) && PlayerPrefs.HasKey(OldStartSpeedKey))
        {
            int old = PlayerPrefs.GetInt(OldStartSpeedKey, 1);
            PlayerPrefs.SetInt(StartSpeedKey, old >= 3 ? 4 : Mathf.Max(0, old));
            PlayerPrefs.Save();
        }
        StartSpeedIndex = Mathf.Clamp(PlayerPrefs.GetInt(StartSpeedKey, 1), 0, SpeedNames.Length - 1);
        ConfirmUproot = PlayerPrefs.GetInt("ConfirmUproot", 0) == 1;
        PauseOnLostFocus = PlayerPrefs.GetInt("PauseOnLostFocus", 1) == 1;
        AutoCast = PlayerPrefs.GetInt("AutoCast", 1) == 1;
        ColourBlind = PlayerPrefs.GetInt("ColourBlindColours", 0) == 1;
        FriendFoeOutlines = PlayerPrefs.GetInt("FriendFoeOutlines", 1) == 1;
        LargeText = PlayerPrefs.GetInt("LargeText", 0) == 1;
        ReduceFlashing = PlayerPrefs.GetInt("ReduceFlashing", 0) == 1;
        ApplyFrameRate();
        ApplyRunInBackground();
        ScreenBrightness.Apply();
    }

    private static void Save(string key, bool value) { PlayerPrefs.SetInt(key, value ? 1 : 0); PlayerPrefs.Save(); Changed?.Invoke(); }
    private static void Save(string key, int value) { PlayerPrefs.SetInt(key, value); PlayerPrefs.Save(); Changed?.Invoke(); }

    public static void SetMuteInBackground(bool on) { MuteInBackground = on; Save("MuteInBackground", on); }

    public static void SetVSync(bool on) { VSync = on; ApplyFrameRate(); Save("VSync", on); }
    public static void SetFrameRate(int index) { FrameRateIndex = index; ApplyFrameRate(); Save("FrameRateLimit", index); }

    public static void SetBrightness(float value)
    {
        Brightness = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat("Brightness", Brightness);
        ScreenBrightness.Apply();
        Changed?.Invoke();
    }

    public static void SetStartSpeed(int index) { StartSpeedIndex = index; Save(StartSpeedKey, index); }
    public static void SetConfirmUproot(bool on) { ConfirmUproot = on; Save("ConfirmUproot", on); }
    public static void SetPauseOnLostFocus(bool on) { PauseOnLostFocus = on; ApplyRunInBackground(); Save("PauseOnLostFocus", on); }
    public static void SetAutoCast(bool on) { AutoCast = on; Save("AutoCast", on); }

    public static void SetColourBlind(bool on) { ColourBlind = on; Save("ColourBlindColours", on); }
    public static void SetFriendFoeOutlines(bool on) { FriendFoeOutlines = on; Save("FriendFoeOutlines", on); }
    public static void SetLargeText(bool on) { LargeText = on; Save("LargeText", on); }
    public static void SetReduceFlashing(bool on) { ReduceFlashing = on; Save("ReduceFlashing", on); }

    // vsync on: one frame a screen refresh and no limit of its own; off: the frame rate limit
    private static void ApplyFrameRate()
    {
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        Application.targetFrameRate = VSync ? -1 : FrameRates[FrameRateIndex];
    }

    // Pause on lost focus (Tommy, 2026-12-02, on unless turned off): the whole game stands still while its window has no
    // focus (insects, timers, the mulch drops' clocks, clouds, weather, every animation) and goes on where it was once the
    // window has focus again. a build does it by not running in the background. the editor keeps play mode running in the
    // background whatever runInBackground says, so clicking away from Unity pauses nothing there (Tommy, 2026-12-07)
    private static void ApplyRunInBackground() => Application.runInBackground = !PauseOnLostFocus;
}
