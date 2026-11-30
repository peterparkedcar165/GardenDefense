using System.Collections.Generic;
using UnityEngine;

// one plant's numbers for this level (Tommy, 2026-11-30, GD - Wave Preview and Plant Stats Prompt; the list is Tommy's
// since 2026-11-30), shown by the info panel's Stats window. counted where the game already does the thing
// (Entity.Damage, Heal, ApplyEffect, the shields' drain, Plant.GenerateSun): damage is only the health actually removed
// (overkill counts nothing), healing only what was missing (overhealing counts nothing). a plant that dies or is
// uprooted keeps its numbers in All until the level ends (ProceduralLevel clears them when a level starts). builds on
// Entity.totalDamageDealt, the old debug counter, which still counts as before
public class PlantStats
{
    public string plantName;
    public string displayName;

    // offensive: damage dealt, split by what dealt it; crits counted; kills and assists
    public float damageAttack, damageSkill, damageDoT, damageReaction, damagePassive;
    public float DamageTotal => damageAttack + damageSkill + damageDoT + damageReaction + damagePassive;
    public int crits;
    public int kills, assists;

    // defensive: health lost, by damage type (true and environmental damage count only in the total)
    public float physicalTaken, magicTaken, otherTaken;
    public float DamageTakenTotal => physicalTaken + magicTaken + otherTaken;

    // supportive: healing, the damage the shields this plant gave took (on any plant), sun made (not from kills),
    // primers put on insects and reactions set off
    public float healingDone, healingReceived;
    public float damageBlocked;
    public int sunMade;
    public int primersApplied, reactionsStarted;

    public static readonly List<PlantStats> All = new List<PlantStats>();

    public static void ResetForLevel() => All.Clear();

    public static PlantStats Begin(Plant plant, bool register)
    {
        PlantStats stats = new PlantStats
        {
            plantName = plant.data != null ? plant.data.plantName : plant.name,
            displayName = plant.data != null ? plant.data.displayName : plant.name,
        };
        if (register) All.Add(stats);
        return stats;
    }

    // a hit this plant landed: the health it removed, sorted by the hit's tags (damage over time first, then a reaction's
    // hit, a skill's, an attack's or its minion's; everything else is passive: passives, auras, counters, reflects and on
    // hit bonuses)
    public void Dealt(float removed, DamageTag[] tags, bool crit)
    {
        if (removed <= 0f) return;
        if (Entity.HasTag(tags, DamageTag.DoT)) damageDoT += removed;
        else if (Entity.HasTag(tags, DamageTag.ElementalDebuff)) damageReaction += removed;
        else if (Entity.HasTag(tags, DamageTag.SkillDamage)) damageSkill += removed;
        else if (Entity.HasTag(tags, DamageTag.Attack) || Entity.HasTag(tags, DamageTag.MinionAttack)) damageAttack += removed;
        else damagePassive += removed;
        if (crit) crits++;
    }

    // health this plant lost to a hit
    public void Took(float removed, DamageType type)
    {
        if (removed <= 0f) return;
        if (type == DamageType.Physical) physicalTaken += removed;
        else if (type == DamageType.Magic) magicTaken += removed;
        else otherTaken += removed;
    }

    // a plant hurt an insect or put an effect on it: it takes part in its kill (an assist, unless it lands the kill)
    public static void Contributed(Entity target, Entity source)
    {
        if (!(target is Insect insect) || !(source is Plant plant) || plant.Stats == null) return;
        if (insect.contributors == null) insect.contributors = new HashSet<PlantStats>();
        insect.contributors.Add(plant.Stats);
    }

    // an insect died: its killer (when a plant) gets the kill, every other plant that took part an assist
    public static void InsectKilled(Entity killed, Entity killer)
    {
        if (!(killed is Insect insect)) return;
        PlantStats byKiller = killer is Plant plant ? plant.Stats : null;
        if (byKiller != null) byKiller.kills++;
        if (insect.contributors == null) return;
        foreach (PlantStats helper in insect.contributors)
            if (helper != byKiller) helper.assists++;
        insect.contributors.Clear();
    }
}
