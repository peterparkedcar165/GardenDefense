using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static EncyclopediaUI;

// finding things in Discoveries (Tommy, 2026-12-30: "add a search bar and sort/filter for the discoveries page"): a bar on
// top of the left panel with a search field and a Sort / Filter plank, which opens the tab's options under it. what the
// options are, how they look and the wording are Claude's (proposals).
// the search looks in an entry's name and its labels (its element, how it attacks, its tags, its group), not in its texts,
// and stays while the player changes tabs: a tab with nothing to show for it goes dim. a tab's sort and filters are its
// own. a locked plant is never found, so nothing gives its name away
public partial class EncyclopediaScreen
{
    // the bar's place on the left panel, where the list used to start; the options and the list follow under it
    private const float FindX = 85f, FindY = 274f, FindW = 690f, FindH = 40f, FindBottom = 1008f;
    private const float FindGap = 12f, OptionLabelW = 134f, OptionGap = 6f;

    private sealed class Filter
    {
        public string name;
        public List<string> options;
        public Func<EncyEntry, string, bool> has;
    }

    private string search = "";
    private bool optionsOpen;
    // each tab's sort, by name (none: the tab's own order), and its picked options, by "tab:filter"
    private readonly Dictionary<string, string> sortBy = new Dictionary<string, string>();
    private readonly Dictionary<string, HashSet<string>> filterOn = new Dictionary<string, HashSet<string>>();

    private TMP_InputField field;
    private GameObject clearSearch;
    private RectTransform findButtonBox, optionsBox;
    // the first card or row on the left, opened by Enter in the search field
    private EncyEntry firstShown;
    private int typedFrame = -10;

    // the player is writing in the search field, or was a frame ago: the keys are the field's (Shift, the Back to key), and
    // Escape only leaves it
    private bool Typing => field != null && (field.isFocused || typedFrame >= Time.frameCount - 1);

    private bool Finding => search.Length > 0 || FiltersOn(tab) > 0;

    private void BuildFind()
    {
        RectTransform bar = NewRect("Find", screen);
        TopLeft(bar, FindX, FindY, FindW, FindH);
        // the button keeps the room its longest words need, so the field never changes size
        float buttonW = PlankWidth("Sort / Filter (9)");
        findButtonBox = NewRect("Options Button", bar);
        TopLeft(findButtonBox, FindW - buttonW, 0f, buttonW, FindH);
        BuildField(bar, FindW - buttonW - 10f);
        optionsBox = NewRect("Options", screen);
        TopLeft(optionsBox, FindX, FindY + FindH + FindGap, FindW, 0f);
    }

    private void BuildField(RectTransform bar, float w)
    {
        Image back = Img(bar, "Search", InsectShowcaseStyle.Instance.stripSunken, Mul(Hex(LeftWood), 0.55f), Image.Type.Sliced);
        TopLeft(back.rectTransform, 0f, 0f, w, FindH);
        back.raycastTarget = true;
        // put together while it's off: the field reads its parts when it's switched on
        back.gameObject.SetActive(false);
        RectTransform view = NewRect("View", back.transform);
        Stretch(view, 14f, 2f, FindH, 2f);
        view.gameObject.AddComponent<RectMask2D>();
        TextMeshProUGUI empty = Bare(view, "Placeholder", 20f, new Color(1f, 0.945f, 0.84f, 0.45f));
        empty.text = "Search";
        TextMeshProUGUI words = Bare(view, "Words", 20f, Cream);
        words.richText = false;
        foreach (TextMeshProUGUI t in new[] { empty, words })
        {
            Stretch(t.rectTransform);
            t.alignment = TextAlignmentOptions.MidlineLeft;
        }

        field = back.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = view;
        field.textComponent = words;
        field.placeholder = empty;
        field.fontAsset = words.font;
        field.pointSize = 20f;
        field.targetGraphic = back;
        field.transition = Selectable.Transition.None;
        field.navigation = new Navigation { mode = Navigation.Mode.None };
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.richText = false;
        field.characterLimit = 40;
        field.customCaretColor = true;
        field.caretColor = Cream;
        field.caretWidth = 2;
        field.selectionColor = new Color(1f, 0.843f, 0f, 0.35f);
        // Escape leaves the field with what was written in it
        field.restoreOriginalTextOnEscape = false;
        field.onValueChanged.AddListener(OnSearch);
        field.onSubmit.AddListener(_ => { if (firstShown != null) Go(tab, firstShown.id); });
        back.gameObject.SetActive(true);

        // an X in its right end while something is written
        TextMeshProUGUI mark = Text(back.transform, "X", 20f, Cream, Hex("#1A1210"), 2f, false, TextAlignmentOptions.Center);
        RectTransform x = Holder(mark);
        TopLeft(x, w - FindH, 0f, FindH, FindH);
        Img(x, "Hit", null, Color.clear).raycastTarget = true;
        Stretch((RectTransform)x.Find("Hit"));
        mark.alignment = TextAlignmentOptions.Midline;
        x.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Midline;
        EncyclopediaPointer pointer = x.gameObject.AddComponent<EncyclopediaPointer>();
        pointer.onEnter = () => mark.color = Gold;
        pointer.onExit = () => mark.color = Cream;
        pointer.onClick = () => field.text = "";
        clearSearch = x.gameObject;
        clearSearch.SetActive(false);
    }

    private void OnSearch(string written)
    {
        clearSearch.SetActive(!string.IsNullOrEmpty(written));
        string now = (written ?? "").Trim();
        if (now == search) return;
        search = now;
        FindChanged();
    }

    // the left side again for what's now looked for, from its top
    private void FindChanged()
    {
        HideTip();
        DrawFind();
        leftAt = 0f;
        findMoved = true;
        try { RenderLeft(); }
        finally
        {
            leftAt = null;
            findMoved = false;
        }
        DrawTabs();
    }

    // the left side was redrawn for a new search, sort or filter: it stays at its top instead of going to the picked entry
    private bool findMoved;

    // the plank and, while they're open, the tab's options; the list starts under them
    private void DrawFind()
    {
        Clear(findButtonBox);
        Clear(optionsBox);
        int on = FiltersOn(tab);
        PlankButton button = FindPlank(findButtonBox, on > 0 ? "Sort / Filter (" + on + ")" : "Sort / Filter", optionsOpen, findButtonBox.sizeDelta.x, () =>
        {
            optionsOpen = !optionsOpen;
            FindChanged();
        });
        TopLeft(button.Rect, 0f, 0f, findButtonBox.sizeDelta.x, FindH);

        float y = 0f;
        if (optionsOpen)
        {
            string t = tab;
            string sort = SortOf(t);
            Options("Sort by", Sorts(t).Select(s => (s, s == sort, (Action)(() => sortBy[t] = s))));
            foreach (Filter f in Filters(t))
            {
                HashSet<string> picked = PickedOf(t, f);
                Options(f.name, f.options.Select(o => (o, picked.Contains(o), (Action)(() => { if (!picked.Remove(o)) picked.Add(o); }))));
            }
        }
        optionsBox.sizeDelta = new Vector2(FindW, y);
        float top = FindY + FindH + FindGap + (y > 0f ? y + FindGap - OptionGap : 0f);
        TopLeft(gridScroll.viewport, FindX, top, FindW, FindBottom - top);

        // a name and its planks after it, on as many lines as they need
        void Options(string name, IEnumerable<(string label, bool on, Action pick)> options)
        {
            TextMeshProUGUI title = Text(optionsBox, name, 20f, Hex(TitleGold), Hex("#160E08"));
            TopLeft(Holder(title), 0f, y + 9f, OptionLabelW, 26f);
            float x = OptionLabelW;
            foreach ((string label, bool picked, Action pick) in options)
            {
                float w = PlankWidth(label);
                if (x + w > FindW && x > OptionLabelW)
                {
                    x = OptionLabelW;
                    y += FindH + OptionGap;
                }
                PlankButton plank = FindPlank(optionsBox, label, picked, w, () =>
                {
                    pick();
                    FindChanged();
                });
                TopLeft(plank.Rect, x, y, w, FindH);
                x += w + OptionGap;
            }
            y += FindH + OptionGap;
        }
    }

    // green while it's on, as a picked tab
    private static PlankButton FindPlank(Transform parent, string label, bool on, float w, Action onClick) =>
        Plank(parent, label, Hex(on ? "#62B83C" : "#F0B42A"), Hex(on ? "#1D3D12" : "#4A2814"), w, 1f, onClick);

    // what's looked for

    private const string TabOrder = "Default", UnlockOrder = "Unlock";

    private static string[] Sorts(string t) => t switch
    {
        "plants" => new[] { UnlockOrder, "Name", "Sun", "Element" },
        "insects" => new[] { TabOrder, "Level", "Name", "Health" },
        _ => new[] { TabOrder, "Name" },
    };

    private string SortOf(string t) => sortBy.TryGetValue(t, out string s) ? s : Sorts(t)[0];

    // a tab's filters, each with only the options something found so far has, and none with a single one
    private List<Filter> Filters(string t)
    {
        List<EncyEntry> list = Entries(t).Where(e => !IsLocked(e)).ToList();
        List<Filter> made = new List<Filter>();
        void Add(string name, IEnumerable<string> options, Func<EncyEntry, string, bool> has)
        {
            List<string> used = options.Where(o => list.Any(e => has(e, o))).ToList();
            if (used.Count > 1) made.Add(new Filter { name = name, options = used, has = has });
        }
        switch (t)
        {
            case "plants":
                Add("Element", StatElements.Append("Neutral"), (e, o) => ((EncyPlant)e).element == o);
                Add("Attack", new[] { AttackStyle.Shooter, AttackStyle.Lobber, AttackStyle.Melee, AttackStyle.Aura }.Select(s => s.ToString()),
                    (e, o) => StyleOf(e) == o);
                break;
            case "insects":
                Add("Moves", new[] { "Walking", "Flying" }, (e, o) => ((EncyInsect)e).flying == (o == "Flying"));
                Add("Aggressivity", list.Select(e => ((EncyInsect)e).aggro).Where(a => !string.IsNullOrEmpty(a)).Distinct().ToList(),
                    (e, o) => ((EncyInsect)e).aggro == o);
                Add("Weak to", StatElements, (e, o) => ((EncyInsect)e).res.Any(r => r.element == o && r.value < 0f));
                break;
            case "elements":
                Add("Show", new[] { "Elements", "Reactions" }, (e, o) => (((EncyElement)e).kind == "element") == (o == "Elements"));
                Add("Element", StatElements, (e, o) => Names(e, o));
                break;
            case "tags":
                Add("Show", new[] { "Damage", "Heal", "Status", "Plant" }, (e, o) => ((EncyTag)e).group == o);
                break;
            case "effects":
                Add("Show", new[] { "Buff", "Debuff", "Primer" }, (e, o) => ((EncyEffect)e).type == o);
                Add("Tag", TagOrder, (e, o) => ((EncyEffect)e).tags.Contains(o));
                break;
            case "mulches":
                Add("Show", MulchKinds.Where(k => k != null), (e, o) => ((EncyMulch)e).cat == o);
                break;
            case "stats":
                Add("Show", data.statGroups.Select(g => g.name), (e, o) => ((EncyStatInfo)e).group == o);
                break;
        }
        return made;
    }

    private static bool Names(EncyEntry e, string element)
    {
        EncyElement el = (EncyElement)e;
        return el.kind == "element" ? el.name == element : el.a == element || el.b == element;
    }

    private static bool IsLocked(EncyEntry e) => e is EncyPlant p && p.locked;

    private string StyleOf(EncyEntry e) => plantData.TryGetValue(e.id, out PlantData pd) ? pd.attackStyle.ToString() : "";

    private HashSet<string> PickedOf(string t, Filter f)
    {
        string key = t + ":" + f.name;
        if (!filterOn.TryGetValue(key, out HashSet<string> picked)) filterOn[key] = picked = new HashSet<string>();
        return picked;
    }

    private int FiltersOn(string t)
    {
        int on = 0;
        foreach (KeyValuePair<string, HashSet<string>> f in filterOn)
            if (f.Key.StartsWith(t + ":", StringComparison.Ordinal)) on += f.Value.Count;
        return on;
    }

    // every word written is in its name or in one of its labels
    private bool Searched(EncyEntry e)
    {
        if (search.Length == 0) return true;
        if (IsLocked(e)) return false;
        string about = e.name + " " + (e switch
        {
            EncyPlant p => p.element + " " + p.damage + " " + StyleOf(p),
            EncyInsect i => (i.flying ? "Flying " : "") + i.aggro,
            EncyElement el => el.a + " " + el.b,
            EncyEffect fx => fx.type + " " + string.Join(" ", fx.tags),
            EncyTag tg => tg.group,
            EncyMulch m => m.cat,
            EncyStatInfo s => s.group,
            _ => "",
        });
        about = Tags.Replace(about, "");
        foreach (string word in search.Split(' '))
            if (word.Length > 0 && about.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
        return true;
    }

    // in a filter any of the picked options will do; every filter with one picked has to agree
    private List<EncyEntry> Found(string t, IEnumerable<EncyEntry> list)
    {
        List<(Filter filter, HashSet<string> picked)> on = new List<(Filter, HashSet<string>)>();
        if (FiltersOn(t) > 0)
            foreach (Filter f in Filters(t))
                if (PickedOf(t, f).Count > 0) on.Add((f, PickedOf(t, f)));
        return list.Where(e => Searched(e) && (on.Count == 0 || (!IsLocked(e) && on.All(f => f.picked.Any(o => f.filter.has(e, o)))))).ToList();
    }

    // found and in the tab's sort. the plants not unlocked yet stay behind the others in their own order
    private List<EncyEntry> Shown(string t, IEnumerable<EncyEntry> list)
    {
        List<EncyEntry> found = Found(t, list);
        string sort = SortOf(t);
        if (sort == TabOrder || sort == UnlockOrder) return found;
        IEnumerable<EncyEntry> open = found.Where(e => !IsLocked(e));
        open = sort switch
        {
            "Name" => open.OrderBy(e => Tags.Replace(e.name ?? "", ""), StringComparer.OrdinalIgnoreCase),
            "Sun" => open.OrderBy(e => Number(((EncyPlant)e).sun)),
            "Element" => open.OrderBy(e => ElementRank(((EncyPlant)e).element)),
            "Level" => open.OrderBy(e => Number((((EncyInsect)e).seen ?? "").Replace("Level ", ""))),
            "Health" => open.OrderBy(e => ((EncyInsect)e).stats.Count > 0 ? Number(((EncyInsect)e).stats[0]) : 0f),
            _ => open,
        };
        return open.Concat(found.Where(IsLocked)).ToList();
    }

    private static float Number(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? n : float.MaxValue;

    private static int ElementRank(string element)
    {
        int i = Array.IndexOf(StatElements, element);
        return i < 0 ? StatElements.Length : i;
    }

    // nothing on this tab is what's looked for: a line saying so, and a plank that shows everything again
    private void NothingFound()
    {
        TextMeshProUGUI line = Text(gridContent, "Nothing here matches.", 20f, Cream, Hex("#1A1210"), 2f, false, TextAlignmentOptions.Top);
        TopLeft(Holder(line), 0f, 40f, FindW, 26f);
        float w = PlankWidth("Show All");
        PlankButton all = FindPlank(gridContent, "Show All", false, w, () =>
        {
            ForgetFind(tab);
            FindChanged();
        });
        TopLeft(all.Rect, Mathf.Round((FindW - w) / 2f), 80f, w, FindH);
        gridContent.sizeDelta = new Vector2(0f, 140f);
    }

    private void ForgetFind(string t)
    {
        foreach (KeyValuePair<string, HashSet<string>> f in filterOn)
            if (f.Key.StartsWith(t + ":", StringComparison.Ordinal)) f.Value.Clear();
        search = "";
        if (field != null) field.SetTextWithoutNotify("");
        if (clearSearch != null) clearSearch.SetActive(false);
    }

    // a page opened from somewhere else (a word, a chip, Back to) that the search or the filters would leave out: they go, so
    // the left side shows where the player is
    private void ShowOnLeft(string t, string id)
    {
        if (id == null || (search.Length == 0 && FiltersOn(t) == 0)) return;
        List<EncyEntry> found = Found(t, Entries(t));
        if (!found.Any(e => e.id == id)) ForgetFind(t);
    }
}
