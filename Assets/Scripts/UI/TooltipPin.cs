using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Left Alt keeps the tooltip that's up open after the pointer leaves what it's about (Tommy, 2026-12-30: "allow the player
// to press Left ALT to keep it open despite not hovering over the respective area"), so its highlighted words can be
// hovered (KeywordTip). a tooltip offers itself while it's shown; while it's kept it isn't hidden, nothing else is shown in
// its place, and it takes the pointer from what lies under it. Left Alt again or Escape lets it go (Claude's pick): then it
// goes, unless the pointer is back on what it's about. one is kept at a time
public class TooltipPin : MonoBehaviour
{
    private static TooltipPin instance;
    private static object owner;
    private static GameObject panel;
    private static Action changed;
    private static bool kept;
    private static int escapedFrame = -1;
    // the panel's own graphic, made to take the pointer while it's kept
    private static Graphic face;
    private static bool faceTook;

    private static bool Kept => kept && panel != null && panel.activeInHierarchy;

    // who shows what; onChange runs when Left Alt starts to keep it and when it's let go
    public static void Offer(object who, GameObject what, Action onChange)
    {
        if (kept && !Kept) Forget();
        if (kept && owner != who) return;
        owner = who;
        panel = what;
        changed = onChange;
        if (instance != null) return;
        GameObject go = new GameObject("Tooltip Pin");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TooltipPin>();
    }

    // it isn't shown any more
    public static void Withdraw(object who)
    {
        if (owner == who && !kept) Forget();
    }

    // what it's about is gone: it can go too, kept or not. the owner hides it
    public static void Drop(object who)
    {
        if (owner == who) Forget();
    }

    public static bool Keeps(object who) => Kept && owner == who;
    public static bool KeepsOther(object who) => Kept && owner != who;
    // this is on the kept tooltip
    public static bool KeepsAround(Component c) => Kept && c != null && c.transform.IsChildOf(panel.transform);

    // the line under a tooltip that can be kept, in the Shift hint's look (Plant.ShiftHint); the words are Claude's
    public static string Hint(object who) =>
        KeepsOther(who) ? "" : Kept ? "<color=grey>[Press LEFT ALT to close]</color>" : "<color=grey>[Press LEFT ALT to keep open]</color>";

    // Escape lets the kept tooltip go and does nothing else, unless something is open over it
    private static bool TakesEscape => Kept && !ConfirmPopup.BlocksEscape && !KeyBindings.BlocksEscape && !PlantStatsWindow.BlocksEscape
        && !(SettingsManager.instance != null && SettingsManager.instance.IsOpen);

    public static bool BlocksEscape => TakesEscape || escapedFrame == Time.frameCount;

    private void Update()
    {
        if (kept && !Kept) { Forget(); return; }
        Keyboard kb = Keyboard.current;
        if (kb == null || owner == null || panel == null || !panel.activeInHierarchy) return;
        if (kb.leftAltKey.wasPressedThisFrame)
        {
            if (kept) Release();
            else Keep();
        }
        else if (kept && kb.escapeKey.wasPressedThisFrame && TakesEscape)
        {
            escapedFrame = Time.frameCount;
            Release();
        }
    }

    private static void Keep()
    {
        kept = true;
        face = panel.GetComponent<Graphic>();
        if (face != null)
        {
            faceTook = face.raycastTarget;
            face.raycastTarget = true;
        }
        changed?.Invoke();
    }

    private static void Release()
    {
        kept = false;
        GiveBack();
        changed?.Invoke();
    }

    private static void GiveBack()
    {
        if (face != null) face.raycastTarget = faceTook;
        face = null;
    }

    private static void Forget()
    {
        kept = false;
        GiveBack();
        owner = null;
        panel = null;
        changed = null;
    }
}
