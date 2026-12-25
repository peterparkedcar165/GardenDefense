// static logic for skill tree purchases, unlock rules, and applying bonuses to plants
public static class SkillTreeManager
{
    private static SaveData Data => SaveManager.instance != null ? SaveManager.instance.saveData : null;

    public static int GetRank(string plantName, string nodeId)
    {
        return Data != null ? Data.GetSkillRank(plantName, nodeId) : 0;
    }

    // a step opens once the previous step has enough total ranks bought
    public static bool IsStepUnlocked(SkillTreeData tree, string plantName, int stepIndex)
    {
        if (stepIndex <= 0) return true;
        SkillTreeStep previous = tree.steps[stepIndex - 1];
        int total = 0;
        foreach (SkillTreeNode node in previous.nodes)
            total += GetRank(plantName, node.id);
        return total >= previous.ranksToUnlockNext;
    }

    // true when every step with a bought node is open by the tree's rules. a save from before a tree changed can break
    // them (Tommy, 2026-12-01: steps 6 and 7 swapped, the insights only after the node before them is maxed); such a
    // plant gets its tree refunded on load (SaveManager.RefundBrokenSkillTrees)
    public static bool FollowsOrder(string plantName, SkillTreeData tree)
    {
        if (tree == null) return true;
        for (int i = 0; i < tree.steps.Count; i++)
        {
            bool bought = false;
            foreach (SkillTreeNode node in tree.steps[i].nodes)
                if (GetRank(plantName, node.id) > 0) bought = true;
            if (bought && !IsStepUnlocked(tree, plantName, i)) return false;
        }
        return true;
    }

    // a fork node is locked forever once its rival has any ranks
    public static bool IsExclusiveLocked(SkillTreeStep step, string plantName, SkillTreeNode node)
    {
        if (step.nodes.Count < 2) return false;
        foreach (SkillTreeNode other in step.nodes)
            if (other != node && GetRank(plantName, other.id) > 0) return true;
        return false;
    }

    // pushes purchased bonuses into the plants stat fields, called from Plant.LoadData before UpdateStats
    public static void ApplyTo(Plant plant)
    {
        if (plant == null || plant.data == null || plant.data.skillTree == null) return;
        if (Data == null) return;
        string plantName = plant.data.plantName;
        foreach (SkillTreeStep step in plant.data.skillTree.steps)
            foreach (SkillTreeNode node in step.nodes)
            {
                int rank = GetRank(plantName, node.id);
                if (rank <= 0) continue;
                foreach (SkillNodeEffect effect in node.effects)
                    PlantStatApplier.ApplyGrowth(plant, effect.statType, effect.valuePerRank * rank);
            }
    }

    // total of one stat across every purchased node in this plant's tree, read from data alone so
    // it works before the plant exists (placement preview)
    public static float SumStat(PlantData data, StatType statType)
    {
        if (data == null || data.skillTree == null || Data == null) return 0f;
        float total = 0f;
        foreach (SkillTreeStep step in data.skillTree.steps)
            foreach (SkillTreeNode node in step.nodes)
            {
                int rank = GetRank(data.plantName, node.id);
                if (rank <= 0) continue;
                foreach (SkillNodeEffect effect in node.effects)
                    if (effect.statType == statType) total += effect.valuePerRank * rank;
            }
        return total;
    }

    // behavior unlock query for bespoke code, true if a purchased node carries this unlock id
    public static bool HasUnlock(Plant plant, string unlockId)
    {
        // a preview copy (the loadout screen's texts) is the plant without its skill tree (Tommy, 2026-11-27)
        if (Plant.BuildingPreview) return false;
        if (plant == null || plant.data == null || plant.data.skillTree == null) return false;
        return HasUnlock(plant.data.plantName, plant.data.skillTree, unlockId);
    }

    public static bool HasUnlock(string plantName, SkillTreeData tree, string unlockId)
    {
        if (tree == null) return false;
        ValidateUnlockCache();
        var key = (plantName, unlockId);
        if (UnlockCache.TryGetValue(key, out bool known)) return known;
        bool found = false;
        foreach (SkillTreeStep step in tree.steps)
        {
            foreach (SkillTreeNode node in step.nodes)
                if (node.unlockId == unlockId && GetRank(plantName, node.id) > 0) { found = true; break; }
            if (found) break;
        }
        UnlockCache[key] = found;
        return found;
    }

    // HasUnlock's answers, kept until the purchases change: it's asked many times every frame (every
    // plant with Tansy's glow, Begonia, Acorn Knight and more), and each answer scanned the plant's
    // whole tree and the purchase list with string compares. checked once a frame against the save,
    // the number of purchases and their ranks added up, so a purchase, a reset or a new save clears
    // it from the next frame on
    private static readonly System.Collections.Generic.Dictionary<(string, string), bool> UnlockCache =
        new System.Collections.Generic.Dictionary<(string, string), bool>();
    private static SaveData _cachedFor;
    private static int _cachedPurchaseCount = -1, _cachedRankSum = -1, _cacheCheckedFrame = -1;

    private static void ValidateUnlockCache()
    {
        int frame = UnityEngine.Time.frameCount;
        if (frame == _cacheCheckedFrame) return;
        _cacheCheckedFrame = frame;
        SaveData data = Data;
        int count = data != null ? data.skillPurchases.Count : -1;
        int rankSum = 0;
        if (data != null)
            foreach (SkillNodePurchase p in data.skillPurchases) rankSum += p.rank;
        if (data == _cachedFor && count == _cachedPurchaseCount && rankSum == _cachedRankSum) return;
        _cachedFor = data;
        _cachedPurchaseCount = count;
        _cachedRankSum = rankSum;
        UnlockCache.Clear();
    }

    // sums confirmed StatType.SunCostReduction effects for this plant - queried at Tile
    // placement time, before any Plant instance exists, since sun is spent off the prefab's own
    // PlantData.sunCost right before Instantiate
    public static int GetSunCostReduction(string plantName, SkillTreeData tree)
    {
        if (tree == null) return 0;
        int total = 0;
        foreach (SkillTreeStep step in tree.steps)
            foreach (SkillTreeNode node in step.nodes)
            {
                int rank = GetRank(plantName, node.id);
                if (rank <= 0) continue;
                foreach (SkillNodeEffect effect in node.effects)
                    if (effect.statType == StatType.SunCostReduction)
                        total += UnityEngine.Mathf.RoundToInt(effect.valuePerRank * rank);
            }
        return total;
    }

    // the actual sun cost to charge/display for placing a fresh plant of this species right
    // now - only the skill tree's reduction applies here, since a not-yet-placed plant can't
    // have been fertilized. shared by Tile (placement charge) and the shop/loadout UI
    // (PlantButton, PlantSlotButton) so the displayed and charged cost always agree
    public static int GetEffectiveSunCost(PlantData data)
    {
        if (data == null) return 0;
        return UnityEngine.Mathf.Max(0, data.sunCost - GetSunCostReduction(data.plantName, data.skillTree));
    }
}
