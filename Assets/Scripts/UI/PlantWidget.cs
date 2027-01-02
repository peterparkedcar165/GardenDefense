using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

// the bar widget over a plant (spec: Downloads\gd_plant_widget\README.md): a slim health bar,
// generic extra bars stacked under it (each a value from 0 to 1 and a color, added and removed at
// runtime), and a circle on the bar's left end that fills clockwise as the skill charges and pulses
// when it's ready. a world space canvas built in code, one canvas unit = one art pixel, every
// position and frame inside it a whole pixel; only fill lengths are free, so they glide (see PlaceFill). the widget itself
// follows its owner without snapping (Tommy, 2026-12-22), so it glides along with a moving insect. the owner feeds it every frame (SetHealth, SetSkill,
// SetExtraBar, SetVisible); the look comes from Resources/PlantWidgetStyle.asset. insects get the
// same widget without the circle (Tommy, 2026-11-20), at the style's insect width, enemies in red
public class PlantWidget : MonoBehaviour
{
    private const int HealthBarHeight = 6;
    private const int ExtraBarHeight = 5;
    private const int CircleSize = 16;
    // the circle's 16 px box starts this far left of the bar, so the 12 px circle overlaps the
    // bar's left end by 3 px
    private const int CircleLeftOfBar = 11;
    // same easing speed as the old health bar (Entity.HealthBarLerpSpeed)
    private const float LerpSpeed = 12f;
    private const float DamageChunkDelay = 0.25f;

    private static PlantWidgetStyle _style;
    public static PlantWidgetStyle Style
    {
        get
        {
            if (_style == null) _style = Resources.Load<PlantWidgetStyle>("PlantWidgetStyle");
            return _style;
        }
    }

    private class Bar
    {
        public string key;
        public Color? color;
        public float target;
        public float displayed = -1f;
        public Image frame;
        public Image fill;
        // an optional second fill over the first, in its own colour (overlayTarget below 0: none)
        public Image overlay;
        public Color? overlayColor;
        public float overlayTarget = -1f;
        public float overlayDisplayed = -1f;
        // the temperature bar (SetTemperatureBar): kept the lowest, with a mark at each end of the plant's comfort
        public bool temperature;
        public float markMin, markMax;
        public Image markMinImage, markMaxImage;
    }

    private const string TemperatureKey = "temperature";

    private Transform owner;
    private float baseHeightUnits;
    private Canvas canvas;
    private RectTransform framesRoot, fillsRoot;
    private Image healthFrame, healthFill, shieldFill, chunkFill;
    private Image circleInside, circleCharge, circleOutline, circleGlow;
    private readonly List<Bar> extraBars = new List<Bar>();
    private bool layoutDirty = true;
    private int builtWidth = -1;

    private float health, maxHealth, shield;
    private float displayedHealth = -1f, displayedShield = -1f;
    private float chunkProtection = -1f, lastProtection = -1f, chunkDelay;

    private bool skillUnlocked, skillReady;
    private float chargeTarget, displayedCharge = -1f;

    // false for insects: no skill circle, and the bar takes the style's insect width
    private bool showCircle = true;
    // an enemy's health fill and damage chunk take the style's enemy colours
    private bool enemy;
    // how far the widget's lowest pixel hangs below the circle's middle, so it sits that far above
    // the sprite: the circle's when it has one (as before), else the bottom of the bar stack
    private int lowestBelowMiddle = CircleVisibleHalf;

    // one small square per equipped mulch, coloured by its rarity, in a row just above the health
    // bar (Tommy: plain coloured squares, not mini icons). size and gap: Style.mulchMarkerSize, mulchMarkerGap
    private readonly List<Image> mulchMarkers = new List<Image>();
    private int markerCount;

    // an icon just above the bars and drawn in front of them, up even while the bars are hidden (an insect's primer:
    // Tommy, 2026-12-18, "always" on top of its health bar). a sprite renderer of its own, not part of the canvas, so
    // hiding the bars leaves it up. the newest one set shows; each goes by the key it was set with. they fade in and out (Tommy,
    // 2027-01-02: "when elemental primers get consumed or when they appear, they should fade in and out"), so one that is
    // cleared is still drawn for a moment
    public const float IconFadeSeconds = 0.2f;
    private class TopIcon
    {
        public object key;
        public Sprite sprite;
        public SpriteRenderer drawn;
        // 0 to 1
        public float shown;
        public bool leaves;
    }
    private readonly List<TopIcon> topIcons = new List<TopIcon>();
    private readonly Stack<SpriteRenderer> spareIcons = new Stack<SpriteRenderer>();
    private Transform topIconGroup;
    private float topIconScale = 1f;
    private int topIconGap = 1;
    private bool topIconAllowed = true;
    // the highest pixel of the bars, circle and mulch squares, in canvas units above the widget's middle (Layout)
    private int topEdge = HealthBarHeight / 2;

    // height from the owner's own sprite (FollowSpriteTop): the highest point of its visible
    // pixels, in world units above the owner, taken as the highest seen over its first moments of
    // idle animation so a bobbing petal can't poke through the bar. negative infinity until then
    private const float MeasureSeconds = 1.5f;
    // the 12 px circle hangs this far below its middle, and it's the lowest part of the widget
    private const int CircleVisibleHalf = 6;
    private SpriteRenderer heightSource;
    private int heightOffsetPixels;
    private float measuredTop = float.NegativeInfinity;
    private float measureUntil;
    // each sprite's mesh vertices, read once for every widget (a sprite's mesh doesn't change)
    private static readonly Dictionary<Sprite, Vector2[]> spriteVertices = new Dictionary<Sprite, Vector2[]>();

    private float PixelsPerUnit => Style != null && Style.barHealth != null ? Style.barHealth.pixelsPerUnit : 32f;
    private int Width => Style != null ? Mathf.Max(5, showCircle ? Style.barWidth : Style.insectBarWidth) : 34;

    // baseHeightUnits: how far above the owner's position the middle of the circle sits before the
    // style's verticalOffset, normally the owner's old health bar height. showCircle false: the
    // insect look, bars only
    public static PlantWidget Create(Transform owner, float baseHeightUnits, bool showCircle = true)
    {
        if (Style == null)
        {
            Debug.LogWarning("PlantWidget: Resources/PlantWidgetStyle.asset not found");
            return null;
        }
        GameObject go = new GameObject("PlantWidget", typeof(RectTransform));
        go.transform.SetParent(owner, false);
        PlantWidget widget = go.AddComponent<PlantWidget>();
        widget.owner = owner;
        widget.baseHeightUnits = baseHeightUnits;
        widget.showCircle = showCircle;
        widget.Build();
        return widget;
    }

    public void SetEnemy(bool value) => enemy = value;

    // sits the widget just above this sprite's visible top instead of at the fixed base height, so
    // tall and short plants each get their bar right above them. the sprite's tight mesh follows its
    // opaque pixels, so transparent padding in a sheet doesn't count. extraOffsetPixels is the
    // plant's own nudge (PlantData.widgetHeightOffset)
    public void FollowSpriteTop(SpriteRenderer source, int extraOffsetPixels)
    {
        heightSource = source;
        heightOffsetPixels = extraOffsetPixels;
        measuredTop = float.NegativeInfinity;
        measureUntil = Time.time + MeasureSeconds;
        MeasureSpriteTop();
    }

    // how far off its usual place it is drawn: with a plant pushed aside (Plant.Aside), and the Iris's own over those of the plant
    // she guards
    [System.NonSerialized] public Vector2 shift;

    public bool Shown => canvas != null && canvas.enabled;

    // the room its bars, circle and mulch squares take in the world right now
    public Rect Box
    {
        get
        {
            float unit = Mathf.Max(1, Style.pixelScale) / PixelsPerUnit;
            int left = -(Width / 2) - (showCircle ? CircleLeftOfBar : 0);
            Vector2 at = transform.position;
            return Rect.MinMaxRect(at.x + left * unit, at.y - lowestBelowMiddle * unit, at.x + (Width - Width / 2) * unit, at.y + topEdge * unit);
        }
    }

    private void MeasureSpriteTop()
    {
        if (heightSource == null || owner == null || Time.time > measureUntil) return;
        Sprite sprite = heightSource.sprite;
        if (sprite == null) return;
        Transform source = heightSource.transform;
        float top = float.NegativeInfinity;
        // Sprite.vertices makes a new array on every read, so each sprite's is read once and kept
        if (!spriteVertices.TryGetValue(sprite, out Vector2[] vertices))
        {
            vertices = sprite.vertices;
            spriteVertices[sprite] = vertices;
        }
        foreach (Vector2 vertex in vertices)
            top = Mathf.Max(top, source.TransformPoint(vertex).y);
        top -= owner.position.y + shift.y;
        if (top > measuredTop) measuredTop = top;
    }

    public void SetVisible(bool visible)
    {
        if (canvas != null && canvas.enabled != visible) canvas.enabled = visible;
    }

    // called once per frame by the owner. eases like the old bar: the fill moves toward the real
    // value, a shield that pops just vanishes, and a hit leaves a white chunk that holds for a
    // moment then drains
    public void SetHealth(float currentHealth, float currentMaxHealth, float currentShield, bool shieldJustExpired)
    {
        health = currentHealth;
        maxHealth = currentMaxHealth;
        shield = currentShield;
        float t = 1f - Mathf.Exp(-LerpSpeed * Time.unscaledDeltaTime);

        if (displayedHealth < 0f) { displayedHealth = health; displayedShield = shield; chunkProtection = health + shield; lastProtection = chunkProtection; }
        displayedHealth = Mathf.Lerp(displayedHealth, health, t);
        displayedShield = shieldJustExpired ? shield : Mathf.Lerp(displayedShield, shield, t);

        float protection = health + shield;
        if (shieldJustExpired) { chunkProtection = protection; chunkDelay = 0f; }
        else if (protection < lastProtection) chunkDelay = DamageChunkDelay;
        else if (protection > chunkProtection) { chunkProtection = protection; chunkDelay = 0f; }
        lastProtection = protection;

        if (chunkDelay > 0f) chunkDelay -= Time.unscaledDeltaTime;
        else if (chunkProtection > protection) chunkProtection = Mathf.Lerp(chunkProtection, protection, t);
    }

    // charge from 0 to 1. a recharge eases up, a skill being used drops it at once
    public void SetSkill(bool unlocked, float charge, bool ready)
    {
        skillUnlocked = unlocked;
        skillReady = unlocked && ready;
        chargeTarget = unlocked ? Mathf.Clamp01(charge) : 0f;
        displayedCharge = EaseUpOnly(displayedCharge, chargeTarget);
    }

    // adds the bar the first time a key is used, then updates it. color null = the style's color
    // for its position in the stack
    public void SetExtraBar(string key, float value, Color? color = null)
    {
        Bar bar = FindBar(key);
        if (bar == null)
        {
            bar = new Bar { key = key };
            // the temperature bar stays the lowest
            int temperatureAt = extraBars.FindIndex(b => b.temperature);
            if (temperatureAt >= 0) extraBars.Insert(temperatureAt, bar);
            else extraBars.Add(bar);
            layoutDirty = true;
        }
        bar.color = color;
        bar.target = Mathf.Clamp01(value);
        bar.displayed = EaseUpOnly(bar.displayed, bar.target);
    }

    // the plant's temperature (Tommy, 2026-12-10): the lowest bar, filled to its place on its meter (0 to 1) in a colour for how
    // comfortable it is, with a 1 pixel line where its comfort starts and ends (0 to 1 along the bar). follows the meter at once
    public void SetTemperatureBar(float fraction, Color color, float comfortMin, float comfortMax)
    {
        Bar bar = FindBar(TemperatureKey);
        if (bar == null)
        {
            bar = new Bar { key = TemperatureKey, temperature = true };
            extraBars.Add(bar);
            layoutDirty = true;
        }
        bar.color = color;
        bar.target = Mathf.Clamp01(fraction);
        bar.displayed = bar.target;
        bar.markMin = Mathf.Clamp01(comfortMin);
        bar.markMax = Mathf.Clamp01(comfortMax);
    }

    public void RemoveTemperatureBar()
    {
        if (FindBar(TemperatureKey) != null) RemoveExtraBar(TemperatureKey);
    }

    // a second fill over an extra bar, in its own colour (the Dandelion's second Intercept charge, Tommy 2026-12-05); a value
    // below 0 hides it. the bar must have been set this frame
    public void SetExtraBarOverlay(string key, float value, Color? color)
    {
        Bar bar = FindBar(key);
        if (bar == null) return;
        bar.overlayColor = color;
        bar.overlayTarget = value < 0f ? -1f : Mathf.Clamp01(value);
        bar.overlayDisplayed = value < 0f ? -1f : EaseUpOnly(bar.overlayDisplayed, bar.overlayTarget);
    }

    public void RemoveExtraBar(string key)
    {
        Bar bar = FindBar(key);
        if (bar == null) return;
        if (bar.frame != null) Destroy(bar.frame.gameObject);
        if (bar.fill != null) Destroy(bar.fill.gameObject);
        if (bar.overlay != null) Destroy(bar.overlay.gameObject);
        if (bar.markMinImage != null) Destroy(bar.markMinImage.gameObject);
        if (bar.markMaxImage != null) Destroy(bar.markMaxImage.gameObject);
        extraBars.Remove(bar);
        layoutDirty = true;
    }

    public bool HasExtraBar(string key) => FindBar(key) != null;

    // the owner's equipped mulches as rarity colours, in slot order. only called when they change
    public void SetMulchMarkers(List<Color> colors)
    {
        int count = colors != null ? colors.Count : 0;
        while (mulchMarkers.Count < count)
            mulchMarkers.Add(NewImage("MulchMarker", transform, null, Image.Type.Simple, Color.white));
        for (int i = 0; i < mulchMarkers.Count; i++)
        {
            bool show = i < count;
            mulchMarkers[i].enabled = show;
            if (show) mulchMarkers[i].color = colors[i];
        }
        if (count != markerCount) layoutDirty = true;
        markerCount = count;
    }

    // shows this sprite above the bars until ClearTopIcon(key). scale: world units per sprite unit; gapPixels: the art
    // pixels between the widget's top and the icon's bottom
    public void SetTopIcon(object key, Sprite sprite, float scale, int gapPixels)
    {
        topIconScale = scale;
        topIconGap = Mathf.Max(0, gapPixels);
        if (sprite == null || Style == null) return;
        // the same picture is still going: a renewed primer, which keeps it as it is
        TopIcon icon = topIcons.Find(one => one.key == key || (one.leaves && one.sprite == sprite));
        if (icon != null) topIcons.Remove(icon);
        else icon = new TopIcon { drawn = NewTopIcon() };
        icon.key = key;
        icon.sprite = icon.drawn.sprite = sprite;
        icon.leaves = false;
        topIcons.Add(icon);
    }

    // it fades out from here. one that was never seen is gone at once
    public void ClearTopIcon(object key)
    {
        TopIcon icon = topIcons.Find(one => one.key == key && !one.leaves);
        if (icon == null) return;
        icon.key = null;
        icon.leaves = true;
        if (icon.shown <= 0f || !topIconAllowed) DropTopIcon(icon);
    }

    // it is there at once (a tutorial about it pauses the game)
    public void FinishTopIcon(object key)
    {
        TopIcon icon = topIcons.Find(one => one.key == key);
        if (icon != null) icon.shown = 1f;
    }

    // false hides the icon without forgetting it (the owner dying, or hidden in the dark). one on its way out is gone then
    public void SetTopIconAllowed(bool allowed)
    {
        if (topIconAllowed == allowed) return;
        topIconAllowed = allowed;
        for (int i = topIcons.Count - 1; i >= 0; i--)
        {
            if (!allowed && topIcons[i].leaves) DropTopIcon(topIcons[i]);
            else topIcons[i].drawn.enabled = allowed && topIcons[i].shown > 0f;
        }
    }

    private void DropTopIcon(TopIcon icon)
    {
        topIcons.Remove(icon);
        icon.drawn.enabled = false;
        spareIcons.Push(icon.drawn);
    }

    private SpriteRenderer NewTopIcon()
    {
        if (spareIcons.Count > 0) return spareIcons.Pop();
        if (topIconGroup == null)
        {
            topIconGroup = new GameObject("TopIcons").transform;
            topIconGroup.SetParent(transform, false);
            // they sort on their own, so an insect drawn under the tree tops (a sorting group on the insect) still has them
            // in front of its bar
            UnityEngine.Rendering.SortingGroup group = topIconGroup.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortAtRoot = true;
            group.sortingLayerName = Style.sortingLayer;
            group.sortingOrder = Style.sortingOrder + 1;
        }
        SpriteRenderer made = new GameObject("TopIcon").AddComponent<SpriteRenderer>();
        made.transform.SetParent(topIconGroup, false);
        made.sortingLayerName = Style.sortingLayer;
        made.enabled = false;
        return made;
    }

    // the newest one fades in, the others out. true while any can be seen
    private bool FadeTopIcons()
    {
        bool any = false, newest = true;
        float step = Time.deltaTime / IconFadeSeconds;
        for (int i = topIcons.Count - 1; i >= 0; i--)
        {
            TopIcon icon = topIcons[i];
            bool shows = !icon.leaves && newest;
            if (shows) newest = false;
            icon.shown = Mathf.MoveTowards(icon.shown, shows ? 1f : 0f, step);
            if (icon.leaves && icon.shown <= 0f) { DropTopIcon(icon); continue; }
            bool drawn = topIconAllowed && icon.shown > 0f;
            if (icon.drawn.enabled != drawn) icon.drawn.enabled = drawn;
            if (!drawn) continue;
            any = true;
            icon.drawn.sortingOrder = i;
            icon.drawn.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, icon.shown));
        }
        return any;
    }

    // the icon's drawn part centred on the bar, its lowest drawn pixel topIconGap art pixels above the widget's highest
    // one. the drawn part comes from the sprite's tight mesh, so the blank margins round each icon (not the same on
    // every element's) don't count
    private void PlaceTopIcon(SpriteRenderer drawn)
    {
        Sprite sprite = drawn.sprite;
        // a canvas unit is this many world units, so the icon's local scale is its world scale over it
        float unit = Mathf.Max(1, Style.pixelScale) / PixelsPerUnit;
        float scale = topIconScale / unit;
        Vector3 localScale = new Vector3(scale, scale, 1f);
        if (!spriteVertices.TryGetValue(sprite, out Vector2[] vertices))
        {
            vertices = sprite.vertices;
            spriteVertices[sprite] = vertices;
        }
        float minX = float.PositiveInfinity, maxX = float.NegativeInfinity, minY = float.PositiveInfinity;
        foreach (Vector2 vertex in vertices)
        {
            minX = Mathf.Min(minX, vertex.x);
            maxX = Mathf.Max(maxX, vertex.x);
            minY = Mathf.Min(minY, vertex.y);
        }
        if (float.IsPositiveInfinity(minY)) { minX = maxX = 0f; minY = sprite.bounds.min.y; }
        Vector3 local = new Vector3(-(minX + maxX) * 0.5f * scale, topEdge + topIconGap - minY * scale, 0f);
        Transform icon = drawn.transform;
        if (icon.localScale != localScale) icon.localScale = localScale;
        if (icon.localPosition != local) icon.localPosition = local;
    }

    private Bar FindBar(string key)
    {
        foreach (Bar bar in extraBars)
            if (bar.key == key) return bar;
        return null;
    }

    // same feel as the old cooldown bars: rising values ease in, a drop snaps
    private static float EaseUpOnly(float displayed, float target)
    {
        if (displayed < 0f || target <= displayed) return target;
        return Mathf.Lerp(displayed, target, 1f - Mathf.Exp(-LerpSpeed * Time.unscaledDeltaTime));
    }

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingLayerName = Style.sortingLayer;
        canvas.sortingOrder = Style.sortingOrder;
        // reference pixels per unit = the sprites' own, so a sprite pixel (and a 9 slice border)
        // is exactly one canvas unit. set on the canvas itself, which is all a world space
        // CanvasScaler did here (with a scale factor of 1), without one more Update per widget
        canvas.referencePixelsPerUnit = PixelsPerUnit;
        canvas.scaleFactor = 1f;

        RectTransform rect = (RectTransform)transform;
        rect.sizeDelta = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);

        // back to front: bar frames, bar fills, circle inside, charge, outline, glow
        framesRoot = NewContainer("Frames");
        fillsRoot = NewContainer("Fills");

        healthFrame = NewImage("HealthFrame", framesRoot, Style.barHealth, Image.Type.Sliced, Color.white);
        chunkFill = NewImage("DamageChunk", fillsRoot, Style.fillHealth, Image.Type.Sliced, Style.damageChunk);
        shieldFill = NewImage("Shield", fillsRoot, Style.fillHealth, Image.Type.Sliced, Style.shield);
        healthFill = NewImage("Health", fillsRoot, Style.fillHealth, Image.Type.Sliced, Style.healthHigh);

        if (showCircle)
        {
            circleInside = NewImage("CircleInside", transform, Style.circleInside, Image.Type.Simple, Style.circleInsideColor);
            circleCharge = NewImage("CircleCharge", transform, Style.circleCharge, Image.Type.Filled, Style.chargeColor);
            circleCharge.fillMethod = Image.FillMethod.Radial360;
            circleCharge.fillOrigin = (int)Image.Origin360.Top;
            circleCharge.fillClockwise = true;
            circleCharge.fillAmount = 0f;
            circleOutline = NewImage("CircleOutline", transform, Style.circleOutline, Image.Type.Simple, Style.circleOutlineColor);
            circleGlow = NewImage("CircleGlow", transform, Style.circleGlow, Image.Type.Simple, Style.readyGlowColor);
            circleGlow.enabled = false;
        }

        canvas.enabled = false;
    }

    private RectTransform NewContainer(string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = Vector2.zero;
        return rect;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Image.Type type, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        // every piece is placed by its top left corner, in whole canvas units (art pixels)
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0f, 1f);
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.type = type;
        image.color = color;
        image.raycastTarget = false;
        image.maskable = false;
        image.pixelsPerUnitMultiplier = 1f;
        return image;
    }

    private static void Place(Image image, int left, int top, int width, int height)
    {
        RectTransform rect = image.rectTransform;
        rect.anchoredPosition = new Vector2(left, top);
        rect.sizeDelta = new Vector2(width, height);
    }

    // the layout rules, in art pixels with y up and (0, 0) the middle of the circle:
    // the bar is centred on the plant's x, the circle's box starts 11 px left of the bar, bars
    // stack down sharing one border row, and the stack's middle lines up with the circle's middle
    // (one bar is centred on it)
    private void Layout()
    {
        layoutDirty = false;
        int width = Width;
        builtWidth = width;
        int left = -(width / 2);

        int count = 1 + extraBars.Count;
        int stackHeight = HealthBarHeight + extraBars.Count * ExtraBarHeight - (count - 1);
        int circleTop = CircleSize / 2;
        // without the circle the health bar stays put and any extra bars hang below it
        int top = showCircle ? circleTop - Mathf.FloorToInt((CircleSize - stackHeight) / 2f) : HealthBarHeight / 2;

        Place(healthFrame, left, top, width, HealthBarHeight);
        int barTop = top + 1 - HealthBarHeight;
        for (int i = 0; i < extraBars.Count; i++)
        {
            Bar bar = extraBars[i];
            if (bar.frame == null)
            {
                bar.frame = NewImage("ExtraFrame", framesRoot, Style.barThin, Image.Type.Sliced, Color.white);
                bar.fill = NewImage("ExtraFill", fillsRoot, Style.fillThin, Image.Type.Sliced, Color.white);
                bar.overlay = NewImage("ExtraOverlay", fillsRoot, Style.fillThin, Image.Type.Sliced, Color.white);
            }
            if (bar.temperature && bar.markMinImage == null)
            {
                bar.markMinImage = NewImage("ComfortMin", fillsRoot, null, Image.Type.Simple, Style.temperatureMark);
                bar.markMaxImage = NewImage("ComfortMax", fillsRoot, null, Image.Type.Simple, Style.temperatureMark);
            }
            Place(bar.frame, left, barTop, width, ExtraBarHeight);
            barTop += 1 - ExtraBarHeight;
        }
        int stackBottom = top - stackHeight;
        lowestBelowMiddle = showCircle ? CircleVisibleHalf : -stackBottom;

        int circleLeft = left - CircleLeftOfBar;

        // mulch squares: a row one pixel above the bar's top border, never under the circle (Tommy,
        // 2026-11-20). a full plant's squares span the bar (Tommy, 2026-11-22: bigger, as wide as the
        // health bar), so their size comes from the bar's width: the row starts on the bar's second
        // pixel, the first one clear of the circle's outline on the row above the bar (the outline
        // only covers the bar's first 3 pixels lower down), and ends with the bar. a 42 wide bar
        // gives six 6 pixel squares 1 apart; fewer mulches keep that size, from the left
        int slots = MulchManager.instance != null ? MulchManager.instance.PlantSlots : 6;
        int markerGap = Mathf.Max(0, Style.mulchMarkerGap);
        int markerLeft = left + 1;
        int markerSize = Mathf.Max(1, (left + width - markerLeft - markerGap * (slots - 1)) / slots);
        int markerStep = markerSize + markerGap;
        for (int i = 0; i < markerCount && i < mulchMarkers.Count; i++)
            Place(mulchMarkers[i], markerLeft + i * markerStep, top + 1 + markerSize, markerSize, markerSize);

        topEdge = top;
        if (markerCount > 0) topEdge = Mathf.Max(topEdge, top + 1 + markerSize);
        if (showCircle) topEdge = Mathf.Max(topEdge, circleTop);

        if (!showCircle) return;
        Place(circleInside, circleLeft, circleTop, CircleSize, CircleSize);
        Place(circleCharge, circleLeft, circleTop, CircleSize, CircleSize);
        Place(circleOutline, circleLeft, circleTop, CircleSize, CircleSize);
        Place(circleGlow, circleLeft, circleTop, CircleSize, CircleSize);
    }

    // a fill sits 1 px inside its bar and is exactly as long as its share of the inside, fractions
    // of a pixel included (tommy's call, 2026-11-15: the readme rounded to whole pixels, which made
    // the eased fills step a pixel at a time). its left end and height stay on whole pixels, only
    // its length is free, so the bar glides as it grows and shrinks
    private void PlaceFill(Image fill, Image frame, float fraction)
    {
        float fillWidth = (Width - 2) * Mathf.Clamp01(fraction);
        bool show = fillWidth > 0.01f;
        if (fill.enabled != show) fill.enabled = show;
        if (!show) return;
        RectTransform frameRect = frame.rectTransform;
        RectTransform rect = fill.rectTransform;
        // written only when different, so a settled bar doesn't touch its rect every frame
        Vector2 position = new Vector2(Mathf.Round(frameRect.anchoredPosition.x) + 1f, Mathf.Round(frameRect.anchoredPosition.y) - 1f);
        Vector2 size = new Vector2(fillWidth, Mathf.Round(frameRect.sizeDelta.y) - 2f);
        if (rect.anchoredPosition != position) rect.anchoredPosition = position;
        if (rect.sizeDelta != size) rect.sizeDelta = size;
    }

    // a 1 pixel line across the inside of a bar, on the whole pixel nearest that share of it
    private void PlaceMark(Image mark, Image frame, float fraction)
    {
        if (mark == null) return;
        RectTransform frameRect = frame.rectTransform;
        int inside = Width - 2;
        float x = Mathf.Round(frameRect.anchoredPosition.x) + 1f + Mathf.Clamp(Mathf.Round(inside * fraction), 0f, inside - 1);
        Vector2 position = new Vector2(x, Mathf.Round(frameRect.anchoredPosition.y) - 1f);
        Vector2 size = new Vector2(1f, Mathf.Round(frameRect.sizeDelta.y) - 2f);
        RectTransform rect = mark.rectTransform;
        if (rect.anchoredPosition != position) rect.anchoredPosition = position;
        if (rect.sizeDelta != size) rect.sizeDelta = size;
    }

    private void LateUpdate()
    {
        if (owner == null) { Destroy(gameObject); return; }
        MeasureSpriteTop();
        // the top icon keeps the widget placed while the bars are hidden
        bool barsShown = canvas != null && canvas.enabled;
        bool iconShown = FadeTopIcons();
        if (Style == null || canvas == null || (!barsShown && !iconShown)) return;
        if (layoutDirty || builtWidth != Width) Layout();

        // one canvas unit = one art pixel, times the style's whole number scale, whatever the
        // owner's own scale is
        float ppu = PixelsPerUnit;
        float worldScale = Mathf.Max(1, Style.pixelScale) / ppu;
        Vector3 parentScale = owner.lossyScale;
        Vector3 scale = new Vector3(
            worldScale / (Mathf.Approximately(parentScale.x, 0f) ? 1f : parentScale.x),
            worldScale / (Mathf.Approximately(parentScale.y, 0f) ? 1f : parentScale.y), 1f);
        // scale and position are only written when they differ, so a still plant's widget isn't
        // marked as moved every frame
        if (transform.localScale != scale) transform.localScale = scale;
        // middle of the circle: just above the plant's measured sprite top (its lowest edge a gap
        // above the sprite), or the old fixed height until a sprite has been measured
        float heightPixels = float.IsNegativeInfinity(measuredTop)
            ? Mathf.Round(baseHeightUnits * ppu)
            : Mathf.Ceil(measuredTop * ppu) + Style.gapAboveSprite + lowestBelowMiddle;
        heightPixels += Style.verticalOffset + heightOffsetPixels;
        // right on the owner, its height a whole number of pixels above it: not snapped to the pixel grid (Tommy,
        // 2026-12-22: the bars and the primer icon over them move along with the insect instead of a pixel at a time)
        Vector3 pos = owner.position;
        // and still while its owner shakes from a hit (HitShake)
        Vector3 placed = new Vector3(pos.x + shift.x - HitShake.ShiftOf(owner), pos.y + shift.y + heightPixels / ppu, pos.z);
        if (transform.position != placed) transform.position = placed;

        if (iconShown)
            foreach (TopIcon icon in topIcons)
                if (icon.drawn.enabled) PlaceTopIcon(icon.drawn);
        if (!barsShown) return;

        float totalDisplay = maxHealth + shield;
        if (totalDisplay > 0f)
        {
            // the color follows the bar as it's drawn (the eased health), so it changes as the bar
            // visibly passes each threshold rather than jumping ahead of it
            healthFill.color = enemy ? Style.enemyHealth : Style.HealthColor(maxHealth > 0f ? displayedHealth / maxHealth : 0f);
            PlaceFill(healthFill, healthFrame, displayedHealth / totalDisplay);
            bool hasShield = displayedShield > 0.001f || shield > 0f;
            PlaceFill(shieldFill, healthFrame, hasShield ? (displayedHealth + displayedShield) / totalDisplay : 0f);
            bool chunk = chunkProtection > health + shield + 0.001f;
            chunkFill.color = enemy ? Style.enemyDamageChunk : Style.damageChunk;
            PlaceFill(chunkFill, healthFrame, chunk ? chunkProtection / totalDisplay : 0f);
        }

        for (int i = 0; i < extraBars.Count; i++)
        {
            Bar bar = extraBars[i];
            bar.fill.color = bar.color ?? Style.ExtraBarColor(i);
            PlaceFill(bar.fill, bar.frame, bar.displayed);
            if (bar.overlay != null)
            {
                bar.overlay.color = bar.overlayColor ?? bar.fill.color;
                PlaceFill(bar.overlay, bar.frame, bar.overlayDisplayed < 0f ? 0f : bar.overlayDisplayed);
            }
            if (bar.temperature)
            {
                PlaceMark(bar.markMinImage, bar.frame, bar.markMin);
                PlaceMark(bar.markMaxImage, bar.frame, bar.markMax);
            }
        }

        if (!showCircle) return;
        circleCharge.fillAmount = skillUnlocked ? Mathf.Clamp01(displayedCharge) : 0f;
        if (circleGlow.enabled != skillReady) circleGlow.enabled = skillReady;
        if (skillReady)
        {
            float period = Mathf.Max(0.01f, Style.glowPulsePeriod);
            // the settings' Reduce flashing (Tommy, 2026-11-30): the ready glow held at its brightest instead of pulsing
            float wave = GameSettings.ReduceFlashing ? 1f : (Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / period) + 1f) * 0.5f;
            Color glow = Style.readyGlowColor;
            glow.a = Mathf.Lerp(Style.glowMinAlpha, Style.glowMaxAlpha, wave);
            circleGlow.color = glow;
        }
    }
}
