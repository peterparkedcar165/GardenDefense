// central place for every tutorial popup's id string, grouped by level - keeps call sites from
// scattering raw string literals (a typo'd id just silently never fires again, no compile error
// to catch it). naming convention: level{N}_{moment}, and plant_{name} for a plant's own introduction (PlantTutorials)
public static class TutorialIds
{
    public const string Level1PlantSelection = "level1_plantselection";
    public const string Level1FertilizerSelection = "level1_fertilizerselection";
    public const string Level1StartLevel = "level1_startlevel";
    public const string Level1PlantInfo = "level1_plantinfo";
    public const string Level1FirstMulch = "level1_firstmulch";
    public const string Level1SoldierAntAppears = "level1_soldierantappears";
    public const string Level1UseSkillForTheFirstTime = "level1_useskillforthefirsttime";
    public const string Level2StartLevel = "level2_startlevel";
    public const string Level2Primers = "level2_primers";
    public const string Level3StartLevel = "level3_startlevel";
    public const string Level3WaterPrimer = "level3_waterprimer";
    public const string PlantRhodiola = "plant_rhodiola";
    public const string PlantPoisonShroom = "plant_poisonshroom";
    public const string PlantCalendula = "plant_calendula";
    public const string PlantBogIris = "plant_bogiris";
    public const string PlantDandelion = "plant_dandelion";
    public const string PlantSnowdrop = "plant_snowdrop";
    public const string PlantLeafRanger = "plant_leafranger";
    public const string PlantAloeVera = "plant_aloevera";
    public const string PlantSaguaro = "plant_saguaro";
    public const string PlantHolly = "plant_holly";
    public const string PlantZinnia = "plant_zinnia";
    public const string PlantBegonia = "plant_begonia";
    public const string PlantBirdOfParadise = "plant_birdofparadise";
    public const string PlantGlowshroom = "plant_glowshroom";
    public const string PlantOleander = "plant_oleander";
    public const string PlantStargazer = "plant_stargazer";
    public const string PlantCarrot = "plant_carrot";
    public const string PlantGloriosa = "plant_gloriosa";
    public const string PlantHellebore = "plant_hellebore";
    public const string PlantAnemone = "plant_anemone";
    public const string PlantKelp = "plant_kelp";
}
