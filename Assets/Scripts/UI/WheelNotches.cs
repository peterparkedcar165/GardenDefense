using UnityEngine;
using UnityEngine.InputSystem;

// the mouse wheel in notches (2026-12-24): the Input System (1.19 here) gives 1 a notch by default (its uniform scroll delta),
// or the platform's own range when a project asks for it (120 a notch on Windows). Plant Growth's scrolling read it as 120 a
// notch, so each notch moved 120 times less than its setting said
public static class WheelNotches
{
    public static float PerNotch =>
        InputSystem.settings != null &&
        InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
        (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor)
            ? 120f : 1f;

    // this frame's wheel (and sideways trackpad) movement, in notches
    public static Vector2 Read()
    {
        Mouse mouse = Mouse.current;
        return mouse != null ? mouse.scroll.ReadValue() / PerNotch : Vector2.zero;
    }
}
