using System.Collections.Generic;

// staged-purchase layer for the Skill Tree screen. left-clicking a node stages it here (no
// save-data mutation, no points actually spent yet); right-clicking a still-staged node unstages
// it for a full refund. nothing is written to SaveData until Confirm is called - at that point
// staged picks become real directly against SaveData, and can no longer be undone short of a
// full SaveManager.ResetAllSkillTrees(). SkillTreeManager itself is never given pending state, so
// gameplay's own SkillTreeManager.ApplyTo/HasUnlock calls (in actual level scenes) only ever see
// confirmed purchases, never anything mid-decision on this screen. skill points are per-plant
// (SaveData.PlantExpRecord.skillPoints), not a global pool - every balance check/spend here is
// scoped to the specific plant a node belongs to
public static class SkillTreeSession
{
    private struct Pending
    {
        public string plantName;
        public string nodeId;
        public int cost;
    }

    private static readonly List<Pending> pending = new List<Pending>();

    private static SaveData Data => SaveManager.instance != null ? SaveManager.instance.saveData : null;

    public static int PendingSpent(string plantName)
    {
        int total = 0;
        foreach (Pending p in pending)
            if (p.plantName == plantName) total += p.cost;
        return total;
    }

    public static int DisplaySkillPoints(string plantName) =>
        Data != null ? Data.GetPlantSkillPoints(plantName) - PendingSpent(plantName) : 0;

    // real (confirmed) rank plus however many additional ranks are currently staged on top of
    // it - multi-rank nodes (e.g. maxRank 3) need every staged click counted, not just whether
    // any stage exists, or the display (and CanStage's maxRank check) would freeze at rank 1
    public static int GetDisplayRank(string plantName, string nodeId)
    {
        return SkillTreeManager.GetRank(plantName, nodeId) + PendingCount(plantName, nodeId);
    }

    private static int PendingCount(string plantName, string nodeId)
    {
        int count = 0;
        foreach (Pending p in pending)
            if (p.plantName == plantName && p.nodeId == nodeId) count++;
        return count;
    }

    public static bool IsPending(string plantName, string nodeId) => PendingCount(plantName, nodeId) > 0;

    public static bool IsConfirmed(string plantName, string nodeId) =>
        SkillTreeManager.GetRank(plantName, nodeId) > 0;

    // same shape as SkillTreeManager.IsStepUnlocked/IsExclusiveLocked, but counting staged picks
    // too so a player can chain-buy several steps in one sitting before confirming
    public static bool IsStepUnlockedDisplay(SkillTreeData tree, string plantName, int stepIndex)
    {
        if (stepIndex <= 0) return true;
        SkillTreeStep previous = tree.steps[stepIndex - 1];
        int total = 0;
        foreach (SkillTreeNode node in previous.nodes)
            total += GetDisplayRank(plantName, node.id);
        return total >= previous.ranksToUnlockNext;
    }

    public static bool IsExclusiveLockedDisplay(SkillTreeStep step, string plantName, SkillTreeNode node)
    {
        if (step.nodes.Count < 2) return false;
        foreach (SkillTreeNode other in step.nodes)
            if (other != node && GetDisplayRank(plantName, other.id) > 0) return true;
        return false;
    }

    public static bool CanStage(SkillTreeData tree, string plantName, int stepIndex, SkillTreeNode node)
    {
        if (Data == null) return false;
        if (GetDisplayRank(plantName, node.id) >= node.maxRank) return false;
        if (!IsStepUnlockedDisplay(tree, plantName, stepIndex)) return false;
        if (IsExclusiveLockedDisplay(tree.steps[stepIndex], plantName, node)) return false;
        return DisplaySkillPoints(plantName) >= node.costPerRank;
    }

    public static bool TryStage(SkillTreeData tree, string plantName, int stepIndex, SkillTreeNode node)
    {
        if (!CanStage(tree, plantName, stepIndex, node)) return false;
        pending.Add(new Pending { plantName = plantName, nodeId = node.id, cost = node.costPerRank });
        SkillTreeUI.instance?.RefreshAll();
        return true;
    }

    // only ever un-does a staged (not yet confirmed) pick - a confirmed purchase is permanent
    // short of a full tree reset, by design. picks staged after it that needed it go too (DropBrokenPicks)
    public static bool TryUnstage(string plantName, string nodeId, SkillTreeData tree = null)
    {
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i].plantName != plantName || pending[i].nodeId != nodeId) continue;
            pending.RemoveAt(i);
            DropBrokenPicks(plantName, tree);
            SkillTreeUI.instance?.RefreshAll();
            return true;
        }
        return false;
    }

    // a pick whose step is no longer open (an insight needs the node before it maxed, Tommy 2026-12-01, so taking a level
    // back can close it) is dropped, again and again until every staged pick left stands, so Confirm never saves a tree
    // out of order
    private static void DropBrokenPicks(string plantName, SkillTreeData tree)
    {
        if (tree == null) return;
        bool dropped = true;
        while (dropped)
        {
            dropped = false;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (pending[i].plantName != plantName) continue;
                int step = StepOf(tree, pending[i].nodeId);
                if (step < 0 || IsStepUnlockedDisplay(tree, plantName, step)) continue;
                pending.RemoveAt(i);
                dropped = true;
            }
        }
    }

    private static int StepOf(SkillTreeData tree, string nodeId)
    {
        for (int s = 0; s < tree.steps.Count; s++)
            foreach (SkillTreeNode node in tree.steps[s].nodes)
                if (node.id == nodeId) return s;
        return -1;
    }

    // the Undo button (Tommy, 2026-11-24): drops the newest staged pick, one per press. nothing picked
    // after it can depend on it, so the rest stay valid; confirmed picks can't be undone
    public static bool UndoLast()
    {
        if (pending.Count == 0) return false;
        pending.RemoveAt(pending.Count - 1);
        SkillTreeUI.instance?.RefreshAll();
        return true;
    }

    // the same, only among one plant's staged picks (Tommy, 2026-12-24: Undo works for the plant shown)
    public static bool UndoLast(string plantName)
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (pending[i].plantName != plantName) continue;
            pending.RemoveAt(i);
            SkillTreeUI.instance?.RefreshAll();
            return true;
        }
        return false;
    }

    public static bool HasPending => pending.Count > 0;

    // whether this plant has a pick staged and not confirmed
    public static bool HasPendingFor(string plantName)
    {
        foreach (Pending p in pending)
            if (p.plantName == plantName) return true;
        return false;
    }

    // drops every staged pick, nothing was spent on them yet so nothing needs a refund (the
    // skill tree screen calls this when it is left)
    public static void ClearPending() => pending.Clear();

    public static void ConfirmAll()
    {
        if (Data == null) return;
        foreach (Pending p in pending)
        {
            Data.AddPlantSkillPoints(p.plantName, -p.cost);
            int current = SkillTreeManager.GetRank(p.plantName, p.nodeId);
            Data.SetSkillRank(p.plantName, p.nodeId, current + 1);
        }
        pending.Clear();
        SaveManager.instance.Save();
        SkillTreeUI.instance?.RefreshAll();
    }

    // clears any staged picks too - a full reset invalidates in-progress decisions along with
    // everything already confirmed
    public static void ResetAll()
    {
        pending.Clear();
        SaveManager.instance?.ResetAllSkillTrees();
    }
}
