using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// the Encyclopedia's building blocks, made in code to the mockup's measures (a 1920 by 1080 screen in canvas units,
// 1 art pixel 2 units unless a size says otherwise): Tommy's kit sprites tinted the way the game tints them, texts
// with a 1 art pixel shadow under them, rows and columns, chips, section boxes, the portrait frame, the paper bag,
// the NEW badge and the planks
public static class EncyclopediaUI
{
    public const float Px = 2f;
    // the canvas's reference pixels per unit: a kit sprite (50 ppu) is 2 units an art pixel at a multiplier of 1
    private const float ReferencePpu = 100f;

    public static readonly Color Cream = Hex("#FFF1D6");

    private static TMP_FontAsset Font => InsectShowcaseStyle.Instance.font;
    private static readonly Regex ColorTags = new Regex(@"</?color(=[^>]*)?>|<#[0-9a-fA-F]{3,8}>", RegexOptions.Compiled);

    // colours, the mockup's helpers

    public static Color Hex(string hex)
    {
        if (string.IsNullOrEmpty(hex)) return Cream;
        return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Cream;
    }

    // each channel times f, as the mockup's mul (kept under 1)
    public static Color Mul(Color c, float f) => new Color(Mathf.Min(1f, c.r * f), Mathf.Min(1f, c.g * f), Mathf.Min(1f, c.b * f), c.a);

    public static Color Mix(Color a, Color b, float t) => new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, 1f);

    public static string ToHex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    // rects

    public static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        return r;
    }

    // (x, y) canvas units from the parent's top left, w by h
    public static void TopLeft(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
    }

    public static void Stretch(RectTransform r, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = new Vector2(left, bottom);
        r.offsetMax = new Vector2(-right, -top);
    }

    // a fixed size for a layout group
    public static LayoutElement Fixed(Component c, float w, float h)
    {
        LayoutElement le = c.GetComponent<LayoutElement>();
        if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
        if (w >= 0f) { le.minWidth = w; le.preferredWidth = w; le.flexibleWidth = 0f; }
        if (h >= 0f) { le.minHeight = h; le.preferredHeight = h; le.flexibleHeight = 0f; }
        return le;
    }

    public static LayoutElement Ignore(Component c)
    {
        LayoutElement le = c.GetComponent<LayoutElement>();
        if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        return le;
    }

    public static RectTransform Spacer(Transform parent, float w, float h, bool flexible = false)
    {
        RectTransform r = NewRect("Space", parent);
        LayoutElement le = r.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = Mathf.Max(0f, w);
        le.minHeight = le.preferredHeight = Mathf.Max(0f, h);
        le.flexibleWidth = flexible ? 1f : 0f;
        return r;
    }

    // images

    public static Image Img(Transform parent, string name, Sprite sprite, Color color, Image.Type type = Image.Type.Simple, float unitsPerPixel = Px)
    {
        RectTransform r = NewRect(name, parent);
        Image image = r.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.type = sprite != null ? type : Image.Type.Simple;
        image.preserveAspect = false;
        if (sprite != null && type != Image.Type.Simple)
            image.pixelsPerUnitMultiplier = ReferencePpu / Mathf.Max(0.01f, sprite.pixelsPerUnit) / unitsPerPixel;
        return image;
    }

    // an image of a fixed size in a layout group; without a sprite it keeps its room and draws nothing
    public static Image Icon(Transform parent, string name, Sprite sprite, float w, float h, Color? color = null)
    {
        Image image = Img(parent, name, sprite, color ?? Color.white);
        image.preserveAspect = true;
        image.rectTransform.sizeDelta = new Vector2(w, h);
        Fixed(image, w, h);
        if (sprite == null) image.enabled = false;
        return image;
    }

    // texts: the shadow is the laid out object, its copy with the colour tags left out, and the text itself its
    // child, one shadow pixel higher, so it draws over it. returns the text

    public static TextMeshProUGUI Text(Transform parent, string s, float size, Color color, Color shadow, float shadowPx = 2f,
        bool wrap = false, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
    {
        RectTransform holder = NewRect("Text", parent);
        TextMeshProUGUI back = holder.gameObject.AddComponent<TextMeshProUGUI>();
        Style(back, size, align, wrap);
        back.color = shadow;
        back.text = Plain(s);

        RectTransform faceRect = NewRect("Face", holder);
        TextMeshProUGUI face = faceRect.gameObject.AddComponent<TextMeshProUGUI>();
        Style(face, size, align, wrap);
        face.color = color;
        face.text = s ?? "";
        Stretch(faceRect, 0f, shadowPx, 0f, -shadowPx);
        return face;
    }

    // a text of its own, without a shadow (the search field's, which moves it as the player writes)
    public static TextMeshProUGUI Bare(Transform parent, string name, float size, Color color)
    {
        TextMeshProUGUI t = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        Style(t, size, TextAlignmentOptions.TopLeft, false);
        t.color = color;
        return t;
    }

    // a text that wraps and takes the room its row or column has left
    public static TextMeshProUGUI Para(Transform parent, string s, float size, Color color, Color shadow, float shadowPx = 2f)
    {
        TextMeshProUGUI face = Text(parent, s, size, color, shadow, shadowPx, true);
        LayoutElement le = Holder(face).gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 0f;
        le.flexibleWidth = 1f;
        return face;
    }

    public static void SetText(TextMeshProUGUI face, string s)
    {
        face.text = s ?? "";
        TextMeshProUGUI back = Holder(face).GetComponent<TextMeshProUGUI>();
        if (back != null && back != face) back.text = Plain(s);
    }

    public static RectTransform Holder(TMP_Text face) => (RectTransform)face.transform.parent;

    // how wide a text is drawn at a size, measured on an empty text the screen keeps for it (MakeProbe)
    public static float Width(string s, float size)
    {
        if (probe == null) return 10f * (s ?? "").Length * size / 20f;
        probe.fontSize = size;
        return probe.GetPreferredValues(s ?? "").x;
    }

    private static TextMeshProUGUI probe;

    public static void MakeProbe(Transform parent)
    {
        if (probe != null) return;
        RectTransform r = NewRect("Text Probe", parent);
        Ignore(r);
        probe = r.gameObject.AddComponent<TextMeshProUGUI>();
        Style(probe, 20f, TextAlignmentOptions.TopLeft, false);
        probe.color = Color.clear;
        probe.text = "";
    }

    private static string Plain(string s) => string.IsNullOrEmpty(s) ? "" : ColorTags.Replace(s, "");

    private static void Style(TextMeshProUGUI t, float size, TextAlignmentOptions align, bool wrap)
    {
        if (Font != null) t.font = Font;
        t.fontSize = size;
        t.fontStyle = FontStyles.Normal;
        t.alignment = align;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.richText = true;
        t.raycastTarget = false;
        t.margin = Vector4.zero;
    }

    // layout groups

    public static RectTransform Row(Transform parent, float gap, TextAnchor align = TextAnchor.MiddleLeft, RectOffset pad = null)
    {
        RectTransform r = NewRect("Row", parent);
        HorizontalLayoutGroup h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = gap;
        h.childAlignment = align;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        if (pad != null) h.padding = pad;
        return r;
    }

    public static RectTransform Column(Transform parent, float gap, RectOffset pad = null, TextAnchor align = TextAnchor.UpperLeft)
    {
        RectTransform r = NewRect("Column", parent);
        VerticalLayoutGroup v = r.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = gap;
        v.childAlignment = align;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        if (pad != null) v.padding = pad;
        return r;
    }

    // takes whatever width its row leaves
    public static void Fill(Component c)
    {
        LayoutElement le = c.GetComponent<LayoutElement>();
        if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 0f;
        le.flexibleWidth = 1f;
    }

    // the kit's pieces

    // a chip: the sunken strip in the panel colour x 0.6, 44 tall, its contents in a row 8 apart. big on the Elements
    // tab's pages (Tommy, 2026-11-29): 60 tall, padded 16, 12 apart
    public static RectTransform Chip(Transform parent, Color panel, bool big = false)
    {
        RectTransform chip = Row(parent, big ? 12f : 8f, TextAnchor.MiddleLeft, big ? new RectOffset(16, 16, 0, 0) : new RectOffset(10, 10, 0, 0));
        chip.name = "Chip";
        Image strip = chip.gameObject.AddComponent<Image>();
        strip.sprite = InsectShowcaseStyle.Instance.stripSunken;
        strip.type = strip.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        if (strip.sprite != null) strip.pixelsPerUnitMultiplier = ReferencePpu / strip.sprite.pixelsPerUnit / Px;
        strip.color = Mul(panel, 0.6f);
        strip.raycastTarget = false;
        LayoutElement le = chip.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = big ? 60f : 44f;
        return chip;
    }

    // a section box: the inset box in the panel colour x 0.45 and Tommy's section frame over its edge in the panel
    // colour lightened, 4 units outside the box like the mockup's. returns the column its contents go in
    public static RectTransform Box(Transform parent, Color panel, RectOffset pad)
    {
        InsectShowcaseStyle style = InsectShowcaseStyle.Instance;
        RectTransform box = Column(parent, 0f, pad);
        box.name = "Box";
        Image back = box.gameObject.AddComponent<Image>();
        back.sprite = style.insetBox;
        back.type = back.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        if (back.sprite != null) back.pixelsPerUnitMultiplier = ReferencePpu / back.sprite.pixelsPerUnit / Px;
        back.color = Mul(panel, 0.45f);
        back.raycastTarget = false;

        RectTransform content = Column(box, 0f);
        content.name = "Content";

        if (style.sectionFrame != null)
        {
            Image frame = Img(box, "SectionFrame", style.sectionFrame, Mix(panel, Color.white, 0.45f), Image.Type.Sliced);
            frame.fillCenter = false;
            Ignore(frame);
            Stretch(frame.rectTransform, -4f, -4f, -4f, -4f);
        }
        return content;
    }

    // the portrait frame, 160 square: the backdrop in the element colour lightened, the opening (128 square, its
    // contents bottom centred and clipped), the band in the element colour and the gold corners. returns the opening
    public static RectTransform PortraitFrame(Transform parent, Color element)
    {
        PlantInfoPanelStyle s = PlantInfoPanelStyle.Instance;
        RectTransform root = NewRect("Portrait", parent);
        Fixed(root, 160f, 160f);
        Image backdrop = Img(root, "Backdrop", s.portraitBackdrop, Mix(element, Color.white, 0.6f));
        TopLeft(backdrop.rectTransform, 16f, 16f, 128f, 128f);
        RectTransform window = NewRect("Opening", root);
        TopLeft(window, 16f, 16f, 128f, 128f);
        window.gameObject.AddComponent<RectMask2D>();
        Image band = Img(root, "Band", s.portraitFrameBand, element);
        TopLeft(band.rectTransform, 0f, 0f, 160f, 160f);
        Image trim = Img(root, "Trim", s.portraitFrameTrim, Color.white);
        TopLeft(trim.rectTransform, 0f, 0f, 160f, 160f);
        return window;
    }

    // something standing on the bottom of a window, centred, lifted by bottom units
    public static void BottomCentre(RectTransform r, float w, float h, float bottom = 0f)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0f);
        r.anchoredPosition = new Vector2(0f, bottom);
        r.sizeDelta = new Vector2(w, h);
    }

    // the paper bag as MulchIcon draws it: the bag brown, the label in the given colour, the symbol a pale version of it
    public static RectTransform Bag(Transform parent, Color label, string symbol, float unitsPerPixel)
    {
        MulchRegistry reg = MulchIcon.Registry;
        float size = 32f * unitsPerPixel;
        RectTransform root = NewRect("Bag", parent);
        root.sizeDelta = new Vector2(size, size);
        Fixed(root, size, size);
        if (reg == null) return root;
        Image bag = Img(root, "Bag", reg.iconBag, MulchIcon.BagColor);
        Stretch(bag.rectTransform);
        Image lab = Img(root, "Label", reg.iconLabel, label);
        Stretch(lab.rectTransform);
        if (!string.IsNullOrEmpty(symbol) && Enum.TryParse(symbol, out MulchSymbol sym) && sym != MulchSymbol.None)
        {
            Color pale = new Color(1f - (1f - label.r) * MulchIcon.SymbolPaleness, 1f - (1f - label.g) * MulchIcon.SymbolPaleness,
                1f - (1f - label.b) * MulchIcon.SymbolPaleness, 1f);
            Image symImage = Img(root, "Symbol", reg.SymbolSprite(sym), pale);
            Stretch(symImage.rectTransform);
        }
        return root;
    }

    public static Sprite ElementSprite(string element) =>
        Enum.TryParse(element, out ElementalType type) ? InsectShowcaseStyle.Instance.ElementIcon(type) : null;

    // the green NEW badge: small on the tabs (15), big on the cards and rows (20)
    public static RectTransform NewBadge(Transform parent, bool small)
    {
        Color green = Hex("#62B83C"), dark = Hex("#1D3D12");
        RectTransform root = NewRect("New", parent);
        float h = small ? 17f : 22f;
        float w = Mathf.Ceil(Width("NEW", small ? 15f : 20f)) + (small ? 8f : 12f);
        root.sizeDelta = new Vector2(w, h);
        Fixed(root, w, h);
        Image outline = Img(root, "Outline", null, dark);
        Stretch(outline.rectTransform, -2f, -2f, -2f, -2f);
        Image fill = Img(root, "Fill", null, green);
        Stretch(fill.rectTransform);
        if (!small)
        {
            Image inner = Img(root, "Shade", null, Hex("#3F8A22"));
            inner.rectTransform.anchorMin = new Vector2(0f, 0f);
            inner.rectTransform.anchorMax = new Vector2(1f, 0f);
            inner.rectTransform.pivot = new Vector2(0.5f, 0f);
            inner.rectTransform.offsetMin = Vector2.zero;
            inner.rectTransform.offsetMax = new Vector2(0f, 2f);
        }
        TextMeshProUGUI t = Text(root, "NEW", small ? 15f : 20f, Cream, dark, small ? 1f : 2f, false, TextAlignmentOptions.Center);
        Stretch(Holder(t), 0f, small ? 0f : 1f, 0f, small ? -1f : 0f);
        return root;
    }

    // one of the game's plank buttons (PlankButton), its face in a colour, the mockup's cream word on it with a shadow
    // in the given colour, as wide as given (canvas units at scale 1) and drawn at a scale (1: 2 units an art pixel)
    public static PlankButton Plank(Transform parent, string label, Color face, Color shadow, float width, float scale, Action onClick, bool large = false)
    {
        GameControlsStyle.ButtonColors colors = new GameControlsStyle.ButtonColors(face, Mul(face, 1.12f), Mul(face, 0.88f), Cream, shadow);
        PlankButton plank = onClick != null
            ? PlankButton.Create((RectTransform)parent, label, colors, Font, onClick)
            : PlankButton.CreateTitle((RectTransform)parent, label, colors, Font, large);
        RectTransform r = plank.Rect;
        if (width > 0f) r.sizeDelta = new Vector2(width, r.sizeDelta.y);
        r.localScale = new Vector3(scale, scale, 1f);
        return plank;
    }

    // the mockup's plank width for a word on a medium plank: the word and 32 art px, rounded to whole art px
    public static float PlankWidth(string label) => Mathf.Ceil((Width(label, 20f) + 64f) / 2f) * 2f;
}
