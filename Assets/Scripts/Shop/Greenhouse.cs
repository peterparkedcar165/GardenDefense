using System;
using System.Collections.Generic;
using UnityEngine;

// one bedding a greenhouse bed can have: the highest level a plant can reach in it, what it costs, its planter's art
[Serializable]
public class Bedding
{
    public string name;
    [Tooltip("the highest level a plant can reach in this bedding (plants stop at PlantLevelCurve.MaxLevel, 30)")]
    public int levelCap;
    [Tooltip("Pollen to upgrade a bed to it; 0 for the bedding every bed starts with")]
    public int price;
    [Tooltip("the planter the bed card shows, 64 by 30, drawn at 2x")]
    public Sprite planter;
}

// the greenhouse daycare (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt): beds a plant can sit in between levels. a plant
// in a bed is out of the levels (locked in the loadout) and, each time the player clears a level, gets a share of the exp
// that level paid, up to its bedding's level cap; exp past the cap is lost. every save has 1 bed, more are bought up to
// maxBeds, and each bed's bedding is upgraded with Pollen. moving plants in and out is free, only between levels (the
// nursery is only open from the main menu). Tommy decided the daycare, the 10 beds and the cap by bedding; every price,
// bedding name and cap and the exp share are Claude's placeholders for the balancing chat (GD - Balancing Handoff).
// one list, loaded from Resources/Greenhouse
[CreateAssetMenu(fileName = "Greenhouse", menuName = "Garden Defense/Greenhouse")]
public class Greenhouse : ScriptableObject
{
    public int maxBeds = 10;
    [Tooltip("Pollen for the 2nd bed; each bed after it costs bedPriceStep more")]
    public int secondBedPrice = 2000;
    public int bedPriceStep = 1000;
    [Tooltip("the share a plant in a bed gets of the exp a cleared level paid: of the average a plant that earned exp got there (0.5 = 50%)")]
    public float expShare = 0.5f;
    [Tooltip("first to last; a bed starts with the first")]
    public List<Bedding> beddings = new List<Bedding>();
    [Tooltip("the greenhouse badge, 22 by 19: on a loadout card of a plant in a bed (2x), in the plant picker's title")]
    public Sprite badge;

    private static Greenhouse _instance;

    public static Greenhouse Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<Greenhouse>("Greenhouse");
            if (_instance == null) _instance = CreateInstance<Greenhouse>();
            return _instance;
        }
    }

    private static SaveData Save => SaveManager.instance != null ? SaveManager.instance.saveData : null;

    public Bedding BeddingOf(GreenhouseBed bed) =>
        beddings.Count == 0 ? null : beddings[Mathf.Clamp(bed != null ? bed.bedding : 0, 0, beddings.Count - 1)];

    public int CapOf(GreenhouseBed bed)
    {
        Bedding b = BeddingOf(bed);
        return b != null ? b.levelCap : PlantLevelCurve.MaxLevel;
    }

    // the bedding a bed upgrades to next, null at the best one
    public Bedding NextBedding(GreenhouseBed bed)
    {
        int next = (bed != null ? bed.bedding : 0) + 1;
        return next < beddings.Count ? beddings[next] : null;
    }

    // the save's beds, never fewer than one (a save from before the greenhouse gets its free bed here)
    public static List<GreenhouseBed> Beds
    {
        get
        {
            SaveData save = Save;
            if (save == null) return new List<GreenhouseBed>();
            if (save.greenhouseBeds == null) save.greenhouseBeds = new List<GreenhouseBed>();
            if (save.greenhouseBeds.Count == 0) save.greenhouseBeds.Add(new GreenhouseBed());
            return save.greenhouseBeds;
        }
    }

    // the bed a plant sits in, null when it's in none
    public static GreenhouseBed BedOf(string plantName)
    {
        if (string.IsNullOrEmpty(plantName) || Save == null) return null;
        foreach (GreenhouseBed bed in Beds)
            if (bed != null && bed.plant == plantName) return bed;
        return null;
    }

    public static bool InBed(string plantName) => BedOf(plantName) != null;

    // the next bed's price, 0 when every bed is bought
    public int NextBedPrice()
    {
        int owned = Beds.Count;
        if (owned >= maxBeds) return 0;
        return secondBedPrice + bedPriceStep * (owned - 1);
    }

    public bool BuyBed()
    {
        SaveData save = Save;
        int price = NextBedPrice();
        if (save == null || price <= 0 || save.currency < price) return false;
        save.currency -= price;
        Beds.Add(new GreenhouseBed());
        SaveManager.instance.Save();
        return true;
    }

    public bool UpgradeBedding(GreenhouseBed bed)
    {
        SaveData save = Save;
        Bedding next = NextBedding(bed);
        if (save == null || bed == null || next == null || save.currency < next.price) return false;
        save.currency -= next.price;
        bed.bedding++;
        SaveManager.instance.Save();
        return true;
    }

    // moving is free (Tommy); a plant already in another bed leaves that one
    public static void MoveIn(GreenhouseBed bed, string plantName)
    {
        if (bed == null || string.IsNullOrEmpty(plantName) || Save == null) return;
        GreenhouseBed old = BedOf(plantName);
        if (old != null) { old.plant = ""; old.lastGain = 0; }
        bed.plant = plantName;
        bed.lastGain = 0;
        // out of the loadout picked last time, so a restart doesn't bring it into a level
        SaveManager.instance.selectedLoadout?.Remove(plantName);
        SaveManager.instance.Save();
    }

    public static void MoveOut(GreenhouseBed bed)
    {
        if (bed == null || Save == null) return;
        bed.plant = "";
        bed.lastGain = 0;
        SaveManager.instance.Save();
    }

    // a level cleared (ProceduralLevel, after the played plants' exp is in the save and before CompleteLevel saves): each
    // plant in a bed gets expShare of the average exp a plant that earned exp got there, Garden Health and Wisdom Leaf
    // bonuses in, levelling up to its bedding's cap (SaveData.AddPlantExpCapped). a lost or test level gives nothing.
    // true when a plant in a bed levelled up (the Victory screen's Plant Growth button gets its NEW)
    public static bool GiveLevelExp(List<Plant.ExpGain> gains)
    {
        SaveData save = Save;
        if (save == null) return false;
        int earners = 0;
        long total = 0;
        if (gains != null)
            foreach (Plant.ExpGain g in gains)
            {
                if (g == null || g.Total <= 0) continue;
                earners++;
                total += g.Total;
            }
        int share = earners > 0 ? Mathf.RoundToInt(total / (float)earners * Instance.expShare) : 0;
        bool grew = false;
        foreach (GreenhouseBed bed in Beds)
        {
            if (bed == null || bed.IsEmpty) continue;
            int before = save.GetPlantLevel(bed.plant);
            bed.lastGain = save.AddPlantExpCapped(bed.plant, share, Instance.CapOf(bed));
            grew |= save.GetPlantLevel(bed.plant) > before;
            Debug.Log($"[Exp] greenhouse: {bed.plant} +{bed.lastGain} (share {share}, cap {Instance.CapOf(bed)})");
        }
        return grew;
    }
}
