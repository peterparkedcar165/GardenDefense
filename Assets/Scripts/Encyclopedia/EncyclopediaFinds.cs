// what the game tells Discoveries it has found (Tommy, 2026-11-30: mulches and fertilizers "the first time you get one",
// elements and reactions "unlock as they first happen"): a mulch the first time one goes into the inventory, a fertilizer
// the first time one is picked for a level, an element the first time its hit lands on an insect, a reaction the first
// time it happens on one. each is kept in the save at once (SaveManager.MarkDiscovered) under its Discoveries tab and id.
// plants and insects need nothing here: Discoveries reads the save's unlocked plants and met insects
public static class EncyclopediaFinds
{
    // a mulch's id is its asset's name without MulchData (ThornsMulchData is Thorns)
    public static void Mulch(MulchData data)
    {
        if (data != null) Mark("mulches:" + MulchId(data.name));
    }

    public static string MulchId(string assetName) =>
        assetName != null && assetName.EndsWith("MulchData") ? assetName.Substring(0, assetName.Length - 9) : assetName;

    // a fertilizer's id is its asset's name
    public static void Fertilizer(FertilizerData data)
    {
        if (data != null) Mark("fertilizers:" + data.name);
    }

    // every hit on an insect: its element is found (Physical has no page of its own). the keys are fixed strings, so a hit makes no garbage
    public static void ElementHit(ElementalType element)
    {
        string key = ElementKey(element);
        if (key != null) Mark(key);
    }

    public static string ElementKey(ElementalType element) => element switch
    {
        ElementalType.Fire => "elements:Fire",
        ElementalType.Water => "elements:Water",
        ElementalType.Grass => "elements:Grass",
        ElementalType.Poison => "elements:Poison",
        ElementalType.Ice => "elements:Ice",
        ElementalType.Wind => "elements:Wind",
        _ => null,
    };

    // an effect put on an insect: a reaction's effect finds its reaction. Windshear is the Wind primer, which only lands on
    // an insect already carrying another primer and reacts with it at once (WindPrimer)
    public static void EffectApplied(StatusEffect effect)
    {
        string key = ReactionKey(effect);
        if (key != null) Mark(key);
    }

    private static string ReactionKey(StatusEffect effect)
    {
        if (effect is WindPrimer) return "elements:R_Windshear";
        if (effect == null || !effect.IsReaction) return null;
        switch (effect)
        {
            case BurnEffect _: return "elements:R_Burn";
            case GerminateEffect _: return "elements:R_Germinate";
            case BrittleEffect _: return "elements:R_Brittle";
            case PoisonedEffect _: return "elements:R_Poisoned";
            case SteamEffect _: return "elements:R_Steam";
            case FractureEffect _: return "elements:R_Fracture";
            case CorrosionEffect _: return "elements:R_Corrosion";
            case FreezeEffect _: return "elements:R_Freeze";
            case SludgeEffect _: return "elements:R_Sludge";
            case FrostbiteEffect _: return "elements:R_Frostbite";
        }
        return null;
    }

    private static void Mark(string key) => SaveManager.instance?.MarkDiscovered(key);
}
