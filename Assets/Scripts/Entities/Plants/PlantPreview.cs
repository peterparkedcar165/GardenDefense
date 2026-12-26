using System.Collections.Generic;
using UnityEngine;

// the in-game texts of a plant that isn't on the field (the loadout screen's plant tooltip, the
// encyclopedia), with the numbers of a plant just placed: every path at level 0 (Tommy, 2026-11-24),
// and its base stats, without its skill tree's bonuses or unlocks (Tommy, 2026-11-27).
// those numbers live in the plant's own stats, which only exist once it's set up, so a copy of its
// prefab is made far off the map, set up like a placed plant (Awake), read, and destroyed before it
// runs a single frame. Plant.BuildingPreview keeps the copy from telling anything it was placed or
// removed. one copy per plant, kept until ClearCache (the loadout screen clears it when it opens)
public static class PlantPreview
{
    public struct Texts
    {
        public string name;
        public string description;
        public string attack;
        public string passive;
        public string skill;
        // for Discoveries (Tommy, 2026-11-30): the skill's own name (empty when it has none), and per path (attack,
        // passive, skill) the detailed text and the max level bonus as a maxed path shows it, in the overview's wording
        // and the detailed one. empty when the copy couldn't be set up
        public string skillName;
        public string[] detailed;
        public string[] maxBonus;
        public string[] detailedMaxBonus;
    }

    private static readonly Dictionary<PlantData, Texts> cache = new Dictionary<PlantData, Texts>();

    public static void ClearCache() => cache.Clear();

    public static Texts For(PlantData data)
    {
        if (data == null) return default;
        if (cache.TryGetValue(data, out Texts texts)) return texts;
        texts = Build(data);
        cache[data] = texts;
        return texts;
    }

    private static Texts Build(PlantData data)
    {
        Plant prefab = data.plantPrefab;
        if (prefab == null) return new Texts { name = data.displayName, description = "", attack = "", passive = "", skill = "" };

        Plant copy = null;
        Plant.BuildingPreview = true;
        try
        {
            copy = Object.Instantiate(prefab, new Vector3(100000f, 100000f, 0f), Quaternion.identity);
            Texts read = Read(copy);
            ReadPaths(copy, ref read);
            return read;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"PlantPreview: {data.displayName} couldn't be set up for its tooltip ({e.Message}); its numbers come from the prefab");
            try { return Read(prefab); }
            catch (System.Exception) { return new Texts { name = data.displayName, description = "", attack = "", passive = "", skill = "" }; }
        }
        finally
        {
            if (copy != null) Object.DestroyImmediate(copy.gameObject);
            Plant.BuildingPreview = false;
        }
    }

    private static Texts Read(Plant plant) => new Texts
    {
        name = plant.GetName(),
        description = WithoutScaling(plant.GetDescription()),
        attack = WithoutScaling(plant.GetAttackDescription()),
        passive = WithoutScaling(plant.GetPassiveDescription()),
        skill = WithoutScaling(plant.GetSkillDesription()),
    };

    // the detailed texts with every path at level 0, then the max level bonuses with every path maxed: only ever on the
    // copy, which is thrown away right after (never the prefab)
    private static void ReadPaths(Plant plant, ref Texts texts)
    {
        string skillName = plant.GetPath3Name();
        // the base class names every skill just Skill: no name of its own
        texts.skillName = skillName == "Skill" ? "" : skillName ?? "";
        texts.detailed = new string[3];
        texts.maxBonus = new string[3];
        texts.detailedMaxBonus = new string[3];
        for (int i = 0; i < 3; i++)
            texts.detailed[i] = Split(PathText(plant, i, true), out _);
        plant.path1Level = plant.path2Level = plant.path3Level = Plant.absoluteLevelCap;
        for (int i = 0; i < 3; i++)
        {
            Split(PathText(plant, i, false), out string bonus);
            texts.maxBonus[i] = WithoutScaling(bonus);
            Split(PathText(plant, i, true), out texts.detailedMaxBonus[i]);
        }
    }

    private static string PathText(Plant plant, int path, bool details)
    {
        try
        {
            return path == 0 ? plant.GetPath1Description(details) : path == 1 ? plant.GetPath2Description(details) : plant.GetPath3Description(details);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"PlantPreview: {plant.DisplayName}'s path {path + 1} text couldn't be read ({e.Message})");
            return "";
        }
    }

    // a path's text is its name and a colon, then its description up to UpgradesBreak, the upgrades, the max level bonus
    // (from MaxLevelBreak: its header, then the bonus) and the Level line: the description, and the bonus (empty when the
    // path has none)
    private const string Gap = "\n\n";

    private static string Split(string text, out string bonus)
    {
        bonus = "";
        if (string.IsNullOrEmpty(text)) return "";
        string description = "";
        int start = text.IndexOf(Gap, System.StringComparison.Ordinal);
        int upgrades = text.IndexOf(Plant.UpgradesBreak, System.StringComparison.Ordinal);
        if (start >= 0 && upgrades > start) description = text.Substring(start + 2, upgrades - start - 2).Trim();
        int max = text.IndexOf(Plant.MaxLevelBreak, System.StringComparison.Ordinal);
        if (max < 0) return description;
        int body = text.IndexOf(Gap, max, System.StringComparison.Ordinal);
        const string levelLine = Gap + "Level: [";
        if (body < 0 || string.CompareOrdinal(text, body, levelLine, 0, levelLine.Length) == 0) return description;
        int end = text.IndexOf(levelLine, body + 2, System.StringComparison.Ordinal);
        if (end < 0) end = text.Length;
        bonus = text.Substring(body + 2, end - body - 2).Trim();
        return description;
    }

    // a bracketed, coloured bonus after a number: magic power [+12], a share of attack damage [33%],
    // defense scaling [+12]. the level texts show them; off the field they're left out (Tommy, 2026-11-24).
    // a plain bracketed word, like [Punctured], stays
    private static readonly System.Text.RegularExpressions.Regex Scaling = new System.Text.RegularExpressions.Regex(
        @" ?\[<color=[^>]+><b>[^\[\]<]*</b></color>\]", System.Text.RegularExpressions.RegexOptions.Compiled);

    public static string WithoutScaling(string text) => string.IsNullOrEmpty(text) ? text : Scaling.Replace(text, "");
}
