using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// small helpers the Plant Growth screen's pieces share (Tommy, 2026-12-24, GD - Plant Growth Roots Prompt): new texts and images,
// and placing a text by its capitals. the game font's capitals start 3 font px under a top aligned text's top and stand 7 tall, a
// font px being the font size over 10 canvas units (a size 20 text draws 2 units a pixel)
public static class PlantGrowthText
{
    // the game font has no middle dot: a full stop raised to the capitals' middle stands in for it ("Turf · 0-5 cm")
    public const string Dot = " <voffset=0.3em>.</voffset> ";

    public static TextMeshProUGUI New(string name, Transform parent, string text, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
        if (kit.font != null) t.font = kit.font;
        t.fontSize = size;
        t.color = color;
        t.text = text;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        t.richText = true;
        t.margin = Vector4.zero;
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        return t;
    }

    // the text's capitals centred on a point (from the anchor its parent gives it), centred across a box this wide
    public static void CentreCaps(TMP_Text t, Vector2 centre, float width)
    {
        float fontPx = t.fontSize / 10f;
        RectTransform r = t.rectTransform;
        r.pivot = new Vector2(0.5f, 1f);
        r.sizeDelta = new Vector2(width, Mathf.Ceil(t.fontSize * 1.6f));
        r.anchoredPosition = new Vector2(centre.x, Mathf.Round(centre.y + 6.5f * fontPx));
        t.alignment = TextAlignmentOptions.Top;
    }

    // left aligned, the capitals' top at capTop (from the anchor), the box starting at x
    public static void CapsTopLeft(TMP_Text t, float x, float capTop, float width)
    {
        float fontPx = t.fontSize / 10f;
        RectTransform r = t.rectTransform;
        r.pivot = new Vector2(0f, 1f);
        r.sizeDelta = new Vector2(width, Mathf.Ceil(t.fontSize * 1.6f));
        r.anchoredPosition = new Vector2(x, Mathf.Round(capTop + 3f * fontPx));
        t.alignment = TextAlignmentOptions.TopLeft;
    }

    // the same, right aligned with the box ending at x
    public static void CapsTopRight(TMP_Text t, float x, float capTop, float width)
    {
        float fontPx = t.fontSize / 10f;
        RectTransform r = t.rectTransform;
        r.pivot = new Vector2(1f, 1f);
        r.sizeDelta = new Vector2(width, Mathf.Ceil(t.fontSize * 1.6f));
        r.anchoredPosition = new Vector2(x, Mathf.Round(capTop + 3f * fontPx));
        t.alignment = TextAlignmentOptions.TopRight;
    }

    // the capitals' height of a text, canvas units
    public static float CapHeight(TMP_Text t) => 7f * t.fontSize / 10f;

    public static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    // a kit piece Sliced or Tiled at its own 2 canvas units an art pixel
    public static Image NewKit(string name, Transform parent, Sprite sprite, Color color, Image.Type type)
    {
        Image image = NewImage(name, parent, sprite, color);
        image.type = sprite != null ? type : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = 1f;
        image.fillCenter = true;
        return image;
    }

    public static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        return r;
    }

    public static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    // a rect placed from its parent's top left corner, x right and y down, canvas units
    public static void TopLeft(RectTransform r, float x, float y, float width, float height)
    {
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(width, height);
    }
}

// the little pictures the Plant Growth screen draws itself, made once (Tommy, 2026-12-24, GD - Plant Growth Roots Prompt): the plank
// arrows (the mockup's 4 by 7), the close button's X, the points dot with its ring, and the open node's breathing glow
public static class PlantGrowthArt
{
    private static Sprite arrowLeft, arrowRight, crossFill, crossEdge, pointsDot, glow;

    // the close button's X (Tommy, 2026-12-24: "a big X instead of Back"), 13 by 13: two strokes 3 px thick across 11 px (the fill),
    // and the same grown by a pixel all round (the edge, drawn under the fill)
    public static Sprite Cross(bool edge)
    {
        if (edge ? crossEdge != null : crossFill != null) return edge ? crossEdge : crossFill;
        const int n = 13;
        bool Stroke(int x, int y) => x >= 1 && x <= 11 && y >= 1 && y <= 11 && (Mathf.Abs(x - y) <= 1 || Mathf.Abs(x + y - 12) <= 1);
        string[] rows = new string[n];
        for (int y = 0; y < n; y++)
        {
            char[] line = new char[n];
            for (int x = 0; x < n; x++)
            {
                bool on = Stroke(x, y);
                if (edge)
                    for (int dy = -1; dy <= 1 && !on; dy++)
                        for (int dx = -1; dx <= 1 && !on; dx++) on = Stroke(x + dx, y + dy);
                line[x] = on ? '#' : '.';
            }
            rows[y] = new string(line);
        }
        Sprite made = FromRows(rows, edge ? "CrossEdge" : "CrossFill");
        if (edge) crossEdge = made; else crossFill = made;
        return made;
    }

    public static Sprite Arrow(bool right)
    {
        if (right ? arrowRight != null : arrowLeft != null) return right ? arrowRight : arrowLeft;
        string[] rows = right
            ? new[] { "#...", "##..", "###.", "####", "###.", "##..", "#..." }
            : new[] { "...#", "..##", ".###", "####", ".###", "..##", "...#" };
        Sprite made = FromRows(rows, right ? "ArrowRight" : "ArrowLeft");
        if (right) arrowRight = made; else arrowLeft = made;
        return made;
    }

    // the points dot (art px): a 20 across disc in the dot's green and a 2 px dark ring round it, 24 across in all (Tommy,
    // 2026-12-24: bigger than the mockup's 14)
    public static Sprite PointsDot()
    {
        if (pointsDot != null) return pointsDot;
        const int size = 24;
        Color32 fill = new Color32(0x8F, 0xD2, 0x5C, 0xFF), ring = new Color32(0x1A, 0x12, 0x08, 0xFF), clear = new Color32(0, 0, 0, 0);
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * size + x] = d <= 10f ? fill : d <= 12f ? ring : clear;
            }
        pointsDot = Make(px, size, size, "PointsDot");
        return pointsDot;
    }

    // the open node's glow (art px): a halo 5 px wide round the 46 px skill frame, fading out from its edge, 56 across
    public static Sprite Glow()
    {
        if (glow != null) return glow;
        const int size = 56, inner = 46;
        float half = inner * 0.5f;
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - half);
                float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - half);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = d <= 0f ? 1f : Mathf.Clamp01(1f - d / 5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * a * 255f));
            }
        glow = Make(px, size, size, "NodeGlow");
        return glow;
    }

    private static Sprite FromRows(string[] rows, string name)
    {
        int h = rows.Length, w = rows[0].Length;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[(h - 1 - y) * w + x] = rows[y][x] == '#' ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
        return Make(px, w, h, name);
    }

    private static Sprite Make(Color32[] px, int w, int h, string name)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = name;
        return sprite;
    }
}
