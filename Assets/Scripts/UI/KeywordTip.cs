using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static EncyclopediaUI;

// a highlighted word's meaning beside it, as in Discoveries (Tommy, 2026-12-30): over a tooltip kept open with Left Alt
// (TooltipPin), and over texts that stay up on their own (the fertilizer cards, the status effects, the Stats window). it
// looks for the word under the pointer in every text it was given (Watch), so those texts need not take the pointer
public class KeywordTip : MonoBehaviour
{
    private struct Watched
    {
        public TMP_Text text;
        public Func<bool> when;
    }

    private static KeywordTip instance;
    private static readonly List<Watched> watched = new List<Watched>();

    // over every screen it can be asked for on: the loadout's canvas is 50, the G panel's 90
    private const int Order = 300;
    // as wide as Discoveries' own
    private const float MaxWidth = 440f;

    private RectTransform screen, tip;
    private TMP_Text shownOn;
    private string shownWord;
    private Rect shownAt;

    // the text's marked words (Glossary.Link) can be hovered, while when says so (always, without one)
    public static void Watch(TMP_Text text, Func<bool> when = null)
    {
        if (text == null) return;
        for (int i = watched.Count - 1; i >= 0; i--)
            if (watched[i].text == null || watched[i].text == text) watched.RemoveAt(i);
        watched.Add(new Watched { text = text, when = when });
        if (instance == null) Build();
    }

    private static void Build()
    {
        RectTransform root = EndScreenKit.NewCanvas("Keyword Tip", Order, out RectTransform screen);
        DontDestroyOnLoad(root.gameObject);
        // it's only ever looked at
        GraphicRaycaster raycaster = root.GetComponent<GraphicRaycaster>();
        if (raycaster != null) raycaster.enabled = false;
        instance = root.gameObject.AddComponent<KeywordTip>();
        instance.screen = screen;

        // Discoveries' tooltip: the flower frame round a column of texts
        RectTransform tip = NewRect("Tooltip", screen);
        tip.anchorMin = tip.anchorMax = tip.pivot = new Vector2(0f, 1f);
        Image frame = tip.gameObject.AddComponent<Image>();
        TooltipFrameLook.Apply(frame);
        frame.raycastTarget = false;
        VerticalLayoutGroup column = tip.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(26, 26, 26, 26);
        column.spacing = 6f;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        ContentSizeFitter fit = tip.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        instance.tip = tip;
        tip.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void LateUpdate()
    {
        bool found = false;
        Vector2 pointer = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-1f, -1f);
        for (int i = watched.Count - 1; i >= 0; i--)
        {
            TMP_Text text = watched[i].text;
            if (text == null) { watched.RemoveAt(i); continue; }
            if (found || !text.isActiveAndEnabled || text.textInfo.linkCount == 0) continue;
            if (watched[i].when != null && !watched[i].when()) continue;
            Camera cam = CameraOf(text);
            int link = TMP_TextUtilities.FindIntersectingLink(text, pointer, cam);
            if (link < 0 || link >= text.textInfo.linkCount) continue;
            TMP_LinkInfo info = text.textInfo.linkInfo[link];
            string id = info.GetLinkID();
            if (id.StartsWith("kw:", StringComparison.Ordinal)) found = Show(text, info, id.Substring(3), cam);
        }
        if (!found) Hide();
    }

    private static Camera CameraOf(TMP_Text text)
    {
        Canvas canvas = text.canvas != null ? text.canvas.rootCanvas : null;
        return canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    private void Hide()
    {
        if (shownOn == null && shownWord == null) return;
        shownOn = null;
        shownWord = null;
        tip.gameObject.SetActive(false);
    }

    private bool Show(TMP_Text text, TMP_LinkInfo info, string word, Camera cam)
    {
        Rect at = LinkRect(text, info, cam);
        bool same = shownOn == text && shownWord == word;
        if (same && at == shownAt) return true;
        if (!same)
        {
            if (!Glossary.TryGet(word, out Glossary.Meaning meaning)) return false;
            Fill(meaning);
        }
        shownOn = text;
        shownWord = word;
        shownAt = at;

        // under the word, over it when there's no room below, and always on the screen
        Vector2 size = tip.rect.size;
        Vector2 a = ToLayout(Vector2.zero), b = ToLayout(new Vector2(Screen.width, Screen.height));
        const float edge = 10f;
        float x = Mathf.Max(a.x + edge, Mathf.Min(at.xMin, b.x - edge - size.x));
        float y = at.yMax + 10f;
        if (y + size.y > a.y - edge) y = Mathf.Max(b.y + edge, at.yMin - size.y - 10f);
        tip.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(y));
        return true;
    }

    // its name in its colour over its meaning
    private void Fill(Glossary.Meaning meaning)
    {
        for (int i = tip.childCount - 1; i >= 0; i--)
        {
            GameObject child = tip.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        tip.gameObject.SetActive(true);
        // the one that measures texts can have gone with another scene's canvas
        MakeProbe(screen);
        Color shadow = Hex("#160E08");
        Text(tip, meaning.title, 20f, meaning.color, shadow);
        if (!string.IsNullOrEmpty(meaning.body))
        {
            float width = Mathf.Ceil(Mathf.Min(MaxWidth, Mathf.Max(Width(meaning.title, 20f), Width(meaning.body, 20f))));
            Fixed(Holder(Text(tip, meaning.body, 20f, Cream, shadow, 2f, true)), width, -1f);
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(tip);
    }

    // where a word's letters are drawn, in layout units
    private Rect LinkRect(TMP_Text text, TMP_LinkInfo info, Camera cam)
    {
        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        TMP_TextInfo letters = text.textInfo;
        for (int i = 0; i < info.linkTextLength; i++)
        {
            int at = info.linkTextfirstCharacterIndex + i;
            if (at < 0 || at >= letters.characterCount) break;
            TMP_CharacterInfo c = letters.characterInfo[at];
            Vector2 a = ToLayout(RectTransformUtility.WorldToScreenPoint(cam, text.transform.TransformPoint(new Vector3(c.bottomLeft.x, c.descender, 0f))));
            Vector2 b = ToLayout(RectTransformUtility.WorldToScreenPoint(cam, text.transform.TransformPoint(new Vector3(c.topRight.x, c.ascender, 0f))));
            xMin = Mathf.Min(xMin, a.x, b.x);
            xMax = Mathf.Max(xMax, a.x, b.x);
            yMin = Mathf.Min(yMin, a.y, b.y);
            yMax = Mathf.Max(yMax, a.y, b.y);
        }
        if (xMin > xMax) return new Rect(ToLayout(RectTransformUtility.WorldToScreenPoint(cam, text.transform.position)), Vector2.zero);
        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    // a screen point in the tip's layout: units from the 1920 by 1080 screen's top left, y down
    private Vector2 ToLayout(Vector2 screenPoint)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(screen, screenPoint, null, out Vector2 local);
        return new Vector2(local.x + 960f, 540f - local.y);
    }
}
