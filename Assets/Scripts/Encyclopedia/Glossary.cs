using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

// what a highlighted word in a tooltip means, outside Discoveries (Tommy, 2026-12-30: "hovering over highlighted or
// important text will give extra information, just like in the Discoveries page"): the glossary Discoveries uses, then the
// status effects, elements, reactions, stats, tags and weathers it has pages for, by their names. Link marks the words in a
// text (<link="kw:word">, nothing to see), KeywordTip shows what they mean
public static class Glossary
{
    public struct Meaning
    {
        public string title, body;
        public Color color;
    }

    private static Dictionary<string, Meaning> words;
    private static Regex known;
    private static readonly Regex AnyTag = new Regex("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex TagSplit = new Regex("(<[^>]+>)", RegexOptions.Compiled);
    private static readonly Regex LinkTag = new Regex("</?link[^>]*>", RegexOptions.Compiled);
    // a name that starts and ends with a letter or a digit ([Weather]: Sunny is only ever written as Sunny)
    private static readonly Regex PlainName = new Regex(@"^\w(.*\w)?$", RegexOptions.Compiled);

    // the words the game's texts use for something listed under another name
    private static readonly (string word, string means)[] OtherWords =
    {
        ("Critical Chance", "Crit Chance"), ("Critical Damage", "Crit Damage"), ("Taunt", "Taunted"), ("Shields", "Shield"),
        ("Burning", "Burn"), ("Knocking Up", "Knocked Up"), ("DoT", "Damage Over Time"),
        ("Protect", "Protecting"), ("Invisibility", "Invisible"),
    };

    private static bool Ready()
    {
        if (words != null) return known != null;
        words = new Dictionary<string, Meaning>();
        // the primer duration and the internal cooldown in the texts are the game's own, read off a plant, as in Discoveries
        PlantRegistry registry = Resources.Load<PlantRegistry>("PlantRegistry");
        Entity entity = registry != null && registry.plants != null
            ? registry.plants.Where(p => p != null && p.plantPrefab != null).Select(p => p.plantPrefab).FirstOrDefault() : null;
        EncyclopediaData data = EncyclopediaData.Load(entity != null ? entity.elementalDebuffDuration : 6f, entity != null ? entity.baseInternalCooldown : 10f);
        if (data == null) return false;

        foreach (EncyGloss g in data.gloss) Add(g.key, g.title, g.color, g.body);
        // in the order a word's page is looked up in Discoveries
        foreach (EncyEntry e in data.effects.Cast<EncyEntry>().Concat(data.elements).Concat(data.reactions).Concat(data.stats)
            .Concat(data.tags).Concat(data.weather))
        {
            string name = AnyTag.Replace(e.name ?? "", "");
            Add(name, name, e.color, FirstLines(e));
        }
        foreach ((string word, string means) in OtherWords)
            if (words.TryGetValue(means, out Meaning m) && !words.ContainsKey(word)) words[word] = m;
        if (words.Count == 0) return false;
        known = new Regex(@"\b(" + string.Join("|", words.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape)) + @")(?![\w'])",
            RegexOptions.CultureInvariant);
        return true;
    }

    private static void Add(string word, string title, string color, string body)
    {
        if (string.IsNullOrEmpty(word) || words.ContainsKey(word) || !PlainName.IsMatch(word)) return;
        words[word] = new Meaning
        {
            title = title,
            body = LinkTag.Replace(body ?? "", ""),
            color = EncyclopediaUI.Hex(string.IsNullOrEmpty(color) ? "#FFF1D6" : color),
        };
    }

    // the first paragraph of what an entry's page says, without links (a tooltip's words can't be clicked)
    public static string FirstLines(EncyEntry e)
    {
        string body = e switch
        {
            EncyPlant p => p.desc,
            EncyInsect i => i.desc,
            EncyElement el => el.kind == "element" || string.IsNullOrEmpty(el.brief) ? el.desc : el.brief,
            EncyEffect fx => fx.desc,
            EncyTag tg => tg.desc,
            EncyStatInfo st => st.desc,
            EncyMulch m => m.descs.Count > 0 ? m.descs[0] : null,
            EncyFertilizer f => f.desc,
            EncyWeather w => w.desc,
            _ => null,
        };
        if (string.IsNullOrEmpty(body)) return "";
        int cut = body.IndexOf('\n');
        return LinkTag.Replace(cut > 0 ? body.Substring(0, cut) : body, "");
    }

    public static bool TryGet(string word, out Meaning meaning)
    {
        meaning = default;
        return word != null && Ready() && words.TryGetValue(word, out meaning);
    }

    // the last texts and what they became: a tooltip kept up to date asks for the same one again and again
    private static readonly Dictionary<string, string> linked = new Dictionary<string, string>();
    private const int LinkedMost = 256;

    // a text with its highlighted words marked: the known ones inside bold or inside a colour (white and the greys of hints
    // and small print don't count as one). what it looks like doesn't change
    public static string Link(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('<') < 0) return text;
        if (linked.TryGetValue(text, out string made)) return made;
        if (!Ready()) return text;

        int bold = 0, link = 0;
        Stack<bool> colours = new Stack<bool>();
        StringBuilder sb = new StringBuilder(text.Length + 128);
        foreach (string part in TagSplit.Split(text))
        {
            if (part.Length == 0) continue;
            if (part[0] != '<')
            {
                bool highlighted = bold > 0 || (colours.Count > 0 && colours.Peek());
                sb.Append(highlighted && link == 0 ? known.Replace(part, "<link=\"kw:$1\">$1</link>") : part);
                continue;
            }
            if (part.StartsWith("<color", StringComparison.OrdinalIgnoreCase) || part[1] == '#') colours.Push(!IsPlain(part));
            else if (part == "</color>") { if (colours.Count > 0) colours.Pop(); }
            else if (part == "<b>") bold++;
            else if (part == "</b>") bold = Mathf.Max(0, bold - 1);
            else if (part.StartsWith("<link", StringComparison.Ordinal)) link++;
            else if (part == "</link>") link = Mathf.Max(0, link - 1);
            sb.Append(part);
        }
        made = sb.ToString();
        if (linked.Count >= LinkedMost) linked.Clear();
        linked[text] = made;
        return made;
    }

    private static readonly string[] PlainColours = { "white", "grey", "gray", "#ffffff", "#fff1d6", "#888", "#aaa", "#bbb", "#c3c2b7" };

    private static bool IsPlain(string tag)
    {
        foreach (string colour in PlainColours)
            if (tag.IndexOf(colour, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    // a label that is one word of the glossary (a stat's name, with or without a colon and a colour), marked as a whole
    public static string LinkName(string label)
    {
        if (string.IsNullOrEmpty(label) || !Ready()) return label;
        string word = AnyTag.Replace(label, "").Trim().TrimEnd(':');
        return words.ContainsKey(word) ? "<link=\"kw:" + word + "\">" + label + "</link>" : label;
    }
}
