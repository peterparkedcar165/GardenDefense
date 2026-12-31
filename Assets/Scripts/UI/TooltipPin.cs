using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// holding Left Alt keeps the tooltip that's up open after the pointer leaves what it's about (Tommy, 2026-12-30: "allow the
// player to press Left ALT to keep it open despite not hovering over the respective area", then "make it a HOLD instead of a
// press"), so its highlighted words can be hovered (KeywordTip). a tooltip offers itself while it's shown; while it's kept
// it isn't hidden, nothing else is shown in its place, and it takes the pointer from what lies under it. let go of Left Alt
// and it goes, unless the pointer is back on what it's about. one is kept at a time, and no tooltip says any of this (Tommy:
// "remove the PRESS LEFT ALT tooltip")
public class TooltipPin : MonoBehaviour
{
    private static TooltipPin instance;
    private static object owner;
    private static GameObject panel;
    private static Action letGo;
    private static bool kept;
    // the panel's own graphic, made to take the pointer while it's kept
    private static Graphic face;
    private static bool faceTook;

    private static bool Kept => kept && panel != null && panel.activeInHierarchy;

    // who shows what; onLetGo runs when Left Alt lets it go
    public static void Offer(object who, GameObject what, Action onLetGo)
    {
        if (kept && !Kept) Forget();
        if (kept && owner != who) return;
        owner = who;
        panel = what;
        letGo = onLetGo;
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

    private void Update()
    {
        if (kept && !Kept) { Forget(); return; }
        if (owner == null || panel == null || !panel.activeInHierarchy) return;
        bool held = Keyboard.current != null && Keyboard.current.leftAltKey.isPressed;
        if (held && !kept) Keep();
        else if (!held && kept) Release();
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
    }

    private static void Release()
    {
        kept = false;
        GiveBack();
        letGo?.Invoke();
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
        letGo = null;
    }
}
