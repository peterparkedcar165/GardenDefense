using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

// the settings' Text size Large (Tommy, 2026-11-30, GD - Settings Menu Prompt): every text under this object drawn at 1.5
// times its own size, the game font at 3x instead of 2x, and back to its own size at Normal. so far on the settings menu
// and the plant info panel (the tooltips scale their own base size). a text that no longer fits its box is written to
// the console once, so the screens that don't fit can be listed before Large goes anywhere else
public class LargeTextScaler : MonoBehaviour
{
    public const float Factor = 1.5f;

    // texts left at their size (the plank buttons' words, the tooltip that sizes its own)
    public Func<TMP_Text, bool> skip;

    private readonly Dictionary<TMP_Text, float> baseSizes = new Dictionary<TMP_Text, float>();
    private readonly HashSet<string> reported = new HashSet<string>();
    private bool shownLarge;

    public static LargeTextScaler Attach(GameObject root, Func<TMP_Text, bool> skip = null)
    {
        LargeTextScaler scaler = root.GetComponent<LargeTextScaler>();
        if (scaler == null) scaler = root.AddComponent<LargeTextScaler>();
        scaler.skip = skip;
        return scaler;
    }

    private void OnEnable()
    {
        GameSettings.Changed += Apply;
        Apply();
    }

    private void OnDisable() => GameSettings.Changed -= Apply;

    public void Apply()
    {
        bool large = GameSettings.LargeText;
        if (!large && !shownLarge) return;
        shownLarge = large;
        foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true))
        {
            if (skip != null && skip(t)) continue;
            if (!baseSizes.TryGetValue(t, out float size))
            {
                if (!large) continue;
                size = t.fontSize;
                baseSizes[t] = size;
            }
            float want = large ? size * Factor : size;
            if (!Mathf.Approximately(t.fontSize, want)) t.fontSize = want;
        }
        if (large && isActiveAndEnabled) StartCoroutine(ReportOverflow());
    }

    // a frame later, once the layout has had the new sizes: every shown text wider or taller than its box
    private IEnumerator ReportOverflow()
    {
        yield return null;
        foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(false))
        {
            if (skip != null && skip(t)) continue;
            if (string.IsNullOrEmpty(t.text)) continue;
            Rect box = t.rectTransform.rect;
            bool wide = t.textWrappingMode == TextWrappingModes.NoWrap && t.preferredWidth > box.width + 1f;
            bool tall = t.preferredHeight > box.height + 1f;
            if (!wide && !tall && !t.isTextOverflowing) continue;
            string path = Path(t.transform);
            if (!reported.Add(path)) continue;
            Debug.Log($"[Large text] doesn't fit: {path} \"{t.text}\" ({(wide ? "too wide" : "too tall")}, box {box.width:0}x{box.height:0})");
        }
    }

    private string Path(Transform t)
    {
        string path = t.name;
        while (t.parent != null && t != transform)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}
