using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

// the game's own data in Discoveries (Tommy, 2026-11-30: "let's make the discoveries fully functional"; 2026-12-02: "every
// information in the Discoveries page should match the actual element/object's"): a plant's element, sun cost, damage type,
// stats and unlock from its PlantData and the registry, its description, ability texts and skill name from a copy of its
// prefab (PlantPreview, made only when its page is opened), every insect's numbers and texts from its InsectData and
// prefab, every mulch and fertilizer from MulchRegistry. these win over the mockup's copies, which went stale. the made
// texts go through the mockup's own passes (Pass), so they look like its: stat names in their colours, Stun words bold,
// glossary words links to their tooltips
public static class EncyclopediaFill
{
    // the mockup's stat colours (its STATC, the exporter's too)
    private static readonly Dictionary<string, string> StatHex = new Dictionary<string, string>
    {
        { "Attack Damage", "#00FF00" }, { "Attack Speed", "#00FF00" }, { "Attack Range", "#00FF00" }, { "Elemental Affinity", "#00FF00" },
        { "Grass Damage", "#00FF00" }, { "Piercing", "#00FF00" }, { "Movement Speed", "#00FF00" },
        { "Fire Damage", "#FF8000" }, { "Heat Resistance", "#FF8000" }, { "Illumination Range", "#FF8000" }, { "Ice Damage", "#00FFFF" },
        { "Cold Resistance", "#00FFFF" }, { "Water Damage", "#4FC3F7" }, { "Poison Damage", "#A020F0" }, { "Wind Damage", "#B2EBF2" },
        { "Magic Damage", "#FFB6C1" }, { "Magic Resistance", "#FFB6C1" }, { "Magic Power", "#FFB6C1" }, { "Magic Penetration", "#FFB6C1" },
        { "Physical Damage", "#A0522D" }, { "Physical Resistance", "#A0522D" }, { "Armor Penetration", "#A0522D" }, { "Armor Shred", "#A0522D" },
        { "Critical Chance", "#FFD700" }, { "Critical Damage", "#FFD700" }, { "Coordinated Damage", "#6495ED" }, { "Healing Bonus", "#FF6B81" },
        { "Healing Received", "#FF6B81" }, { "Max Health", "#FF6B81" }, { "Health", "#FF0000" },
        { "Magic Armor", "#FF69B4" }, { "Armor", "#00CED1" }, { "Sun Yield", "#FFD700" }, { "Grass Resistance", "#00FF00" },
        { "Fire Resistance", "#FF8000" }, { "Water Resistance", "#4FC3F7" }, { "Ice Resistance", "#00FFFF" },
        { "Wind Resistance", "#B2EBF2" }, { "Poison Resistance", "#A020F0" },
    };
    private static readonly Regex StatWords = new Regex(@"\b(" + string.Join("|", StatHex.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape)) + @")\b", RegexOptions.CultureInvariant);
    private static readonly Regex StunWords = new Regex(@"\b(Stun|Stuns|Stunned|Stunning)\b", RegexOptions.CultureInvariant);
    private static readonly Regex TagSplit = new Regex("(<[^>]+>)", RegexOptions.CultureInvariant);
    private static readonly Regex AnyTag = new Regex("<[^>]+>", RegexOptions.CultureInvariant);

    // an element's text colour (the screen's TextHex), white for Neutral
    private static string ElementText(ElementalType element) => element switch
    {
        ElementalType.Fire => "#FF8000",
        ElementalType.Water => "#4FC3F7",
        ElementalType.Ice => "#00FFFF",
        ElementalType.Wind => "#B2EBF2",
        ElementalType.Grass => "#00FF00",
        ElementalType.Poison => "#A020F0",
        _ => "#FFFFFF",
    };

    // the glossary's words, longest first, a word ending where the next character is no letter, digit or apostrophe
    public static Regex Keywords(EncyclopediaData data)
    {
        List<string> keys = data.gloss.Select(g => g.key).Where(k => !string.IsNullOrEmpty(k)).OrderByDescending(k => k.Length).ToList();
        if (keys.Count == 0) return null;
        return new Regex(@"\b(" + string.Join("|", keys.Select(Regex.Escape)) + @")(?![\w'])", RegexOptions.CultureInvariant);
    }

    // the mockup's passes over a game text: the characters the font lacks, stat names outside any colour coloured and
    // bold, Stun words outside bold made bold, then glossary words inside bold made links
    public static string Pass(string text, Regex keywords)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        text = text.Replace('×', 'x').Replace('−', '-').Replace('÷', '/');
        text = Walk(text, (run, colour, bold) => colour ? run
            : StatWords.Replace(run, m => "<color=" + StatHex[m.Groups[1].Value] + "><b>" + m.Groups[1].Value + "</b></color>"));
        text = Walk(text, (run, colour, bold) => bold ? run : StunWords.Replace(run, "<b>$1</b>"));
        if (keywords != null) text = Walk(text, (run, colour, bold) => bold ? keywords.Replace(run, "<link=\"kw:$1\">$1</link>") : run);
        return text;
    }

    // each run of text between tags, told whether it sits inside a colour and inside bold
    private static string Walk(string text, Func<string, bool, bool, string> change)
    {
        int colour = 0, bold = 0;
        StringBuilder made = new StringBuilder(text.Length + 64);
        foreach (string part in TagSplit.Split(text))
        {
            if (part.Length == 0) continue;
            if (part[0] != '<')
            {
                made.Append(change(part, colour > 0, bold > 0));
                continue;
            }
            if (part.StartsWith("<color", StringComparison.Ordinal)) colour++;
            else if (part == "</color>") colour = Mathf.Max(0, colour - 1);
            else if (part == "<b>") bold++;
            else if (part == "</b>") bold = Mathf.Max(0, bold - 1);
            made.Append(part);
        }
        return made.ToString();
    }

    private static string Plain(string rich) => string.IsNullOrEmpty(rich) ? "" : AnyTag.Replace(rich, "").Trim();

    private static string NameOr(string rich, string fallback)
    {
        string name = Plain(rich);
        return name.Length > 0 ? name : fallback;
    }
    private static string Num(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // plants

    // a plant the game's registry has and the mockup doesn't goes at the end, in the registry's order
    public static void AddPlants(EncyclopediaData data, IEnumerable<PlantData> registry, Func<PlantData, string> idOf)
    {
        HashSet<string> have = new HashSet<string>(data.plants.Select(p => p.id));
        foreach (PlantData plant in registry)
        {
            if (plant == null || !have.Add(idOf(plant))) continue;
            data.plants.Add(new EncyPlant
            {
                id = idOf(plant),
                name = string.IsNullOrEmpty(plant.displayName) ? plant.plantName : plant.displayName,
                locked = true,
                unlock = "",
            });
        }
    }

    // a plant's element, sun cost, damage type and stats: what its card and the top of its page show, always from its
    // PlantData, locked or not (Tommy, 2026-12-01: the Calendula's changed numbers didn't show; the mockup's copies of
    // these went stale for the six plants it had them for, so the game's data now wins over them; "all plants and all
    // insects should use stats from their insectdata and plantdata"). its texts wait for its page (PlantTexts)
    public static void PlantBasics(EncyPlant plant, PlantData data, int unlockLevel = -1)
    {
        if (data == null) return;
        // the plant at the registry's slot n is unlocked by clearing level n (SaveManager.GetPlantUnlockedByLevel); slot 0
        // is the plant every garden starts with
        if (unlockLevel >= 0) plant.unlock = unlockLevel > 0 ? "Unlocked by clearing Level " + unlockLevel : "";
        plant.element = data.elementalType.ToString();
        if (!string.IsNullOrEmpty(data.displayName)) plant.name = data.displayName;
        plant.sun = data.sunCost.ToString(CultureInfo.InvariantCulture);
        plant.damage = data.ShownDamageType;
        if (data.plantPrefab != null)
        {
            plant.attackTitle = data.plantPrefab.Path1Title;
            plant.passiveTitle = data.plantPrefab.Path2Title;
        }
        PlantBaseStats stats = data.plantPrefab != null ? data.plantPrefab.GetBaseStats() : default;
        plant.stats = new List<EncyStat>
        {
            new EncyStat { icon = "heart", label = "Health", value = Num(data.baseMaxHealth) },
            new EncyStat { icon = "st_ad", label = "Attack Damage", value = Num(stats.attackDamage) },
            new EncyStat { icon = "st_as", label = "Attack Speed", value = Num(stats.attackSpeed) },
            new EncyStat { icon = "st_rng", label = "Attack Range", value = Num(stats.attackRange) },
            new EncyStat { icon = "st_arm", label = "Armor", value = Num(data.baseArmor) },
            new EncyStat { icon = "st_mr", label = "Magic Armor", value = Num(data.baseMagicArmor) },
        };
        // a plant with no attack has no Attack Damage and no Attack Speed (the Iris)
        if (!data.HasAttack) plant.stats.RemoveAll(s => s.icon == "st_ad" || s.icon == "st_as");
        // the plants that walk (Tommy, 2026-12-29 and 2026-12-30), under the name an insect's has here
        if (data is LeafAssassinData runner)
            plant.stats.Add(new EncyStat { icon = "st_ms", label = "Speed", value = Num(runner.baseMovementSpeed) });
        else if (data is IrisData walker)
            plant.stats.Add(new EncyStat { icon = "st_ms", label = "Speed", value = Num(walker.baseMovementSpeed) });
    }

    // a plant's description, its attack, passive and skill texts (overview, detailed and their max level bonuses) and its
    // skill's name, as the game writes them for a plant just placed, over the mockup's. the Short texts are the overview
    // ones (the game has no short wording)
    public static void PlantTexts(EncyPlant plant, PlantData data, Regex keywords)
    {
        if (data == null || plant.textsMade) return;
        plant.textsMade = true;
        PlantPreview.Texts texts = PlantPreview.For(data);
        plant.desc = Pass(texts.description, keywords);
        if (!string.IsNullOrEmpty(texts.skillName)) plant.skillName = texts.skillName;
        plant.attack = Ability(texts.attack, texts, 0, keywords);
        plant.passive = Ability(texts.passive, texts, 1, keywords);
        plant.skill = Ability(texts.skill, texts, 2, keywords);
    }

    private static EncyAbility Ability(string overview, PlantPreview.Texts texts, int path, Regex keywords)
    {
        string text = Pass(overview, keywords);
        string max = Pass(At(texts.maxBonus, path), keywords);
        string detail = Pass(At(texts.detailed, path), keywords);
        return new EncyAbility
        {
            text = text,
            max = max,
            detail = string.IsNullOrEmpty(detail) ? text : detail,
            detailMax = Pass(At(texts.detailedMaxBonus, path), keywords),
            brief = text,
            briefMax = max,
        };
    }

    private static string At(string[] list, int i) => list != null && i < list.Length ? list[i] ?? "" : "";

    // plant tags

    // a plant's tag is how it attacks (PlantData.attackStyle, Tommy 2026-11-30: "a plant tag called Shooter, Melee, Lobber");
    // its page on the Tags tab, in the Plant tags group, says what that means and lists the plants found with it. the
    // wording and colours are Claude's (proposal)
    private static readonly (AttackStyle style, string color, string desc)[] PlantTags =
    {
        (AttackStyle.Shooter, "#F4C26B", "Fires at its target in a straight line. An obstacle between them blocks the shot, so a Shooter only targets insects it can see."),
        (AttackStyle.Lobber, "#9CD3F2", "Lobs its attack in an arc, or brings it down from above or up from below, so obstacles in the way never block it."),
        (AttackStyle.Melee, "#F28B82", "Hits insects up close. An obstacle in the way blocks it, it can't reach flying insects, and bonuses to its range do nothing."),
        (AttackStyle.Aura, "#C7A6F5", "Reaches the insects around it without firing a shot, so obstacles never block it. Most Aura plants hit every insect around them at once."),
    };

    public static string PlantTagId(AttackStyle style) => "PT_" + style;

    // the Unique tag (Tommy, 2026-12-02 as Elder, renamed 2026-12-27), on every plant whose PlantData.category is Unique,
    // with his text; its page lists the unique plants found. the colour is Claude's (proposal)
    public const string UniqueTagId = "PT_Unique";
    private const string UniqueColor = "#7FD8BE";
    private const string UniqueDesc = "Unique plants cost more but are very powerful. Only one of each Unique plant can exist on the garden at a time.";

    public static void AddPlantTags(EncyclopediaData data, IDictionary<string, PlantData> plantData)
    {
        foreach ((AttackStyle style, string color, string desc) in PlantTags)
        {
            if (data.tags.Exists(t => t.id == PlantTagId(style))) continue;
            EncyTag tag = new EncyTag { id = PlantTagId(style), name = style.ToString(), color = color, group = "Plant", desc = desc };
            foreach (EncyPlant plant in data.plants)
                if (!plant.locked && plantData.TryGetValue(plant.id, out PlantData pd) && pd.attackStyle == style)
                    tag.sources.Add(new EncySource { kind = "plants", id = plant.id, name = plant.name });
            data.tags.Add(tag);
        }
        if (data.tags.Exists(t => t.id == UniqueTagId)) return;
        EncyTag unique = new EncyTag { id = UniqueTagId, name = "Unique", color = UniqueColor, group = "Plant", desc = UniqueDesc };
        foreach (EncyPlant plant in data.plants)
            if (!plant.locked && plantData.TryGetValue(plant.id, out PlantData pd) && pd.category == PlantData.PlantCategory.Unique)
                unique.sources.Add(new EncySource { kind = "plants", id = plant.id, name = plant.name });
        data.tags.Add(unique);
    }

    // insects

    // every insect the game has and the mockup doesn't, after the mockup's, by the first level it's in (none last)
    public static void AddInsects(EncyclopediaData data, EncyclopediaArt art, Regex keywords)
    {
        if (art == null || art.insects == null) return;
        HashSet<string> have = new HashSet<string>(data.insects.Select(i => i.id));
        List<EncyInsect> made = new List<EncyInsect>();
        foreach (InsectData insect in art.insects)
        {
            if (insect == null) continue;
            string id = SaveManager.DiscoveryInsectId(insect.name);
            if (have.Add(id)) made.Add(MakeInsect(insect, id, keywords));
        }
        int Order(EncyInsect i)
        {
            int level = art.FirstLevel(i.id);
            return level > 0 ? level : int.MaxValue;
        }
        data.insects.AddRange(made.OrderBy(Order).ThenBy(i => i.name, StringComparer.Ordinal));
    }

    private static EncyInsect MakeInsect(InsectData data, string id, Regex keywords)
    {
        EncyInsect made = new EncyInsect { id = id, name = id, seen = "" };
        InsectTexts(made, data, keywords);
        InsectNumbers(made, data);
        return made;
    }

    // its description from its InsectData, its ability and traits as the loadout screen's insect tooltip reads them off
    // its prefab
    private static void InsectTexts(EncyInsect insect, InsectData data, Regex keywords)
    {
        Insect prefab = data.insectPrefab != null ? data.insectPrefab.GetComponent<Insect>() : null;
        string ability = null, traits = null;
        if (prefab != null)
        {
            // the same texts as the loadout screen's insect tooltip, read off the prefab
            try
            {
                ability = prefab.GetAbilityDescription();
                traits = prefab.GetUntaggedTraitsText();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Discoveries: {data.displayName}'s ability couldn't be read ({e.Message})");
            }
        }
        string abilityText = string.IsNullOrEmpty(ability) ? "None" : ability;
        if (!string.IsNullOrEmpty(traits)) abilityText += "\n\n" + traits;
        insect.desc = Pass(data.description, keywords);
        insect.ability = Pass(abilityText, keywords);
    }

    // every insect's name, flying, aggressivity, stats, resistances and texts from its InsectData and prefab, the
    // mockup's own insects too (Tommy, 2026-12-01: "all plants and all insects should use stats from their insectdata
    // and plantdata"; 2026-12-02: their texts as well)
    public static void InsectNumbers(EncyclopediaData data, EncyclopediaArt art, Regex keywords)
    {
        if (art == null) return;
        foreach (EncyInsect insect in data.insects)
        {
            InsectData insectData = art.Insect(insect.id);
            if (insectData == null) continue;
            InsectNumbers(insect, insectData);
            InsectTexts(insect, insectData, keywords);
        }
    }

    private static void InsectNumbers(EncyInsect insect, InsectData data)
    {
        Insect prefab = data.insectPrefab != null ? data.insectPrefab.GetComponent<Insect>() : null;
        if (!string.IsNullOrEmpty(data.displayName)) insect.name = data.displayName;
        if (prefab != null) insect.flying = prefab is FlyingInsect;
        insect.aggro = Insect.AggressivityName(data.aggressivity);
        // health, speed, armor, magic armor, attack damage, attack speed
        insect.stats = new List<string>
        {
            Num(data.baseMaxHealth), Num(data.baseMovementSpeed), Num(data.baseArmor),
            Num(data.baseMagicArmor), Num(data.baseAttackDamage), Num(data.baseAttackSpeed),
        };
        insect.res = new List<EncyResist>();
        (string element, float value)[] resistances =
        {
            ("Grass", data.baseGrassResistance), ("Fire", data.baseFireResistance), ("Water", data.baseWaterResistance),
            ("Wind", data.baseWindResistance), ("Ice", data.baseIceResistance), ("Poison", data.basePoisonResistance),
        };
        foreach ((string element, float value) in resistances)
        {
            float percent = Mathf.Round(value * 1000f) / 10f;
            if (Mathf.Approximately(percent, 0f)) continue;
            insect.res.Add(new EncyResist { element = element, value = percent, text = (percent > 0f ? "+" : "") + Num(percent) });
        }
    }

    // mulches and fertilizers

    // every mulch the game has, in the registry's order, made from its data in place of the mockup's list: its name, its
    // colour and symbol, its three rarities' texts and what it needs to drop
    public static void SetMulches(EncyclopediaData data, MulchRegistry registry, Regex keywords)
    {
        if (registry == null || registry.mulches == null) return;
        data.mulches.Clear();
        HashSet<string> have = new HashSet<string>();
        foreach (MulchData mulch in registry.mulches)
        {
            if (mulch == null) continue;
            string id = EncyclopediaFinds.MulchId(mulch.name);
            if (!have.Add(id)) continue;
            EncyMulch made = new EncyMulch
            {
                id = id,
                name = NameOr(mulch.mulchName, id),
                color = ElementText(mulch.elementalType),
                cat = mulch.symbol == MulchSymbol.None ? "" : mulch.symbol.ToString(),
                drops = Pass(Drops(mulch), keywords),
            };
            foreach (MulchTier tier in new[] { MulchTier.Common, MulchTier.Rare, MulchTier.Epic })
                made.descs.Add(Pass(MulchText(mulch, tier), keywords));
            data.mulches.Add(made);
        }
    }

    private static string MulchText(MulchData mulch, MulchTier tier)
    {
        try
        {
            return mulch.GetDescription(new MulchItem(mulch, tier));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Discoveries: {Plain(mulch.mulchName)}'s {tier} text couldn't be read ({e.Message})");
            return mulch.description ?? "";
        }
    }

    // every fertilizer the game has, in the registry's order, made from its data in place of the mockup's list
    public static void SetFertilizers(EncyclopediaData data, MulchRegistry registry, Regex keywords)
    {
        if (registry == null || registry.fertilizers == null) return;
        data.fertilizers.Clear();
        HashSet<string> have = new HashSet<string>();
        foreach (FertilizerData fertilizer in registry.fertilizers)
        {
            if (fertilizer == null || !have.Add(fertilizer.name)) continue;
            string text;
            try
            {
                text = fertilizer.GetDescription();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Discoveries: {fertilizer.name}'s text couldn't be read ({e.Message})");
                text = fertilizer.description ?? "";
            }
            data.fertilizers.Add(new EncyFertilizer
            {
                id = fertilizer.name,
                name = NameOr(fertilizer.fertilizerName, fertilizer.name),
                color = ElementText(fertilizer.elementalType),
                desc = Pass(text, keywords),
            });
        }
    }

    // a mulch's Conditions to appear: its loadout condition and its own rule (MulchData.UsefulFor) in words
    private static string Drops(MulchData mulch)
    {
        string condition = Describe(mulch.condition);
        string useful = mulch.UsefulFor;
        if (condition == null) return useful ?? "Any loadout";
        return UpperFirst(condition) + (useful == null ? "" : ", and " + LowerFirst(useful));
    }

    // a condition is its own requirement, or any one of its alternatives. null when every loadout passes
    private static string Describe(LoadoutCondition condition)
    {
        string main = Describe((LoadoutRequirement)condition);
        if (main == null) return null;
        List<string> parts = new List<string> { main };
        if (condition.orAlternatives != null)
            foreach (LoadoutRequirement alternative in condition.orAlternatives)
            {
                if (alternative == null) continue;
                string text = Describe(alternative);
                if (text == null) return null;
                parts.Add(text);
            }
        return string.Join(", or ", parts);
    }

    private static readonly string[] PathNames = { "", "Attack", "Passive", "Skill" };

    // every group needs one match: "a Fire or Ice plant and Calendula or Tansy, from wave 5" (a plant's name keeps its
    // capital, only the whole text starts with one). null when it asks nothing
    private static string Describe(LoadoutRequirement requirement)
    {
        if (requirement == null) return null;
        List<string> parts = new List<string>();
        if (requirement.requiredElementGroups != null)
            foreach (ElementGroup group in requirement.requiredElementGroups)
            {
                if (group == null || group.anyOf == null || group.anyOf.Length == 0) continue;
                string text = "a " + Or(group.anyOf.Select(e => e.ToString()).ToList()) + " plant";
                List<string> excluded = group.excludedPlants == null ? new List<string>()
                    : group.excludedPlants.Where(p => p != null).Select(p => p.displayName).ToList();
                if (excluded.Count > 0) text += " other than " + Or(excluded);
                parts.Add(text);
            }
        if (requirement.requiredPlantGroups != null)
            foreach (PlantGroup group in requirement.requiredPlantGroups)
            {
                if (group == null || group.anyOf == null) continue;
                List<string> names = new List<string>();
                foreach (QualifiedPlant plant in group.anyOf)
                {
                    if (plant == null || plant.plant == null) continue;
                    string name = plant.plant.displayName;
                    if (!string.IsNullOrEmpty(plant.requiredUnlockId)) name += " with " + UnlockName(plant.plant, plant.requiredUnlockId);
                    if (plant.requiredMaxedPath > 0 && plant.requiredMaxedPath < PathNames.Length)
                        name += " with its " + PathNames[plant.requiredMaxedPath] + " path maxed";
                    names.Add(name);
                }
                if (names.Count > 0) parts.Add(Or(names));
            }
        List<string> waves = new List<string>();
        if (requirement.minWave > 0) waves.Add("from wave " + requirement.minWave);
        if (requirement.maxWave > 0) waves.Add("until wave " + requirement.maxWave);
        if (parts.Count == 0 && waves.Count == 0) return null;
        if (waves.Count == 0) return And(parts);
        return parts.Count == 0 ? And(waves) : And(parts) + ", " + And(waves);
    }

    // the Plant Growth step that unlocks it, by name
    private static string UnlockName(PlantData plant, string unlockId)
    {
        if (plant.skillTree != null && plant.skillTree.steps != null)
            foreach (SkillTreeStep step in plant.skillTree.steps)
                if (step != null && step.nodes != null)
                    foreach (SkillTreeNode node in step.nodes)
                        if (node != null && node.unlockId == unlockId && !string.IsNullOrEmpty(node.nodeName)) return Plain(node.nodeName);
        return "its Plant Growth unlock";
    }

    private static string Or(List<string> items) => Joined(items, " or ");
    private static string And(List<string> items) => Joined(items, " and ");

    private static string Joined(List<string> items, string last) =>
        items.Count <= 1 ? (items.Count == 1 ? items[0] : "") : string.Join(", ", items.Take(items.Count - 1)) + last + items[items.Count - 1];

    private static string UpperFirst(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    private static string LowerFirst(string s) => string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);
}
