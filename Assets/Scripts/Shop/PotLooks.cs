using System;
using System.Collections.Generic;
using UnityEngine;

public enum PotKind { FlowerPot, WaterPot }

// what a pot look gives the plant standing in it. AttackSpeed, DamageResistance, SkillCooldown and AttackRange go through
// the stats plants already have (PlantStatApplier); Exp and HealPerSecond have no stat and use the plant's own field
// (expBoost) or a heal from the pot (PotBonus). stored by number: DamageResistance was DamageTaken until 2026-12-26
public enum PotBonusKind { None, AttackSpeed, DamageResistance, Exp, SkillCooldown, HealPerSecond, AttackRange }

[Serializable]
public class PotLook
{
    public string id;
    public PotKind pot;
    public string name;
    public Sprite sprite;
    [Tooltip("Pollen; 0 = owned from the start")]
    public int price;
    public PotBonusKind stat;
    [Tooltip("a share: 0.1 = 10%")]
    public float value;

    // the bonus in words, from its own numbers (so the balancing chat can change them), every word capitalized (Tommy,
    // 2026-11-30)
    public string Describe()
    {
        int percent = Mathf.RoundToInt(value * 100f);
        return stat switch
        {
            PotBonusKind.AttackSpeed => $"+{percent}% Attack Speed",
            PotBonusKind.DamageResistance => $"+{percent}% Damage Resistance",
            PotBonusKind.Exp => $"+{percent}% EXP",
            PotBonusKind.SkillCooldown => $"Skill Cooldowns {percent}% Faster",
            PotBonusKind.HealPerSecond => $"Heals {percent}% Of Its Max Health Every Second",
            PotBonusKind.AttackRange => $"+{percent}% Range",
            _ => "No Bonus",
        };
    }
}

// the nursery's pot looks (Tommy, 2026-11-30, GD - Nursery Prompt): one list, loaded from Resources/PotLooks. Tommy
// decided pots get looks that give bonuses; every name, colour, price and number here is Claude's placeholder for the
// balancing chat to change. a pot's first look in the list is its free one (Terracotta)
[CreateAssetMenu(fileName = "PotLooks", menuName = "Garden Defense/Pot Looks")]
public class PotLooks : ScriptableObject
{
    public List<PotLook> looks = new List<PotLook>();

    private static PotLooks _instance;

    public static PotLooks Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<PotLooks>("PotLooks");
            if (_instance == null) _instance = CreateInstance<PotLooks>();
            return _instance;
        }
    }

    public IEnumerable<PotLook> For(PotKind pot)
    {
        foreach (PotLook look in looks)
            if (look != null && look.pot == pot) yield return look;
    }

    public PotLook Get(string id)
    {
        foreach (PotLook look in looks)
            if (look != null && look.id == id) return look;
        return null;
    }

    public PotLook Default(PotKind pot)
    {
        foreach (PotLook look in For(pot)) return look;
        return null;
    }

    private static SaveData Save => SaveManager.instance != null ? SaveManager.instance.saveData : null;

    public static bool Owns(PotLook look)
    {
        if (look == null) return false;
        if (look.price <= 0) return true;
        SaveData save = Save;
        return save != null && save.ownedPotLooks.Contains(look.id);
    }

    // the look every pot of this kind placed in a level wears
    public PotLook Equipped(PotKind pot)
    {
        SaveData save = Save;
        string id = save == null ? null : pot == PotKind.FlowerPot ? save.flowerPotLook : save.waterPotLook;
        PotLook look = string.IsNullOrEmpty(id) ? null : Get(id);
        return look != null && look.pot == pot && Owns(look) ? look : Default(pot);
    }

    public static void Equip(PotLook look)
    {
        SaveData save = Save;
        if (save == null || look == null || !Owns(look)) return;
        if (look.pot == PotKind.FlowerPot) save.flowerPotLook = look.id;
        else save.waterPotLook = look.id;
        SaveManager.instance.Save();
    }

    public static bool Buy(PotLook look)
    {
        SaveData save = Save;
        if (save == null || look == null || Owns(look) || save.currency < look.price) return false;
        save.currency -= look.price;
        save.ownedPotLooks.Add(look.id);
        SaveManager.instance.Save();
        return true;
    }
}
