using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// the Nursery (Tommy, 2026-11-30, GD - Nursery Prompt), opened over the main menu on the settings menu's panel
// (MenuPanel): the wallet on the top border right of the title, tabs Pots, Garden, Greenhouse and Tools, Back under the
// panel. Pots: each pot's upgrade (today's upgrades and prices) and its 4 looks; Garden: the Garden Health steps;
// Greenhouse: the daycare's beds (NurseryMenu.Greenhouse.cs); Tools: the pickaxe tiers (NurseryMenu.Tools.cs, both GD -
// Nursery Round 2 Prompt). prices and bonuses are Claude's placeholders (PotLooks, SaveData.GardenHealthPrices,
// Greenhouse, Pickaxes); skins are not built yet
public partial class NurseryMenu : MonoBehaviour
{
    private static NurseryMenu instance;
    private static int closedFrame = -1;

    public static bool IsOpen => instance != null && instance.gameObject.activeSelf;
    // the escape that closes it opens nothing else (the settings menu)
    public static bool BlocksEscape => IsOpen || closedFrame == Time.frameCount;

    private static readonly Color Muted = MenuPanel.Muted;
    private static readonly Color CantAfford = Hex("#FF8A7A");
    private static readonly Color Done = Hex("#9BE58A");
    private static readonly Color PipOn = Hex("#FFD84A"), PipOff = Hex("#2E2E2E"), PipEdge = Hex("#141414");
    private const int GardenBase = 200, GardenCap = 250;

    private MenuPanel panel;
    private TextMeshProUGUI wallet;
    private readonly List<Action> refreshers = new List<Action>();
    private int shownCurrency = int.MinValue, shownLevel = int.MinValue;

    private static SaveData Save => SaveManager.instance != null ? SaveManager.instance.saveData : null;

    public static void Open(Transform owner)
    {
        if (Save == null) return;
        if (instance == null) Build(owner);
        instance.gameObject.SetActive(true);
        instance.Refresh();
    }

    public void Close()
    {
        ClosePicker();
        gameObject.SetActive(false);
        closedFrame = Time.frameCount;
    }

    private const int PotsTab = 0, GardenTab = 1, GreenhouseTab = 2;

    private static void Build(Transform owner)
    {
        MenuPanel panel = MenuPanel.Create(owner, "Nursery", 100, "Nursery", new[] { "Pots", "Garden", "Greenhouse" });
        instance = panel.gameObject.AddComponent<NurseryMenu>();
        instance.panel = panel;
        panel.AddButton("Back", YellowFace, MenuPanel.BrownShadow, instance.Close);
        panel.LayoutButtons();
        instance.BuildWallet();
        instance.BuildPots(panel.Page(PotsTab));
        instance.BuildGarden(panel.Page(GardenTab));
        instance.BuildGreenhouse(panel.Page(GreenhouseTab));
        panel.TabChanged += _ => instance.Refresh();
    }

    private void Update()
    {
        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
        // escape closes the greenhouse's plant picker first, then the nursery
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !TutorialManager.BlocksEscape)
        {
            if (ClosePicker()) return;
            Close();
            return;
        }
        // a debug key changing the money or the levels shows at once
        SaveData save = Save;
        if (save != null && (save.currency != shownCurrency || save.highestLevelUnlocked != shownLevel)) Refresh();
    }

    private void Refresh()
    {
        SaveData save = Save;
        if (save == null) return;
        shownCurrency = save.currency;
        shownLevel = save.highestLevelUnlocked;
        SetText(wallet, Commas(save.currency));
        foreach (Action r in refreshers) r();
        // the greenhouse's bed count on the name plate while its tab is open
        panel.SetHeaderNote(panel.Tab == GreenhouseTab ? $"Beds {Greenhouse.Beds.Count} / {Greenhouse.Instance.maxBeds}" : null);
    }

    private static string Commas(int n) => n.ToString("#,0", CultureInfo.InvariantCulture);

    // the wallet: the inset box chip, 56 tall, the Pollen icon (32) and the amount (30), across the panel's top border
    // right of the title, its right edge at 1490
    private void BuildWallet()
    {
        RectTransform chip = EncyclopediaUI.Row(panel.Screen, 10f, TextAnchor.MiddleCenter, new RectOffset(14, 14, 0, 0));
        chip.name = "Wallet";
        Inset(chip);
        chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        chip.anchorMin = chip.anchorMax = new Vector2(0f, 1f);
        chip.pivot = new Vector2(1f, 1f);
        chip.anchoredPosition = new Vector2(1490f, -66f);
        chip.sizeDelta = new Vector2(100f, 56f);
        Icon(chip, "Pollen", MenuPanelStyle.Instance.pollen, 32f, 32f);
        wallet = Label(chip, "0", 30f, Cream, null, TextAlignmentOptions.TopLeft);
    }

    private static void Inset(RectTransform r)
    {
        Image box = r.gameObject.AddComponent<Image>();
        box.sprite = InsectShowcaseStyle.Instance.insetBox;
        box.type = box.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        if (box.sprite != null) box.pixelsPerUnitMultiplier = 100f / box.sprite.pixelsPerUnit / Px;
        box.raycastTarget = false;
    }

    // a price button: the inset box chip with the Pollen icon and the price (20); or a word in a colour (MAX, Equip,
    // Equipped). Set changes it; a click does onClick while it's clickable
    private class PriceButton
    {
        public Image icon;
        public TextMeshProUGUI text;
        public Button button;
        public Action onClick;

        public void SetPrice(int price)
        {
            icon.gameObject.SetActive(true);
            bool afford = Save != null && Save.currency >= price;
            SetText(text, Commas(price));
            text.color = afford ? Cream : CantAfford;
            button.interactable = afford;
        }

        public void SetWord(string word, Color colour, bool clickable)
        {
            icon.gameObject.SetActive(false);
            SetText(text, word);
            text.color = colour;
            button.interactable = clickable;
        }
    }

    // the price chip as the pot rows have it (40 tall, the word 20, the icon 24) unless smaller sizes are given (the
    // greenhouse's bed cards)
    private PriceButton NewPriceButton(Transform parent, float height = 40f, float textSize = 20f, float iconSize = 24f, int pad = 10)
    {
        RectTransform chip = EncyclopediaUI.Row(parent, textSize < 20f ? 4f : 6f, TextAnchor.MiddleCenter, new RectOffset(pad, pad, 0, 0));
        chip.name = "Price";
        Inset(chip);
        chip.GetComponent<Image>().raycastTarget = true;
        LayoutElement le = chip.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        PriceButton price = new PriceButton
        {
            icon = Icon(chip, "Pollen", MenuPanelStyle.Instance.pollen, iconSize, iconSize),
            text = Label(chip, "", textSize, Cream, null, TextAlignmentOptions.TopLeft),
        };
        price.button = chip.gameObject.AddComponent<Button>();
        price.button.transition = Selectable.Transition.None;
        price.button.onClick.AddListener(() => { price.onClick?.Invoke(); Refresh(); });
        return price;
    }

    // level pips: 14 square, 4 apart, a 2 unit dark edge, filled gold or empty grey
    private static List<Image> Pips(Transform parent, int count)
    {
        RectTransform row = EncyclopediaUI.Row(parent, 4f, TextAnchor.MiddleCenter);
        row.name = "Pips";
        List<Image> fills = new List<Image>();
        for (int i = 0; i < count; i++)
        {
            RectTransform pip = NewRect("Pip", row);
            Fixed(pip, 14f, 14f);
            Stretch(Img(pip, "Edge", null, PipEdge).rectTransform);
            Image fill = Img(pip, "Fill", null, PipOff);
            Stretch(fill.rectTransform, 2f, 2f, 2f, 2f);
            fills.Add(fill);
        }
        return fills;
    }

    private static void ShowPips(List<Image> pips, int filled)
    {
        for (int i = 0; i < pips.Count; i++) pips[i].color = i < filled ? PipOn : PipOff;
    }

    // a row strip (the sunken strip in the panel's wood) of a fixed height, its parts in a row
    private static RectTransform StripRow(Transform parent, float height)
    {
        RectTransform row = EncyclopediaUI.Row(parent, 16f, TextAnchor.MiddleLeft, new RectOffset(12, 12, 6, 6));
        MenuPanel.Strip(row, MenuPanel.RowWood);
        LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        return row;
    }

    // the pots

    private void BuildPots(RectTransform page)
    {
        VerticalLayoutGroup v = page.GetComponent<VerticalLayoutGroup>();
        if (v != null) v.spacing = 12f;
        PotSection(page, PotKind.FlowerPot, "Flower Pot");
        PotSection(page, PotKind.WaterPot, "Water Pot");
        Para(page, "Pick one look per pot. Every pot of that kind you place in a level uses it, and its bonus goes to the plant in it.",
            15f, Cream, Ink, 2f);
    }

    private void PotSection(RectTransform page, PotKind kind, string label)
    {
        RectTransform section = Column(page, 10f);
        section.name = label;

        // the upgrade row: today's pot, its name and sun cost, the 4 level pips, the price
        RectTransform row = StripRow(section, 76f);
        PotLook basic = PotLooks.Instance.Default(kind);
        Icon(row, "Pot", basic != null ? basic.sprite : null, 56f, 56f);
        RectTransform words = Column(row, 2f, null, TextAnchor.MiddleLeft);
        Fill(words);
        Label(words, label, 20f, Cream, null, TextAlignmentOptions.TopLeft);
        TextMeshProUGUI cost = Label(words, "", 15f, Muted, null, TextAlignmentOptions.TopLeft);
        List<Image> pips = Pips(row, 4);
        PriceButton price = NewPriceButton(row);
        int[] costs = kind == PotKind.FlowerPot ? ShopManager.FlowerPotCosts : ShopManager.WaterPotCosts;
        int[] sun = kind == PotKind.FlowerPot ? ShopManager.FlowerPotSunCosts : ShopManager.WaterPotSunCosts;
        price.onClick = () => BuyPotUpgrade(kind, costs);
        refreshers.Add(() =>
        {
            SaveData save = Save;
            int level = kind == PotKind.FlowerPot ? save.flowerPotLevel : save.waterPotLevel;
            bool locked = kind == PotKind.FlowerPot && save.highestLevelUnlocked < SaveData.FlowerPotRequiredHighestLevelUnlocked;
            ShowPips(pips, level);
            if (locked)
            {
                SetText(cost, $"Unlocks at Level {SaveData.FlowerPotRequiredHighestLevelUnlocked + 1}");
                price.SetWord($"Level {SaveData.FlowerPotRequiredHighestLevelUnlocked + 1}", Muted, false);
            }
            else if (level >= costs.Length)
            {
                SetText(cost, $"Sun cost per pot: {sun[sun.Length - 1]} (max)");
                price.SetWord("MAX", Done, false);
            }
            else
            {
                SetText(cost, level == 0 ? $"Sun cost per pot: not owned yet → {sun[0]}" : $"Sun cost per pot: {sun[level - 1]} → {sun[level]}");
                price.SetPrice(costs[level]);
            }
        });

        // the looks, 4 a row
        RectTransform grid = NewRect("Looks", section);
        GridLayoutGroup g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2((MenuPanel.PageW - 30f) / 4f, 190f);
        g.spacing = new Vector2(10f, 10f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;
        foreach (PotLook look in PotLooks.Instance.For(kind)) LookCard(grid, look);
    }

    private void LookCard(RectTransform grid, PotLook look)
    {
        RectTransform card = Column(grid, 4f, new RectOffset(8, 8, 10, 10), TextAnchor.UpperCenter);
        card.name = look.name;
        card.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = false;
        MenuPanel.Strip(card, MenuPanel.RowWood);
        Icon(card, "Pot", look.sprite, 56f, 56f);
        Label(card, look.name, 20f, Cream, null, TextAlignmentOptions.Top);
        TextMeshProUGUI bonus = Text(card, look.Describe(), 15f, Muted, Ink, 2f, true, TextAlignmentOptions.Top);
        LayoutElement le = Holder(bonus).gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = (MenuPanel.PageW - 30f) / 4f - 16f;
        PriceButton button = NewPriceButton(card);
        button.onClick = () =>
        {
            if (PotLooks.Owns(look)) PotLooks.Equip(look);
            else PotLooks.Buy(look);
        };
        refreshers.Add(() =>
        {
            if (!PotLooks.Owns(look)) button.SetPrice(look.price);
            else if (PotLooks.Instance.Equipped(look.pot) == look) button.SetWord("Equipped", Done, false);
            else button.SetWord("Equip", Gold, true);
        });
    }

    // today's pot upgrades, as the old shop sold them
    private void BuyPotUpgrade(PotKind kind, int[] costs)
    {
        SaveData save = Save;
        if (save == null) return;
        if (kind == PotKind.FlowerPot && save.highestLevelUnlocked < SaveData.FlowerPotRequiredHighestLevelUnlocked) return;
        int level = kind == PotKind.FlowerPot ? save.flowerPotLevel : save.waterPotLevel;
        if (level >= costs.Length || save.currency < costs[level]) return;
        save.currency -= costs[level];
        if (kind == PotKind.FlowerPot) save.flowerPotLevel++;
        else save.waterPotLevel++;
        SaveManager.instance.Save();
    }

    // the garden

    private void BuildGarden(RectTransform page)
    {
        RectTransform row = StripRow(page, 76f);
        Icon(row, "Heart", EndScreenStyle.Instance.heart, 36f, 36f);
        RectTransform words = Column(row, 2f, null, TextAnchor.MiddleLeft);
        Fill(words);
        TextMeshProUGUI health = Label(words, "", 20f, Cream, null, TextAlignmentOptions.TopLeft);
        Para(words, $"Every insect that reaches the garden takes some. +{SaveData.GardenHealthStep} a step, {GardenCap} is the cap.", 15f, Muted, Ink, 2f);
        List<Image> pips = Pips(row, SaveData.GardenHealthPrices.Length);
        PriceButton price = NewPriceButton(row);
        price.onClick = () =>
        {
            SaveData save = Save;
            int step = save.gardenHealthSteps;
            if (step >= SaveData.GardenHealthPrices.Length || save.currency < SaveData.GardenHealthPrices[step]) return;
            save.currency -= SaveData.GardenHealthPrices[step];
            save.gardenHealthSteps++;
            SaveManager.instance.Save();
        };
        refreshers.Add(() =>
        {
            int step = Mathf.Clamp(Save.gardenHealthSteps, 0, SaveData.GardenHealthPrices.Length);
            SetText(health, $"Garden Health {GardenBase + step * SaveData.GardenHealthStep} / {GardenCap}");
            ShowPips(pips, step);
            if (step >= SaveData.GardenHealthPrices.Length) price.SetWord("MAX", Done, false);
            else price.SetPrice(SaveData.GardenHealthPrices[step]);
        });
        // the level end bonus under the row, as on Tommy's Nursery canvas (2026-11-30): perfect from 200
        Para(page, $"Level-end EXP bonus: {GameManager.PerfectGardenHealth} or more counts as perfect, so the extra health is a cushion.\n" +
            $"Under 100: -50%. 100 to {GameManager.PerfectGardenHealth - 1}: +0%. {GameManager.PerfectGardenHealth} and up: +100%.", 15f, Cream, Ink, 2f);
    }
}
