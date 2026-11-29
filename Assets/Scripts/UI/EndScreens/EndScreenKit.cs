using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static EncyclopediaUI;

// the end screens' shared pieces (Tommy, 2026-11-29, GD - End Screens Prompt): their own canvas over the level, and
// the kit's panel, name plate, chip, bars, plank buttons and plant card, in canvas units of a 1920 by 1080 screen
// (1 art pixel = 2 units unless said). positions are from the parent's top left, y down
public static class EndScreenKit
{
    public static Color Ink => Hex("#160E08");
    public static Color Gold => Hex("#FFD84A");
    public static Color ExpGreen => Hex("#00FF00");
    public static Color Penalty => Hex("#FF5050");
    public static Color PanelWood => Hex("#945B3D");
    public static Color PlateWood => Hex("#3C2518");
    public static Color GreenFace => Hex("#62B83C");
    public static Color YellowFace => Hex("#F0B329");
    public static Color BlueFace => Hex("#4899FF");

    public const float ButtonWidth = 330f, ButtonHeight = 60f;

    // the game font's shadow under a text: 2 units at 15 and 20, 3 at 30 and 40, 4 at 50 and 60
    public static float ShadowFor(float size) => size >= 50f ? 4f : size >= 30f ? 3f : 2f;

    // the element colours of names (the element texts')
    public static Color ElementText(ElementalType element) => element switch
    {
        ElementalType.Grass => Hex("#00FF00"),
        ElementalType.Fire => Hex("#FF8000"),
        ElementalType.Water => Hex("#4FC3F7"),
        ElementalType.Ice => Hex("#00FFFF"),
        ElementalType.Wind => Hex("#B2EBF2"),
        ElementalType.Poison => Hex("#A020F0"),
        _ => Cream,
    };

    // a screen of its own over everything: an overlay canvas, its 1920 by 1080 screen centred and shrunk to fit a
    // smaller window (EndScreenFit)
    public static RectTransform NewCanvas(string name, int order, out RectTransform screen)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        int ui = LayerMask.NameToLayer("UI");
        if (ui >= 0) go.layer = ui;
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
        scaler.referencePixelsPerUnit = 100f;
        RectTransform root = (RectTransform)go.transform;
        screen = NewRect("Screen", root);
        screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0.5f, 0.5f);
        screen.sizeDelta = new Vector2(1920f, 1080f);
        MakeProbe(screen);
        go.AddComponent<EndScreenFit>().screen = screen;
        return root;
    }

    // a rect centred on x, its top at y, w by h
    public static void Centred(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
    }

    // a text at its size with the font's shadow (or the given shadow colour)
    public static TextMeshProUGUI Label(Transform parent, string s, float size, Color color, Color? shadow = null,
        TextAlignmentOptions align = TextAlignmentOptions.Top)
        => Text(parent, s, size, color, shadow ?? Ink, ShadowFor(size), false, align);

    // a text placed centred on x with its top at y
    public static TextMeshProUGUI LabelAt(Transform parent, string s, float size, Color color, float x, float y, float w,
        Color? shadow = null)
    {
        TextMeshProUGUI t = Label(parent, s, size, color, shadow, TextAlignmentOptions.Top);
        Centred(Holder(t), x, y, w, Mathf.Ceil(size * 1.3f));
        return t;
    }

    // letter spacing in canvas units (Tommy's -1 for long names), on the text and its shadow
    public static void Spacing(TextMeshProUGUI face, float units)
    {
        float em = units / Mathf.Max(1f, face.fontSize) * 100f;
        face.characterSpacing = em;
        TextMeshProUGUI back = Holder(face).GetComponent<TextMeshProUGUI>();
        if (back != null) back.characterSpacing = em;
    }

    // the right panel's tall frame (ui_panel_tall), 2x, in the end screens' wood
    public static Image Panel(RectTransform parent, float x, float y, float w, float h)
    {
        Image body = Img(parent, "Panel", null, Color.white);
        TopLeft(body.rectTransform, x, y, w, h);
        TallPanelLook.Apply(body);
        body.color = PanelWood;
        return body;
    }

    // the wood name plate (2x, 58 tall) with its trim and a gold word in the middle, size 30
    public static RectTransform Plate(RectTransform parent, string word, float x, float y, float w)
    {
        SkillTreeStyle st = SkillTreeStyle.Instance;
        RectTransform plate = NewRect("Plate " + word, parent);
        TopLeft(plate, x, y, w, 58f);
        Stretch(Img(plate, "Wood", st.namePlate, PlateWood, Image.Type.Sliced).rectTransform);
        if (st.namePlateTrim != null) Stretch(Img(plate, "Trim", st.namePlateTrim, Color.white, Image.Type.Sliced).rectTransform);
        TextMeshProUGUI label = Label(plate, word, 30f, Gold);
        TopLeft(Holder(label), 0f, 10f, w, 40f);
        return plate;
    }

    // the inset box chip (2x), its contents in a row, as wide as they need, centred on x with its top at y
    public static RectTransform Chip(RectTransform parent, float x, float y, float h, float gap = 8f)
    {
        RectTransform chip = Row(parent, gap, TextAnchor.MiddleCenter, new RectOffset(12, 12, 0, 0));
        chip.name = "Chip";
        Image box = chip.gameObject.AddComponent<Image>();
        box.sprite = InsectShowcaseStyle.Instance.insetBox;
        box.type = box.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        if (box.sprite != null) box.pixelsPerUnitMultiplier = 100f / box.sprite.pixelsPerUnit / Px;
        box.raycastTarget = false;
        ContentSizeFitter fit = chip.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        Centred(chip, x, y, 10f, h);
        return chip;
    }

    // one of the game's medium plank buttons at 3x: 330 by 60, its word size 30, centred on x with its top at y
    public static PlankButton Button(RectTransform parent, string word, Color face, Color shadow, float x, float y, Action onClick)
    {
        PlankButton plank = Plank(parent, word, face, shadow, ButtonWidth / 1.5f, 1.5f, onClick);
        Centred(plank.Rect, x, y, ButtonWidth / 1.5f, ButtonHeight / 1.5f);
        return plank;
    }

    // the large leafy title plank, stretched to w by h canvas units at scale (4 or 5 units an art pixel), its word at size
    public static PlankButton Title(RectTransform parent, string word, Color face, Color shadow, float scale, float w, float y, float size)
    {
        PlankButton plank = Plank(parent, word, face, shadow, w / (scale / Px), scale / Px, null, true);
        TextMeshProUGUI label = plank.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null) label.fontSize = size / (scale / Px);
        Centred(plank.Rect, 960f, y, w / (scale / Px), plank.Rect.sizeDelta.y);
        return plank;
    }

    public static float TitleHeight(PlankButton title) => title.Rect.sizeDelta.y * title.Rect.localScale.y;

    // the game's plant card at 1.5x (138 by 176) in a wood colour, with its 96 square window at (21, 25) and its name
    // slot at (24, 133), 90 by 21
    public static RectTransform Card(RectTransform parent, Color wood, out RectTransform window, out RectTransform slot)
    {
        PlantInfoPanelStyle ps = PlantInfoPanelStyle.Instance;
        RectTransform card = NewRect("Card", parent);
        card.sizeDelta = new Vector2(138f, 176f);
        TopLeft(Img(card, "Wood", ps.plantCardBase, wood).rectTransform, 0f, 0f, 138f, 176f);
        TopLeft(Img(card, "Trim", ps.plantCardTrim, Color.white).rectTransform, 0f, 0f, 138f, 176f);
        window = NewRect("Window", card);
        TopLeft(window, 21f, 25f, 96f, 96f);
        window.gameObject.AddComponent<RectMask2D>();
        slot = NewRect("Slot", card);
        TopLeft(slot, 24f, 133f, 90f, 21f);
        return card;
    }

    // a plant's card: its idle in the window, its name in the slot in its element's colour (letter spacing -1 past
    // 10 letters)
    public static RectTransform PlantCard(RectTransform parent, PlantData plant)
    {
        ElementalType element = plant != null ? plant.elementalType : ElementalType.Neutral;
        RectTransform card = Card(parent, PlantData.ElementPanelColor(element), out RectTransform window, out RectTransform slot);
        Sprite icon = plant != null ? plant.icon : null;
        Image picture = Img(window, "Plant", icon, Color.white);
        picture.preserveAspect = true;
        Stretch(picture.rectTransform);
        if (icon == null) picture.enabled = false;
        else PlantPortraitAnimator.ShowIdle(picture, plant);
        string name = plant != null ? plant.displayName : "";
        TextMeshProUGUI label = Label(slot, name, 15f, ElementText(element), null, TextAlignmentOptions.Center);
        Stretch(Holder(label));
        if (name.Length > 10) Spacing(label, -1f);
        return card;
    }

    // a bar: a 3 unit dark border, a dark back, a fill with a light top line, and a text in the middle
    public class Bar
    {
        public RectTransform root;
        public RectTransform fill;
        public TextMeshProUGUI text;
        private float inner;

        public Bar(RectTransform parent, float w, float h, Color fillColour, float lineHeight, float lineAlpha, float textSize)
        {
            root = NewRect("Bar", parent);
            root.sizeDelta = new Vector2(w, h);
            Stretch(Img(root, "Border", null, Ink).rectTransform);
            Image back = Img(root, "Back", null, Hex("#2A1A0E"));
            Stretch(back.rectTransform, 3f, 3f, 3f, 3f);
            inner = w - 6f;
            fill = Img(root, "Fill", null, fillColour).rectTransform;
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.offsetMin = new Vector2(3f, 3f);
            fill.offsetMax = new Vector2(3f, -3f);
            RectTransform line = Img(fill, "Shine", null, new Color(1f, 1f, 1f, lineAlpha)).rectTransform;
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(1f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.offsetMin = new Vector2(0f, -lineHeight);
            line.offsetMax = Vector2.zero;
            if (textSize > 0f)
            {
                text = Label(root, "", textSize, Cream, null, TextAlignmentOptions.Center);
                Stretch(Holder(text));
            }
        }

        public void Set(float share, string words = null)
        {
            fill.sizeDelta = new Vector2(Mathf.Round(inner * Mathf.Clamp01(share)), fill.sizeDelta.y);
            if (words != null && text != null) SetText(text, words);
        }
    }

    // the plant info panel's health bar, as Plant Growth's exp bar draws it (Tommy, 2026-11-29: the exp bars use the same bar
    // as the plant's health): the kit's bar frame sliced at 2x, its fill one art pixel in with the shine over it, the words
    // in white with a dark shadow
    public class KitBar
    {
        public RectTransform root;
        private readonly RectTransform fill;
        private readonly TextMeshProUGUI text;
        private readonly float inner;

        public KitBar(RectTransform parent, float w, float h, Color fillColour, float textSize)
        {
            InsectShowcaseStyle kit = InsectShowcaseStyle.Instance;
            root = Img(parent, "Bar", kit.barFrame, Color.white, Image.Type.Sliced).rectTransform;
            root.sizeDelta = new Vector2(w, h);
            inner = w - 2f * Px;
            fill = Img(root, "Fill", kit.barFill, fillColour).rectTransform;
            fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = new Vector2(Px, 0f);
            fill.sizeDelta = new Vector2(inner, h - 2f * Px);
            Stretch(Img(fill, "Shine", kit.barFillShine, Color.white).rectTransform);
            text = Text(root, "", textSize, Color.white, Hex("#141414"), 2f, false, TextAlignmentOptions.Center);
            Stretch(Holder(text));
        }

        public void Set(float share, string words = null)
        {
            fill.sizeDelta = new Vector2(Mathf.Round(inner * Mathf.Clamp01(share)), fill.sizeDelta.y);
            if (words != null) SetText(text, words);
        }
    }

    // ease out cubic over 0 to 1
    public static float EaseOut(float x)
    {
        x = Mathf.Clamp01(x);
        float k = 1f - x;
        return 1f - k * k * k;
    }

    public static float EaseIn(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * x;
    }

    // the pop (Tommy's mockups): hidden before its start, then over 450 ms from 60% to 110% and back to full size while
    // rising 8 and fading in. rest is where it sits when done
    public static void Pop(RectTransform r, CanvasGroup group, Vector2 rest, float t)
    {
        if (t < 0f)
        {
            group.alpha = 0f;
            r.localScale = Vector3.one * 0.6f;
            r.anchoredPosition = rest + new Vector2(0f, -8f);
            return;
        }
        float u = Mathf.Clamp01(t / 450f);
        float scale = u < 0.6f ? Mathf.Lerp(0.6f, 1.1f, EaseOut(u / 0.6f)) : Mathf.Lerp(1.1f, 1f, (u - 0.6f) / 0.4f);
        r.localScale = Vector3.one * scale;
        r.anchoredPosition = rest + new Vector2(0f, -8f * (1f - EaseOut(u)));
        group.alpha = Mathf.Clamp01(u / 0.3f);
    }
}
