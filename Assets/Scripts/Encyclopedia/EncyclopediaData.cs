using System;
using System.Collections.Generic;
using UnityEngine;

// the Encyclopedia's contents (Tommy, 2026-11-28: "put in the game whatever is in the mockup at the moment"): the
// mockup artifact's data, written to Resources/Encyclopedia/EncyclopediaData.json by
// Tools/EncyclopediaExport/export_mockup.py, every text already TMP rich text with the mockup's stat colours, bold
// words and glossary links (<link="kw:word">) in it. what is discovered and what is NEW is the mockup's own save
// (Level 5 just cleared), not the player's yet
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

    public const string ResourcePath = "Encyclopedia/EncyclopediaData";

    private Dictionary<string, EncyGloss> _gloss;

    public static EncyclopediaData Load()
    {
        TextAsset json = Resources.Load<TextAsset>(ResourcePath);
        if (json == null) return null;
        EncyclopediaData data = JsonUtility.FromJson<EncyclopediaData>(json.text);
        if (data == null) return null;
        // the reactions sit with the elements on their tab
        foreach (EncyElement e in data.elements) e.kind = string.IsNullOrEmpty(e.kind) ? "element" : e.kind;
        foreach (EncyElement r in data.reactions) r.kind = string.IsNullOrEmpty(r.kind) ? "reaction" : r.kind;
        return data;
    }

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
}
