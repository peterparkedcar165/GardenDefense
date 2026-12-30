using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class SaveData
{
    public int highestLevelUnlocked = 0;
    public List<string> unlockedPlants = new List<string>();
    public int currency = 0;

    // bumped by SaveManager.MigrateExpCurve whenever PlantLevelCurve's growth rate changes, so an
    // already-saved plant's (level, totalExp) can be reconstructed and re-leveled under the new
    // curve exactly once - 0 means still on the original GrowthRate 1.5 curve
    public int expCurveVersion = 0;

    // 0 = locked, 1 = unlocked (25 sun), 2 = 20 sun, 3 = 15 sun, 4 = 10 sun.
    // unlike waterPotLevel (purchased from level 0 in the Shop), flowerPotLevel's 0->1 step is
    // free and automatic the moment Level 11 is unlocked (see SaveManager.RepairFlowerPotFromLevel)
    // - only the 1->2->3->4 sun-cost upgrades beyond that are purchased
    public int flowerPotLevel = 0;
    public int waterPotLevel  = 0;

    // the nursery (Tommy, 2026-11-30, GD - Nursery Prompt): the pot looks bought (PotLooks ids; the free Terracotta isn't
    // listed), the one worn by each kind of pot (empty = Terracotta), and the Garden Health steps bought (+25 each)
    public List<string> ownedPotLooks = new List<string>();
    public string flowerPotLook = "";
    public string waterPotLook = "";
    public int gardenHealthSteps = 0;

    // the pickaxe bought (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt): 0 none, else the Pickaxes tier counted from 1
    // (1 Stone, 2 Iron, 3 Gold)
    public int pickaxeTier = 0;

    // the Garden Health steps (Tommy, 2026-11-30: 250 is the cap; the step and prices are Claude's placeholders)
    public const int GardenHealthStep = 25;
    public static readonly int[] GardenHealthPrices = { 5000, 10000 };
    public static int GardenHealthBonus =>
        SaveManager.instance != null ? Mathf.Clamp(SaveManager.instance.saveData.gardenHealthSteps, 0, GardenHealthPrices.Length) * GardenHealthStep : 0;

    // Level 11 unlocked == highestLevelUnlocked >= 10 (same off-by-one convention as
    // LevelSelector/MaxLoadoutSize above)
    public const int FlowerPotRequiredHighestLevelUnlocked = 10;

    // tutorial popup ids already shown to this save - each one only ever shows once. ids follow a
    // "level{N}_{moment}" convention (e.g. "level1_plantselection") so they stay easy to tell
    // apart as more get added - see TutorialIds
    public List<string> seenTutorials = new List<string>();

    // insects this save has already fought, by InsectData asset name: the loadout screen marks the
    // others NEW (Tommy, 2026-11-24). added the first time one spawns (SaveManager.MarkInsectSeen)
    public List<string> seenInsects = new List<string>();

    // plants this save has seen, by plantName (Tommy, 2026-11-27): one counts as seen once a level starts after it's
    // unlocked (the loadout's Confirm, SaveManager.MarkUnlockedPlantsSeen). the loadout screen marks unlocked plants not
    // in here NEW, like the insects, and Plant Growth only shows the ones in here
    public List<string> seenPlants = new List<string>();
    // what Discoveries shows as looked at (Tommy, 2026-11-30): "plants:<plantName>" and "insects:<InsectData name without
    // Data>", its NEW gone for good. 0 until what the save already had counts as looked at (SaveManager.MigrateDiscoveries)
    public List<string> discoveriesSeen = new List<string>();
    public int discoveriesVersion;
    // what Discoveries shows besides plants and insects (Tommy, 2026-11-30: "unlock as they first happen"), by tab and id:
    // "mulches:<id>" and "fertilizers:<id>" the first time one is got, "elements:<element>" the first time that element's
    // hit lands on an insect, "elements:<reaction id>" the first time the reaction happens. added by
    // SaveManager.MarkDiscovered (EncyclopediaFinds)
    public List<string> discovered = new List<string>();
    // the level each insect was first met in, Discoveries' First seen (insects met before 2026-11-30 have none; the level
    // data's first level stands in, EncyclopediaArt.FirstLevel)
    public List<InsectSighting> insectFirstLevels = new List<InsectSighting>();
    // plants whose NEW on Plant Growth is gone: every plant shown there is added when that screen is left
    public List<string> seenGrowthPlants = new List<string>();
    // 0 until the save's plants have been counted as seen (SaveManager.MigrateSeenPlants): a save from before these
    // lists counts every plant it already has as seen in both places
    public int seenPlantsVersion;

    // plant slots unlock through level progression, not purchase: +1 slot (past the base 4) for
    // every 5 levels unlocked - level 6 unlocked (highestLevelUnlocked >= 5) grants slot 5, level
    // 11 (>= 10) grants slot 6, level 16 (>= 15) grants slot 7, level 21 (>= 20) grants slot 8,
    // capped there for now
    public int MaxLoadoutSize => 4 + Mathf.Clamp(highestLevelUnlocked / 5, 0, 4);

    // every plant slot there is, unlocked or not: the loadout screen and the plant bar draw this many
    // squares (Tommy, 2026-11-22)
    public const int MaxLoadoutSlots = 8;

    // the level to beat to open a slot (slot counted from 0): beating level 5 unlocks level 6, which
    // opens slot 5, and so on every 5 levels. 0 for the 4 slots every save starts with
    public static int LevelToBeatForSlot(int slot) => slot < 4 ? 0 : (slot - 3) * 5;

    public static string SlotUnlockHint(int slot) =>
        $"<b>Locked plant slot</b>\nBeat Level {LevelToBeatForSlot(slot)} to unlock it.";

    // the plant bar's hover on an open slot no plant was picked for this level
    public const string EmptySlotHint = "<b>Empty plant slot</b>\nNo plant was picked for it this level.";

    // skill tree meta progression - skill points are earned per plant (see PlantExpRecord),
    // not from a global pool, so using a plant more is what lets its own tree get built out
    public List<SkillNodePurchase> skillPurchases = new List<SkillNodePurchase>();

    // runtime lookup over skillPurchases (plant name, then node id, to the first matching entry),
    // so a rank lookup is not a walk with string compares every time. not saved. built again
    // whenever the list's count no longer matches, which catches entries added or removed
    // straight on the list (SaveManager's tree reset removes them that way)
    [System.NonSerialized] private Dictionary<string, Dictionary<string, SkillNodePurchase>> purchaseLookup;
    [System.NonSerialized] private List<SkillNodePurchase> purchaseLookupList;
    [System.NonSerialized] private int purchaseLookupCount = -1;

    private Dictionary<string, Dictionary<string, SkillNodePurchase>> PurchaseLookup
    {
        get
        {
            if (purchaseLookup == null || purchaseLookupList != skillPurchases || purchaseLookupCount != skillPurchases.Count)
            {
                if (purchaseLookup == null) purchaseLookup = new Dictionary<string, Dictionary<string, SkillNodePurchase>>();
                else purchaseLookup.Clear();
                foreach (SkillNodePurchase p in skillPurchases)
                {
                    if (p == null || p.plantName == null || p.nodeId == null) continue;
                    if (!purchaseLookup.TryGetValue(p.plantName, out var nodes))
                        purchaseLookup[p.plantName] = nodes = new Dictionary<string, SkillNodePurchase>();
                    // the first matching entry wins, same as the old walk
                    if (!nodes.ContainsKey(p.nodeId)) nodes[p.nodeId] = p;
                }
                purchaseLookupList = skillPurchases;
                purchaseLookupCount = skillPurchases.Count;
            }
            return purchaseLookup;
        }
    }

    private SkillNodePurchase FindPurchase(string plantName, string nodeId)
    {
        if (skillPurchases == null || plantName == null || nodeId == null) return null;
        return PurchaseLookup.TryGetValue(plantName, out var nodes) && nodes.TryGetValue(nodeId, out SkillNodePurchase p) ? p : null;
    }

    public int GetSkillRank(string plantName, string nodeId)
    {
        SkillNodePurchase p = FindPurchase(plantName, nodeId);
        return p != null ? p.rank : 0;
    }

    public void SetSkillRank(string plantName, string nodeId, int rank)
    {
        SkillNodePurchase existing = FindPurchase(plantName, nodeId);
        if (existing != null) { existing.rank = rank; return; }
        skillPurchases.Add(new SkillNodePurchase { plantName = plantName, nodeId = nodeId, rank = rank });
        // the count check above builds the lookup again with this entry on the next call
    }

    // persistent per-species exp/level/skill points, banked from a plant's own (session-scoped)
    // exp whenever it dies, is uprooted, or survives to a level's completion - shown on the
    // Skill Tree screen. level and skillPoints are this plant species's OWN meta progression -
    // there is no global skill point pool, so a plant only grows its tree by actually being used
    public List<PlantExpRecord> plantExp = new List<PlantExpRecord>();

    private PlantExpRecord GetOrCreatePlantRecord(string plantName)
    {
        foreach (PlantExpRecord r in plantExp)
            if (r.plantName == plantName) return r;
        PlantExpRecord created = new PlantExpRecord { plantName = plantName };
        plantExp.Add(created);
        return created;
    }

    // any plant ever earned exp (the main menu shows Plant Growth from then on)
    public bool HasAnyPlantExp
    {
        get
        {
            foreach (PlantExpRecord r in plantExp)
                if (r.totalExp > 0 || r.level > 1) return true;
            return false;
        }
    }

    public int GetPlantExp(string plantName)
    {
        foreach (PlantExpRecord r in plantExp)
            if (r.plantName == plantName) return r.totalExp;
        return 0;
    }

    public void AddPlantExp(string plantName, int amount)
    {
        if (amount <= 0) return;
        GetOrCreatePlantRecord(plantName).totalExp += amount;
    }

    // has this plant won this level before (its First Clear bonus is spent there)
    public bool HasPlantCleared(string plantName, int level)
    {
        foreach (PlantExpRecord r in plantExp)
            if (r.plantName == plantName) return r.clearedLevels != null && r.clearedLevels.Contains(level);
        return false;
    }

    public void MarkPlantCleared(string plantName, int level)
    {
        PlantExpRecord record = GetOrCreatePlantRecord(plantName);
        if (record.clearedLevels == null) record.clearedLevels = new List<int>();
        if (!record.clearedLevels.Contains(level)) record.clearedLevels.Add(level);
    }

    public int GetPlantLevel(string plantName)
    {
        foreach (PlantExpRecord r in plantExp)
            if (r.plantName == plantName) return r.level;
        return 1;
    }

    public int GetPlantSkillPoints(string plantName)
    {
        foreach (PlantExpRecord r in plantExp)
            if (r.plantName == plantName) return r.skillPoints;
        return 0;
    }

    // amount may be negative (spending); never lets a plant's balance go below 0
    public void AddPlantSkillPoints(string plantName, int amount)
    {
        PlantExpRecord record = GetOrCreatePlantRecord(plantName);
        record.skillPoints = Mathf.Max(0, record.skillPoints + amount);
    }

    // points a plant earns (a level up): added to its balance and counted for its +N tag on Plant Growth until that
    // screen has shown it (Tommy, 2026-11-29)
    public void EarnPlantSkillPoints(string plantName, int amount)
    {
        if (amount <= 0) return;
        PlantExpRecord record = GetOrCreatePlantRecord(plantName);
        record.skillPoints += amount;
        record.newSkillPoints += amount;
    }

    public int GetNewPlantSkillPoints(string plantName)
    {
        foreach (PlantExpRecord r in plantExp)
            if (r.plantName == plantName) return r.newSkillPoints;
        return 0;
    }

    // plants renamed after saves began, old plantName then new (Tommy, 2026-12-03: the Cactus is the Saguaro; 2026-12-29:
    // the Bog Iris is the Iris, the Leaf Ranger the Leaf Assassin), and the Discoveries and tutorial keys that changed
    // since (with them, and the Elder tag that is Unique since 2026-12-27); SaveManager.MigrateRenamedPlants moves a save
    // over when it loads
    public static readonly string[][] RenamedPlants =
    {
        new[] { "Cactus", "Saguaro" },
        new[] { "BogIris", "Iris" },
        new[] { "LeafRanger", "LeafAssassin" },
    };
    public static readonly string[][] RenamedDiscoveries =
    {
        new[] { "plants:Cactus", "plants:Saguaro" },
        new[] { "effects:CactusArmor", "effects:SaguaroArmor" },
        new[] { "tags:PT_Elder", "tags:PT_Unique" },
        new[] { "plants:BogIris", "plants:Iris" },
        new[] { "plants:LeafRanger", "plants:LeafAssassin" },
    };
    // the Leaf Ranger's introduction isn't here: the Leaf Assassin is a new plant to meet, so his own shows once (Claude's pick)
    public static readonly string[][] RenamedTutorials = { new[] { "plant_bogiris", "plant_iris" } };

    // everything this save keeps under a plant's old name moves to its new one: unlocked, seen, its exp record and its
    // bought Plant Growth nodes. true if anything moved
    public bool RenamePlant(string from, string to)
    {
        bool changed = RenameIn(unlockedPlants, from, to);
        changed |= RenameIn(seenPlants, from, to);
        changed |= RenameIn(seenGrowthPlants, from, to);
        if (skillPurchases != null)
            foreach (SkillNodePurchase p in skillPurchases)
                if (p != null && p.plantName == from) { p.plantName = to; changed = true; }
        if (plantExp != null)
        {
            PlantExpRecord old = plantExp.Find(r => r != null && r.plantName == from);
            if (old != null)
            {
                // a record under both names can't come from play (this runs before any), so the one with more exp stays
                PlantExpRecord current = plantExp.Find(r => r != null && r.plantName == to);
                if (current == null) old.plantName = to;
                else if (old.totalExp > current.totalExp) { plantExp.Remove(current); old.plantName = to; }
                else plantExp.Remove(old);
                changed = true;
            }
        }
        // the lookup was built under the old name
        if (changed) purchaseLookup = null;
        return changed;
    }

    // a Discoveries key under its new name, in both lists that hold them
    public bool RenameDiscovery(string from, string to) => RenameIn(discoveriesSeen, from, to) | RenameIn(discovered, from, to);

    // a tutorial already read stays read under its new id
    public bool RenameTutorial(string from, string to) => RenameIn(seenTutorials, from, to);

    private static bool RenameIn(List<string> list, string from, string to)
    {
        if (list == null || !list.Contains(from)) return false;
        list.RemoveAll(s => s == from);
        if (!list.Contains(to)) list.Add(to);
        return true;
    }

}

[System.Serializable]
public class SkillNodePurchase
{
    public string plantName;
    public string nodeId;
    public int rank;
}

[System.Serializable]
public class InsectSighting
{
    // the InsectData asset's name
    public string insect;
    public int level;
}

[System.Serializable]
public class PlantExpRecord
{
    public string plantName;
    public int totalExp;
    public int level = 1;
    public int skillPoints = 0;
    // earned since Plant Growth last showed this plant (its +N tag)
    public int newSkillPoints = 0;
    // the levels this plant has won, each once: its First Clear bonus is its own (Tommy, 2026-12-06: a plant's first time
    // completing a level, not the player's). saves from before have none, so each plant's next win of a level counts
    public List<int> clearedLevels = new List<int>();
}
