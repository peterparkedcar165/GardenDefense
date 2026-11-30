using System;
using System.Collections.Generic;
using UnityEngine;

// one pickaxe tier: its uses a level, the Sun a use costs, its Pollen price and its art (64 by 64, like the shovel)
[Serializable]
public class PickaxeTier
{
    public string name;
    public int usesPerLevel = 1;
    public int sunPerUse = 100;
    [Tooltip("Pollen")]
    public int price;
    public Sprite sprite;
}

// the pickaxe (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt): bought in the nursery's Tools tab, each tier replacing the
// one before and adding a use (Stone 1 use at 100 Sun, Iron 2 at 75, Gold 3 at 50, Tommy's numbers; the Pollen prices
// are Claude's placeholders). in a level it breaks rocks and boulders only (PickaxeTool), any time. which tiles count as
// rocks is the breakable list: sprite names on the Collider and LowCollider tilemaps, checked by Tommy. loaded from
// Resources/Pickaxes
[CreateAssetMenu(fileName = "Pickaxes", menuName = "Garden Defense/Pickaxes")]
public class Pickaxes : ScriptableObject
{
    [Tooltip("first to last; each replaces the one before")]
    public List<PickaxeTier> tiers = new List<PickaxeTier>();
    [Tooltip("the sprites it breaks on the Collider and LowCollider tilemaps, by name; a name ending in * takes every sprite starting with it")]
    public List<string> breakable = new List<string>();
    [Tooltip("the shovel's art, for the Tools tab's Shovel row")]
    public Sprite shovel;

    private static Pickaxes _instance;

    public static Pickaxes Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<Pickaxes>("Pickaxes");
            if (_instance == null) _instance = CreateInstance<Pickaxes>();
            return _instance;
        }
    }

    private static SaveData Save => SaveManager.instance != null ? SaveManager.instance.saveData : null;

    // the tier the save owns, null without a pickaxe
    public PickaxeTier Owned
    {
        get
        {
            SaveData save = Save;
            int tier = save != null ? Mathf.Min(save.pickaxeTier, tiers.Count) : 0;
            return tier > 0 ? tiers[tier - 1] : null;
        }
    }

    // how many tiers the save has bought (0 to tiers.Count)
    public int OwnedCount => Save != null ? Mathf.Clamp(Save.pickaxeTier, 0, tiers.Count) : 0;

    // tiers are bought in order: only the one after the owned one can be bought
    public bool Buy(int index)
    {
        SaveData save = Save;
        if (save == null || index != OwnedCount || index >= tiers.Count || save.currency < tiers[index].price) return false;
        save.currency -= tiers[index].price;
        save.pickaxeTier = index + 1;
        SaveManager.instance.Save();
        return true;
    }

    public bool Breaks(Sprite sprite)
    {
        if (sprite == null) return false;
        string name = sprite.name;
        foreach (string entry in breakable)
        {
            if (string.IsNullOrEmpty(entry)) continue;
            if (entry.EndsWith("*"))
            {
                if (name.StartsWith(entry.Substring(0, entry.Length - 1), StringComparison.Ordinal)) return true;
            }
            else if (name == entry) return true;
        }
        return false;
    }
}
