using UnityEngine;
using System.IO;
using System.Collections.Generic;

public class SaveManager : MonoBehaviour
{
    public static SaveManager instance;
    public SaveData saveData = new SaveData();
    private string savePath;
    public int selectedLevel;
    [SerializeField] private PlantRegistry plantRegistry;

    [System.NonSerialized] public List<string> selectedLoadout = new List<string>();
    
    void Awake()
    {
        if (instance != null) // if an instance already exists, destroy it, and return
        {
            Destroy(gameObject);
            Debug.Log("Another save manager found, removed, and replaced with original.");
            return;
        }

        instance = this; // sets the instance of savemanager to this object
        Debug.Log("SaveManager instance initialized");
        DontDestroyOnLoad(gameObject);
        savePath = Application.persistentDataPath + "/save.json";
        saveData = new SaveData { highestLevelUnlocked = 0 };
        Load();
    }

    // the first spawn of an insect this save never fought: remembered at once, so the loadout screen's
    // NEW badge goes even if the level is lost or left. once per kind of insect, so the save is rare
    public void MarkInsectSeen(InsectData data)
    {
        if (data == null || saveData == null) return;
        if (saveData.seenInsects == null) saveData.seenInsects = new List<string>();
        if (saveData.seenInsects.Contains(data.name)) return;
        saveData.seenInsects.Add(data.name);
        // the level it was met in, Discoveries' First seen (Tommy, 2026-11-30)
        int level = ProceduralLevel.CurrentConfig != null ? ProceduralLevel.CurrentConfig.levelNumber : 0;
        if (level > 0)
        {
            if (saveData.insectFirstLevels == null) saveData.insectFirstLevels = new List<InsectSighting>();
            saveData.insectFirstLevels.Add(new InsectSighting { insect = data.name, level = level });
        }
        Save();
    }

    public bool HasSeenInsect(InsectData data) =>
        data != null && saveData?.seenInsects != null && saveData.seenInsects.Contains(data.name);

    // the level an insect (by its InsectData asset's name) was first met in, 0 when the save didn't note it
    public int InsectFirstLevel(string insectDataName)
    {
        if (saveData?.insectFirstLevels != null)
            foreach (InsectSighting sighting in saveData.insectFirstLevels)
                if (sighting != null && sighting.insect == insectDataName) return sighting.level;
        return 0;
    }

    // what Discoveries has found besides plants and insects (SaveData.discovered), also kept in a set while the game runs:
    // every hit on an insect asks whether its element is found yet, so asking costs one lookup. the set is made again
    // when the save is another one or its list changed size
    private HashSet<string> discoveredSet;
    private SaveData discoveredSetOf;

    private HashSet<string> DiscoveredSet
    {
        get
        {
            if (saveData.discovered == null) saveData.discovered = new List<string>();
            if (discoveredSet == null || discoveredSetOf != saveData || discoveredSet.Count != saveData.discovered.Count)
            {
                discoveredSet = new HashSet<string>(saveData.discovered);
                // a list holding a key twice (a save edited by hand) is made distinct, so the sizes match from then on
                if (discoveredSet.Count != saveData.discovered.Count) saveData.discovered = new List<string>(discoveredSet);
                discoveredSetOf = saveData;
            }
            return discoveredSet;
        }
    }

    public bool HasDiscovered(string key) => saveData != null && key != null && DiscoveredSet.Contains(key);

    // found for the first time: kept in the save at once (saves only then, so once per thing found)
    public void MarkDiscovered(string key)
    {
        if (saveData == null || string.IsNullOrEmpty(key) || !DiscoveredSet.Add(key)) return;
        saveData.discovered.Add(key);
        Save();
    }

    // a level starting (the loadout's Confirm): every unlocked plant counts as seen from now on, so its loadout NEW goes
    // and Plant Growth shows it (Tommy, 2026-11-27). saves only when a plant is new to the list
    public void MarkUnlockedPlantsSeen()
    {
        if (saveData == null) return;
        if (saveData.seenPlants == null) saveData.seenPlants = new List<string>();
        bool changed = false;
        foreach (string plant in saveData.unlockedPlants)
        {
            if (saveData.seenPlants.Contains(plant)) continue;
            saveData.seenPlants.Add(plant);
            changed = true;
        }
        if (changed) Save();
    }

    public bool HasSeenPlant(string plantName) =>
        plantName != null && saveData?.seenPlants != null && saveData.seenPlants.Contains(plantName);

    // Plant Growth's NEW on a plant, and its +N tag (points earned since the last visit): gone once that screen has been
    // left with the plant on it
    public bool HasSeenPlantGrowth(string plantName) =>
        plantName != null && saveData?.seenGrowthPlants != null && saveData.seenGrowthPlants.Contains(plantName);

    public void MarkPlantGrowthSeen(IEnumerable<string> plantNames)
    {
        if (saveData == null || plantNames == null) return;
        if (saveData.seenGrowthPlants == null) saveData.seenGrowthPlants = new List<string>();
        bool changed = false;
        foreach (string plant in plantNames)
        {
            if (plant == null) continue;
            foreach (PlantExpRecord record in saveData.plantExp)
                if (record.plantName == plant && record.newSkillPoints != 0)
                {
                    record.newSkillPoints = 0;
                    changed = true;
                }
            if (saveData.seenGrowthPlants.Contains(plant)) continue;
            saveData.seenGrowthPlants.Add(plant);
            changed = true;
        }
        if (changed) Save();
    }

    // a save from before the seen plant lists (2026-11-27) counts every plant it already has as seen, in Plant Growth
    // too, so nothing the player owns turns NEW or leaves Plant Growth. a new game starts with none seen
    // Discoveries follows the save (Tommy, 2026-11-30): the plants and insects a save already had then count as looked
    // at there, so only what's found from now on shows NEW
    private void MigrateDiscoveries(bool fromFile)
    {
        if (saveData.discoveriesVersion >= 1) return;
        if (saveData.discoveriesSeen == null) saveData.discoveriesSeen = new List<string>();
        if (fromFile)
        {
            foreach (string plant in saveData.unlockedPlants) AddDiscoverySeen("plants:" + plant);
            if (saveData.seenInsects != null)
                foreach (string insect in saveData.seenInsects) AddDiscoverySeen("insects:" + DiscoveryInsectId(insect));
        }
        saveData.discoveriesVersion = 1;
        Save();
    }

    // an insect's Discoveries id: its InsectData asset's name without Data (WorkerAntData is WorkerAnt)
    public static string DiscoveryInsectId(string insectDataName) =>
        insectDataName != null && insectDataName.EndsWith("Data") ? insectDataName.Substring(0, insectDataName.Length - 4) : insectDataName;

    public bool HasSeenDiscovery(string key) => saveData?.discoveriesSeen != null && saveData.discoveriesSeen.Contains(key);

    // looked at in Discoveries: its NEW is gone for good (saved only when it's new to the list)
    public void MarkDiscoverySeen(string key)
    {
        if (saveData == null || HasSeenDiscovery(key)) return;
        AddDiscoverySeen(key);
        Save();
    }

    private void AddDiscoverySeen(string key)
    {
        if (saveData.discoveriesSeen == null) saveData.discoveriesSeen = new List<string>();
        if (!saveData.discoveriesSeen.Contains(key)) saveData.discoveriesSeen.Add(key);
    }

    private void MigrateSeenPlants(bool fromFile)
    {
        if (saveData.seenPlantsVersion >= 1) return;
        if (saveData.seenPlants == null) saveData.seenPlants = new List<string>();
        if (saveData.seenGrowthPlants == null) saveData.seenGrowthPlants = new List<string>();
        if (fromFile)
        {
            foreach (string plant in saveData.unlockedPlants)
            {
                if (!saveData.seenPlants.Contains(plant)) saveData.seenPlants.Add(plant);
                if (!saveData.seenGrowthPlants.Contains(plant)) saveData.seenGrowthPlants.Add(plant);
            }
        }
        saveData.seenPlantsVersion = 1;
        Save();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(savePath));
            string json = JsonUtility.ToJson(saveData);
            WriteSaveFile(json);
            Debug.Log("Saved to: " + savePath);
        }
        catch (System.Exception e)
        {
            Debug.LogError("Save failed: " + e.Message);
        }
    }

    // writes the whole save to a temp file first and only then swaps it in, keeping the old save
    // as save.json.bak, so a crash or power cut mid write never leaves a cut off save.json. if
    // the swap itself fails on this machine, it writes save.json directly like before
    private void WriteSaveFile(string json)
    {
        string tempPath = savePath + ".tmp";
        File.WriteAllText(tempPath, json);
        try
        {
            if (File.Exists(savePath)) File.Replace(tempPath, savePath, savePath + ".bak");
            else File.Move(tempPath, savePath);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Save swap failed, writing directly: " + e.Message);
            File.WriteAllText(savePath, json);
            try { File.Delete(tempPath); } catch (System.Exception) { }
        }
    }

    // null when the file is missing, empty or not a readable save
    private static SaveData ReadSaveFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return null;
            return JsonUtility.FromJson<SaveData>(json);
        }
        catch (System.Exception e)
        {
            Debug.LogError("Could not read save file " + path + ": " + e.Message);
            return null;
        }
    }

    public void Load()
    {
        Debug.Log("Started");
        bool fromFile = false;
        if (File.Exists(savePath))
        {
            SaveData loaded = ReadSaveFile(savePath);
            if (loaded == null)
            {
                // keep the broken file aside before anything saves over it, then try the backup
                Debug.LogError("Save file is broken, kept as save.json.corrupt, trying the backup");
                try { File.Copy(savePath, savePath + ".corrupt", true); } catch (System.Exception) { }
                loaded = ReadSaveFile(savePath + ".bak");
            }
            if (loaded != null)
            {
                saveData = loaded;
                fromFile = true;
                Debug.Log("Loaded save data");
            }
        }

        MigrateExpCurve();
        MigrateRenamedPlants();

        // on load, fill any plant gaps caused by levels already completed
        RepairPlantsFromLevels();
        RepairFlowerPotFromLevel();
        MigrateSeenPlants(fromFile);
        MigrateDiscoveries(fromFile);
        RefundBrokenSkillTrees();
    }

    // a save from before a plant was renamed keeps all it had under the new name (SaveData.RenamedPlants), before the
    // repairs below would give the new name a fresh start
    private void MigrateRenamedPlants()
    {
        bool changed = false;
        foreach (string[] pair in SaveData.RenamedPlants) changed |= saveData.RenamePlant(pair[0], pair[1]);
        foreach (string[] pair in SaveData.RenamedDiscoveries) changed |= saveData.RenameDiscovery(pair[0], pair[1]);
        foreach (string[] pair in SaveData.RenamedTutorials) changed |= saveData.RenameTutorial(pair[0], pair[1]);
        if (changed)
        {
            Debug.Log("[Save] renamed plants moved to their new names");
            Save();
        }
    }

    // a plant whose bought Plant Growth nodes no longer follow its tree's order gets its whole tree back, as Reset does
    // (Claude's suggestion, proposal, for Tommy's 2026-12-01 changes: steps 6 and 7 swapped, the insights only after a
    // maxed node), and the save is written
    private void RefundBrokenSkillTrees()
    {
        if (plantRegistry == null || plantRegistry.plants == null) return;
        bool refunded = false;
        foreach (PlantData data in plantRegistry.plants)
        {
            if (data == null || data.skillTree == null || SkillTreeManager.FollowsOrder(data.plantName, data.skillTree)) continue;
            ResetSkillTree(data.plantName, data.skillTree);
            Debug.Log($"[Plant Growth] {data.plantName}'s nodes no longer followed its tree's order, its points were refunded");
            refunded = true;
        }
        if (refunded) Save();
    }

    // legacy curve constants, kept only for MigrateExpCurve below - the live curve is now
    // PlantLevelCurve (see there for its numbers). exists purely so an already-saved (level, totalExp) pair
    // can be reconstructed into a lifetime exp figure under the curve it was actually earned on
    private const int LegacyBaseExp = 3500;
    private const float LegacyGrowthRate = 1.5f;
    private static int LegacyExpForNextLevel(int level) => Mathf.RoundToInt(LegacyBaseExp * Mathf.Pow(LegacyGrowthRate, level - 1));

    // one-time migration: growth rate changed from 1.5 to 1.15, so every plant's already-saved
    // (level, totalExp) pair is reconstructed into its lifetime exp total (under the OLD curve)
    // and re-leveled under the NEW curve. a friendlier curve always requires <= the exp the old
    // one did to reach any given level, so this only ever raises a plant's level, never lowers
    // it - skill points are topped up by however many extra levels the migration grants
    private void MigrateExpCurve()
    {
        if (saveData.expCurveVersion >= 1) return;

        foreach (PlantExpRecord record in saveData.plantExp)
        {
            int lifetimeExp = record.totalExp;
            for (int l = 1; l < record.level; l++)
                lifetimeExp += LegacyExpForNextLevel(l);

            int oldLevel = record.level;
            record.level = 1;
            int remaining = lifetimeExp;
            while (record.level < PlantLevelCurve.MaxLevel && remaining >= PlantLevelCurve.ExpForNextLevel(record.level))
            {
                remaining -= PlantLevelCurve.ExpForNextLevel(record.level);
                record.level++;
            }
            record.totalExp = remaining;

            int levelsGained = record.level - oldLevel;
            if (levelsGained > 0) saveData.AddPlantSkillPoints(record.plantName, levelsGained);
        }

        saveData.expCurveVersion = 1;
        Save();
    }

    // derives plants strictly from highestLevelUnlocked, levels are the single source of truth
    private void RepairPlantsFromLevels()
    {
        // index 0 is always unlocked regardless of level
        string defaultPlant = GetPlantUnlockedByLevel(0);
        if (defaultPlant != null && !saveData.unlockedPlants.Contains(defaultPlant))
            saveData.unlockedPlants.Add(defaultPlant);

        for (int i = 1; i <= saveData.highestLevelUnlocked; i++)
        {
            string plant = GetPlantUnlockedByLevel(i);
            if (plant != null && !saveData.unlockedPlants.Contains(plant))
                saveData.unlockedPlants.Add(plant);
        }
    }

    // Flower Pot's base unlock (flowerPotLevel 0->1) is free and tied directly to Level 11 being
    // unlocked, not a Shop purchase - locked whenever the level isn't, unlocked the instant it is.
    // called everywhere highestLevelUnlocked can change, mirroring RepairPlantsFromLevels. purchased
    // upgrade tiers (1->2->3->4) are untouched here - only ever lost if the level requirement is no
    // longer met, which in real gameplay never happens (highestLevelUnlocked only ever increases)
    private void RepairFlowerPotFromLevel()
    {
        if (saveData.highestLevelUnlocked < SaveData.FlowerPotRequiredHighestLevelUnlocked)
            saveData.flowerPotLevel = 0;
        else if (saveData.flowerPotLevel < 1)
            saveData.flowerPotLevel = 1;
    }

    // the save cheats, each only with Alt held (DebugKeys; Tommy, 2026-12-19): Alt+U every level and plant, Alt+I back to
    // level 1, Alt+- and Alt+= one level less or more, Alt+O no pot upgrades, Alt+[ and Alt+] 99999 or no currency, Alt+;
    // 20 growth points each, Alt+' every plant back to level 1, Alt+T tutorials unseen; Alt+0 resets everything (editor
    // and development builds only)
    void Update()
    {
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.U))
        {
            saveData.highestLevelUnlocked = plantRegistry != null ? plantRegistry.plants.Length - 1 : 40;
            saveData.unlockedPlants.Clear();
            saveData.unlockedPlants.Add("AcornKnight");
            RepairPlantsFromLevels();
            RepairFlowerPotFromLevel();
            Save();
            LoadoutSelectionUI.instance?.RefreshUI();
            Debug.Log("Unlocked all levels and plants");
        }
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.I))
        {
            saveData.highestLevelUnlocked = 0;
            saveData.unlockedPlants.Clear();
            saveData.unlockedPlants.Add("AcornKnight");
            // and forgets which plants were seen, so plants unlocked again are NEW again
            saveData.seenPlants?.Clear();
            saveData.seenGrowthPlants?.Clear();
            RepairFlowerPotFromLevel();
            Save();
            LoadoutSelectionUI.instance?.RefreshUI();
            Debug.Log("Reset to level 1 only (seen plants forgotten)");
        }
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.Minus))
        {
            if (saveData.highestLevelUnlocked > 0)
            {
                string plant = GetPlantUnlockedByLevel(saveData.highestLevelUnlocked);
                if (plant != null) saveData.unlockedPlants.Remove(plant);
                saveData.highestLevelUnlocked--;
            }
            RepairFlowerPotFromLevel();
            Save();
            LoadoutSelectionUI.instance?.RefreshUI();
            Debug.Log($"highestLevelUnlocked decreased to {saveData.highestLevelUnlocked}");
        }
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.Equals))
        {
            int maxLevel = plantRegistry != null ? plantRegistry.plants.Length - 1 : 40;
            saveData.highestLevelUnlocked = Mathf.Min(maxLevel, saveData.highestLevelUnlocked + 1);
            RepairPlantsFromLevels();
            RepairFlowerPotFromLevel();
            Save();
            LoadoutSelectionUI.instance?.RefreshUI();
            Debug.Log($"highestLevelUnlocked increased to {saveData.highestLevelUnlocked}");
        }
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.O))
        {
            saveData.flowerPotLevel = 0;
            saveData.waterPotLevel  = 0;
            Save();
            Debug.Log("Reset shop upgrades");
        }
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.LeftBracket))
        {
            saveData.currency += 99999;
            Save();
            Debug.Log("Added 99999 currency");
        }
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.RightBracket))
        {
            saveData.currency = 0;
            Save();
            Debug.Log("Removed all currency");
        }
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.Semicolon))
        {
            // no single "current plant" to target from here, so this dev shortcut just tops up
            // every unlocked plant at once
            foreach (string plantName in saveData.unlockedPlants)
                saveData.EarnPlantSkillPoints(plantName, 20);
            Save();
            SkillTreeUI.instance?.RefreshAll();
            Debug.Log("Added 20 skill points to every unlocked plant");
        }
        // every plant back to level 1 (Tommy, 2026-11-29: Plant Growth's Reset button already refunds the trees): no exp, no
        // growth points, no +N tags, empty trees, staged picks dropped
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.Quote))
        {
            foreach (PlantExpRecord record in saveData.plantExp)
            {
                record.level = 1;
                record.totalExp = 0;
                record.skillPoints = 0;
                record.newSkillPoints = 0;
            }
            saveData.skillPurchases.Clear();
            SkillTreeSession.ClearPending();
            Save();
            SkillTreeUI.instance?.RefreshAll();
            Debug.Log("Reset every plant to level 1: no exp, growth points or growth picks");
        }
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.T))
        {
            saveData.seenTutorials.Clear();
            Save();
            Debug.Log("Cleared all seen tutorials");
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Alt+0 (the number row's) starts the game over from nothing (Tommy, 2026-11-30: "a new hotkey that resets EVERYTHING",
        // then 0, after numpad * and F12; Alt since 2026-12-19). only in the editor and development builds, so a stray key can't wipe a player's save
        if (DebugKeys.Pressed(UnityEngine.InputSystem.Key.Digit0))
            ResetEverything();
#endif
    }

    // a brand new game: every bit of progress goes (levels and plants, currency, the nursery's pots, looks, Garden Health and
    // pickaxe, Plant Growth, Discoveries, tutorials, the insects and plants seen), the save is made the way a first launch
    // makes it, and the game goes back to the main menu. settings and key bindings stay (PlayerPrefs, not progress). the save
    // as it was is copied to save.json.before_reset first, the one way back from a press made by mistake
    public void ResetEverything()
    {
        try
        {
            if (File.Exists(savePath)) File.Copy(savePath, savePath + ".before_reset", true);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Reset everything: the old save couldn't be copied aside (" + e.Message + ")");
        }

        // what Awake and Load do for a first launch, with no save file
        saveData = new SaveData { highestLevelUnlocked = 0 };
        MigrateExpCurve();
        RepairPlantsFromLevels();
        RepairFlowerPotFromLevel();
        MigrateSeenPlants(false);
        MigrateDiscoveries(false);
        Save();

        // what the running game remembers beside the save
        selectedLoadout.Clear();
        selectedLevel = 0;
        SkillTreeSession.ClearPending();
        PlantPreview.ClearCache();
        EncyclopediaScreen.ForgetOpened();
        Debug.Log("Reset everything: a new game (the old save is save.json.before_reset)");

        // back to the main menu, out of a level the way Settings' Main Menu leaves one
        Time.timeScale = 1f;
        LoadoutSelectionUI.instance?.Hide();
        FertilizerSelectionUI.instance?.CloseForSceneExit();
        MulchDebugMenu.instance?.CloseForSceneExit();
        if (SceneTransition.IsTransitioning) return;
        SceneTransition transition = FindAnyObjectByType<SceneTransition>();
        if (transition != null) transition.StartCoroutine(transition.FadeToScene("MainMenu"));
        else UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    // refunds one plant's spent skill points (computed from its tree's own costPerRank * rank
    // per purchased node, since points are per-species, not a global pool) and wipes its
    // purchased nodes
    private void ResetSkillTree(string plantName, SkillTreeData tree)
    {
        if (tree == null) return;
        int refund = 0;
        foreach (SkillTreeStep step in tree.steps)
            foreach (SkillTreeNode node in step.nodes)
            {
                int rank = SkillTreeManager.GetRank(plantName, node.id);
                if (rank > 0) refund += node.costPerRank * rank;
            }
        saveData.AddPlantSkillPoints(plantName, refund);
        saveData.skillPurchases.RemoveAll(p => p.plantName == plantName);
    }

    // resets every plant that has any purchased nodes - wired to the quote-key debug shortcut
    // for now, later becomes a UI reset button
    public void ResetAllSkillTrees()
    {
        if (plantRegistry == null) return;
        HashSet<string> plantNames = new HashSet<string>();
        foreach (SkillNodePurchase p in saveData.skillPurchases) plantNames.Add(p.plantName);

        foreach (string plantName in plantNames)
        {
            PlantData data = System.Array.Find(plantRegistry.plants, d => d != null && d.plantName == plantName);
            if (data != null) ResetSkillTree(plantName, data.skillTree);
        }
        Save();
        SkillTreeUI.instance?.RefreshAll();
    }

    // checks every plant with any banked exp for level-ups earned since the last check, granting
    // 1 skill point per level gained (up to PlantLevelCurve.MaxLevel) - called once per level
    // completion, since leveling is deliberately a post-game event, not a live one.
    // totalExp is progress within the CURRENT level, not a lifetime total - each level-up
    // subtracts that level's threshold rather than resetting to 0, so overflow exp carries into
    // the next level and a single big completion can chain multiple level-ups
    private void ProcessPlantLevelUps()
    {
        foreach (PlantExpRecord record in saveData.plantExp)
        {
            while (record.level < PlantLevelCurve.MaxLevel &&
                   record.totalExp >= PlantLevelCurve.ExpForNextLevel(record.level))
            {
                record.totalExp -= PlantLevelCurve.ExpForNextLevel(record.level);
                record.level++;
                saveData.EarnPlantSkillPoints(record.plantName, 1);
            }
        }
    }

    // a lost level's exp (Plant.CommitLostLevelExp, 25% of what was earned) is in: its level ups, then the save
    // (Tommy, 2026-11-29)
    public void SaveLostLevelExp()
    {
        ProcessPlantLevelUps();
        Save();
    }

    // what a won level unlocked, for the Victory screen: a plant new to the player, a plant slot opened by this win
    public class LevelCompletion
    {
        public string newPlant;
        public bool slotOpened;
    }

    // the level has never been won before (asked before CompleteLevel records the win)
    public bool IsFirstClear(int level) => level > saveData.highestLevelUnlocked;

    public LevelCompletion CompleteLevel(int level)
    {
        bool firstClear = IsFirstClear(level);
        LevelCompletion done = new LevelCompletion();
        // a slot opens the first time its level is beaten (SaveData.LevelToBeatForSlot: 5, 10, 15, 20)
        for (int slot = 4; slot < 8; slot++)
            if (firstClear && SaveData.LevelToBeatForSlot(slot) == level) done.slotOpened = true;
        saveData.highestLevelUnlocked = Mathf.Max(saveData.highestLevelUnlocked, level);
        RepairFlowerPotFromLevel();
        string plant = GetPlantUnlockedByLevel(level);
        if (plant != null && !saveData.unlockedPlants.Contains(plant))
        {
            saveData.unlockedPlants.Add(plant);
            done.newPlant = plant;
        }
        saveData.currency += 200 + level * 40;
        // plant exp was already banked and committed to saveData by Plant.BankAllExpForLevelEnd()
        // and Plant.CommitPendingExpToSave() just before this call (see ProceduralLevel). a game
        // over never reaches this method; a lost level's 25% goes through SaveLostLevelExp instead.
        // level-ups (and the skill points they grant) are processed here since leveling only ever
        // happens at a level's end, never mid-level
        ProcessPlantLevelUps();
        Save();
        Debug.Log($"Level {level} completed. Unlocked: {plant ?? "none"}. highestLevelUnlocked={saveData.highestLevelUnlocked}. firstClear={firstClear}");
        return done;
    }

    private string GetPlantUnlockedByLevel(int level)
    {
        if (plantRegistry == null) return null;
        if (level < 0 || level >= plantRegistry.plants.Length) return null;
        // empty registry slots mark levels that unlock no plant, such as the level before a boss
        if (plantRegistry.plants[level] == null) return null;
        return plantRegistry.plants[level].plantName;
    }
}