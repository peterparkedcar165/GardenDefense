using System.Collections.Generic;
using UnityEngine;

// a tutorial for every plant the player unlocks (Tommy, 2026-12-27: "for every plant that is unlocked, we should make a new
// tutorial"): the plant introduces itself once, the first time it's brought to a level, in the setup phase right after the
// fertilizer is picked (FertilizerSelectionUI). the Acorn Knight, the Sunflower and the Waterlily have theirs in levels 1 to 3.
// when they show is Claude's pick (proposal): one a level start, the plant unlocked last first, the others at a later start.
// page 2 waits for the plant to be placed, so a plant that can't be placed here yet waits for another level: no tile and no
// Flower Pot for it, or too little Sun
public static class PlantTutorials
{
    // by PlantData.plantName. a new plant needs its id, its pages and a line here
    private static readonly Dictionary<string, (string id, TutorialPage[] pages)> introductions =
        new Dictionary<string, (string id, TutorialPage[] pages)>
    {
        { "Rhodiola", (TutorialIds.PlantRhodiola, TutorialContent.PlantRhodiola) },
        { "PoisonShroom", (TutorialIds.PlantPoisonShroom, TutorialContent.PlantPoisonShroom) },
        { "Calendula", (TutorialIds.PlantCalendula, TutorialContent.PlantCalendula) },
        { "BogIris", (TutorialIds.PlantBogIris, TutorialContent.PlantBogIris) },
        { "Dandelion", (TutorialIds.PlantDandelion, TutorialContent.PlantDandelion) },
        { "Snowdrop", (TutorialIds.PlantSnowdrop, TutorialContent.PlantSnowdrop) },
        { "LeafRanger", (TutorialIds.PlantLeafRanger, TutorialContent.PlantLeafRanger) },
        { "AloeVera", (TutorialIds.PlantAloeVera, TutorialContent.PlantAloeVera) },
        { "Saguaro", (TutorialIds.PlantSaguaro, TutorialContent.PlantSaguaro) },
        { "Holly", (TutorialIds.PlantHolly, TutorialContent.PlantHolly) },
        { "Zinnia", (TutorialIds.PlantZinnia, TutorialContent.PlantZinnia) },
        { "Begonia", (TutorialIds.PlantBegonia, TutorialContent.PlantBegonia) },
        { "BirdOfParadise", (TutorialIds.PlantBirdOfParadise, TutorialContent.PlantBirdOfParadise) },
        { "Glowshroom", (TutorialIds.PlantGlowshroom, TutorialContent.PlantGlowshroom) },
        { "NeriumOleander", (TutorialIds.PlantOleander, TutorialContent.PlantOleander) },
        { "Stargazer", (TutorialIds.PlantStargazer, TutorialContent.PlantStargazer) },
        { "Carrot", (TutorialIds.PlantCarrot, TutorialContent.PlantCarrot) },
        { "Gloriosa", (TutorialIds.PlantGloriosa, TutorialContent.PlantGloriosa) },
        { "Hellebore", (TutorialIds.PlantHellebore, TutorialContent.PlantHellebore) },
        { "Anemone", (TutorialIds.PlantAnemone, TutorialContent.PlantAnemone) },
        { "Kelp", (TutorialIds.PlantKelp, TutorialContent.PlantKelp) },
    };

    // the ground a Flower Pot can go on (Tile.OnMouseDown)
    private static readonly TileType[] potGrounds =
        { TileType.Grass, TileType.Dirt, TileType.Sand, TileType.Cave, TileType.Snow, TileType.Seafloor };

    // shows the introduction of one plant of the loadout that hasn't had it yet, if there is one. true if it did
    public static bool TryShow()
    {
        TutorialManager tutorials = TutorialManager.instance;
        SaveManager save = SaveManager.instance;
        if (tutorials == null || save == null || GameManager.instance == null || tutorials.IsAnyTutorialActive) return false;
        // not in the Test level (level 0), which saves nothing
        if (ProceduralLevel.CurrentConfig == null || ProceduralLevel.CurrentConfig.levelNumber < 1) return false;

        // the registry is in the order the plants unlock
        PlantRegistry registry = Resources.Load<PlantRegistry>("PlantRegistry");
        if (registry == null) return false;
        for (int i = registry.plants.Length - 1; i >= 0; i--)
        {
            PlantData plant = registry.plants[i];
            if (plant == null || !save.selectedLoadout.Contains(plant.plantName)) continue;
            if (!introductions.TryGetValue(plant.plantName, out (string id, TutorialPage[] pages) own) || tutorials.HasSeen(own.id)) continue;
            TutorialPage[] pages = PagesHere(plant, own.pages);
            if (pages != null) return tutorials.TryShow(own.id, pages, plant);
        }
        return false;
    }

    // the plant's pages as this level shows them: its own key for {slot}, the tile to place it on for {tile}, and the Flower
    // Pot's page in place of its second when no tile here takes the plant. null if it can't be placed here
    private static TutorialPage[] PagesHere(PlantData plant, TutorialPage[] pages)
    {
        TileType[] allowed = plant.plantPrefab != null ? plant.plantPrefab.allowedTiles : null;
        if (allowed == null) return null;
        int cost = FertilizerManager.GetPlacementCost(plant);
        bool inPot = !TryFindTile(allowed, out TileType tile);
        if (inPot)
        {
            if (!HasFlowerPot || System.Array.IndexOf(allowed, TileType.Potted) < 0 || !TryFindTile(potGrounds, out tile)) return null;
            cost += FlowerPot.SunCost;
        }
        if (GameManager.instance.SunCount < cost) return null;

        TutorialPage[] here = new TutorialPage[pages.Length];
        for (int i = 0; i < pages.Length; i++)
        {
            bool placing = pages[i].waitForEventId == TutorialEvents.PlaceThisPlant;
            string text = placing && inPot ? TutorialContent.PlantNeedsPot[0].text : pages[i].text;
            // {slot:Name} is the key of the slot that plant is in (KeyBindings.InText)
            text = text.Replace("{slot}", "{slot:" + plant.plantName + "}").Replace("{tile}", TileName(tile));
            here[i] = new TutorialPage(text, pages[i].waitForEventId);
        }
        return here;
    }

    // the Flower Pot's button shows from the level it unlocks at (PotButtonVisibility)
    private static bool HasFlowerPot =>
        SaveManager.instance.saveData.flowerPotLevel > 0
        && SaveManager.instance.saveData.highestLevelUnlocked >= SaveData.FlowerPotRequiredHighestLevelUnlocked;

    // the first of these kinds of tile that this level has a free one of. a plant's own list starts with the one that suits it
    // (a Grass plant's with Grass); a pot already placed isn't counted, there is none at the start
    private static bool TryFindTile(TileType[] kinds, out TileType found)
    {
        foreach (TileType kind in kinds)
        {
            if (kind == TileType.Potted || kind == TileType.WaterPotted) continue;
            foreach (Tile tile in Tile.allTiles.Values)
            {
                if (tile == null || tile.isOccupied || tile.tileType != kind) continue;
                found = kind;
                return true;
            }
        }
        found = default;
        return false;
    }

    // a tile's name in its colour, as the tutorials write it (Grass, Dirt and Water are Tommy's; the others' colours are the
    // game's own for sand, ice and water, the cave's grey Claude's pick)
    private static string TileName(TileType type) => type switch
    {
        TileType.Grass => "<b><color=green>Grass Tile</color></b>",
        TileType.Dirt => "<b><color=#8B4513>Dirt Tile</color></b>",
        TileType.Water => "<b><color=#4FC3F7>Water Tile</color></b>",
        TileType.Sand => "<b><color=#E8D9A8>Sand Tile</color></b>",
        TileType.Cave => "<b><color=#A9A9A9>Cave Tile</color></b>",
        TileType.Snow => "<b><color=#00FFFF>Snow Tile</color></b>",
        TileType.Seafloor => "<b><color=#4FC3F7>Seafloor Tile</color></b>",
        _ => "free tile",
    };
}
