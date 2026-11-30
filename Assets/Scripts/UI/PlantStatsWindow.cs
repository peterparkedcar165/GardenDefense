using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// a plant's numbers for this level (Tommy, 2026-11-30, GD - Wave Preview and Plant Stats Prompt; which numbers is
// Claude's proposal): opened by the info panel's Stats button, over the field left of the right panel, kept up to date
// while it's open. it follows the plant the info panel shows; a plant that died or was uprooted keeps its numbers
// (PlantStats). it first opens against the right panel, its bottom on the screen's bottom, just under the Stats button
// (Tommy, 2026-11-30); the player drags it anywhere by its panel, it stays on the screen and keeps its place until the
// level ends; the X at its top right or escape closes it (Tommy, 2026-11-30: movable, an X instead of the Close button)
public class PlantStatsWindow : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    private static PlantStatsWindow instance;
    private static int closedFrame = -1;

    public static bool IsOpen => instance != null && instance.gameObject.activeSelf;
    public static bool BlocksEscape => IsOpen || closedFrame == Time.frameCount;

    private const float W = 760f, H = 520f;
    // the middle of the field: the screen left of the 464 wide right panel
    private const float CentreX = (1920f - 464f) / 2f;
    private const float Left = CentreX - W / 2f, Top = (1080f - H) / 2f;
    // the X: the kit's small button at 2x, inside the frame's corner (its contents keep TallPanelLook.Inset art px)
    private const float CloseSize = 36f, CloseInset = 20f;

    private PlantStats stats;
    private TextMeshProUGUI title, note;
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
        Centred(Holder(instance.title), CentreX, top + 34f, W - 2f * (CloseInset + CloseSize + 8f), 40f);
        instance.note = Label(win, "", 15f, MenuPanel.Muted, null, TextAlignmentOptions.Top);
        Centred(Holder(instance.note), CentreX, top + 76f, W - 80f, 20f);

        RectTransform body = EncyclopediaUI.Row(win, 40f, TextAnchor.UpperLeft);
        TopLeft(body, left + 60f, top + 110f, W - 120f, H - 150f);
        HorizontalLayoutGroup row = body.GetComponent<HorizontalLayoutGroup>();
        row.childForceExpandWidth = true;
        RectTransform a = Column(body, 2f);
        RectTransform b = Column(body, 2f);

        instance.Group(a, "Damage dealt");
        instance.Line(a, "Total", s => Whole(s.DamageTotal));
        instance.Line(a, "Attacks", s => Whole(s.damageAttack));
        instance.Line(a, "Skill", s => Whole(s.damageSkill));
        instance.Line(a, "Damage over time", s => Whole(s.damageDoT));
        instance.Line(a, "Reactions", s => Whole(s.damageReaction));
        instance.Line(a, "Other", s => Whole(s.damageOther));
        instance.Line(a, "Highest hit", s => Whole(s.highestHit));
        instance.Line(a, "Crits", s => Whole(s.crits));
        instance.Group(a, "Kills");
        instance.Line(a, "Kills", s => Whole(s.kills));
        instance.Line(a, "Elite kills", s => Whole(s.eliteKills));

        instance.Group(b, "Support");
        instance.Line(b, "Healing done", s => Whole(s.healingDone));
        instance.Line(b, "Shielding done", s => Whole(s.shieldingDone));
        instance.Line(b, "Sun made", s => Whole(s.sunMade));
        instance.Group(b, "Taken");
        instance.Line(b, "Damage taken", s => Whole(s.damageTaken));
        instance.Line(b, "Blocked by shields", s => Whole(s.damageBlocked));
        instance.Line(b, "Healing received", s => Whole(s.healingReceived));
        instance.Line(b, "Shielding received", s => Whole(s.shieldingReceived));
        instance.Group(b, "Other");
        instance.Line(b, "Time alive", s => Clock(s.TimeAlive));
        instance.Line(b, "Skill uses", s => Whole(s.skillUses));
        instance.Line(b, "Primers applied", s => Whole(s.primersApplied));
        instance.Line(b, "Reactions started", s => Whole(s.reactionsStarted));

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

    private void Group(RectTransform column, string name)
    {
        if (column.childCount > 0) Spacer(column, 10f, 8f);
        Label(column, name, 20f, Gold, null, TextAlignmentOptions.TopLeft);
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
        SetText(note, stats.Removed ? "This level, until it was removed" : "This level so far");
        foreach ((TextMeshProUGUI text, System.Func<PlantStats, string> value) in lines)
        {
            string v = value(stats);
            if (text.text != v) SetText(text, v);
        }
    }
}
