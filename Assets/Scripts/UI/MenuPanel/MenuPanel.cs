using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// the big menu panel (Tommy, 2026-11-30, GD - Settings Menu Prompt): a canvas of its own over everything, the level or
// the menu behind under a dark green veil, Tommy's frame (1400 by 900, left 260, top 64) with its fill tile inside, the
// gold leafy title on its top border, a column of tab planks on the left (the open one green, the rest yellow), the open
// tab's page on the right under a name plate, and a row of plank buttons under the panel. the settings menu and the
// nursery are built on it. canvas units of a 1920 by 1080 screen, y down from the top left
public class MenuPanel : MonoBehaviour
{
    public const float PanelX = 260f, PanelY = 64f, PanelW = 1400f, PanelH = 900f;
    // the inside: 102 from the top, 81 from the sides, 79 from the bottom
    public const float ContentX = PanelX + 81f, ContentY = PanelY + 102f, ContentW = 1238f, ContentH = 719f;
    public const float TabW = 300f, TabH = 60f, TabGap = 16f;
    // the right column, its page under the 58 tall name plate and 12 of space
    public const float PageX = ContentX + TabW + 40f, PageW = 898f;
    public const float PageY = ContentY + 58f + 12f, PageH = ContentH - 58f - 12f;
    public const float ButtonsY = 988f, ButtonGap = 30f;

    public static readonly Color Veil = new Color(8f / 255f, 16f / 255f, 10f / 255f, 0.74f);
    public static readonly Color TitleGold = Hex("#F0B32A");
    public static readonly Color BrownShadow = Hex("#4A2814");
    public static readonly Color GreenShadow = Hex("#1D3D12");
    public static readonly Color Muted = Hex("#D9C7A8");
    public static readonly Color RowWood = Hex("#945B3D");

    public RectTransform Screen { get; private set; }
    public int Tab { get; private set; }
    public event Action<int> TabChanged;

    private readonly List<string> tabNames = new List<string>();
    private readonly List<PlankButton> tabPlanks = new List<PlankButton>();
    private readonly List<RectTransform> pages = new List<RectTransform>();
    private readonly List<RectTransform> buttons = new List<RectTransform>();
    private TextMeshProUGUI header;
    private RectTransform plate;
    private TextMeshProUGUI headerNote;

    public static GameControlsStyle.ButtonColors Look(Color face, Color shadow) =>
        new GameControlsStyle.ButtonColors(face, Mul(face, 1.12f), Mul(face, 0.88f), Cream, shadow);

    private static GameControlsStyle.ButtonColors OpenTab => Look(GreenFace, GreenShadow);
    private static GameControlsStyle.ButtonColors ClosedTab => Look(YellowFace, BrownShadow);

    // a closed panel, its canvas a child of owner (so it lives as long as owner does)
    public static MenuPanel Create(Transform owner, string name, int order, string title, IList<string> tabs)
    {
        RectTransform root = NewCanvas(name, order, out RectTransform screen);
        if (owner != null) root.SetParent(owner, false);
        MenuPanel panel = root.gameObject.AddComponent<MenuPanel>();
        panel.Screen = screen;
        panel.Build(root, title, tabs);
        root.gameObject.SetActive(false);
        return panel;
    }

    private void Build(RectTransform root, string title, IList<string> tabs)
    {
        Image veil = Img(root, "Veil", null, Veil);
        Stretch(veil.rectTransform);
        veil.raycastTarget = true;
        veil.transform.SetAsFirstSibling();

        // Tommy's frame: the fill tile 61 in from every side, the border over it, both tiled at 1 art pixel a unit
        MenuPanelStyle style = MenuPanelStyle.Instance;
        Image fill = Img(Screen, "Panel Fill", style.fillTile, Color.white, Image.Type.Tiled, 1f);
        TopLeft(fill.rectTransform, PanelX + 61f, PanelY + 61f, PanelW - 122f, PanelH - 122f);
        if (style.fillTile == null) fill.color = Hex("#9A6440");
        Image border = Img(Screen, "Panel Border", style.border, Color.white, Image.Type.Tiled, 1f);
        border.fillCenter = false;
        TopLeft(border.rectTransform, PanelX, PanelY, PanelW, PanelH);
        if (style.border == null) border.enabled = false;

        for (int i = 0; i < tabs.Count; i++)
        {
            int index = i;
            tabNames.Add(tabs[i]);
            PlankButton plank = Plank(Screen, tabs[i], YellowFace, BrownShadow, TabW / 1.5f, 1.5f, () => ShowTab(index));
            Centred(plank.Rect, ContentX + TabW / 2f, ContentY + i * (TabH + TabGap), TabW / 1.5f, TabH / 1.5f);
            tabPlanks.Add(plank);

            RectTransform page = NewRect("Page " + tabs[i], Screen);
            TopLeft(page, PageX, PageY, PageW, PageH);
            VerticalLayoutGroup v = page.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10f;
            v.childAlignment = TextAnchor.UpperLeft;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            pages.Add(page);
        }

        // the name plate over the page, the open tab's name in gold
        SkillTreeStyle st = SkillTreeStyle.Instance;
        plate = NewRect("Plate", Screen);
        TopLeft(plate, PageX, ContentY, PageW, 58f);
        Stretch(Img(plate, "Wood", st.namePlate, PlateWood, Image.Type.Sliced).rectTransform);
        if (st.namePlateTrim != null) Stretch(Img(plate, "Trim", st.namePlateTrim, Color.white, Image.Type.Sliced).rectTransform);
        header = Label(plate, "", 30f, Gold);
        TopLeft(Holder(header), 0f, 10f, PageW, 40f);

        // the title on the panel's top border (its top at 32), over the frame: the leafy plank at 4 units an art pixel
        PlankButton plankTitle = Title(Screen, title, TitleGold, BrownShadow, 4f, 476f, 32f, 50f);
        plankTitle.transform.SetAsLastSibling();

        ShowTab(0);
    }

    public RectTransform Page(int tab) => pages[tab];

    public void ShowTab(int tab)
    {
        if (tab < 0 || tab >= pages.Count) return;
        Tab = tab;
        for (int i = 0; i < pages.Count; i++)
        {
            pages[i].gameObject.SetActive(i == tab);
            tabPlanks[i].SetColors(i == tab ? OpenTab : ClosedTab);
        }
        SetText(header, tabNames[tab]);
        SetHeaderNote(null);
        TabChanged?.Invoke(tab);
    }

    // a few words on the name plate right of the open tab's name, 20 in the muted colour (the greenhouse's "Beds 3 / 10",
    // Tommy's Nursery canvas, 2026-11-30); null or empty hides them. a tab change hides them again
    public void SetHeaderNote(string words)
    {
        if (string.IsNullOrEmpty(words))
        {
            if (headerNote != null) Holder(headerNote).gameObject.SetActive(false);
            return;
        }
        if (headerNote == null) headerNote = Label(plate, "", 20f, Muted, null, TextAlignmentOptions.TopLeft);
        RectTransform holder = Holder(headerNote);
        holder.gameObject.SetActive(true);
        SetText(headerNote, words);
        // 16 right of the centred name, level with it
        float x = Mathf.Round(PageW / 2f + Width(tabNames[Tab], 30f) / 2f + 16f);
        TopLeft(holder, x, 17f, Mathf.Max(10f, PageW - x - 12f), 26f);
    }

    // a plank button under the panel (330 by 60, its word 30); LayoutButtons centres the shown ones, 30 apart
    public GameObject AddButton(string word, Color face, Color shadow, Action onClick)
    {
        RectTransform holder = NewRect(word, Screen);
        Centred(holder, 960f, ButtonsY, ButtonWidth, ButtonHeight);
        Button(holder, word, face, shadow, ButtonWidth / 2f, 0f, onClick);
        buttons.Add(holder);
        return holder.gameObject;
    }

    public void LayoutButtons()
    {
        int shown = 0;
        foreach (RectTransform b in buttons) if (b.gameObject.activeSelf) shown++;
        float x = 960f - (shown * ButtonWidth + Mathf.Max(0, shown - 1) * ButtonGap) / 2f + ButtonWidth / 2f;
        foreach (RectTransform b in buttons)
        {
            if (!b.gameObject.activeSelf) continue;
            Centred(b, x, ButtonsY, ButtonWidth, ButtonHeight);
            x += ButtonWidth + ButtonGap;
        }
    }

    // the rows

    // a setting's row: the sunken strip in the panel's wood at 2x, at least 56 tall (4 in at the top and bottom, 12 at
    // the sides), its label (20, cream) with the description under it (15), and the control right aligned in a 340 wide
    // box at the right. returns the row; control is that box
    public static RectTransform Row(Transform page, string label, string desc, out RectTransform control, float minHeight = 56f)
    {
        RectTransform row = EncyclopediaUI.Row(page, 20f, TextAnchor.MiddleLeft, new RectOffset(12, 12, 4, 4));
        row.name = "Row " + label;
        Strip(row, RowWood);
        LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
        le.minHeight = minHeight;

        RectTransform words = Column(row, 4f, null, TextAnchor.MiddleLeft);
        Fill(words);
        Label(words, label, 20f, Cream, null, TextAlignmentOptions.TopLeft);
        if (!string.IsNullOrEmpty(desc)) Para(words, desc, 15f, Muted, Ink, 2f);

        control = EncyclopediaUI.Row(row, 10f, TextAnchor.MiddleRight);
        control.name = "Control";
        LayoutElement box = control.gameObject.AddComponent<LayoutElement>();
        box.minWidth = box.preferredWidth = 340f;
        box.flexibleWidth = 0f;
        box.minHeight = 36f;
        return row;
    }

    // the kit's sunken strip (InfoPanel strip_sunken) at 2x in a colour, on an object of its own
    public static Image Strip(RectTransform r, Color colour)
    {
        Image strip = r.gameObject.AddComponent<Image>();
        strip.sprite = InsectShowcaseStyle.Instance.stripSunken;
        strip.type = strip.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        if (strip.sprite != null) strip.pixelsPerUnitMultiplier = 100f / strip.sprite.pixelsPerUnit / Px;
        strip.color = colour;
        strip.raycastTarget = false;
        return strip;
    }

    // the end screens' chip (the inset box at 2x) as tall as given, padded at the sides, its word at 20. clickable when
    // onClick is given
    public static TextMeshProUGUI Chip(Transform parent, string word, Color colour, float height, int pad, Action onClick = null)
    {
        RectTransform chip = EncyclopediaUI.Row(parent, 0f, TextAnchor.MiddleCenter, new RectOffset(pad, pad, 0, 0));
        chip.name = "Chip " + word;
        Image box = chip.gameObject.AddComponent<Image>();
        box.sprite = InsectShowcaseStyle.Instance.insetBox;
        box.type = box.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        if (box.sprite != null) box.pixelsPerUnitMultiplier = 100f / box.sprite.pixelsPerUnit / Px;
        box.raycastTarget = onClick != null;
        LayoutElement le = chip.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        TextMeshProUGUI text = Label(chip, word, 20f, colour, null, TextAlignmentOptions.Center);
        if (onClick != null)
        {
            UnityEngine.UI.Button button = chip.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.transition = Selectable.Transition.ColorTint;
            button.targetGraphic = box;
            ColorBlock c = button.colors;
            c.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            c.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0f;
            button.colors = c;
            button.onClick.AddListener(() => onClick());
        }
        return text;
    }
}
