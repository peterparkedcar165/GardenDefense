using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// every action the player can rebind
public enum KeyAction
{
    StartPause, CastSkill, Faster, Slower, FlowerPot, WaterPot, CallNextWave,
    Select1, Select2, Select3, Select4, Select5, Select6, Select7, Select8,
    Cycle1, Cycle2, Cycle3, Cycle4, Cycle5, Cycle6, Cycle7, Cycle8,
    // Discoveries' Back to button, the page a word or a chip was opened from (Tommy, 2026-11-30: a hotkey, nothing set yet)
    DiscoveriesBack,
    // the Auto Cast button (Tommy, 2026-12-24, GD - Auto Cast Prompt)
    ToggleAutoCast,
}

// the one place that holds each action's key (Tommy, 2026-11-30, GD - Settings Menu Prompt), saved in PlayerPrefs; every
// script asks here instead of reading a key itself. Esc (settings, deselect) and the mouse stay fixed, and so do the
// camera's WASD and the G info panel, which the menu doesn't list. a key given to an action another already has swaps
// the two
public static class KeyBindings
{
    public static event Action Changed;

    private static readonly Dictionary<KeyAction, Key> defaults = new Dictionary<KeyAction, Key>
    {
        { KeyAction.StartPause, Key.Space },
        { KeyAction.CastSkill, Key.Q },
        { KeyAction.Faster, Key.NumpadPlus },
        { KeyAction.Slower, Key.NumpadMinus },
        { KeyAction.FlowerPot, Key.F },
        // E, easy to reach from WASD (Tommy, 2026-12-19: off W, which also moves the camera up; E is Claude's pick)
        { KeyAction.WaterPot, Key.E },
        // Enter (Tommy, 2026-12-19; nothing set before), the numpad's Enter too (AliasOf)
        { KeyAction.CallNextWave, Key.Enter },
        { KeyAction.Select1, Key.Digit1 }, { KeyAction.Select2, Key.Digit2 }, { KeyAction.Select3, Key.Digit3 }, { KeyAction.Select4, Key.Digit4 },
        { KeyAction.Select5, Key.Digit5 }, { KeyAction.Select6, Key.Digit6 }, { KeyAction.Select7, Key.Digit7 }, { KeyAction.Select8, Key.Digit8 },
        { KeyAction.Cycle1, Key.F1 }, { KeyAction.Cycle2, Key.F2 }, { KeyAction.Cycle3, Key.F3 }, { KeyAction.Cycle4, Key.F4 },
        { KeyAction.Cycle5, Key.F5 }, { KeyAction.Cycle6, Key.F6 }, { KeyAction.Cycle7, Key.F7 }, { KeyAction.Cycle8, Key.F8 },
        { KeyAction.DiscoveriesBack, Key.None },
        // R, free in every default (the prompt's pick, 2026-12-24); an R a player already gave another action stays theirs
        // and this one starts with no key (Load)
        { KeyAction.ToggleAutoCast, Key.R },
    };

    private static readonly Dictionary<KeyAction, Key> keys = new Dictionary<KeyAction, Key>();

    // the cheat and debug keys need Alt held (DebugKeys, Tommy 2026-12-19), so every key but Alt can go to an action, and
    // while Alt is held no action starts

    // a saved key still on a default that moved (2026-12-19: Water Pot from W, Call Next Wave from none) moves with it,
    // once; a key the player picked stays
    private const string MovedDefaultsKey = "Keys.MovedDefaults.2026-12-19";

    public static KeyAction Select(int slot) => KeyAction.Select1 + slot;
    public static KeyAction Cycle(int slot) => KeyAction.Cycle1 + slot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        keys.Clear();
        foreach (KeyValuePair<KeyAction, Key> d in defaults)
        {
            int saved = PlayerPrefs.GetInt(PrefKey(d.Key), (int)d.Value);
            keys[d.Key] = Enum.IsDefined(typeof(Key), saved) ? (Key)saved : d.Value;
        }

        if (PlayerPrefs.GetInt(MovedDefaultsKey, 0) == 0)
        {
            // W is the camera's up, so a Water Pot left on W gets E, or no key when another action has E
            if (keys[KeyAction.WaterPot] == Key.W) MoveSaved(KeyAction.WaterPot, Key.E, Key.None);
            if (keys[KeyAction.CallNextWave] == Key.None) MoveSaved(KeyAction.CallNextWave, Key.Enter, Key.None);
            PlayerPrefs.SetInt(MovedDefaultsKey, 1);
            PlayerPrefs.Save();
        }

        // an action still on its default whose key the player gave another action has no key, so one key never does two
        // things (a default that changed since they picked it)
        foreach (KeyValuePair<KeyAction, Key> d in defaults)
        {
            if (PlayerPrefs.HasKey(PrefKey(d.Key)) || keys[d.Key] == Key.None) continue;
            foreach (KeyValuePair<KeyAction, Key> other in defaults)
                if (other.Key != d.Key && PlayerPrefs.HasKey(PrefKey(other.Key)) && keys[other.Key] == keys[d.Key])
                {
                    keys[d.Key] = Key.None;
                    break;
                }
        }
    }

    // gives a saved action its new key, or fallback when another action already has that key
    private static void MoveSaved(KeyAction action, Key key, Key fallback)
    {
        foreach (KeyValuePair<KeyAction, Key> other in keys)
            if (other.Key != action && other.Value == key) { key = fallback; break; }
        keys[action] = key;
        PlayerPrefs.SetInt(PrefKey(action), (int)key);
    }

    private static string PrefKey(KeyAction action) => "Key." + action;

    public static Key Get(KeyAction action)
    {
        if (keys.Count == 0) Load();
        return keys.TryGetValue(action, out Key k) ? k : Key.None;
    }

    // the new key for an action; the action that had it gets this one's old key
    public static void Set(KeyAction action, Key key)
    {
        if (keys.Count == 0) Load();
        Key old = Get(action);
        if (key != Key.None)
            foreach (KeyAction other in new List<KeyAction>(keys.Keys))
                if (other != action && keys[other] == key)
                {
                    keys[other] = old;
                    PlayerPrefs.SetInt(PrefKey(other), (int)old);
                }
        keys[action] = key;
        PlayerPrefs.SetInt(PrefKey(action), (int)key);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // Alt is the cheats' key (DebugKeys), so no action can take it
    public static bool CanBind(Key key) =>
        key != Key.None && key != Key.Escape && key != Key.LeftAlt && key != Key.RightAlt;

    // the menu is waiting for a key: no action answers to it meanwhile, nor on the frame it got one
    private static bool listening;
    private static int listenEndedFrame = -1;

    public static bool Listening => listening;
    public static bool BlocksEscape => listening || listenEndedFrame == Time.frameCount;

    public static void StartListening() => listening = true;

    public static void StopListening()
    {
        listening = false;
        listenEndedFrame = Time.frameCount;
    }

    private static KeyControl Control(KeyAction action)
    {
        if (listening || listenEndedFrame == Time.frameCount) return null;
        Keyboard kb = Keyboard.current;
        Key key = Get(action);
        return kb == null || key == Key.None ? null : kb[key];
    }

    // the numpad's Enter does what Enter does, unless an action has it of its own
    private static KeyControl AliasControl(KeyAction action)
    {
        if (listening || listenEndedFrame == Time.frameCount) return null;
        Keyboard kb = Keyboard.current;
        if (kb == null || Get(action) != Key.Enter) return null;
        foreach (Key k in keys.Values)
            if (k == Key.NumpadEnter) return null;
        return kb[Key.NumpadEnter];
    }

    // a press with Alt held is a cheat's (DebugKeys), never an action's too
    public static bool Pressed(KeyAction action)
    {
        if (DebugKeys.AltHeld) return false;
        KeyControl k = Control(action), alias = AliasControl(action);
        return (k != null && k.wasPressedThisFrame) || (alias != null && alias.wasPressedThisFrame);
    }

    public static bool Released(KeyAction action)
    {
        KeyControl k = Control(action), alias = AliasControl(action);
        return (k != null && k.wasReleasedThisFrame) || (alias != null && alias.wasReleasedThisFrame);
    }

    public static bool Held(KeyAction action)
    {
        KeyControl k = Control(action), alias = AliasControl(action);
        return (k != null && k.isPressed) || (alias != null && alias.isPressed);
    }

    // a key's name on the key caps and in the hints
    public static string Name(Key key)
    {
        if (key == Key.None) return "Not Set";
        if (key >= Key.Digit1 && key <= Key.Digit9) return ((int)(key - Key.Digit1) + 1).ToString();
        if (key == Key.Digit0) return "0";
        if (key >= Key.Numpad0 && key <= Key.Numpad9) return "Num " + (int)(key - Key.Numpad0);
        return key switch
        {
            Key.NumpadPlus => "Num +",
            Key.NumpadMinus => "Num -",
            Key.NumpadMultiply => "Num *",
            Key.NumpadDivide => "Num /",
            Key.NumpadEnter => "Num Enter",
            Key.NumpadPeriod => "Num .",
            Key.LeftShift => "L Shift",
            Key.RightShift => "R Shift",
            Key.LeftCtrl => "L Ctrl",
            Key.RightCtrl => "R Ctrl",
            Key.LeftAlt => "L Alt",
            Key.RightAlt => "R Alt",
            Key.Backquote => "`",
            Key.Minus => "-",
            Key.Equals => "=",
            Key.LeftBracket => "[",
            Key.RightBracket => "]",
            Key.Semicolon => ";",
            Key.Quote => "'",
            Key.Comma => ",",
            Key.Period => ".",
            Key.Slash => "/",
            Key.Backslash => "\\",
            Key.UpArrow => "Up",
            Key.DownArrow => "Down",
            Key.LeftArrow => "Left",
            Key.RightArrow => "Right",
            Key.PageUp => "Page Up",
            Key.PageDown => "Page Down",
            Key.CapsLock => "Caps Lock",
            _ => key.ToString(),
        };
    }

    public static string Name(KeyAction action) => Name(Get(action));

    // a text written for the default keys with the player's own (the tutorials' "press Space", "Press 1" and "press F")
    public static string InText(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        string space = Name(KeyAction.StartPause), one = Name(KeyAction.Select1), pot = Name(KeyAction.FlowerPot);
        if (space != "Space") s = s.Replace("ress <b>Space</b>", "ress <b>" + space + "</b>");
        if (one != "1") s = s.Replace("ress <b>1</b>", "ress <b>" + one + "</b>");
        if (pot != "F") s = s.Replace("ress <b>F</b>", "ress <b>" + pot + "</b>");
        s = SubstituteSlotTokens(s);
        return s;
    }

    // "{slot:PlantName}" becomes the Select key for whichever loadout slot holds that plant - lets
    // a tutorial page for a plant whose slot isn't known at write time (every plant other than the
    // Acorn Knight) still say "or press 2" / "or press 3" dynamically. only resolved while PlantBar
    // exists (in a level); elsewhere the token substitutes to an empty string
    private static string SubstituteSlotTokens(string s)
    {
        const string token = "{slot:";
        int i = s.IndexOf(token);
        if (i < 0) return s;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        int start = 0;
        while (i >= 0)
        {
            sb.Append(s, start, i - start);
            int end = s.IndexOf('}', i + token.Length);
            if (end < 0) { start = i; break; }
            string plantName = s.Substring(i + token.Length, end - i - token.Length);
            sb.Append(PlantBar.instance != null ? PlantBar.instance.SlotKeyName(plantName) : "");
            start = end + 1;
            i = s.IndexOf(token, start);
        }
        sb.Append(s, start, s.Length - start);
        return sb.ToString();
    }
}
