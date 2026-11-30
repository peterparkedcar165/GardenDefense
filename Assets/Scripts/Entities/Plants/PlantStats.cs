using System.Collections.Generic;
using UnityEngine;

// one plant's numbers for this level (Tommy, 2026-11-30, GD - Wave Preview and Plant Stats Prompt; the list is Claude's
// proposal), shown by the info panel's Stats window. counted where the game already does the thing (Entity.Damage, Heal,
// ApplyEffect, Plant.GenerateSun, TriggerSkill): damage is only the health actually removed (overkill counts nothing),
// healing only what was missing (overhealing counts nothing). a plant that dies or is uprooted keeps its numbers in All
// until the level ends (ProceduralLevel clears them when a level starts). builds on Entity.totalDamageDealt, the old
// debug counter, which still counts as before
public class PlantStats
{
    public string plantName;
    public string displayName;

    // damage dealt, split by what dealt it
    public float damageAttack, damageSkill, damageDoT, damageReaction, damageOther;
    public float DamageTotal => damageAttack + damageSkill + damageDoT + damageReaction + damageOther;
    public float highestHit;
    public int crits;

    public int kills, eliteKills;

    // support
    public float healingDone, shieldingDone;
    public int sunMade;

    // taken
    public float damageTaken, damageBlocked, healingReceived, shieldingReceived;

    // other
    public float placedAt;
    public float removedAt = -1f;
    public int skillUses, primersApplied, reactionsStarted;

    // game seconds on the field (stops while paused), up to its death or uproot
    public float TimeAlive => Mathf.Max(0f, (removedAt >= 0f ? removedAt : Time.time) - placedAt);
    public bool Removed => removedAt >= 0f;

    public static readonly List<PlantStats> All = new List<PlantStats>();

    public static void ResetForLevel() => All.Clear();

    public static PlantStats Begin(Plant plant, bool register)
    {
        PlantStats stats = new PlantStats
        {
            plantName = plant.data != null ? plant.data.plantName : plant.name,
            displayName = plant.data != null ? plant.data.displayName : plant.name,
            placedAt = Time.time,
        };
        if (register) All.Add(stats);
        return stats;
    }

    public void MarkRemoved()
    {
        if (removedAt < 0f) removedAt = Time.time;
    }

    // a hit this plant landed: the health it removed, sorted by the hit's tags (damage over time first, then a reaction's
    // hit, a skill's, an attack's, everything else: auras, counters, reflects, on hit bonuses)
    public void Dealt(float removed, DamageTag[] tags, bool crit)
    {
        if (removed <= 0f) return;
        if (Entity.HasTag(tags, DamageTag.DoT)) damageDoT += removed;
        else if (Entity.HasTag(tags, DamageTag.ElementalDebuff)) damageReaction += removed;
        else if (Entity.HasTag(tags, DamageTag.SkillDamage)) damageSkill += removed;
        else if (Entity.HasTag(tags, DamageTag.Attack)) damageAttack += removed;
        else damageOther += removed;
        if (removed > highestHit) highestHit = removed;
        if (crit) crits++;
    }
}
