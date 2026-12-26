using UnityEngine;
using UnityEngine.Serialization;

// how the wind takes an insect (Tommy, 2026-12-04, for the dandelion's cyclone): light ones are carried off, medium ones
// pulled in, heavy ones only slowed. flyers are carried whatever their weight, and elites count as heavy (Insect.Weight).
// the cyclone stopped reading it on 2026-12-05 (Tommy: it gathers every insect but a boss, threatType Boss)
public enum InsectWeight { Light, Medium, Heavy }

[CreateAssetMenu(fileName = "InsectData", menuName = "Scriptable Objects/Insect Data")]
public class InsectData : ScriptableObject
{
    [Header("Display")]
    public string displayName;
    public Color nameColor = Color.white;
    [Tooltip("what the insect is, in a few words: on its card on the loadout screen, at the top of its tooltip and first in " +
        "its description in the level. its ability, with the numbers, is written by the insect's own script (GetAbilityDescription)")]
    [TextArea(2, 4)] public string description;
    public Sprite sprite;
    public GameObject insectPrefab;
    [Tooltip("widget pixels to move this insect's health bar up (or down, negative) from just above its sprite")]
    public int widgetHeightOffset = 0;

    [Header("Core Stats")]
    public float baseMaxHealth;
    public float baseAttackDamage;
    public float baseMagicPower;
    public float baseAttackSpeed;
    public float baseAttackRange;
    public float baseMovementSpeed;
    public float baseTargetingRange;
    [FormerlySerializedAs("baseArmor")] public int baseDefense;

    [Header("Offensive")]
    public ElementalType attackElementalType = ElementalType.Physical;
    public float baseLifesteal;
    public float basePhysicalDamage;
    [FormerlySerializedAs("baseArmorPenFlat")] public int baseDefensePenFlat;
    [FormerlySerializedAs("baseArmorPenPercent")] public float baseDefensePenPercent;

    [Header("Resistances")]
    public float startingShield;
    public float baseTenacity;
    [Tooltip("a share less damage from every hit, whatever its element, true damage too: 0.1 = 10% less")]
    public float baseDamageResistance;
    public float baseFireResistance;
    public float baseWaterResistance;
    public float basePoisonResistance;
    public float baseIceResistance;
    public float baseGrassResistance;
    public float baseWindResistance;
    public float basePhysicalResistance;
    public float baseDotResistance;
    public float flatPhysicalDamageReduction;


    [Header("Threat")]
    public float threatValue = 1f;
    public ThreatType threatType = ThreatType.Basic;

    [Header("Carry")]
    [Tooltip("A carrier (e.g. Duskdarter) picks up the eligible ground insect with the highest carryPriority in range, rather than the slowest one. Insects that should naturally get ferried past danger (slow, tanky, or otherwise valuable to protect) should have this set higher than the default.")]
    public int carryPriority = 0;

    [Header("Evasion / Accuracy")]
    public float baseEvasion;
    public float baseAccuracy;

    [Header("Visibility")]
    [Tooltip("the share of a plant's range this insect can be seen in, 1 = 100%. 0.5: a plant with a 6 range only sees it within 3")]
    public float baseVisibility = 1f;

    [Header("Flight")]
    [Tooltip("flying insects only - center of this species' flight-height range, so different " +
        "species visibly hover at different altitudes instead of all flying at the same height")]
    public float baseFlightHeight = 1.5f;

    [Header("Weight")]
    [Tooltip("how the dandelion's cyclone takes it: light is carried off, medium pulled in, heavy only slowed. flyers are " +
        "carried whatever this says, elites count as heavy")]
    public InsectWeight weight = InsectWeight.Medium;

    [Header("Other")]
    public int sunDrop;
    public float sunDropAdder;
    public float sunDropMultiplier;
    public int currencyDrop;
    public float currencyDropAdder;
    public float currencyDropMultiplier;
    [Tooltip("EXP for killing it, shared by the plants that hit it. 0 = half its sunDrop (how it always was " +
        "before 2026-11-21, when the sun yields were cut and every insect's EXP was written in to keep it)")]
    public int expDrop;
    public Aggressivity aggressivity;
    public float baseLightEmissionRange;
    public float baseHealingBonus;
    public float baseHealingReceived;

    [Header("Audio")]
    [Tooltip("played on this insect when it takes a direct hit (not a DoT tick)")]
    public SoundEffect hitSound;

}
