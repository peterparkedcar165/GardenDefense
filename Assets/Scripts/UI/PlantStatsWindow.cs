using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// a plant's numbers for this level (Tommy, 2026-11-30, GD - Wave Preview and Plant Stats Prompt; which numbers is
// Claude's proposal): opened by the info panel's Stats button, over the field left of the right panel, kept up to date
// while it's open. it follows the plant the info panel shows; a plant that died or was uprooted keeps its numbers
// (PlantStats). Close or escape closes it
public class PlantStatsWindow : MonoBehaviour
{
    private static PlantStatsWindow instance;
    private static int closedFrame = -1;

    public static bool IsOpen => instance != null && instance.gameObject.activeSelf;
    public static bool BlocksEscape => IsOpen || closedFrame == Time.frameCount;

    private const float W = 760f, H = 520f;
    // the middle of the field: the screen left of the 464 wide right panel
    private const float CentreX = (1920f - 464f) / 2f;

    private PlantStats stats;
    private TextMeshProUGUI title, note;
    private readonly List<(TextMeshProUGUI text, System.Func<PlantStats, string> value)> lines = new List<(TextMeshProUGUI, System.Func<PlantStats, string>)>();
    private float nextRefresh;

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
        float left = Mathf.Round(CentreX - W / 2f), top = Mathf.Round((1080f - H - 8f - ButtonHeight) / 2f);
        Image panel = Panel(screen, left, top, W, H);
        panel.raycastTarget = true;

        instance.title = Label(screen, "", 30f, Gold, null, TextAlignmentOptions.Top);
        Centred(Holder(instance.title), CentreX, top + 34f, W - 80f, 40f);
        instance.note = Label(screen, "", 15f, MenuPanel.Muted, null, TextAlignmentOptions.Top);
        Centred(Holder(instance.note), CentreX, top + 76f, W - 80f, 20f);

        RectTransform body = EncyclopediaUI.Row(screen, 40f, TextAnchor.UpperLeft);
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

        Button(screen, "Close", YellowFace, MenuPanel.BrownShadow, CentreX, top + H + 8f, instance.Close);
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
