using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// the Encyclopedia's contents (Tommy, 2026-11-28: "put in the game whatever is in the mockup at the moment"): the
// mockup artifact's data, written to Resources/Encyclopedia/EncyclopediaData.json by
// Tools/EncyclopediaExport/export_mockup.py, every text already TMP rich text with the mockup's stat colours, bold
// words and glossary links (<link="kw:word">) in it. what is discovered and what is NEW follows the player's save for
// plants, insects, mulches, fertilizers, elements and reactions (EncyclopediaScreen.ApplySave, Tommy 2026-11-30), with
// what the mockup lacks made from the game's own data (EncyclopediaFill); the rest is the mockup's own save (Level 5
// just cleared)
[Serializable]
public class EncyEntry
{
    public string id;
    public string name;
    public string color;
    public bool isNew;
}

[Serializable]
public class EncyGloss
{
    public string key;
    public string title;
    public string color;
    public string body;
}

[Serializable]
public class EncyPair
{
    public string a;
    public string b;
    public string name;
}

[Serializable]
public class EncyStat
{
    public string icon;
    public string label;
    public string value;
}

[Serializable]
public class EncyAbility
{
    public string text;
    public string max;
    public string detail;
    public string detailMax;
    public string brief;
    public string briefMax;
}

[Serializable]
public class EncyPlant : EncyEntry
{
    public string element;
    public bool locked;
    public string damage;
    public string sun;
    public string unlock;
    public string skillName;
    public string desc;
    public List<EncyStat> stats = new List<EncyStat>();
    public EncyAbility attack;
    public EncyAbility passive;
    public EncyAbility skill;
    // what its first two paths are called, from the plant itself (Plant.Path1Title)
    [NonSerialized] public string attackTitle = "Attack", passiveTitle = "Passive";
    // its texts were made from the game's (EncyclopediaFill.PlantTexts), once, when its page first opened
    [NonSerialized] public bool textsMade;
}

[Serializable]
public class EncyResist
{
    public string element;
    public float value;
    public string text;
}

[Serializable]
public class EncyInsect : EncyEntry
{
    public string seen;
    public bool flying;
    public string aggro;
    public string desc;
    public string ability;
    // health, speed, armor, magic armor, attack damage, attack speed
    public List<string> stats = new List<string>();
    public List<EncyResist> res = new List<EncyResist>();
}

// an element or a reaction (the Elements tab lists both)
[Serializable]
public class EncyElement : EncyEntry
{
    public string kind;
    public string desc;
    // a reaction's short wording, shown in its section on an element's page
    public string brief;
    public string a;
    public string b;
}

[Serializable]
public class EncySource
{
    public string kind;
    public string id;
    public string name;
    public string detail;
}

[Serializable]
public class EncyEffect : EncyEntry
{
    public string type;
    public List<string> tags = new List<string>();
    public string desc;
    public List<EncySource> sources = new List<EncySource>();
    public int more;
}

[Serializable]
public class EncyTag : EncyEntry
{
    public string group;
    public string desc;
    public List<EncySource> sources = new List<EncySource>();
    public int more;
}

[Serializable]
public class EncyMulch : EncyEntry
{
    public string cat;
    public List<string> descs = new List<string>();
    public string drops;
}

[Serializable]
public class EncyFertilizer : EncyEntry
{
    public string desc;
}

[Serializable]
public class EncyWeather : EncyEntry
{
    public string icon;
    public string desc;
    public List<string> where = new List<string>();
    public string effect;
}

// a stat on the Stats tab (round 2, Tommy 2026-11-29): who has it (Plants, Insects), its short line and how it works; the
// damage bonuses also name their damage tag's id
[Serializable]
public class EncyStatInfo : EncyEntry
{
    public string group;
    public List<string> who = new List<string>();
    public string desc;
    public string how;
    public string tag;
}

// a Stats tab group, in order, with its group page's text
[Serializable]
public class EncyStatGroup
{
    public string name;
    public string text;
}

[Serializable]
public class EncyclopediaData
{
    public List<EncyGloss> gloss = new List<EncyGloss>();
    public List<EncyPair> allPairs = new List<EncyPair>();
    public List<EncyPlant> plants = new List<EncyPlant>();
    public List<EncyInsect> insects = new List<EncyInsect>();
    public List<EncyElement> elements = new List<EncyElement>();
    public List<EncyElement> reactions = new List<EncyElement>();
    public List<EncyEffect> effects = new List<EncyEffect>();
    public List<EncyTag> tags = new List<EncyTag>();
    public List<EncyMulch> mulches = new List<EncyMulch>();
    public List<EncyFertilizer> fertilizers = new List<EncyFertilizer>();
    public List<EncyWeather> weather = new List<EncyWeather>();
    public List<EncyStatInfo> stats = new List<EncyStatInfo>();
    public List<EncyStatGroup> statGroups = new List<EncyStatGroup>();
    // the Elements tab's group pages: Elemental Reactions, Elemental Primers and its Internal Cooldown section. {primer} and
    // {icd} in these and in the glossary are the primer duration and internal cooldown, filled from the game's code
    public string rxInfo;
    public string primersTxt;
    public string icdTxt;

    public const string ResourcePath = "Encyclopedia/EncyclopediaData";

    private Dictionary<string, EncyGloss> _gloss;

    // primer and icd are the game's own numbers (Entity.elementalDebuffDuration, Entity.baseInternalCooldown), written
    // into the texts where they say {primer} and {icd}
    public static EncyclopediaData Load(float primer, float icd)
    {
        TextAsset json = Resources.Load<TextAsset>(ResourcePath);
        if (json == null) return null;
        string text = json.text.Replace("{primer}", Num(primer)).Replace("{icd}", Num(icd));
        EncyclopediaData data = JsonUtility.FromJson<EncyclopediaData>(text);
        if (data == null) return null;
        // the reactions sit with the elements on their tab
        foreach (EncyElement e in data.elements) e.kind = string.IsNullOrEmpty(e.kind) ? "element" : e.kind;
        foreach (EncyElement r in data.reactions) r.kind = string.IsNullOrEmpty(r.kind) ? "reaction" : r.kind;
        return data;
    }

    private static string Num(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    public EncyGloss Gloss(string key)
    {
        if (_gloss == null)
        {
            _gloss = new Dictionary<string, EncyGloss>();
            foreach (EncyGloss g in gloss) _gloss[g.key] = g;
        }
        return key != null && _gloss.TryGetValue(key, out EncyGloss found) ? found : null;
    }

    public EncyPlant Plant(string id) => plants.Find(p => p.id == id);
    public EncyEffect Effect(string id) => effects.Find(e => e.id == id);
    public EncyEffect EffectNamed(string name) => effects.Find(e => e.name == name);
    public EncyTag TagNamed(string name) => tags.Find(t => t.name == name);
    public EncyMulch Mulch(string id) => mulches.Find(m => m.id == id);
    public EncyStatInfo StatInfo(string id) => stats.Find(s => s.id == id);
}
