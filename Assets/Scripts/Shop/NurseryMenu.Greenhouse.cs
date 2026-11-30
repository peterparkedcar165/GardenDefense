using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// the Nursery's Greenhouse tab (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt; the look from Tommy's Nursery canvas): the
// daycare's beds (Greenhouse) as a 5 by 2 grid of cards, 304 tall and 10 apart: the beds bought, then one New Bed card
// with its price, then dim cards (30%) for the rest up to 10. a bed card: "Bed N", its bedding's planter at 2x with the
// plant standing in it, the plant's name, its level against the bedding's cap, an exp bar towards the cap, the exp it
// got from the last level cleared, the next bedding, and two chips: Move Out (or Move In) and the next bedding's price
// (or MAX). Move In opens a picker over the grid with the unlocked plants not in a bed. the "Beds 3 / 10" on the name
// plate is set by Refresh
public partial class NurseryMenu
{
    private const float BedH = 304f, BedGap = 10f;
    private static float BedW => (MenuPanel.PageW - 4f * BedGap) / 5f;
    private static readonly Color BarEdge = Hex("#141414"), BarBack = Hex("#2E2E2E"), BarFill = Hex("#5ED45E");
    private static readonly Color GainGreen = Hex("#9BE58A");
    private static readonly Color Faint = new Color(1f, 241f / 255f, 214f / 255f, 0.35f);

    private class BedCard
    {
        public CanvasGroup group;
        public TextMeshProUGUI title, plus, name, sub, gain, next;
        public Image planter, plant;
        public RectTransform bar, barFill, chips;
        public PriceButton move, buy;
    }

    private readonly List<BedCard> bedCards = new List<BedCard>();
    private RectTransform picker, pickerList;
    private ScrollRect pickerScroll;
    private TextMeshProUGUI pickerTitle;
    private GreenhouseBed pickingFor;
    private static PlantRegistry registry;

    private static PlantData PlantNamed(string plantName)
    {
        if (registry == null) registry = Resources.Load<PlantRegistry>("PlantRegistry");
        if (registry == null || registry.plants == null || string.IsNullOrEmpty(plantName)) return null;
        foreach (PlantData p in registry.plants)
            if (p != null && p.plantName == plantName) return p;
        return null;
    }

    private void BuildGreenhouse(RectTransform page)
    {
        VerticalLayoutGroup v = page.GetComponent<VerticalLayoutGroup>();
        if (v != null) v.spacing = 8f;

        bedGrid = NewRect("Beds", page);
        GridLayoutGroup g = bedGrid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(BedW, BedH);
        g.spacing = new Vector2(BedGap, BedGap);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 5;
        for (int i = 0; i < Greenhouse.Instance.maxBeds; i++) bedCards.Add(BuildBedCard(bedGrid, i));

        int share = Mathf.RoundToInt(Greenhouse.Instance.expShare * 100f);
        Para(page, $"In a bed, a plant sits out of your levels and gets {share}% of each cleared level's EXP, up to its bedding's cap.",
            15f, Cream, Ink, 2f);

        BuildPicker(page);
        refreshers.Add(RefreshBeds);
        panel.TabChanged += _ => ClosePicker();
    }

    private RectTransform bedGrid;

    private BedCard BuildBedCard(RectTransform grid, int index)
    {
        float w = BedW;
        RectTransform card = NewRect("Bed " + (index + 1), grid);
        MenuPanel.Strip(card, MenuPanel.RowWood);
        BedCard c = new BedCard { group = card.gameObject.AddComponent<CanvasGroup>() };

        // the top: "Bed N" at the top left of a 140 by 124 box, the planter at its bottom, the plant standing in it
        float box = Mathf.Round((w - 140f) / 2f);
        c.title = Label(card, "Bed " + (index + 1), 15f, Muted, null, TextAlignmentOptions.TopLeft);
        TopLeft(Holder(c.title), box, 6f, 140f, 20f);
        c.plant = Img(card, "Plant", null, Color.white);
        c.plant.preserveAspect = true;
        c.plus = Text(card, "+", 50f, Faint, Color.clear, 0f, false, TextAlignmentOptions.Top);
        Centred(Holder(c.plus), w / 2f, 40f, 140f, 60f);
        c.planter = Img(card, "Planter", null, Color.white);
        TopLeft(c.planter.rectTransform, Mathf.Round((w - 128f) / 2f), 70f, 128f, 60f);

        c.name = LabelAt(card, "", 20f, Cream, w / 2f, 134f, w - 4f);
        c.sub = LabelAt(card, "", 15f, Muted, w / 2f, 162f, w - 4f);

        // the exp bar towards the cap: 130 by 10, a 2 unit dark edge, grey behind, green fill
        c.bar = Img(card, "Exp Bar", null, BarEdge).rectTransform;
        TopLeft(c.bar, Mathf.Round((w - 130f) / 2f), 184f, 130f, 10f);
        Image back = Img(c.bar, "Back", null, BarBack);
        TopLeft(back.rectTransform, 2f, 2f, 126f, 6f);
        c.barFill = Img(c.bar, "Fill", null, BarFill).rectTransform;
        TopLeft(c.barFill, 2f, 2f, 0f, 6f);

        c.gain = Text(card, "", 15f, GainGreen, Ink, 2f, true, TextAlignmentOptions.Top);
        TopLeft(Holder(c.gain), 2f, 198f, w - 4f, 40f);
        // the next bedding, its last line just over the chips
        c.next = Text(card, "", 15f, Muted, Ink, 2f, true, TextAlignmentOptions.Bottom);
        TopLeft(Holder(c.next), 2f, 222f, w - 4f, 40f);

        c.chips = EncyclopediaUI.Row(card, 4f, TextAnchor.MiddleCenter);
        c.chips.name = "Chips";
        TopLeft(c.chips, 0f, 266f, w, 30f);
        c.move = NewPriceButton(c.chips, 30f, 15f, 16f, 6);
        c.buy = NewPriceButton(c.chips, 30f, 15f, 16f, 6);
        return c;
    }

    // the cards from the save: the beds bought, the New Bed card, the dim rest
    private void RefreshBeds()
    {
        Greenhouse gh = Greenhouse.Instance;
        List<GreenhouseBed> beds = Greenhouse.Beds;
        Sprite straw = gh.beddings.Count > 0 ? gh.beddings[0].planter : null;
        for (int i = 0; i < bedCards.Count; i++)
        {
            BedCard c = bedCards[i];
            if (i < beds.Count) ShowBed(c, beds[i]);
            else if (i == beds.Count) ShowNewBed(c, straw);
            else ShowDimBed(c, straw);
        }
    }

    private void ShowBed(BedCard c, GreenhouseBed bed)
    {
        Greenhouse gh = Greenhouse.Instance;
        Bedding bedding = gh.BeddingOf(bed);
        Bedding next = gh.NextBedding(bed);
        int cap = gh.CapOf(bed);
        string beddingName = bedding != null ? bedding.name : "";
        c.group.alpha = 1f;
        SetPlanter(c, bedding != null ? bedding.planter : null);

        PlantData data = bed.IsEmpty ? null : PlantNamed(bed.plant);
        SaveData save = Save;
        int level = data != null ? save.GetPlantLevel(data.plantName) : 0;
        SetPlant(c, data);
        Holder(c.plus).gameObject.SetActive(data == null);
        FitLine(c.name, data != null ? data.displayName : "Empty", 20f);
        FitLine(c.sub, data != null ? $"Lv {level} / {cap}, {beddingName}" : $"Cap {cap}, {beddingName}", 15f);

        c.bar.gameObject.SetActive(data != null);
        Holder(c.gain).gameObject.SetActive(data != null);
        if (data != null)
        {
            bool atCap = level >= cap;
            int exp = save.GetPlantExp(data.plantName);
            int need = PlantLevelCurve.ExpForNextLevel(level);
            float share = atCap || cap <= 1 ? 1f : Mathf.Clamp01((level - 1 + exp / (float)Mathf.Max(1, need)) / (cap - 1));
            c.barFill.sizeDelta = new Vector2(Mathf.Round(126f * share), 6f);
            if (atCap) SetGain(c, "At the cap:\nno more EXP", CantAfford);
            else if (bed.lastGain > 0) SetGain(c, $"+{Commas(bed.lastGain)} EXP last level", GainGreen);
            else SetGain(c, "No EXP yet", Muted);
        }

        Holder(c.next).gameObject.SetActive(true);
        FitLine(c.next, next != null ? $"Next: {next.name}, cap {next.levelCap}" : "Best bedding", 15f);

        c.move.button.gameObject.SetActive(true);
        c.move.SetWord(data != null ? "Move Out" : "Move In", Gold, true);
        c.move.onClick = () =>
        {
            if (bed.IsEmpty) OpenPicker(bed);
            else Greenhouse.MoveOut(bed);
        };
        c.buy.button.gameObject.SetActive(true);
        if (next != null) c.buy.SetPrice(next.price);
        else c.buy.SetWord("MAX", Done, false);
        c.buy.onClick = () => gh.UpgradeBedding(bed);
    }

    private void ShowNewBed(BedCard c, Sprite straw)
    {
        Greenhouse gh = Greenhouse.Instance;
        c.group.alpha = 1f;
        SetPlanter(c, straw);
        SetPlant(c, null);
        Holder(c.plus).gameObject.SetActive(false);
        FitLine(c.name, "New Bed", 20f);
        string first = gh.beddings.Count > 0 ? gh.beddings[0].name : "";
        FitLine(c.sub, $"Comes with {first}", 15f);
        c.bar.gameObject.SetActive(false);
        Holder(c.gain).gameObject.SetActive(false);
        Holder(c.next).gameObject.SetActive(false);
        c.move.button.gameObject.SetActive(false);
        c.buy.button.gameObject.SetActive(true);
        c.buy.SetPrice(gh.NextBedPrice());
        c.buy.onClick = () => gh.BuyBed();
    }

    private void ShowDimBed(BedCard c, Sprite straw)
    {
        c.group.alpha = 0.3f;
        SetPlanter(c, straw);
        SetPlant(c, null);
        Holder(c.plus).gameObject.SetActive(false);
        SetText(c.name, "");
        SetText(c.sub, "");
        c.bar.gameObject.SetActive(false);
        Holder(c.gain).gameObject.SetActive(false);
        Holder(c.next).gameObject.SetActive(false);
        c.move.button.gameObject.SetActive(false);
        c.buy.button.gameObject.SetActive(false);
    }

    private static void SetPlanter(BedCard c, Sprite sprite)
    {
        c.planter.sprite = sprite;
        c.planter.enabled = sprite != null;
    }

    // the plant standing in the planter, its feet 14 into it: a pixel art plant (a small sprite) at 96, a painted one at 80
    private static void SetPlant(BedCard c, PlantData data)
    {
        Sprite icon = data != null ? data.icon : null;
        c.plant.sprite = icon;
        c.plant.enabled = icon != null;
        if (icon == null) return;
        float size = icon.rect.width <= 128f ? 96f : 80f;
        TopLeft(c.plant.rectTransform, Mathf.Round((BedW - size) / 2f), 84f - size, size, size);
    }

    private static void SetGain(BedCard c, string words, Color colour)
    {
        SetText(c.gain, words);
        c.gain.color = colour;
    }

    // a line on a card: one unit tighter when it's wider than the card (Tommy's -1 for long names), then 2 smaller
    private static void FitLine(TextMeshProUGUI face, string words, float size)
    {
        float room = BedW - 6f;
        float drawn = size;
        if (Width(words, size) > room) drawn = size - 2f;
        face.fontSize = drawn;
        TextMeshProUGUI back = Holder(face).GetComponent<TextMeshProUGUI>();
        if (back != null && back != face) back.fontSize = drawn;
        Spacing(face, Width(words, drawn) > room ? -1f : 0f);
        SetText(face, words);
    }

    // the plant picker: over the grid, the darkened beds behind; the greenhouse badge, the title and Cancel, the unlocked
    // plants not in a bed as buttons (portrait, name, level; 5 a row, 3 rows shown, the rest scroll), a note under them

    private const float PickW = 760f, PickCell = 132f, PickGap = 8f;
    private const int PickColumns = 5, PickRowsShown = 3;

    private void BuildPicker(RectTransform page)
    {
        picker = NewRect("Plant Picker", page);
        Ignore(picker);
        Stretch(picker, -6f, -6f, -6f, -6f);
        Image shade = picker.gameObject.AddComponent<Image>();
        shade.color = new Color(8f / 255f, 6f / 255f, 4f / 255f, 0.72f);
        shade.raycastTarget = true;

        RectTransform strip = Column(picker, 12f, new RectOffset(18, 18, 16, 16));
        strip.name = "Strip";
        MenuPanel.Strip(strip, MenuPanel.RowWood);
        strip.anchorMin = strip.anchorMax = strip.pivot = new Vector2(0.5f, 0.5f);
        strip.anchoredPosition = Vector2.zero;
        strip.sizeDelta = new Vector2(PickW, 100f);
        ContentSizeFitter fit = strip.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform head = EncyclopediaUI.Row(strip, 12f, TextAnchor.MiddleLeft);
        Icon(head, "Greenhouse", Greenhouse.Instance.badge, 44f, 38f);
        pickerTitle = Label(head, "", 20f, Cream, null, TextAlignmentOptions.TopLeft);
        Fill(Holder(pickerTitle));
        PriceButton cancel = NewPriceButton(head, 34f, 20f, 24f, 10);
        cancel.SetWord("Cancel", Gold, true);
        cancel.onClick = () => ClosePicker();

        RectTransform view = NewRect("List", strip);
        view.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        view.gameObject.AddComponent<RectMask2D>();
        pickerScroll = view.gameObject.AddComponent<ScrollRect>();
        pickerScroll.viewport = view;
        pickerScroll.horizontal = false;
        pickerScroll.vertical = true;
        pickerScroll.movementType = ScrollRect.MovementType.Clamped;
        pickerScroll.inertia = false;
        pickerScroll.scrollSensitivity = 40f;
        Fixed(view, -1f, PickCell);

        pickerList = NewRect("Plants", view);
        pickerList.anchorMin = new Vector2(0f, 1f);
        pickerList.anchorMax = new Vector2(1f, 1f);
        pickerList.pivot = new Vector2(0.5f, 1f);
        pickerList.anchoredPosition = Vector2.zero;
        GridLayoutGroup g = pickerList.gameObject.AddComponent<GridLayoutGroup>();
        float inner = PickW - 36f;
        g.cellSize = new Vector2((inner - (PickColumns - 1) * PickGap) / PickColumns, PickCell);
        g.spacing = new Vector2(PickGap, PickGap);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = PickColumns;
        ContentSizeFitter listFit = pickerList.gameObject.AddComponent<ContentSizeFitter>();
        listFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        pickerScroll.content = pickerList;

        Para(strip, "Plants already in a bed aren't listed. A plant in a bed shows locked in the loadout until it moves out.", 15f, Muted, Ink, 2f);
        picker.gameObject.SetActive(false);
    }

    private void OpenPicker(GreenhouseBed bed)
    {
        if (picker == null || bed == null) return;
        pickingFor = bed;
        int number = Greenhouse.Beds.IndexOf(bed) + 1;
        SetText(pickerTitle, $"Move a plant into Bed {number}");

        for (int i = pickerList.childCount - 1; i >= 0; i--)
        {
            GameObject old = pickerList.GetChild(i).gameObject;
            old.SetActive(false);
            Destroy(old);
        }
        SaveData save = Save;
        int count = 0;
        if (registry == null) registry = Resources.Load<PlantRegistry>("PlantRegistry");
        if (registry != null && registry.plants != null)
            foreach (PlantData data in registry.plants)
            {
                if (data == null || !save.unlockedPlants.Contains(data.plantName) || Greenhouse.InBed(data.plantName)) continue;
                PickButton(data, save.GetPlantLevel(data.plantName));
                count++;
            }
        if (count == 0)
        {
            TextMeshProUGUI none = Label(pickerList, "Every plant you have is in a bed.", 15f, Muted, null, TextAlignmentOptions.TopLeft);
            Holder(none).name = "None";
        }
        int rows = Mathf.Clamp((count + PickColumns - 1) / PickColumns, 1, PickRowsShown);
        Fixed(pickerScroll.viewport, -1f, rows * PickCell + (rows - 1) * PickGap);
        pickerList.anchoredPosition = Vector2.zero;
        picker.gameObject.SetActive(true);
        picker.SetAsLastSibling();
    }

    // one plant in the picker: a chip with its portrait, name and level; a click moves it into the bed
    private void PickButton(PlantData data, int level)
    {
        RectTransform chip = Column(pickerList, 4f, new RectOffset(4, 4, 6, 6), TextAnchor.LowerCenter);
        chip.name = data.displayName;
        chip.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = false;
        Inset(chip);
        Image box = chip.GetComponent<Image>();
        box.raycastTarget = true;
        Sprite icon = data.icon;
        float size = icon != null && icon.rect.width <= 128f ? 72f : 64f;
        Icon(chip, "Plant", icon, size, size);
        TextMeshProUGUI name = Label(chip, data.displayName, 15f, Cream, null, TextAlignmentOptions.Top);
        if (Width(data.displayName, 15f) > (PickW - 36f - (PickColumns - 1) * PickGap) / PickColumns - 8f) Spacing(name, -1f);
        Label(chip, "Lv " + level, 15f, Muted, null, TextAlignmentOptions.Top);
        Button button = chip.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.ColorTint;
        button.targetGraphic = box;
        ColorBlock colours = button.colors;
        colours.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        colours.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colours.fadeDuration = 0f;
        button.colors = colours;
        string plantName = data.plantName;
        button.onClick.AddListener(() =>
        {
            GreenhouseBed bed = pickingFor;
            ClosePicker();
            Greenhouse.MoveIn(bed, plantName);
            Refresh();
        });
    }

    // true when the picker was open (escape closes it before the nursery)
    private bool ClosePicker()
    {
        pickingFor = null;
        if (picker == null || !picker.gameObject.activeSelf) return false;
        picker.gameObject.SetActive(false);
        return true;
    }
}
