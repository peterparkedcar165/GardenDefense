using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// the Nursery's Tools tab (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt; the look from Tommy's Nursery canvas): one card
// per pickaxe tier (Pickaxes) in a row of three: the pickaxe at 2x on a dark square, its name, its uses a level and its
// Sun a use, and a chip: Owned for the tier the save has, Replaced for the ones before it, the price for the next one,
// "Needs Iron" in grey for the one after (that card dimmed). under them the Shovel's row (a tool from Level 1, tool
// slots come later) and a note
public partial class NurseryMenu
{
    private const int ToolsTab = 2;
    private static readonly Color NeedsGrey = Hex("#9C9C9C");

    private void BuildTools(RectTransform page)
    {
        VerticalLayoutGroup v = page.GetComponent<VerticalLayoutGroup>();
        if (v != null) v.spacing = 12f;
        Pickaxes picks = Pickaxes.Instance;

        RectTransform grid = NewRect("Pickaxes", page);
        GridLayoutGroup g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2((MenuPanel.PageW - 24f) / 3f, 296f);
        g.spacing = new Vector2(12f, 12f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        for (int i = 0; i < picks.tiers.Count; i++) PickaxeCard(grid, i);

        // the shovel: already a tool from Level 1 (Tommy), its tiers come with the tool slots later
        RectTransform row = StripRow(page, 64f);
        Icon(row, "Shovel", picks.shovel, 48f, 48f);
        RectTransform words = Column(row, 2f, null, TextAnchor.MiddleLeft);
        Fill(words);
        Label(words, "Shovel", 20f, Cream, null, TextAlignmentOptions.TopLeft);
        Para(words, "Already a tool from Level 1. Tool slots (up to 4) come later.", 15f, Muted, Ink, 2f);

        Para(page, "Each tier replaces the one before and adds a use. Uses refill every level.\n" +
            "In a level the Pickaxe breaks rocks and boulders only, any time, even during a wave.", 15f, Cream, Ink, 2f);
    }

    private void PickaxeCard(RectTransform grid, int index)
    {
        PickaxeTier tier = Pickaxes.Instance.tiers[index];
        RectTransform card = Column(grid, 8f, new RectOffset(10, 10, 12, 14), TextAnchor.UpperCenter);
        card.name = tier.name;
        card.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = false;
        MenuPanel.Strip(card, MenuPanel.RowWood);
        CanvasGroup group = card.gameObject.AddComponent<CanvasGroup>();

        // the pickaxe at 2x on a dark square
        Image square = Img(card, "Back", null, new Color(0f, 0f, 0f, 0.25f));
        Fixed(square, 136f, 136f);
        Image art = Img(square.rectTransform, "Pickaxe", tier.sprite, Color.white);
        art.preserveAspect = true;
        Stretch(art.rectTransform, 4f, 4f, 4f, 4f);
        if (tier.sprite == null) art.enabled = false;

        Label(card, tier.name, 20f, Cream, null, TextAlignmentOptions.Top);
        Label(card, tier.usesPerLevel + (tier.usesPerLevel == 1 ? " use per level" : " uses per level"), 15f, Muted, null, TextAlignmentOptions.Top);
        RectTransform sun = EncyclopediaUI.Row(card, 6f, TextAnchor.MiddleCenter);
        PlantInfoPanelStyle ps = PlantInfoPanelStyle.Instance;
        Icon(sun, "Sun", ps.sunGlyph, 14f, 14f, ps.normal.sun);
        Label(sun, tier.sunPerUse + " Sun per use", 15f, Muted, null, TextAlignmentOptions.TopLeft);

        PriceButton chip = NewPriceButton(card);
        chip.onClick = () => Pickaxes.Instance.Buy(index);
        refreshers.Add(() =>
        {
            int owned = Pickaxes.Instance.OwnedCount;
            bool have = owned > index, next = owned == index;
            group.alpha = have || next ? 1f : 0.55f;
            if (have) chip.SetWord(owned == index + 1 ? "Owned" : "Replaced", Done, false);
            else if (next) chip.SetPrice(tier.price);
            else
            {
                string before = Pickaxes.Instance.tiers[index - 1].name.Split(' ')[0];
                chip.SetWord("Needs " + before, NeedsGrey, false);
            }
        });
    }
}
