using UnityEngine.InputSystem;

// every cheat and debug key works only with Alt held, left or right (Tommy, 2026-12-19): Alt+U, Alt+0 and so on, the key
// alone does nothing, so players can bind those keys to actions. a later cheat asks here too, so it gets the same rule.
// while Alt is held no rebindable action starts (KeyBindings.Pressed), so Alt+1 is never also plant 1. not while the
// settings menu waits for a key. where each one works (every build, or the editor and development builds) stays as it
// was, set by its own script. one exception: the sun cheat M works without Alt in the editor and development builds
// (Tommy, 2026-12-24, PressedAltOrNot); a release build still needs Alt+M
public static class DebugKeys
{
    public static bool AltHeld
    {
        get
        {
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
        }
    }

    public static bool Pressed(Key key)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || key == Key.None || KeyBindings.Listening || !AltHeld) return false;
        return kb[key].wasPressedThisFrame;
    }

    // the key with Alt or without, for a cheat Tommy wants on one key: the sun cheat M, in the editor and development
    // builds only (Tommy, 2026-12-24; a release build keeps Alt+M, so a player never gets it from one key). still not while
    // the settings menu waits for a key
    public static bool PressedAltOrNot(Key key)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || key == Key.None || KeyBindings.Listening) return false;
        return kb[key].wasPressedThisFrame;
    }
}
