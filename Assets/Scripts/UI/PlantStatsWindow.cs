using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// a plant's numbers for this level (Tommy, 2026-11-30, GD - Wave Preview and Plant Stats Prompt): opened by the info
// panel's Stats button, kept up to date while it's open. it follows the plant the info panel shows; a plant that died or
// was uprooted keeps its numbers (PlantStats). Tommy's layout (2026-11-30): the plant's name over a line, then its
// numbers in three parts, Offensive on the left, Defensive and Supportive on the right, each group under a bold gold
// title (the parts' colours are Claude's). it first opens against the right panel, its bottom on the screen's bottom, just under the Stats button
// (Tommy, 2026-11-30); the player drags it anywhere by its panel, it stays on the screen and keeps its place until the
// level ends; the X at its top right or escape closes it (Tommy, 2026-11-30: movable, an X instead of the Close button)
public class PlantStatsWindow : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    private static PlantStatsWindow instance;
    private static int closedFrame = -1;

    public static bool IsOpen => instance != null && instance.gameObject.activeSelf;
    public static bool BlocksEscape => IsOpen || closedFrame == Time.frameCount;

    private const float W = 900f, H = 490f;
    // the middle of the field: the screen left of the 464 wide right panel (where it's laid out before it's placed)
    private const float CentreX = (1920f - 464f) / 2f;
    private const float Left = CentreX - W / 2f, Top = (1080f - H) / 2f;
    // the body: 50 in from the sides, its columns 340 and 400 wide, 60 apart, under the title's line
    private const float Pad = 50f, LeftColumn = 340f, RightColumn = 400f, ColumnGap = 60f, LineY = 72f, BodyY = 88f;
    private static readonly Color Offensive = Hex("#FF8A7A"), Defensive = Hex("#8FD0FF"), Supportive = Hex("#9BE58A");
    private static readonly Color LineColour = new Color(1f, 241f / 255f, 214f / 255f, 0.35f);
    // the X: the kit's small button at 2x, inside the frame's corner (its contents keep TallPanelLook.Inset art px)
    private const float CloseSize = 36f, CloseInset = 20f;

    private PlantStats stats;
    private TextMeshProUGUI title;
    private readonly List<(TextMeshProUGUI text, System.Func<PlantStats, string> value)> lines = new List<(TextMeshProUGUI, System.Func<PlantStats, string>)>();
    private float nextRefresh;
    // everything of the window in one rect over the screen, moved together; the screen it's laid out on
    private RectTransform window, screen;
    private Vector2 dragFrom;

    public static void Toggle(PlantStats stats)
    {
        if (IsOpen && instance.stats == stats) { instance.Close(); return; }
        Show(stats);
    }

    public static void Show(PlantStats stats)
    {
        if (stats == null) return;
        if (instance == null) Build();
        instance.stats = stats;
        instance.gameObject.SetActive(true);
        instance.Refresh();
    }

    // the info panel moved to another plant: the window, if open, follows it
    public static void Follow(PlantStats stats)
    {
        if (IsOpen && stats != null && instance.stats != stats) Show(stats);
    }

    public void Close()
    {
        gameObject.SetActive(false);
        closedFrame = Time.frameCount;
    }

    private static string Whole(float v) => Mathf.RoundToInt(v).ToString("#,0", CultureInfo.InvariantCulture);

    private static string Clock(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return $"{s / 60}:{s % 60:00}";
    }

    private static void Build()
    {
        RectTransform root = NewCanvas("Plant Stats", 40, out RectTransform screen);
        instance = root.gameObject.AddComponent<PlantStatsWindow>();
        instance.screen = screen;
        RectTransform win = NewRect("Window", screen);
        Stretch(win);
        instance.window = win;

        float left = Mathf.Round(Left), top = Mathf.Round(Top);
        Image panel = Panel(win, left, top, W, H);
        // the panel takes the pointer: a drag on it moves the window (OnDrag, reached through the canvas), and no click
        // falls through to the level
        panel.raycastTarget = true;

        instance.title = Label(win, "", 30f, Gold, null, TextAlignmentOptions.Top);
        Centred(Holder(instance.title), CentreX, top + 26f, W - 2f * (CloseInset + CloseSize + 8f), 40f);
        // a line under the name (Tommy, 2026-11-30: instead of "This level so far")
        Image line = Img(win, "Line", null, LineColour);
        TopLeft(line.rectTransform, left + Pad, top + LineY, W - 2f * Pad, 2f);

        RectTransform body = EncyclopediaUI.Row(win, ColumnGap, TextAnchor.UpperLeft);
        TopLeft(body, left + Pad, top + BodyY, W - 2f * Pad, H - BodyY - 30f);
        RectTransform a = Column(body, 0f);
        Fixed(a, LeftColumn, -1f);
        RectTransform b = Column(body, 0f);
        Fixed(b, RightColumn, -1f);

        instance.Part(a, "Offensive", Offensive);
        instance.Group(a, "Damage Dealt");
        instance.Line(a, "Attack Damage", s => Whole(s.damageAttack));
        instance.Line(a, "Passive Damage", s => Whole(s.damagePassive));
        instance.Line(a, "Skill Damage", s => Whole(s.damageSkill));
        instance.Line(a, "Damage Over Time", s => Whole(s.damageDoT));
        instance.Line(a, "Elemental Reactions", s => Whole(s.damageReaction));
        instance.Line(a, "Critical Hits", s => Whole(s.crits));
        instance.Line(a, "Total Damage Dealt", s => Whole(s.DamageTotal));
        instance.Group(a, "Kill Participations");
        instance.Line(a, "Kills", s => Whole(s.kills));
        instance.Line(a, "Assists", s => Whole(s.assists));

        instance.Part(b, "Defensive", Defensive);
        instance.Group(b, "Damage Taken");
        instance.Line(b, "Physical Damage Taken", s => Whole(s.physicalTaken));
        instance.Line(b, "Magic Damage Taken", s => Whole(s.magicTaken));
        instance.Line(b, "Total Damage Taken", s => Whole(s.DamageTakenTotal));
        instance.Part(b, "Supportive", Supportive);
        instance.Group(b, "Healing and Shielding");
        instance.Line(b, "Healing Done", s => Whole(s.healingDone));
        instance.Line(b, "Healing Received", s => Whole(s.healingReceived));
        instance.Line(b, "Damage Blocked", s => Whole(s.damageBlocked));
        instance.Group(b, "Miscellaneous");
        instance.Line(b, "Sun Generated", s => Whole(s.sunMade));
        instance.Line(b, "Primers Applied", s => Whole(s.primersApplied));
        instance.Line(b, "Elemental Reactions Initiated", s => Whole(s.reactionsStarted));

        CloseX(win, left + W - CloseInset - CloseSize, top + CloseInset, instance.Close);
        instance.PlaceAgainstPanel();
    }

    // the first place (Tommy, 2026-11-30): the window's right edge against the right panel's frame, its bottom on the
    // screen's bottom, which leaves it just under the info panel's Stats button
    private void PlaceAgainstPanel()
    {
        Canvas.ForceUpdateCanvases();
        Rect area = ScreenArea();
        float right = area.xMax - 464f;
        RectTransform frame = PlantUpgradeUI.instance != null ? PlantUpgradeUI.instance.RightPanelRect : null;
        if (frame != null)
        {
            Vector3[] corners = new Vector3[4];
            frame.GetWorldCorners(corners);
            Canvas canvas = frame.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            right = ToLayout(RectTransformUtility.WorldToScreenPoint(cam, corners[0])).x;
        }
        window.anchoredPosition = Clamp(new Vector2(right - (Mathf.Round(Left) + W), Mathf.Round(Top) + H - area.yMax));
    }

    // a screen point in the window's layout: units from the 1920 by 1080 screen's top left, y down
    private Vector2 ToLayout(Vector2 screenPoint)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(screen, screenPoint, null, out Vector2 local);
        return new Vector2(local.x + 960f, 540f - local.y);
    }

    // the whole screen in the layout's units (wider or taller than 1920 by 1080 on other screen shapes)
    private Rect ScreenArea()
    {
        Vector2 a = ToLayout(Vector2.zero), b = ToLayout(new Vector2(Screen.width, Screen.height));
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    // an offset that keeps the panel inside the screen
    private Vector2 Clamp(Vector2 offset)
    {
        Rect area = ScreenArea();
        float left = Mathf.Round(Left), top = Mathf.Round(Top);
        offset.x = Mathf.Clamp(offset.x, area.xMin - left, area.xMax - left - W);
        offset.y = Mathf.Clamp(offset.y, top + H - area.yMax, top - area.yMin);
        return new Vector2(Mathf.Round(offset.x), Mathf.Round(offset.y));
    }

    // the X at the top right (Tommy, 2026-11-30): the kit's small square button (the mulch Sell popup's) at 2x in the info
    // panel's button colours, lighter under the pointer, an X on it
    private static void CloseX(RectTransform parent, float x, float y, System.Action onClick)
    {
        PlantInfoPanelStyle ps = PlantInfoPanelStyle.Instance;
        Image face = Img(parent, "Close", ps.button, ps.normal.face);
        TopLeft(face.rectTransform, x, y, CloseSize, CloseSize);
        face.raycastTarget = true;
        TextMeshProUGUI mark = Label(face.rectTransform, "X", 20f, ps.normal.text, ps.normal.shadow, TextAlignmentOptions.Center);
        Stretch(Holder(mark));
        Button button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colours = button.colors;
        colours.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        colours.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colours.selectedColor = Color.white;
        colours.fadeDuration = 0f;
        button.colors = colours;
        button.onClick.AddListener(() => onClick());
    }

    // a part of the window (Offensive, Defensive, Supportive), bold in its own colour, a little space over it after
    // the column's first
    private void Part(RectTransform column, string name, Color colour)
    {
        if (column.childCount > 0) Spacer(column, 10f, 12f);
        Bold(Label(column, name, 24f, colour, null, TextAlignmentOptions.TopLeft));
        partJustOpened = true;
    }

    // a group's title: bold gold (Tommy, 2026-11-30), space over it unless it opens its part
    private bool partJustOpened;

    private void Group(RectTransform column, string name)
    {
        if (column.childCount > 0 && !partJustOpened) Spacer(column, 10f, 8f);
        partJustOpened = false;
        Bold(Label(column, name, 20f, Gold, null, TextAlignmentOptions.TopLeft));
    }

    private static void Bold(TextMeshProUGUI face)
    {
        face.fontStyle = FontStyles.Bold;
        TextMeshProUGUI back = Holder(face).GetComponent<TextMeshProUGUI>();
        if (back != null) back.fontStyle = FontStyles.Bold;
    }

    private void Line(RectTransform column, string label, System.Func<PlantStats, string> value)
    {
        RectTransform row = EncyclopediaUI.Row(column, 8f, TextAnchor.MiddleLeft);
        TextMeshProUGUI words = Label(row, label, 20f, Cream, null, TextAlignmentOptions.TopLeft);
        Fill(Holder(words));
        TextMeshProUGUI number = Label(row, "0", 20f, Cream, null, TextAlignmentOptions.TopRight);
        lines.Add((number, value));
    }

    // dragging: the window follows the pointer in the screen's own units, its panel kept inside the screen
    public void OnBeginDrag(PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(screen, eventData.position, eventData.pressEventCamera, out dragFrom);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(screen, eventData.position, eventData.pressEventCamera, out Vector2 now)) return;
        Vector2 moved = now - dragFrom;
        dragFrom = now;
        window.anchoredPosition = Clamp(window.anchoredPosition + moved);
    }

    private void Update()
    {
        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
        if (Time.unscaledTime < nextRefresh) return;
        Refresh();
    }

    private void Refresh()
    {
        nextRefresh = Time.unscaledTime + 0.2f;
        if (stats == null) return;
        SetText(title, stats.displayName);
        foreach ((TextMeshProUGUI text, System.Func<PlantStats, string> value) in lines)
        {
            string v = value(stats);
            if (text.text != v) SetText(text, v);
        }
    }
}
