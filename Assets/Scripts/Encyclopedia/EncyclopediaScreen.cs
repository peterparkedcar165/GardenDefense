using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using static EncyclopediaUI;

// the Encyclopedia screen (Tommy, 2026-11-28: "put in the game whatever is in the mockup at the moment"), built in code
// from the mockup artifact (claude.ai/artifact/SfsmHv9oEqcPTJoRaVjTs5) with its data from EncyclopediaData.json: the
// title and Back planks, nine tabs, the tall panel on the left with the cards (plants, insects, elements, weather;
// five a row, a plant row shown once one of its plants is unlocked, the elements six a row on cards at the card art's own size) or the rows
// (tags, status effects, mulches, fertilizers, stats) under their group titles, and the wood panel on the right with its name
// plate and the page of what is picked, an entry or a group title. bold glossary words and the base stat chips show
// their meaning when hovered; a bold word that names a page opens it when clicked, and the Back to button by the name
// plate goes back to where it was opened from (Tommy, 2026-11-30); Shift shows a plant's detailed texts; Esc and Back go
// a tab back, from Plants to the main menu. NEW leaves an entry once it is opened, for as long as the game runs. players
// see it as Discoveries (Tommy, 2026-11-29: Encyclopedia implies a book, and there is no book); the code keeps the
// Encyclopedia name
public partial class EncyclopediaScreen : MonoBehaviour
{
    // Stats after Weather (round 2, Claude's placement, proposal)
    private static readonly string[] TabIds = { "plants", "insects", "elements", "tags", "effects", "mulches", "fertilizers", "weather", "stats" };
    private static readonly string[] TabLabels = { "Plants", "Insects", "Elements", "Tags", "Status Effects", "Mulches", "Fertilizers", "Weather", "Stats" };

    // the mockup's colours: a panel's wood per element, the element's own colour, its text colour, a mulch kind's wood
    private static readonly Dictionary<string, string> PanelHex = new Dictionary<string, string>
    {
        { "Fire", "#B86E00" }, { "Water", "#2A6DB0" }, { "Ice", "#1F9FBF" }, { "Wind", "#4F9484" },
        { "Grass", "#3A8A2E" }, { "Poison", "#7A3592" }, { "Insect", "#7A3B2A" }, { "Neutral", "#6B6B6B" },
    };
    private static readonly Dictionary<string, string> ElementHex = new Dictionary<string, string>
    {
        { "Fire", "#FFA500" }, { "Water", "#4FC3F7" }, { "Ice", "#00FFFF" }, { "Wind", "#B2EBF2" }, { "Grass", "#008000" }, { "Poison", "#800080" },
        { "Any", "#B2EBF2" },
    };
    private static readonly Dictionary<string, string> TextHex = new Dictionary<string, string>
    {
        { "Fire", "#FF8000" }, { "Water", "#4FC3F7" }, { "Ice", "#00FFFF" }, { "Wind", "#B2EBF2" }, { "Grass", "#00FF00" }, { "Poison", "#A020F0" },
        { "Any", "#C8C8C8" },
    };
    private static readonly Dictionary<string, string> CategoryHex = new Dictionary<string, string>
    {
        { "Heal", "#3A8A2E" }, { "Defense", "#5B6B7A" }, { "Attack", "#B86E00" }, { "Affliction", "#7A3592" }, { "Sun", "#A8861C" }, { "Time", "#2A6DB0" },
    };
    // a Stats group's wood (round 2, Tommy); an element's Damage and Resistance rows take that element's panel colour
    private static readonly Dictionary<string, string> StatGroupHex = new Dictionary<string, string>
    {
        { "Core", "#7A4A2A" }, { "Attacks", "#8A3A30" }, { "Defense", "#2E6A6A" }, { "Penetration", "#6A4A2A" },
        { "Elemental Damage", "#3A7A2E" }, { "Healing", "#8A3A50" }, { "Damage Bonuses", "#4A5A7A" }, { "Mulch Drops", "#8A6A2A" },
    };
    private static readonly string[] StatElements = { "Grass", "Fire", "Water", "Wind", "Ice", "Poison" };
    // the base stat chips' Stats pages (round 2, proposal): an insect's Speed is Movement Speed
    private static readonly Dictionary<string, string> StatOfChip = new Dictionary<string, string>
    {
        { "Health", "MaxHealth" }, { "Attack Damage", "AttackDamage" }, { "Attack Speed", "AttackSpeed" }, { "Attack Range", "AttackRange" },
        { "Armor", "Armor" }, { "Magic Armor", "MagicArmor" }, { "Speed", "MovementSpeed" },
    };
    private static readonly string[] TierNames = { "Common", "Rare", "Epic" };
    private static readonly string[] TierHex = { "#4DFF33", "#3380FF", "#FF4DCC" };
    private static readonly string[] MulchKinds = { "Heal", "Defense", "Attack", "Affliction", "Sun", "Time", null };
    private const string LeftWood = "#965C3C";
    private const string LockedWood = "#7D4429";
    private const string TitleGold = "#FFD84A";
    // made when used, not in the class's static fields: unity calls (a RectOffset's setters) aren't allowed while it
    // rebuilds this component after a script reload in play mode
    private static Color Gold => Hex("#FFD700");
    private static readonly Regex Tags = new Regex("<[^>]+>", RegexOptions.Compiled);
    // status effects sharing a tag sit together in their group (Tommy): reactions first, then these, untagged last
    private static readonly string[] TagOrder = { "Elemental Reaction", "Damage Over Time", "Crowd Control", "Slow", "Regenerative", "Shield", "Aura" };

    // the left side's titles open a page about their group (Tommy, 2026-11-29). the wording is Claude's (proposal); the
    // Elements tab's two titles take Tommy's texts from the data instead
    private static readonly Dictionary<string, string> GroupTexts = new Dictionary<string, string>
    {
        { "Damage tags", "Labels on every hit that say what kind of damage it is. Some mulches, fertilizers and effects only work with damage that carries a certain tag." },
        { "Heal tags", "Labels on every heal that say where it comes from. Some effects only work with heals that carry a certain tag." },
        { "Status effect tags", "Labels that sort status effects by what they do." },
        { "Plant tags", "How a plant attacks, and so whether obstacles in the way block it, and whether it is Unique." },
        { "Buffs", "Status effects that help whatever carries them." },
        { "Debuffs", "Status effects that hinder whatever carries them." },
        { "Primers", "Left on an insect by an elemental hit. When an insect carrying a primer is hit by a different element, the two react." },
        { "Heal mulches", "Mulches that heal your plants or make their healing stronger." },
        { "Defense mulches", "Mulches that help your plants take hits." },
        { "Attack mulches", "Mulches that change how your plants attack." },
        { "Affliction mulches", "Mulches that strengthen what your plants do to insects." },
        { "Sun mulches", "Mulches built around Sun." },
        { "Time mulches", "Mulches built around time." },
        { "No symbol yet", "Mulches that don't have a category symbol yet." },
    };

    // what was opened stays opened (its NEW gone) while the game runs; a plant's or an insect's for good, in the save
    // (MarkOpened)
    private static readonly HashSet<string> Opened = new HashSet<string>();

    // a new game (SaveManager.ResetEverything): nothing counts as opened any more
    public static void ForgetOpened() => Opened.Clear();

    private EncyclopediaData data;
    private EncyclopediaArt art;
    // the glossary's words, for the texts made from the game's (EncyclopediaFill.Pass)
    private Regex keywords;
    private Action exit;
    private readonly Dictionary<string, PlantData> plantData = new Dictionary<string, PlantData>();
    private readonly Dictionary<string, List<EncyEntry>> entries = new Dictionary<string, List<EncyEntry>>();
    private readonly Dictionary<string, string> sel = new Dictionary<string, string>();
    private string tab = "plants";
    private int rarity;
    private string descMode = "standard";
    private bool shift;
    // the tab the left side was last drawn for (it keeps its scroll within a tab), and the picked card, row or title on it
    private string lastLeftTab;
    private RectTransform picked;

    private Canvas canvas;
    private Camera eventCamera;
    private RectTransform root, screen, tabsBox, plateBox, gridContent, detailContent, tip;
    private ScrollRect gridScroll, detailScroll;
    private Image rightWood;
    private GameObject scrollHint;
    private Material silhouette;
    private EncyclopediaLinkText tipOwner;

    // the way back (Tommy, 2026-11-30): a page opened from another page (a word, a chip, a box) leaves where the screen
    // was on the trail, and the Back to button goes to the last place on it, scrolled as it was
    private struct Place
    {
        public string tab, pick;
        public int rarity;
        public float left, right;
    }
    private readonly List<Place> trail = new List<Place>();
    private const int TrailMax = 50;
    private RectTransform returnBox;
    // the name plate's left edge (the panel's middle with no plate), so the Back to button stays clear of it
    private const float PlateMiddle = 844f + 518f;
    private float plateLeft = PlateMiddle;
    // set while a place on the trail is drawn again: where its left side and its page were scrolled
    private float? leftAt, rightAt;
    // the page each name opens (Pages)
    private Dictionary<string, (string tab, string id)> pages;

    // the screen on a canvas, or null when there is no data to show
    public static EncyclopediaScreen Create(Canvas canvas, Action exit)
    {
        if (canvas == null) return null;
        // the primer duration and the internal cooldown in the texts are the game's own, read off a plant
        PlantRegistry registry = Resources.Load<PlantRegistry>("PlantRegistry");
        Entity entity = registry != null && registry.plants != null
            ? registry.plants.Where(p => p != null && p.plantPrefab != null).Select(p => p.plantPrefab).FirstOrDefault() : null;
        EncyclopediaData data = EncyclopediaData.Load(entity != null ? entity.elementalDebuffDuration : 6f, entity != null ? entity.baseInternalCooldown : 10f);
        if (data == null) return null;
        RectTransform r = NewRect("Encyclopedia Screen", canvas.transform);
        Stretch(r);
        EncyclopediaScreen self = r.gameObject.AddComponent<EncyclopediaScreen>();
        self.canvas = canvas;
        self.data = data;
        self.exit = exit;
        self.Build();
        return self;
    }

    // a tab back, from the first to wherever the screen was opened from
    public void Back()
    {
        // Escape out of the search field stays on the page
        if (Typing) { field.DeactivateInputField(); return; }
        HideTip();
        int i = Array.IndexOf(TabIds, tab);
        if (i > 0) Go(TabIds[i - 1]);
        else exit?.Invoke();
    }

    private void Build()
    {
        eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        art = Resources.Load<EncyclopediaArt>(EncyclopediaArt.ResourcePath);
        keywords = EncyclopediaFill.Keywords(data);
        PlantRegistry registry = Resources.Load<PlantRegistry>("PlantRegistry");
        if (registry != null && registry.plants != null)
        {
            for (int i = 0; i < registry.plants.Length; i++)
            {
                PlantData p = registry.plants[i];
                if (p == null) continue;
                plantData[PlantId(p)] = p;
                plantUnlockLevel[PlantId(p)] = i;
            }
            EncyclopediaFill.AddPlants(data, registry.plants, PlantId);
        }
        ApplySave();
        // a white silhouette material the image colour fills: the locked plants and the picked card's gold edge
        Material silhouetteBase = Resources.Load<Material>("UISilhouette");
        if (silhouetteBase != null)
        {
            silhouette = new Material(silhouetteBase);
            silhouette.SetColor("_Color", Color.white);
        }

        root = (RectTransform)transform;
        Image backdrop = Img(root, "Backdrop", InsectShowcaseStyle.Instance.panelBase, Hex("#26302B"), Image.Type.Sliced);
        Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;
        screen = NewRect("Screen", root);
        screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0.5f, 0.5f);
        screen.sizeDelta = new Vector2(1920f, 1080f);
        MakeProbe(screen);

        PlankButton title = Plank(screen, "Discoveries", Hex("#F0B42A"), Hex("#4A2814"), 0f, 2f, null, true);
        Vector2 titleSize = title.Rect.sizeDelta;
        TopLeft(title.Rect, Mathf.Round((1920f - titleSize.x * 2f) / 2f), 14f, titleSize.x, titleSize.y);
        PlankButton back = Plank(screen, "Back", Hex("#C8503C"), Hex("#4A1410"), 166f, 1.5f, Back);
        TopLeft(back.Rect, 40f, 46f, 166f, 40f);

        tabsBox = NewRect("Tabs", screen);
        TopLeft(tabsBox, 0f, 156f, 1920f, 60f);

        Image left = Img(screen, "Left Panel", null, Color.white);
        TopLeft(left.rectTransform, 40f, 236f, 780f, 812f);
        TallPanelLook.Apply(left);
        left.color = Hex(LeftWood);
        gridScroll = Scroll("Grid", FindX, FindY, FindW, FindBottom - FindY);
        BuildFind();

        SkillTreeStyle st = SkillTreeStyle.Instance;
        rightWood = Img(screen, "Right Panel", st.woodPanel, Color.white, Image.Type.Tiled);
        TopLeft(rightWood.rectTransform, 844f, 236f, 1036f, 812f);
        if (st.woodPanelTrim != null) Stretch(Img(rightWood.transform, "Trim", st.woodPanelTrim, Color.white, Image.Type.Tiled).rectTransform);
        plateBox = NewRect("Name Plate", screen);
        detailScroll = Scroll("Page", 886f, 300f, 952f, 708f);

        TextMeshProUGUI hint = Text(screen, "Scroll ▼", 20f, Cream, Hex("#1A1210"), 2f, false, TextAlignmentOptions.Top);
        TopLeft(Holder(hint), 1322f, 1012f, 80f, 26f);
        CanvasGroup hintGroup = Holder(hint).gameObject.AddComponent<CanvasGroup>();
        hintGroup.alpha = 0.85f;
        hintGroup.blocksRaycasts = false;
        scrollHint = Holder(hint).gameObject;

        // the tooltip, Tommy's flower frame round a column of texts, over everything
        tip = NewRect("Tooltip", screen);
        tip.anchorMin = tip.anchorMax = tip.pivot = new Vector2(0f, 1f);
        Image frame = tip.gameObject.AddComponent<Image>();
        TooltipFrameLook.Apply(frame);
        frame.raycastTarget = false;
        VerticalLayoutGroup tipColumn = tip.gameObject.AddComponent<VerticalLayoutGroup>();
        tipColumn.padding = new RectOffset(26, 26, 26, 26);
        tipColumn.spacing = 6f;
        tipColumn.childControlWidth = tipColumn.childControlHeight = true;
        tipColumn.childForceExpandWidth = true;
        tipColumn.childForceExpandHeight = false;
        ContentSizeFitter tipFit = tip.gameObject.AddComponent<ContentSizeFitter>();
        tipFit.horizontalFit = tipFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        CanvasGroup tipGroup = tip.gameObject.AddComponent<CanvasGroup>();
        tipGroup.blocksRaycasts = false;
        tipGroup.interactable = false;
        tip.gameObject.SetActive(false);

        foreach (string t in TabIds)
        {
            List<EncyEntry> list = Entries(t);
            if (list.Count > 0) sel[t] = list[0].id;
        }
        if (data.Plant("AcornKnight") != null) sel["plants"] = "AcornKnight";
        Fit();
        Go("plants");
    }

    // the level whose clearing unlocks each plant: its slot in the registry
    private readonly Dictionary<string, int> plantUnlockLevel = new Dictionary<string, int>();

    private static string PlantId(PlantData p) => p.name.EndsWith("Data") ? p.name.Substring(0, p.name.Length - 4) : p.name;

    // the player's own save (Tommy, 2026-11-30: "connect it to my real save", then "let's make the discoveries fully
    // functional"): a plant is discovered the moment it's playable (unlocked by clearing the level before it), an insect
    // once it was met in a level, a mulch or a fertilizer the first time one is got, an element the first time its hit
    // lands on an insect and a reaction the first time it happens (EncyclopediaFinds); each NEW until it's looked at
    // here. what the mockup has no entry or text for is made from the game's own data (EncyclopediaFill). the status
    // effects of reactions and primers not found yet stay hidden with them; the other status effects, tags, weather and
    // stats still show the mockup's own save. without a save (the scene opened on its own in the editor) the mockup's
    // save shows everywhere
    private void ApplySave()
    {
        SaveManager manager = SaveManager.instance;
        SaveData save = manager != null ? manager.saveData : null;
        if (save != null)
            foreach (EncyPlant p in data.plants)
            {
                string name = plantData.TryGetValue(p.id, out PlantData pd) ? pd.plantName : p.id;
                p.locked = save.unlockedPlants == null || !save.unlockedPlants.Contains(name);
                p.isNew = !p.locked && !manager.HasSeenDiscovery(Key("plants", p.id));
            }
        // every plant in the game, locked or not: its card's sun cost and its page's top from its data, over what the
        // mockup has (its texts when its page opens, PlantPage)
        foreach (EncyPlant p in data.plants)
            if (plantData.TryGetValue(p.id, out PlantData pd))
                EncyclopediaFill.PlantBasics(p, pd, plantUnlockLevel.TryGetValue(p.id, out int unlockLevel) ? unlockLevel : -1);
        // the plant tags (Shooter, Lobber, Melee, Aura), each listing the plants found with it
        EncyclopediaFill.AddPlantTags(data, plantData);
        // the mockup's insects' numbers and texts, and every mulch and fertilizer, from the game's data (Tommy, 2026-12-02:
        // everything here matches the game), with a save or without
        EncyclopediaFill.InsectNumbers(data, art, keywords);
        MulchRegistry registry = Resources.Load<MulchRegistry>("MulchRegistry");
        EncyclopediaFill.SetMulches(data, registry, keywords);
        EncyclopediaFill.SetFertilizers(data, registry, keywords);
        if (save == null) return;

        HashSet<string> met = new HashSet<string>();
        if (save.seenInsects != null)
            foreach (string insect in save.seenInsects) met.Add(SaveManager.DiscoveryInsectId(insect));
        EncyclopediaFill.AddInsects(data, art, keywords);
        data.insects.RemoveAll(i => !met.Contains(i.id));
        foreach (EncyInsect i in data.insects)
        {
            i.isNew = !manager.HasSeenDiscovery(Key("insects", i.id));
            // the level the save met it in, else the first level it's in (an insect met before the save noted it)
            int level = manager.InsectFirstLevel(i.id + "Data");
            if (level <= 0 && art != null) level = art.FirstLevel(i.id);
            if (level > 0) i.seen = "Level " + level;
        }

        bool Found(string t, string id) => manager.HasDiscovered(Key(t, id));
        data.mulches.RemoveAll(m => !Found("mulches", m.id));
        data.fertilizers.RemoveAll(f => !Found("fertilizers", f.id));
        HashSet<string> reactionNames = new HashSet<string>(data.reactions.Select(r => r.name));
        data.reactions.RemoveAll(r => !Found("elements", r.id));
        // a reaction that happened finds its elements too
        data.elements.RemoveAll(e => !Found("elements", e.id) && !data.reactions.Any(r => r.a == e.name || r.b == e.name));
        data.effects.RemoveAll(fx => fx.type == "Primer"
            ? !data.elements.Any(e => fx.name.StartsWith(e.name + " ", StringComparison.Ordinal))
            : reactionNames.Contains(fx.name) && !data.reactions.Any(r => r.name == fx.name));
        foreach (EncyEntry e in data.mulches) e.isNew = !manager.HasSeenDiscovery(Key("mulches", e.id));
        foreach (EncyEntry e in data.fertilizers) e.isNew = !manager.HasSeenDiscovery(Key("fertilizers", e.id));
        foreach (EncyEntry e in data.elements.Concat(data.reactions)) e.isNew = !manager.HasSeenDiscovery(Key("elements", e.id));
    }

    // the tabs whose NEW is kept in the save once looked at (the others' NEW is the mockup's)
    private static readonly HashSet<string> SavedTabs = new HashSet<string> { "insects", "mulches", "fertilizers", "elements" };

    // an entry looked at: its NEW goes; a discovered plant's, a met insect's and a found mulch's, fertilizer's, element's
    // or reaction's for good (a locked plant's page doesn't count, so it's still NEW once unlocked)
    private static void MarkOpened(string t, EncyEntry e)
    {
        if (e == null) return;
        Opened.Add(Key(t, e.id));
        bool saved = SavedTabs.Contains(t) || (t == "plants" && e is EncyPlant plant && !plant.locked);
        if (saved) SaveManager.instance?.MarkDiscoverySeen(Key(t, e.id));
    }

    // the right page of a tab with nothing found yet (the wording is Claude's, proposal)
    private static string EmptyText(string t) => t switch
    {
        "insects" => "Insects show up here once you meet them in a level.",
        "elements" => "Elements show up here the first time their hit lands on an insect, and reactions the first time they happen.",
        "mulches" => "Mulches show up here the first time you pick one up.",
        "fertilizers" => "Fertilizers show up here the first time you pick one before a level.",
        _ => "Nothing found yet.",
    };

    // a screen shorter or narrower than 1920 by 1080 canvas units shows it all, smaller
    private void Fit()
    {
        Rect area = root.rect;
        float k = Mathf.Min(1f, area.width / 1920f, area.height / 1080f);
        if (k > 0f && !Mathf.Approximately(screen.localScale.x, k)) screen.localScale = new Vector3(k, k, 1f);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (screen != null) Fit();
    }

    private void OnDestroy()
    {
        if (silhouette != null) Destroy(silhouette);
    }

    private void Update()
    {
        if (field != null && field.isFocused) typedFrame = Time.frameCount;
        if (Typing) return;
        if (KeyBindings.Pressed(KeyAction.DiscoveriesBack) && !SceneTransition.IsTransitioning) Return();
        Keyboard kb = Keyboard.current;
        bool held = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        if (held == shift) return;
        shift = held;
        if (tab == "plants")
        {
            HideTip();
            RenderDetail(true);
        }
    }

    // state

    private static string Key(string t, string id) => t + ":" + id;
    private string Sel(string t) => sel.TryGetValue(t, out string id) ? id : null;
    private static bool IsList(string t) => t == "tags" || t == "effects" || t == "mulches" || t == "fertilizers" || t == "stats";
    // a left title picked: the tab's pick is "@" and its name
    private static bool IsTitle(string id) => id != null && id.StartsWith("@");
    // the Elements tab's pages are bigger (Tommy): text 30, boxes padded 30 by 24, chips 60 tall
    private bool Big => tab == "elements";
    private float FS => Big ? 30f : 20f;
    private RectOffset Pad => Big ? new RectOffset(30, 30, 24, 24) : new RectOffset(20, 20, 16, 16);
    private bool IsNew(EncyEntry e, string t) => e.isNew && !Opened.Contains(Key(t, e.id));
    private bool TabHasNew(string t) => Entries(t).Any(e => IsNew(e, t));

    private List<EncyEntry> Entries(string t)
    {
        if (entries.TryGetValue(t, out List<EncyEntry> cached)) return cached;
        IEnumerable<EncyEntry> list = t switch
        {
            "plants" => data.plants,
            "insects" => data.insects,
            "elements" => data.elements.Cast<EncyEntry>().Concat(data.reactions),
            "tags" => data.tags,
            "effects" => data.effects,
            "mulches" => data.mulches,
            "fertilizers" => data.fertilizers,
            "weather" => data.weather,
            "stats" => data.stats,
            _ => Enumerable.Empty<EncyEntry>(),
        };
        List<EncyEntry> made = list.ToList();
        entries[t] = made;
        return made;
    }

    private void Go(string t, string id = null)
    {
        if (Array.IndexOf(TabIds, t) < 0) return;
        if (id != null && !IsTitle(id) && !Entries(t).Any(e => e.id == id)) return;
        if (t != tab || id != Sel(t)) rarity = 0;
        tab = t;
        if (id != null) sel[t] = id;
        string pick = Sel(t);
        if (pick != null && !IsTitle(pick)) MarkOpened(t, Entries(t).Find(x => x.id == pick));
        HideTip();
        DrawFind();
        RenderLeft();
        RenderDetail();
        DrawTabs();
    }

    // colours

    private static string Txt(string element) => element != null && TextHex.TryGetValue(element, out string h) ? h : "#FFF1D6";
    private static Color PanelOf(string key) => Hex(key != null && PanelHex.TryGetValue(key, out string h) ? h : "#6B6B6B");
    private static Color Ecol(string element) => Hex(element != null && ElementHex.TryGetValue(element, out string h) ? h : "#6B6B6B");

    private Color TintOf(EncyEntry e, string t)
    {
        switch (t)
        {
            case "plants":
                EncyPlant p = (EncyPlant)e;
                return p.locked ? Hex(LockedWood) : PanelOf(p.element);
            case "insects":
                return PanelOf("Insect");
            case "elements":
                EncyElement el = (EncyElement)e;
                if (el.kind == "element") return PanelOf(el.name);
                return el.b == "Any" ? PanelOf("Wind") : Mix(PanelOf(el.a), PanelOf(el.b), 0.5f);
            case "mulches":
                string cat = ((EncyMulch)e).cat;
                return Hex(cat != null && CategoryHex.TryGetValue(cat, out string mh) ? mh : "#7A5A3A");
            case "fertilizers":
                return Hex("#8A6A2A");
            case "weather":
                return PanelOf(WeatherElement((EncyWeather)e));
            case "effects":
                switch (((EncyEffect)e).type)
                {
                    case "Buff": return Hex("#3A7A2E");
                    case "Debuff": return Hex("#8A3A30");
                    case "Primer": return Hex("#8A6A1C");
                    case "Weather": return Hex("#2A6DB0");
                }
                return Hex("#6B6B6B");
            case "tags":
                switch (((EncyTag)e).group)
                {
                    case "Damage": return Hex("#7A4A2A");
                    case "Heal": return Hex("#3A7A2E");
                    case "Status": return Hex("#4A5A7A");
                    case "Plant": return Hex("#6A5530");
                }
                return Hex("#6B6B6B");
            case "stats":
                foreach (string element in StatElements)
                    if (e.name != null && e.name.StartsWith(element + " ")) return PanelOf(element);
                string group = ((EncyStatInfo)e).group;
                return Hex(group != null && StatGroupHex.TryGetValue(group, out string gh) ? gh : "#6B6B6B");
        }
        return Hex("#6B6B6B");
    }

    private string SourceColor(EncySource s)
    {
        switch (s.kind)
        {
            case "plants":
                EncyPlant p = data.Plant(s.id);
                return p != null ? Txt(p.element) : "#FFF1D6";
            case "insects":
                return "#E8C8A0";
            case "effects":
                EncyEffect e = data.Effect(s.id);
                return e != null ? e.color : "#FFF1D6";
            case "mulches":
                EncyMulch m = data.Mulch(s.id);
                return m != null ? m.color : "#FFF1D6";
            case "tags":
                EncyTag tag = data.tags.Find(x => x.id == s.id);
                return tag != null && !string.IsNullOrEmpty(tag.color) ? tag.color : "#FFF1D6";
            case "elements":
                EncyElement el = data.elements.Find(x => x.id == s.id);
                if (el != null) return Txt(el.name);
                break;
            case "stats":
                EncyStatInfo stat = data.StatInfo(s.id);
                return stat != null && !string.IsNullOrEmpty(stat.color) ? stat.color : "#FFF1D6";
        }
        return "#FFD700";
    }

    private Sprite StatSprite(string icon)
    {
        InsectShowcaseStyle s = InsectShowcaseStyle.Instance;
        switch (icon)
        {
            case "heart": return s.health;
            case "st_ad": return s.attackDamage;
            case "st_as": return s.attackSpeed;
            case "st_arm": return s.armor;
            case "st_mr": return s.magicArmor;
            case "st_ms": return s.movementSpeed;
            case "st_rng": return SkillTreeStyle.Instance.attackRange;
        }
        return null;
    }

    private Sprite Sun => art != null ? art.sun : null;

    // the tabs

    private void DrawTabs()
    {
        Clear(tabsBox);
        // the tabs run from the left panel's left edge to the right panel's right edge, 10 apart (Tommy): each as wide
        // as its word needs plus an equal share of the room left, in steps of 2, the leftover 2s to the first tabs
        const float gap = 10f, left = 40f, right = 1880f;
        float[] widths = TabLabels.Select(PlankWidth).ToArray();
        float extra = right - left - gap * (TabIds.Length - 1) - widths.Sum();
        float per = Mathf.Floor(extra / TabIds.Length / 2f) * 2f;
        extra -= per * TabIds.Length;
        for (int i = 0; i < widths.Length; i++)
        {
            widths[i] += per;
            if (extra < 2f) continue;
            widths[i] += 2f;
            extra -= 2f;
        }
        float x = left;
        for (int i = 0; i < TabIds.Length; i++)
        {
            string id = TabIds[i];
            bool on = tab == id;
            Color face = Hex(on ? "#62B83C" : "#F0B42A");
            // nothing on it for what's searched (EncyclopediaFind)
            if (search.Length > 0 && !Entries(id).Any(Searched)) face = Mul(face, 0.55f);
            PlankButton plank = Plank(tabsBox, TabLabels[i], face, Hex(on ? "#1D3D12" : "#4A2814"), widths[i], 1f, () => Go(id));
            TopLeft(plank.Rect, x, on ? -4f : 0f, widths[i], 40f);
            if (TabHasNew(id))
            {
                RectTransform badge = NewBadge(plank.Rect, true);
                badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 1f);
                badge.anchoredPosition = new Vector2(6f, 10f);
            }
            x += widths[i] + gap;
        }
    }

    // the left panel

    private ScrollRect Scroll(string name, float x, float y, float w, float h)
    {
        RectTransform view = NewRect(name, screen);
        TopLeft(view, x, y, w, h);
        Image hit = view.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        view.gameObject.AddComponent<RectMask2D>();
        ScrollRect s = view.gameObject.AddComponent<ScrollRect>();
        s.viewport = view;
        s.horizontal = false;
        s.vertical = true;
        s.movementType = ScrollRect.MovementType.Clamped;
        s.inertia = false;
        s.scrollSensitivity = 40f;
        return s;
    }

    private static RectTransform NewContent(ScrollRect s)
    {
        if (s.content != null)
        {
            s.content.gameObject.SetActive(false);
            Destroy(s.content.gameObject);
        }
        RectTransform c = NewRect("Content", s.viewport);
        c.anchorMin = new Vector2(0f, 1f);
        c.anchorMax = new Vector2(1f, 1f);
        c.pivot = new Vector2(0.5f, 1f);
        c.anchoredPosition = Vector2.zero;
        c.sizeDelta = Vector2.zero;
        s.content = c;
        s.velocity = Vector2.zero;
        return c;
    }

    private static void Clear(RectTransform r)
    {
        for (int i = r.childCount - 1; i >= 0; i--)
        {
            GameObject child = r.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    private void RenderLeft()
    {
        // picking another entry keeps the left side scrolled where it was (Tommy); another tab starts at the top
        float y = leftAt ?? (tab == lastLeftTab && gridScroll.content != null ? gridScroll.content.anchoredPosition.y : 0f);
        lastLeftTab = tab;
        picked = null;
        firstShown = null;
        gridContent = NewContent(gridScroll);
        if (Finding && Found(tab, Entries(tab)).Count == 0) NothingFound();
        else if (IsList(tab)) RenderList();
        else if (tab == "elements") RenderElements();
        else
        {
            List<EncyEntry> list = Entries(tab);
            if (tab == "plants" && !Finding)
            {
                List<EncyEntry> shown = new List<EncyEntry>();
                for (int i = 0; i < list.Count; i += 5)
                {
                    List<EncyEntry> row = list.Skip(i).Take(5).ToList();
                    if (row.Any(e => !((EncyPlant)e).locked)) shown.AddRange(row);
                }
                list = shown;
            }
            list = Shown(tab, list);
            firstShown = list.FirstOrDefault(e => !IsLocked(e));
            for (int i = 0; i < list.Count; i++) Card(list[i], (i % 5) * 138f, (i / 5) * 176f + 8f, 1.5f);
            int rows = (list.Count + 4) / 5;
            gridContent.sizeDelta = new Vector2(0f, rows * 176f + 8f);
        }
        KeepScroll(gridScroll, y, findMoved ? null : picked);
    }

    // the Elements tab (Tommy): the Elemental Primers title, the elements 6 a row 20 under it (Tommy 2026-12-22: all six
    // in one row) on cards at 1.125 times the card art (103.5 by 131.6; they were 184 by 234, then the art's own 92 by
    // 117, then a little bigger, as big as six still fit the 690 wide list with 12 between them: 681), 12 apart both
    // ways, the block centred, the Elemental Reactions title 20 under them and the reactions 5 a row 20 under that; no
    // Elemental Reactions title while none is discovered
    private void RenderElements()
    {
        const float elementScale = 1.125f, gapX = 12f, gapY = 12f;
        const int perRow = 6;
        float elW = CardW * elementScale, elH = CardH * elementScale;
        List<EncyEntry> list = Shown(tab, Entries(tab));
        firstShown = list.FirstOrDefault();
        List<EncyEntry> elements = list.Where(e => ((EncyElement)e).kind == "element").ToList();
        List<EncyEntry> reactions = list.Where(e => ((EncyElement)e).kind != "element").ToList();
        int across = Mathf.Clamp(elements.Count, 1, perRow);
        float bx = (690f - across * elW - (across - 1) * gapX) / 2f;
        float elTop = 4f + 58f + 20f;
        float bottom = elTop + Mathf.Ceil(elements.Count / (float)perRow) * (elH + gapY) - gapY;
        // a search or a filter can leave only reactions, whose title then goes first
        if (elements.Count == 0 && reactions.Count > 0) bottom = 4f - 20f;
        else TopLeft(LeftTitle(gridContent, "Elemental Primers"), 0f, 4f, 690f, 58f);
        for (int i = 0; i < elements.Count; i++) Card(elements[i], bx + (i % perRow) * (elW + gapX), elTop + (i / perRow) * (elH + gapY), elementScale);
        if (reactions.Count > 0)
        {
            float barTop = bottom + 20f;
            TopLeft(LeftTitle(gridContent, "Elemental Reactions"), 0f, barTop, 690f, 58f);
            float top = barTop + 58f + 20f;
            for (int j = 0; j < reactions.Count; j++) Card(reactions[j], (j % 5) * 138f, top + (j / 5) * 176f, 1.5f);
            bottom = top + ((reactions.Count + 4) / 5) * 176f;
        }
        gridContent.sizeDelta = new Vector2(0f, bottom);
    }

    // a scroll put back where it was, inside its new content, and when the picked entry is out of view, moved just
    // enough to show it, 12 above its top
    private static void KeepScroll(ScrollRect s, float y, RectTransform show = null)
    {
        RectTransform c = s.content;
        LayoutRebuilder.ForceRebuildLayoutImmediate(c);
        float view = s.viewport.rect.height;
        float max = Mathf.Max(0f, c.rect.height - view);
        y = Mathf.Clamp(y, 0f, max);
        if (show != null)
        {
            Vector3[] corners = new Vector3[4];
            show.GetWorldCorners(corners);
            float top = -c.InverseTransformPoint(corners[1]).y, bottom = -c.InverseTransformPoint(corners[0]).y;
            if (top < y || bottom > y + view) y = Mathf.Clamp(top - 12f, 0f, max);
        }
        c.anchoredPosition = new Vector2(c.anchoredPosition.x, y);
        s.velocity = Vector2.zero;
    }

    // the card art's own size; a card is it at a scale, and so are its window, its bottom slot and an element's icon,
    // name and outline: 1.5 for the lists, 1.125 for the Elements tab's elements (2 until 2026-12-22)
    private const float CardW = 92f, CardH = 117f;

    // a card at (x, y) on the left, the card art at scale k
    private void Card(EncyEntry e, float x, float y, float k)
    {
        PlantInfoPanelStyle ps = PlantInfoPanelStyle.Instance;
        string t = tab;
        bool selected = Sel(t) == e.id;
        bool locked = e is EncyPlant lp && lp.locked;
        float w = CardW * k, h = CardH * k;
        RectTransform card = NewRect("Card " + e.id, gridContent);
        // the list cards keep their old 176 tall rect (their art is 175.5)
        TopLeft(card, x, y - (selected ? 6f : 0f), w, Mathf.Approximately(k, 1.5f) ? 176f : h);
        if (selected) picked = card;
        Color wood = TintOf(e, t);
        if (selected)
        {
            wood = Mul(wood, 1.15f);
            GoldEdge(card, ps.plantCardBase, w, h);
        }
        Image woodImage = Img(card, "Wood", ps.plantCardBase, wood);
        TopLeft(woodImage.rectTransform, 0f, 0f, w, h);
        woodImage.raycastTarget = true;
        Image trim = Img(card, "Trim", ps.plantCardTrim, Color.white);
        TopLeft(trim.rectTransform, 0f, 0f, w, h);
        RectTransform window = NewRect("Window", card);
        TopLeft(window, 15f * k, 15f * k, 62f * k, 66f * k);
        window.gameObject.AddComponent<RectMask2D>();
        RectTransform slot = Row(card, 4f, TextAnchor.MiddleCenter);
        TopLeft(slot, 16f * k, 89f * k, 60f * k, 14f * k);

        if (t == "plants" || t == "insects")
        {
            Portrait(window, t, e.id, 96f, locked, selected);
            if (locked) Text(slot, "???", 20f, Hex("#C8C8C8"), Hex("#3A3A3A"));
            else if (e is EncyPlant p)
            {
                Icon(slot, "Sun", Sun, 21f, 21f);
                Text(slot, p.sun, 20f, Hex("#FFD700"), Hex("#3A2A00"));
            }
            else if (e is EncyInsect insect && !string.IsNullOrEmpty(insect.seen))
                Text(slot, "Lv. " + insect.seen.Replace("Level ", ""), 20f, Cream, Hex("#2A1A0E"));
        }
        else if (t == "elements")
        {
            EncyElement el = (EncyElement)e;
            if (el.kind == "element")
            {
                float size = 64f * k;
                Image icon = Icon(window, "Element", ElementSprite(el.name), size, size);
                BottomCentre(icon.rectTransform, size, size, 2f);
            }
            else
            {
                RectTransform pair = Row(window, 0f, TextAnchor.LowerCenter);
                Icon(pair, "A", ElementSprite(el.a), 46f, 46f);
                if (el.b != "Any") Icon(pair, "B", ElementSprite(el.b), 46f, 46f);
                BottomCentre(pair, el.b != "Any" ? 92f : 46f, 46f, 26f);
            }
            Text(slot, el.name, 10f * k, el.kind == "element" ? Hex(Txt(el.name)) : Gold, Hex("#101010"), 1f * k);
        }
        else if (t == "weather")
        {
            // weather as cards (Tommy): its element's icon (WeatherElement), its name in its colour
            EncyWeather weather = (EncyWeather)e;
            Image icon = Icon(window, "Weather", ElementSprite(WeatherElement(weather)), 96f, 96f);
            BottomCentre(icon.rectTransform, 96f, 96f, 2f);
            Text(slot, e.name, 15f, Hex(e.color), Hex("#101010"), 1.5f);
        }
        if (IsNew(e, t))
        {
            RectTransform badge = NewBadge(card, false);
            TopLeft(badge, 4f, 4f, badge.sizeDelta.x, badge.sizeDelta.y);
        }

        EncyclopediaPointer pointer = card.gameObject.AddComponent<EncyclopediaPointer>();
        string name = locked ? "???" : Tags.Replace(e.name ?? "", "");
        pointer.onEnter = () =>
        {
            if (!selected) woodImage.color = Mul(wood, 1.1f);
            ShowTip(name, card);
        };
        pointer.onExit = () =>
        {
            woodImage.color = wood;
            HideTip();
        };
        pointer.onClick = () => Go(t, e.id);
    }

    // the picked card's or row's gold edge: its shape drawn in gold 3 units out each way, behind it
    private void GoldEdge(RectTransform parent, Sprite sprite, float w, float h)
    {
        if (silhouette == null || sprite == null) return;
        Vector2[] offsets = { new Vector2(3f, 0f), new Vector2(-3f, 0f), new Vector2(0f, 3f), new Vector2(0f, -3f) };
        foreach (Vector2 o in offsets)
        {
            Image edge = Img(parent, "Gold Edge", sprite, Gold);
            edge.material = silhouette;
            TopLeft(edge.rectTransform, o.x, o.y, w, h);
        }
    }

    // a plant's icon or an insect's sprite, standing on the bottom of a window. a plant plays its idle animation when it
    // has one and animate is on: on the page and in its sources, and on the left only on the picked card (Tommy,
    // 2026-11-28). an insect with an idle plays it the same way (Tommy, 2026-12-07: the Soldier Ant's)
    private Image Portrait(RectTransform window, string kind, string id, float size, bool dark, bool animate = true)
    {
        Sprite sprite = null;
        PlantData plant = null;
        InsectData insect = null;
        if (kind == "plants")
        {
            plantData.TryGetValue(id, out plant);
            if (plant != null) sprite = plant.icon;
        }
        else if (kind == "insects")
        {
            insect = art != null ? art.Insect(id) : null;
            if (insect != null) sprite = insect.sprite;
        }
        Image image = Img(window, "Portrait " + id, sprite, Color.white);
        image.preserveAspect = true;
        BottomCentre(image.rectTransform, size, size);
        if (sprite == null) image.enabled = false;
        if (dark)
        {
            if (silhouette != null) image.material = silhouette;
            image.color = Hex("#120D0A");
        }
        else if (plant != null && animate) PlantPortraitAnimator.ShowIdle(image, plant);
        else if (insect != null && animate) PlantPortraitAnimator.ShowIdle(image, insect);
        return image;
    }

    private void RenderList()
    {
        VerticalLayoutGroup column = gridContent.gameObject.AddComponent<VerticalLayoutGroup>();
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        ContentSizeFitter fit = gridContent.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        bool big = tab == "mulches" || tab == "fertilizers";
        float rowGap = big ? 8f : 6f;
        bool first = true;
        foreach ((string header, List<EncyEntry> all) in Groups(tab))
        {
            List<EncyEntry> items = Shown(tab, all);
            if (items.Count == 0) continue;
            firstShown ??= items[0];
            if (header != null)
            {
                // a title on the name plate (Tommy): 4 under the top, otherwise 20 clear of the row above (its row gap
                // counted), and 20 over its rows
                Spacer(gridContent, 0f, first ? 4f : 20f - rowGap);
                Fixed(LeftTitle(gridContent, header), -1f, 58f);
                Spacer(gridContent, 0f, 20f);
            }
            first = false;
            foreach (EncyEntry e in items)
            {
                ListRow(e, big);
                Spacer(gridContent, 0f, rowGap);
            }
        }
    }

    // a list tab's groups in order, each under its title; fertilizers are one group with no title. status effects
    // sharing a tag sit together inside their group (Tommy), ties in the data's order
    private List<(string header, List<EncyEntry> items)> Groups(string t)
    {
        List<EncyEntry> list = Entries(t);
        List<(string header, List<EncyEntry> items)> groups = new List<(string, List<EncyEntry>)>();
        if (t == "tags")
        {
            groups.Add(("Damage tags", list.Where(e => ((EncyTag)e).group == "Damage").ToList()));
            groups.Add(("Heal tags", list.Where(e => ((EncyTag)e).group == "Heal").ToList()));
            groups.Add(("Status effect tags", list.Where(e => ((EncyTag)e).group == "Status").ToList()));
            groups.Add(("Plant tags", list.Where(e => ((EncyTag)e).group == "Plant").ToList()));
        }
        else if (t == "effects")
        {
            groups.Add(("Buffs", list.Where(e => ((EncyEffect)e).type == "Buff").OrderBy(e => TagRank((EncyEffect)e)).ToList()));
            groups.Add(("Debuffs", list.Where(e => ((EncyEffect)e).type == "Debuff").OrderBy(e => TagRank((EncyEffect)e)).ToList()));
            groups.Add(("Primers", list.Where(e => ((EncyEffect)e).type == "Primer").ToList()));
        }
        else if (t == "mulches")
        {
            foreach (string kind in MulchKinds)
                groups.Add((kind != null ? kind + " mulches" : "No symbol yet", list.Where(e => (((EncyMulch)e).cat ?? "") == (kind ?? "")).ToList()));
        }
        else if (t == "stats")
        {
            // the data's groups, in its order (round 2)
            foreach (EncyStatGroup g in data.statGroups)
                groups.Add((g.name, list.Where(e => ((EncyStatInfo)e).group == g.name).ToList()));
        }
        else groups.Add((null, list));
        return groups;
    }

    private static int TagRank(EncyEffect e)
    {
        int best = TagOrder.Length;
        foreach (string t in e.tags)
        {
            if (t == e.type) continue;
            int i = Array.IndexOf(TagOrder, t);
            if (i >= 0 && i < best) best = i;
        }
        return best;
    }

    // a title board: the name plate in a wood colour x 0.4 with its trim, the name centred on it at size 30 in gold
    // with a 3 unit shadow. it spans the left grid as a separator, or a page's width
    private static RectTransform TitleBoard(Transform parent, string name, Color wood, out Image plate, bool centred = false)
    {
        SkillTreeStyle st = SkillTreeStyle.Instance;
        RectTransform board = NewRect("Title " + name, parent);
        plate = Img(board, "Wood", st.namePlate, Mul(wood, 0.4f), Image.Type.Sliced);
        Stretch(plate.rectTransform);
        if (st.namePlateTrim != null) Stretch(Img(board, "Trim", st.namePlateTrim, Color.white, Image.Type.Sliced).rectTransform);
        TextMeshProUGUI label = Text(board, name, 30f, Hex(TitleGold), Hex("#160E08"), 3f, false, TextAlignmentOptions.Top);
        Stretch(Holder(label), 0f, 8f, 0f, 10f);
        if (centred) CentreOnPlate(label);
        return board;
    }

    // the wood between a name plate's trims runs from 14 to 50 of its 58 (rows 7 to 24 of the 29 pixel art), its middle 32
    // down. the right panel's titles are centred on it (Tommy, 2026-12-01; top aligned they sat 5 high): Capline puts the
    // middle of the capitals on the middle of the text's rect whatever the letters, and the gold face sits 3 above its
    // shadow, so the rect's middle goes 33.5 down (14 from the top, 5 from the bottom) and the letters with their shadow
    // share the wood's middle
    private static void CentreOnPlate(TextMeshProUGUI label)
    {
        RectTransform holder = Holder(label);
        label.alignment = TextAlignmentOptions.Capline;
        TextMeshProUGUI back = holder.GetComponent<TextMeshProUGUI>();
        if (back != null) back.alignment = TextAlignmentOptions.Capline;
        Stretch(holder, 0f, 5f, 0f, 14f);
    }

    // a title board across the page (Reactions, Source, Applied by, In this group), its name centred on the wood
    private static void PageTitle(RectTransform w, string name, Color panel) => Fixed(TitleBoard(w, name, panel, out _, true), -1f, 58f);

    // a left side title (Tommy): clicking it opens its group's page, kept as the tab's pick "@" and its name. the picked
    // one is brighter (x 1.18) with a soft gold glow, and the pointer brightens one a little (x 1.12)
    private RectTransform LeftTitle(Transform parent, string name)
    {
        string t = tab, id = "@" + name;
        bool selected = Sel(t) == id;
        Color wood = Hex(LeftWood);
        RectTransform board = TitleBoard(parent, name, wood, out Image plate);
        Color normal = Mul(wood, 0.4f * (selected ? 1.18f : 1f));
        plate.color = normal;
        plate.raycastTarget = true;
        if (selected)
        {
            picked = board;
            Glow(board, plate);
        }
        EncyclopediaPointer pointer = board.gameObject.AddComponent<EncyclopediaPointer>();
        pointer.onEnter = () => { if (!selected) plate.color = Mul(normal, 1.12f); };
        pointer.onExit = () => plate.color = normal;
        pointer.onClick = () => Go(t, id);
        return board;
    }

    // a soft gold glow round a plate: its shape in faint gold, 4 and 2 units out, behind it
    private void Glow(RectTransform board, Image plate)
    {
        if (silhouette == null || plate.sprite == null) return;
        foreach ((float d, float a) in new[] { (2f, 0.45f), (4f, 0.2f) })
        {
            Image glow = Img(board, "Glow", plate.sprite, new Color(1f, 0.843f, 0f, a), Image.Type.Sliced);
            glow.material = silhouette;
            Stretch(glow.rectTransform, -d, -d, -d, -d);
            glow.transform.SetAsFirstSibling();
        }
    }

    private void ListRow(EncyEntry e, bool big)
    {
        string t = tab;
        bool selected = Sel(t) == e.id;
        float h = big ? 80f : 50f;
        RectTransform holder = NewRect("Row " + e.id, gridContent);
        Fixed(holder, -1f, h);
        if (selected) picked = holder;
        if (selected)
        {
            // the gold edge 3 units out, its corners left open like the mockup's four shadows
            Image across = Img(holder, "Gold Edge", null, Gold);
            Stretch(across.rectTransform, -3f, 0f, -3f, 0f);
            Image down = Img(holder, "Gold Edge", null, Gold);
            Stretch(down.rectTransform, 0f, -3f, 0f, -3f);
        }
        int pad = big ? 12 : 14;
        RectTransform row = Row(holder, big ? 16f : 12f, TextAnchor.MiddleLeft, new RectOffset(pad, pad, 0, 0));
        Stretch(row);
        Color strip = Mul(TintOf(e, t), 0.75f);
        if (selected) strip = Mul(strip, 1.15f);
        Image back = row.gameObject.AddComponent<Image>();
        back.sprite = InsectShowcaseStyle.Instance.stripSunken;
        back.type = back.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        if (back.sprite != null) back.pixelsPerUnitMultiplier = 100f / back.sprite.pixelsPerUnit / Px;
        back.color = strip;

        if (t == "fertilizers") Bag(row, MulchIcon.FertilizerLabelColor, null, 2f);
        if (t == "mulches") Bag(row, Hex(TierHex[0]), ((EncyMulch)e).cat, 2f);
        if (t == "effects" && ((EncyEffect)e).type == "Primer") Icon(row, "Primer", ElementSprite(e.name.Split(' ')[0]), 32f, 32f);
        Text(row, e.name, big ? 30f : 20f, Hex(e.color), Hex("#160E08"), big ? 3f : 2f);
        // status effect rows show no tags (Tommy); NEW sits at a row's right end
        if (IsNew(e, t))
        {
            Spacer(row, 0f, 0f, true);
            NewBadge(row, false);
        }

        EncyclopediaPointer pointer = row.gameObject.AddComponent<EncyclopediaPointer>();
        pointer.onEnter = () => { if (!selected) back.color = Mul(strip, 1.12f); };
        pointer.onExit = () => back.color = strip;
        pointer.onClick = () => Go(t, e.id);
    }

    // the right panel

    private void SetPlate(string name, Color wood, Color col)
    {
        Clear(plateBox);
        SkillTreeStyle st = SkillTreeStyle.Instance;
        float w = Mathf.Max(152f, Mathf.Ceil((Width(name, 30f) + 104f) / 2f) * 2f);
        plateLeft = PlateMiddle - w / 2f;
        TopLeft(plateBox, plateLeft, 224f, w, 58f);
        Stretch(Img(plateBox, "Wood", st.namePlate, Mul(wood, st.namePlateShade), Image.Type.Sliced).rectTransform);
        if (st.namePlateTrim != null) Stretch(Img(plateBox, "Trim", st.namePlateTrim, Color.white, Image.Type.Sliced).rectTransform);
        TextMeshProUGUI label = Text(plateBox, name, 30f, col, Hex("#160E08"), 3f, false, TextAlignmentOptions.Top);
        CentreOnPlate(label);
    }

    // keep: a switch (Short, Standard, Detailed, Shift, a rarity) rebuilds the page where it was scrolled (Tommy); another
    // pick opens at the top
    private void RenderDetail(bool keep = false)
    {
        float y = rightAt ?? (keep && detailScroll.content != null ? detailScroll.content.anchoredPosition.y : 0f);
        detailContent = NewContent(detailScroll);
        VerticalLayoutGroup column = detailContent.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(6, 6, 6, 40);
        column.spacing = 22f;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        ContentSizeFitter fit = detailContent.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        string pick = Sel(tab);
        if (IsTitle(pick))
        {
            // a left title's page: its name in gold on the tall panel's wood
            string title = pick.Substring(1);
            Color wood = Hex(LeftWood);
            rightWood.color = wood;
            SetPlate(title, wood, Hex(TitleGold));
            GroupPage(title, detailContent, wood, Mul(wood, 0.3f));
            ShowPage(y);
            return;
        }
        List<EncyEntry> list = Entries(tab);
        EncyEntry e = list.Find(x => x.id == pick) ?? (list.Count > 0 ? list[0] : null);
        if (e == null)
        {
            // nothing found on this tab yet: no name plate, a line saying how things get here
            Clear(plateBox);
            plateLeft = PlateMiddle;
            Color wood = Hex(LeftWood);
            rightWood.color = wood;
            Desc(detailContent, EmptyText(tab), Mul(wood, 0.3f));
            ShowPage(y);
            return;
        }
        MarkOpened(tab, e);
        Color panel = TintOf(e, tab);
        rightWood.color = panel;
        Color sh = Mul(panel, 0.3f);
        bool locked = e is EncyPlant lp && lp.locked;
        string nameCol = tab == "plants" && !locked ? Txt(((EncyPlant)e).element)
            : tab == "elements" && ((EncyElement)e).kind == "element" ? Txt(e.name)
            : string.IsNullOrEmpty(e.color) ? "#FFF1D6" : e.color;
        SetPlate(locked ? "???" : e.name, panel, Hex(nameCol));

        RectTransform w = detailContent;
        switch (tab)
        {
            case "plants":
                if (locked) LockedPlantPage((EncyPlant)e, w, panel, sh);
                else PlantPage((EncyPlant)e, w, panel, sh);
                break;
            case "insects": InsectPage((EncyInsect)e, w, panel, sh); break;
            case "elements":
                if (((EncyElement)e).kind == "element") ElementPage((EncyElement)e, w, panel, sh);
                else ReactionPage((EncyElement)e, w, panel, sh);
                break;
            case "tags": TagPage((EncyTag)e, w, panel, sh); break;
            case "effects": EffectPage((EncyEffect)e, w, panel, sh); break;
            case "mulches": MulchPage((EncyMulch)e, w, panel, sh); break;
            case "fertilizers": FertilizerPage((EncyFertilizer)e, w, panel, sh); break;
            case "weather": WeatherPage((EncyWeather)e, w, panel, sh); break;
            case "stats": StatPage((EncyStatInfo)e, w, panel, sh); break;
        }
        ShowPage(y);
    }

    private void ShowPage(float y)
    {
        KeepScroll(detailScroll, y);
        scrollHint.SetActive(detailContent.rect.height > detailScroll.viewport.rect.height + 4f);
        DrawReturn();
    }

    // page parts

    // the page's top: the portrait (when it has one), and beside it the chips over the description box
    private void Top(RectTransform w, Color element, Action<RectTransform> portrait, Action<RectTransform> chips, string desc, Color panel, Color sh)
    {
        RectTransform row = Row(w, 24f, TextAnchor.UpperLeft);
        if (portrait != null) portrait(PortraitFrame(row, element));
        RectTransform right = Column(row, 14f);
        Fill(right);
        // no chip row when there are no chips (Tommy: tag and element pages start with the description)
        RectTransform chipRow = Row(right, 10f);
        chips?.Invoke(chipRow);
        if (chipRow.childCount == 0)
        {
            chipRow.gameObject.SetActive(false);
            Destroy(chipRow.gameObject);
        }
        else Wrap(chipRow, 940f - (portrait != null ? 184f : 0f), 10f);
        Desc(Box(right, panel, Pad), desc, sh, FS);
    }

    // chips that don't fit the row's width go on to a next row, gap under it, as the mockup's chip row wraps
    private static void Wrap(RectTransform row, float width, float gap)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(row);
        List<(RectTransform r, float w)> chips = new List<(RectTransform, float)>();
        float total = -gap;
        foreach (Transform c in row)
        {
            float w = LayoutUtility.GetPreferredWidth((RectTransform)c);
            chips.Add(((RectTransform)c, w));
            total += w + gap;
        }
        if (total <= width) return;
        RectTransform column = Column(row.parent, gap);
        column.SetSiblingIndex(row.GetSiblingIndex());
        RectTransform line = null;
        float used = 0f;
        foreach ((RectTransform r, float w) in chips)
        {
            if (line != null && used + gap + w <= width) used += gap + w;
            else
            {
                line = Row(column, gap);
                used = w;
            }
            r.SetParent(line, false);
        }
        row.gameObject.SetActive(false);
        Destroy(row.gameObject);
    }

    private TextMeshProUGUI Desc(Transform parent, string s, Color sh, float size = 20f)
    {
        s = Linkify(s);
        TextMeshProUGUI text = Para(parent, s, size, Cream, sh);
        if (!string.IsNullOrEmpty(s) && s.Contains("<link"))
        {
            text.raycastTarget = true;
            EncyclopediaLinkText links = text.gameObject.AddComponent<EncyclopediaLinkText>();
            links.eventCamera = eventCamera;
            links.onLink = OnLink;
            links.onClick = OnLinkClick;
        }
        return text;
    }

    private static TextMeshProUGUI Title(Transform parent, string s, Color sh) => Text(parent, s, 30f, Cream, sh, 3f);

    // on the Elements tab's pages a chip's text is 30 with a 3 unit shadow (Tommy)
    private TextMeshProUGUI ChipText(Transform row, Color panel, string s, Color col, Color sh) =>
        Text(Chip(row, panel, Big), s, Big ? 30f : 20f, col, sh, Big ? 3f : 2f);

    // a chip, row or link that opens another entry; a chip lights up under the pointer
    private static void Clickable(RectTransform r, Action onClick)
    {
        Image image = r.GetComponent<Image>();
        bool chip = image != null;
        if (image == null)
        {
            image = r.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
        }
        image.raycastTarget = true;
        EncyclopediaPointer pointer = r.gameObject.AddComponent<EncyclopediaPointer>();
        pointer.onClick = onClick;
        if (!chip) return;
        Color normal = image.color;
        pointer.onEnter = () => image.color = Mul(normal, 1.25f);
        pointer.onExit = () => image.color = normal;
    }

    private void StatGrid(RectTransform w, IEnumerable<(string icon, string label, string value, string col)> stats, Color panel)
    {
        RectTransform g = NewRect("Stats", w);
        GridLayoutGroup grid = g.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2((940f - 20f) / 3f, 44f);
        grid.spacing = new Vector2(10f, 10f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        foreach ((string icon, string label, string value, string col) in stats)
        {
            RectTransform c = Chip(g, panel);
            Icon(c, icon, StatSprite(icon), 32f, 32f);
            Text(c, label + ": <color=" + col + ">" + value + "</color>", 20f, Cream, Mul(panel, 0.3f));
            StatTip(c, label);
        }
    }

    // a base stat chip shows its stat's glossary tooltip when hovered, as a bold keyword does (Tommy), and opens its Stats
    // page when clicked (round 2, proposal), lighting up under the pointer like the other chips that open something; an
    // insect's Speed is Movement Speed
    private void StatTip(RectTransform chip, string label)
    {
        EncyGloss g = data.Gloss(label == "Speed" ? "Movement Speed" : label);
        string statId = StatOfChip.TryGetValue(label, out string id) && data.StatInfo(id) != null ? id : null;
        if (g == null && statId == null) return;
        Image strip = chip.GetComponent<Image>();
        if (strip != null) strip.raycastTarget = true;
        Color normal = strip != null ? strip.color : Color.white;
        EncyclopediaPointer pointer = chip.gameObject.AddComponent<EncyclopediaPointer>();
        pointer.onEnter = () =>
        {
            if (statId != null && strip != null) strip.color = Mul(normal, 1.25f);
            if (g != null) ShowKeyword(g.title, Hex(g.color), g.body, ScreenRect(chip));
        };
        pointer.onExit = () =>
        {
            if (strip != null) strip.color = normal;
            HideTip();
        };
        if (statId != null) pointer.onClick = () => { HideTip(); Jump("stats", statId); };
    }

    // a chip that shows a glossary word's tooltip while hovered, and opens nothing (Tommy, 2026-12-01: a plant's Physical or
    // Magic chip shows Physical Damage's or Magic Damage's tooltip)
    private void GlossTip(RectTransform chip, string key)
    {
        EncyGloss g = data.Gloss(key);
        if (g == null) return;
        Image strip = chip.GetComponent<Image>();
        if (strip == null)
        {
            strip = chip.gameObject.AddComponent<Image>();
            strip.color = new Color(0f, 0f, 0f, 0f);
        }
        strip.raycastTarget = true;
        EncyclopediaPointer pointer = chip.gameObject.AddComponent<EncyclopediaPointer>();
        pointer.onEnter = () => ShowKeyword(g.title, Hex(g.color), g.body, ScreenRect(chip));
        pointer.onExit = HideTip;
    }

    // a plant tag chip (Tommy, 2026-12-01: "add tooltips to Melee, Shooter, Lobber and Aura"): hovered, it lights up and
    // shows the tag's name in its colour over what it means, as a stat chip does, with the line saying it opens its page;
    // clicked, it opens the tag's page
    private void TagTip(RectTransform chip, EncyTag tag)
    {
        Image strip = chip.GetComponent<Image>();
        if (strip == null)
        {
            strip = chip.gameObject.AddComponent<Image>();
            strip.color = new Color(0f, 0f, 0f, 0f);
        }
        strip.raycastTarget = true;
        Color normal = strip.color;
        string tagId = tag.id;
        EncyclopediaPointer pointer = chip.gameObject.AddComponent<EncyclopediaPointer>();
        pointer.onEnter = () =>
        {
            strip.color = Mul(normal, 1.25f);
            ShowKeyword(tag.name, Hex(tag.color), tag.desc, ScreenRect(chip), OpenHint);
        };
        pointer.onExit = () =>
        {
            strip.color = normal;
            HideTip();
        };
        pointer.onClick = () => { HideTip(); Jump("tags", tagId); };
    }

    // a section box that opens something: the pointer brightens it a little (x 1.1)
    private static void ClickableBox(RectTransform content, Action onClick)
    {
        RectTransform box = (RectTransform)content.parent;
        Image back = box.GetComponent<Image>();
        Transform frameTransform = box.Find("SectionFrame");
        Image frame = frameTransform != null ? frameTransform.GetComponent<Image>() : null;
        Color normalBack = back.color, normalFrame = frame != null ? frame.color : Color.white;
        back.raycastTarget = true;
        EncyclopediaPointer pointer = box.gameObject.AddComponent<EncyclopediaPointer>();
        pointer.onEnter = () =>
        {
            back.color = Mul(normalBack, 1.1f);
            if (frame != null) frame.color = Mul(normalFrame, 1.1f);
        };
        pointer.onExit = () =>
        {
            back.color = normalBack;
            if (frame != null) frame.color = normalFrame;
        };
        pointer.onClick = onClick;
    }

    // an element's icon in a row, or for Windshear's other side a grey Any in the same room
    private static void ElementIcon(Transform row, string element, float size)
    {
        if (element != "Any")
        {
            Icon(row, element, ElementSprite(element), size, size);
            return;
        }
        RectTransform room = NewRect("Any", row);
        Fixed(room, size, size);
        bool large = size >= 60f;
        TextMeshProUGUI any = Text(room, "Any", large ? 30f : 15f, Hex("#C8C8C8"), Hex("#160E08"), large ? 3f : 1.5f, false, TextAlignmentOptions.Center);
        Stretch(Holder(any));
    }

    // plank switches: the Descriptions and the Rarity rows
    private void Switch(RectTransform row, string label, bool on, Action pick)
    {
        float width = PlankWidth(label);
        PlankButton plank = Plank(row, label, Hex(on ? "#62B83C" : "#F0B42A"), Hex(on ? "#1D3D12" : "#4A2814"), width, 1f, pick);
        Fixed(plank, width, 40f);
    }

    // what is not discovered yet is not listed (Tommy): no ??? line
    // a source's name as the game has it now, not the mockup's copy (Tommy, 2026-12-02: Lady Begonia, not Begonia); the
    // copy only when the entry is nowhere in the game's lists
    private string LiveName(EncySource s)
    {
        string name = null;
        switch (s.kind)
        {
            case "plants": name = data.Plant(s.id)?.name; break;
            case "insects":
                name = data.insects.Find(x => x.id == s.id)?.name;
                if (string.IsNullOrEmpty(name) && art != null) name = art.Insect(s.id)?.displayName;
                break;
            case "mulches": name = data.mulches.Find(x => x.id == s.id)?.name; break;
            case "fertilizers": name = data.fertilizers.Find(x => x.id == s.id)?.name; break;
        }
        return string.IsNullOrEmpty(name) ? s.name : name;
    }

    private void SourceList(RectTransform parent, List<EncySource> sources, Color panel, Color sh)
    {
        RectTransform list = Column(parent, 8f);
        foreach (EncySource s in sources)
        {
            RectTransform line = Row(list, 12f);
            RectTransform chip = Chip(line, panel);
            if (s.kind == "plants" || s.kind == "insects")
            {
                RectTransform face = NewRect("Face", chip);
                Fixed(face, 40f, 40f);
                Portrait(face, s.kind, s.id, 40f, false);
            }
            Text(chip, LiveName(s), 20f, Hex(SourceColor(s)), Hex("#160E08"));
            string kind = s.kind, id = s.id;
            Clickable(chip, () => Jump(kind, id));
            if (!string.IsNullOrEmpty(s.detail)) Desc(line, s.detail, sh);
        }
    }

    private void EffectLink(RectTransform row, EncyEffect effect, Color panel, Color sh)
    {
        RectTransform chip = Chip(row, panel, Big);
        Text(chip, "Status effect: <color=" + effect.color + ">" + effect.name + "</color>", Big ? 30f : 20f, Cream, sh, Big ? 3f : 2f);
        string id = effect.id;
        Clickable(chip, () => Jump("effects", id));
    }

    private void ElementIconIn(RectTransform window, string element, float size)
    {
        Image icon = Icon(window, element, ElementSprite(element), size, size);
        BottomCentre(icon.rectTransform, size, size);
    }

    // the pages

    private void PlantPage(EncyPlant e, RectTransform w, Color panel, Color sh)
    {
        // a plant the mockup has no texts for gets the game's, made the first time its page opens
        if (plantData.TryGetValue(e.id, out PlantData source)) EncyclopediaFill.PlantTexts(e, source, keywords);
        Top(w, Ecol(e.element), win => Portrait(win, "plants", e.id, 128f, false), row =>
        {
            RectTransform element = Chip(row, panel);
            Icon(element, "Element", ElementSprite(e.element), 30f, 30f);
            Text(element, e.element, 20f, Hex(Txt(e.element)), sh);
            // its damage type, which shows Physical Damage's or Magic Damage's tooltip when hovered (GlossTip); a harmless
            // plant's (Begonia's) shows Harmless in grey, with no tooltip (Tommy, 2026-12-01)
            RectTransform damageChip = Chip(row, panel);
            if (e.damage == "Harmless") Text(damageChip, "<color=" + PlantData.HarmlessColor + ">Harmless</color>", 20f, Cream, sh);
            else
            {
                bool physical = e.damage == "Physical";
                Text(damageChip, physical ? "<color=#A0522D>Physical</color>" : "<color=#FFB6C1>Magic</color>", 20f, Cream, sh);
                GlossTip(damageChip, physical ? "Physical Damage" : "Magic Damage");
            }
            // its plant tag (Shooter, Lobber, Melee, Aura): its meaning when hovered, its page when clicked (TagTip)
            EncyTag plantTag = plantData.TryGetValue(e.id, out PlantData tagged)
                ? data.tags.Find(x => x.id == EncyclopediaFill.PlantTagId(tagged.attackStyle)) : null;
            if (plantTag != null)
            {
                RectTransform tagChip = Chip(row, panel);
                Text(tagChip, plantTag.name, 20f, Hex(plantTag.color), sh);
                TagTip(tagChip, plantTag);
            }
            // the Unique tag on unique plants (Tommy, 2026-12-02), hovered and clicked like the tag above
            EncyTag uniqueTag = tagged != null && tagged.category == PlantData.PlantCategory.Unique
                ? data.tags.Find(x => x.id == EncyclopediaFill.UniqueTagId) : null;
            if (uniqueTag != null)
            {
                RectTransform uniqueChip = Chip(row, panel);
                Text(uniqueChip, uniqueTag.name, 20f, Hex(uniqueTag.color), sh);
                TagTip(uniqueChip, uniqueTag);
            }
            RectTransform sun = Chip(row, panel);
            Icon(sun, "Sun", Sun, 24f, 24f);
            Text(sun, e.sun, 20f, Hex("#FFD700"), Hex("#3A2A00"));
            if (!string.IsNullOrEmpty(e.unlock)) ChipText(row, panel, e.unlock, Hex("#C9D6C2"), sh);
        }, e.desc, panel, sh);
        StatGrid(w, e.stats.Select(s => (s.icon, s.label, s.value, "#00FF00")), panel);

        string mode = shift ? "detailed" : descMode;
        RectTransform switches = Row(w, 10f);
        Text(switches, "Descriptions:", 20f, Cream, sh);
        foreach ((string id, string label) in new[] { ("brief", "Short"), ("standard", "Standard"), ("detailed", "Detailed") })
            Switch(switches, label, mode == id, () => { descMode = id; RenderDetail(true); });
        Text(switches, "hold <color=#FFD700>Shift</color> for Detailed", 15f, Hex("#C9D6C2"), sh, 1.5f);

        AbilityBox(w, "attack", e.attackTitle, e, e.attack, mode, panel, sh, false);
        AbilityBox(w, "passive", e.passiveTitle, e, e.passive, mode, panel, sh, false);
        AbilityBox(w, "skill", "Skill", e, e.skill, mode, panel, sh, false);
    }

    private void AbilityBox(RectTransform w, string k, string lab, EncyPlant e, EncyAbility a, string mode, Color panel, Color sh, bool locked)
    {
        string body = "?", max = "?";
        if (!locked && a != null)
        {
            body = mode == "brief" ? a.brief : mode == "detailed" ? a.detail : a.text;
            max = mode == "brief" ? a.briefMax : mode == "detailed" ? (string.IsNullOrEmpty(a.detailMax) ? a.max : a.detailMax) : a.max;
        }
        RectTransform box = Box(w, panel, new RectOffset(22, 22, 16, 18));
        RectTransform head = Row(box, 14f);
        if (k == "skill") SkillFrame(head, e, panel, locked);
        // a skill with no name of its own is just Skill
        string heading = lab + (k != "skill" ? "" : locked ? ": ?"
            : string.IsNullOrEmpty(e.skillName) ? "" : ": <color=" + Txt(e.element) + ">" + e.skillName + "</color>");
        Title(head, heading, sh);
        Spacer(box, 0f, 10f);
        Desc(box, body, sh);
        if (string.IsNullOrEmpty(max)) return;
        Spacer(box, 0f, 12f);
        Image line = Img(box, "Line", null, Mix(panel, Color.white, 0.25f));
        Fixed(line, -1f, 2f);
        Spacer(box, 0f, 12f);
        RectTransform bonus = Row(box, 10f, TextAnchor.UpperLeft);
        Icon(bonus, "Pip", PlantInfoPanelStyle.Instance.pipFilled, 30f, 30f);
        Desc(bonus, "<link=\"mlb:" + k + ":" + lab + "\"><color=#FFD700>Max Level Bonus:</color></link> " + max, sh);
    }

    private void SkillFrame(RectTransform head, EncyPlant e, Color panel, bool locked)
    {
        PlantInfoPanelStyle ps = PlantInfoPanelStyle.Instance;
        RectTransform frame = NewRect("Skill Frame", head);
        Fixed(frame, 92f, 92f);
        Stretch(Img(frame, "Base", ps.skillFrameBase, Mul(panel, 0.8f)).rectTransform);
        Stretch(Img(frame, "Trim", ps.skillFrameTrim, Color.white).rectTransform);
        if (locked)
        {
            TextMeshProUGUI q = Text(frame, "?", 40f, Hex("#C8C8C8"), Hex("#3A3A3A"), 4f, false, TextAlignmentOptions.Center);
            Stretch(Holder(q));
            return;
        }
        plantData.TryGetValue(e.id, out PlantData plant);
        Sprite icon = plant != null ? plant.skillIcon : null;
        if (icon != null) TopLeft(Img(frame, "Icon", icon, Color.white).rectTransform, 13f, 13f, 66f, 66f);
        else if (ElementSprite(e.element) != null)
        {
            Image element = Img(frame, "Icon", ElementSprite(e.element), Color.white);
            element.preserveAspect = true;
            TopLeft(element.rectTransform, 14f, 14f, 64f, 64f);
        }
    }

    private void LockedPlantPage(EncyPlant e, RectTransform w, Color panel, Color sh)
    {
        Color grey = Hex("#C8C8C8");
        // what is not known yet says so, and when it unlocks (Tommy)
        Top(w, Hex("#6B6B6B"), win => Portrait(win, "plants", e.id, 128f, true), row =>
        {
            ChipText(row, panel, "Unknown Element", grey, sh);
            ChipText(row, panel, "Unknown Damage Type", grey, sh);
            RectTransform sun = Chip(row, panel);
            Icon(sun, "Sun", Sun, 24f, 24f);
            Text(sun, "???", 20f, grey, sh);
            if (!string.IsNullOrEmpty(e.unlock)) ChipText(row, panel, e.unlock, Hex("#C9D6C2"), sh);
        }, "?", panel, sh);
        (string, string)[] stats = { ("heart", "Health"), ("st_ad", "Attack Damage"), ("st_as", "Attack Speed"), ("st_rng", "Attack Range"), ("st_arm", "Armor"), ("st_mr", "Magic Armor") };
        StatGrid(w, stats.Select(s => (s.Item1, s.Item2, "?", "#C8C8C8")), panel);
        AbilityBox(w, "attack", "Attack", e, null, null, panel, sh, true);
        AbilityBox(w, "passive", "Special", e, null, null, panel, sh, true);
        AbilityBox(w, "skill", "Skill", e, null, null, panel, sh, true);
    }

    private void InsectPage(EncyInsect e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Hex("#B0A090"), win => Portrait(win, "insects", e.id, 128f, false), row =>
        {
            if (e.flying) ChipText(row, panel, "Flying", Hex("#B2EBF2"), sh);
            ChipText(row, panel, e.aggro, Hex(e.aggro == "Passive" ? "#C9D6C2" : "#FF9C6B"), sh);
            if (!string.IsNullOrEmpty(e.seen)) ChipText(row, panel, "First seen: " + e.seen, Hex("#C9D6C2"), sh);
        }, e.desc, panel, sh);
        string S(int i) => i < e.stats.Count ? e.stats[i] : "?";
        (string, string, string)[] stats =
        {
            ("heart", "Health", S(0)), ("st_arm", "Armor", S(2)), ("st_ad", "Attack Damage", S(4)),
            ("st_ms", "Speed", S(1)), ("st_mr", "Magic Armor", S(3)), ("st_as", "Attack Speed", S(5)),
        };
        StatGrid(w, stats.Select(s => (s.Item1, s.Item2, s.Item3, "#00FF00")), panel);
        RectTransform ability = Box(w, panel, Pad);
        // called Special as the plants' second path is (Tommy, 2026-12-31: "insects should also be special")
        Title(ability, "Special", sh);
        Desc(ability, e.ability, sh);
        if (e.res.Count == 0) return;
        RectTransform resist = Box(w, panel, Pad);
        Title(resist, "Resistances", sh);
        RectTransform list = Column(resist, 6f);
        foreach (EncyResist r in e.res)
        {
            RectTransform line = Row(list, 10f);
            Icon(line, r.element, ElementSprite(r.element), 30f, 30f);
            Text(line, "<color=" + Txt(r.element) + ">" + r.element + " Resistance</color>: <color=" + (r.value > 0f ? "#00FF00" : "#FF4040") + ">"
                + r.text + "%</color>" + (r.value < 0f ? " (weak)" : ""), 20f, Cream, sh);
        }
    }

    // no Element chip (Tommy): the portrait and the description, then a Reactions board and a section per discovered
    // reaction (icons 48, its name 40 in gold, its short text 30) that opens it. Windshear, Wind and any other element,
    // is on every element's page
    private void ElementPage(EncyElement e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Ecol(e.name), win => ElementIconIn(win, e.name, 128f), null, e.desc, panel, sh);
        List<EncyElement> reactions = data.reactions.Where(r => r.a == e.name || r.b == e.name || (r.b == "Any" && r.a != e.name)).ToList();
        if (reactions.Count == 0) return;
        PageTitle(w, "Reactions", panel);
        foreach (EncyElement r in reactions)
        {
            RectTransform box = Box(w, panel, Pad);
            RectTransform head = Row(box, 12f);
            RectTransform icons = Row(head, 4f);
            ElementIcon(icons, r.a, 48f);
            ElementIcon(icons, r.b, 48f);
            Text(head, r.name, 40f, Gold, sh, 3f);
            Desc(box, r.brief, sh, 30f);
            string id = r.id;
            ClickableBox(box, () => Jump("elements", id));
        }
    }

    // no How it works box (Tommy): the portrait, the Reaction and A + B chips, the game's own effect text with its
    // scaling, then the element links and its status effect
    private void ReactionPage(EncyElement e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Mix(Ecol(e.a), Ecol(e.b), 0.5f), win =>
        {
            RectTransform icons = Row(win, 0f, TextAnchor.LowerCenter);
            ElementIcon(icons, e.a, 64f);
            ElementIcon(icons, e.b, 64f);
            BottomCentre(icons, 128f, 64f, 30f);
        }, row =>
        {
            ChipText(row, panel, "Reaction", Hex("#C9D6C2"), sh);
            ChipText(row, panel, "<color=" + Txt(e.a) + ">" + e.a + "</color> + <color=" + Txt(e.b) + ">" + e.b + "</color>", Cream, sh);
        }, e.desc, panel, sh);
        RectTransform links = Row(w, 10f);
        foreach (string x in new[] { e.a, e.b })
        {
            if (x == "Any") continue;
            RectTransform chip = Chip(links, panel, Big);
            Icon(chip, x, ElementSprite(x), 48f, 48f);
            Text(chip, x, 30f, Hex(Txt(x)), sh, 3f);
            string to = x;
            Clickable(chip, () => Jump("elements", to));
        }
        EncyEffect effect = data.EffectNamed(e.name);
        if (effect != null) EffectLink(links, effect, panel, sh);
    }

    // no group chip (Tommy): the description, then a Source board ("Effects with this tag" for status effect tags) over
    // the sources
    private void TagPage(EncyTag e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Cream, null, null, e.desc, panel, sh);
        PageTitle(w, e.group == "Status" ? "Effects with this tag" : e.group == "Plant" ? "Plants with this tag" : "Source", panel);
        SourceList(Box(w, panel, Pad), e.sources, panel, sh);
    }

    private void EffectPage(EncyEffect e, RectTransform w, Color panel, Color sh)
    {
        bool primer = e.type == "Primer";
        string element = e.name.Split(' ')[0];
        Action<RectTransform> portrait = null;
        if (primer) portrait = win => ElementIconIn(win, element, 128f);
        Top(w, Ecol(element), portrait, row =>
        {
            foreach (string t in e.tags)
            {
                EncyTag tag = data.TagNamed(t);
                RectTransform chip = Chip(row, panel);
                Text(chip, t, 20f, tag != null ? Hex(tag.color) : Cream, sh);
                if (tag == null) continue;
                string id = tag.id;
                Clickable(chip, () => Jump("tags", id));
            }
        }, e.desc, panel, sh);
        PageTitle(w, "Applied by", panel);
        SourceList(Box(w, panel, Pad), e.sources, panel, sh);
    }

    // a left title's page (Tommy): its text, its extra sections, then the group's entries under an In this group board,
    // each a chip in its own colour that opens it. the Elements tab's two titles have no list; Elemental Primers has an
    // Internal Cooldown section
    private void GroupPage(string name, RectTransform w, Color panel, Color sh)
    {
        string text;
        bool list = true;
        (string title, string body)[] extras = null;
        switch (name)
        {
            case "Elemental Primers":
                text = data.primersTxt;
                list = false;
                extras = new[] { ("Internal Cooldown", data.icdTxt) };
                break;
            case "Elemental Reactions":
                text = data.rxInfo;
                list = false;
                break;
            default:
                EncyStatGroup statGroup = tab == "stats" ? data.statGroups.Find(g => g.name == name) : null;
                if (statGroup != null) text = statGroup.text;
                else GroupTexts.TryGetValue(name, out text);
                break;
        }
        Top(w, Cream, null, null, text, panel, sh);
        if (extras != null)
            foreach ((string title, string body) in extras)
            {
                PageTitle(w, title, panel);
                Desc(Box(w, panel, Pad), body, sh, FS);
            }
        if (!list) return;
        List<EncyEntry> items = Groups(tab).Where(g => g.header == name).SelectMany(g => g.items).ToList();
        if (items.Count == 0) return;
        PageTitle(w, "In this group", panel);
        SourceList(Box(w, panel, Pad), items.Select(x => new EncySource { kind = tab, id = x.id, name = x.name }).ToList(), panel, sh);
    }

    // a stat (round 2, Tommy): who has it, the damage tag a damage bonus works with (a chip that opens it), its short line,
    // then a How it works board over its full text
    private void StatPage(EncyStatInfo e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Cream, null, row =>
        {
            foreach (string who in e.who) ChipText(row, panel, who, Hex("#C9D6C2"), sh);
            EncyTag tag = string.IsNullOrEmpty(e.tag) ? null : data.tags.Find(x => x.id == e.tag);
            if (tag == null) return;
            RectTransform chip = Chip(row, panel, Big);
            string tagColor = string.IsNullOrEmpty(tag.color) ? "#FFF1D6" : tag.color;
            Text(chip, "Damage tag: <color=" + tagColor + ">" + tag.name + "</color>", 20f, Cream, sh);
            string tagId = tag.id;
            Clickable(chip, () => Jump("tags", tagId));
        }, e.desc, panel, sh);
        PageTitle(w, "How it works", panel);
        Desc(Box(w, panel, Pad), e.how, sh);
    }

    private void MulchPage(EncyMulch e, RectTransform w, Color panel, Color sh)
    {
        int tier = Mathf.Clamp(rarity, 0, TierNames.Length - 1);
        Top(w, Hex("#C8A878"), win => BottomCentre(Bag(win, Hex(TierHex[tier]), e.cat, 4f), 128f, 128f), row =>
        {
            ChipText(row, panel, "Mulch", Hex("#C9D6C2"), sh);
            ChipText(row, panel, string.IsNullOrEmpty(e.cat) ? "No symbol yet" : e.cat, Cream, sh);
        }, tier < e.descs.Count ? e.descs[tier] : "", panel, sh);
        RectTransform switches = Row(w, 10f);
        Text(switches, "Rarity:", 20f, Cream, sh);
        for (int i = 0; i < TierNames.Length; i++)
        {
            int pick = i;
            Switch(switches, TierNames[i], tier == i, () => { rarity = pick; RenderDetail(true); });
        }
        RectTransform box = Box(w, panel, Pad);
        Title(box, "Conditions to appear", sh);
        Desc(box, e.drops, sh);
    }

    private void FertilizerPage(EncyFertilizer e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Hex("#C8A878"), win => BottomCentre(Bag(win, MulchIcon.FertilizerLabelColor, null, 4f), 128f, 128f),
            row => ChipText(row, panel, "Fertilizer", Hex("#C9D6C2"), sh), e.desc, panel, sh);
    }

    // a weather's element, for its icon and its panel: the element its icon word names (Sunny fire, Rain water, Snow ice,
    // Sandstorm wind, Underwater water; Tommy 2026-12-02, every weather the game has)
    private static string WeatherElement(EncyWeather w) =>
        w == null || string.IsNullOrEmpty(w.icon) ? "Water" : char.ToUpperInvariant(w.icon[0]) + w.icon.Substring(1);

    private void WeatherPage(EncyWeather e, RectTransform w, Color panel, Color sh)
    {
        string element = WeatherElement(e);
        Top(w, Ecol(element), win => ElementIconIn(win, element, 128f), row => ChipText(row, panel, "Weather", Hex("#C9D6C2"), sh), e.desc, panel, sh);
        RectTransform box = Box(w, panel, Pad);
        Title(box, "Seen on", sh);
        RectTransform list = Column(box, 6f);
        foreach (string x in e.where) Text(list, "- " + x, 20f, Cream, sh);
        EncyEffect effect = data.Effect(e.effect);
        if (effect != null) EffectLink(Row(w, 10f), effect, panel, sh);
    }

    // links and the way back

    // words whose page has another name (Claude's, proposal): the stat a word is part of, the plant a stance, skill or
    // resource belongs to, the weather a day is, and the Elements tab's group pages, which explain primers, the internal
    // cooldown and reactions
    private static readonly Dictionary<string, string> LinkAliases = new Dictionary<string, string>
    {
        { "Health", "Max Health" }, { "Total Attack Damage", "Attack Damage" }, { "Base Armor", "Armor" },
        { "critically strike", "Crit Chance" }, { "Critical Strike", "Crit Chance" }, { "Slowing", "Slow" },
        { "Elemental Primer", "@Elemental Primers" }, { "Elemental Primers", "@Elemental Primers" }, { "Internal Cooldown", "@Elemental Primers" },
        { "Elemental Reaction", "@Elemental Reactions" }, { "Elemental Reactions", "@Elemental Reactions" },
        { "Attack Stance", "Acorn Knight" }, { "Guard Stance", "Acorn Knight" }, { "Buckler", "Acorn Knight" }, { "Buckler Bash", "Acorn Knight" },
        { "Golden Sap", "Rhodiola Rosea" }, { "Sunray", "Sunflower" }, { "Floral Glow", "Calendula" }, { "Calendula's Ember", "Calendula" },
        { "Sunny Day", "Sunny" }, { "Rainy Day", "Rain" }, { "Snowy Day", "Snow" },
        { "Protect", "Protecting" },
    };
    // a name on more than one tab opens the first of these that has it: a status effect before its reaction, a stat
    // before its damage tag
    private static readonly string[] LinkOrder = { "effects", "elements", "stats", "tags", "weather", "plants", "insects", "mulches", "fertilizers" };
    // the wording is Claude's (proposal)
    private const string OpenHint = "Click to open its page";
    private static readonly Regex BoldRun = new Regex("<b>(.*?)</b>", RegexOptions.Singleline | RegexOptions.Compiled);

    // every page a word can open, by its name: what this save has found (a locked plant has no page to show yet), and
    // the Elements tab's group pages
    private Dictionary<string, (string tab, string id)> Pages
    {
        get
        {
            if (pages != null) return pages;
            pages = new Dictionary<string, (string tab, string id)>();
            foreach (string t in LinkOrder)
                foreach (EncyEntry e in Entries(t))
                {
                    if (e is EncyPlant p && p.locked) continue;
                    string name = Tags.Replace(e.name ?? "", "");
                    if (name.Length > 0 && !pages.ContainsKey(name)) pages[name] = (t, e.id);
                }
            pages["@Elemental Primers"] = ("elements", "@Elemental Primers");
            if (data.reactions.Count > 0) pages["@Elemental Reactions"] = ("elements", "@Elemental Reactions");
            return pages;
        }
    }

    // the page a word opens: by its alias, its own name or its glossary title; null for a word with no page (a number, a
    // damage type, Sun)
    private (string tab, string id)? PageOf(string word)
    {
        if (string.IsNullOrEmpty(word)) return null;
        EncyGloss g = data.Gloss(word);
        foreach (string w in g != null && g.title != word ? new[] { word, g.title } : new[] { word })
        {
            if (LinkAliases.TryGetValue(w, out string named) && Pages.TryGetValue(named, out var aliased)) return aliased;
            if (Pages.TryGetValue(w, out var found)) return found;
        }
        return null;
    }

    private bool IsHere((string tab, string id) page) => page.tab == tab && page.id == Sel(tab);

    // a bold word that names a page becomes a link to it (Tommy, 2026-11-30: "all bolded text or keywords link to their
    // page"); glossary words are links already, and numbers, damage types, words with no page and the page's own name
    // (drawn while its page is) stay as they are
    private string Linkify(string s)
    {
        if (string.IsNullOrEmpty(s) || s.IndexOf("<b>", StringComparison.Ordinal) < 0) return s;
        return BoldRun.Replace(s, m =>
        {
            string inner = m.Groups[1].Value;
            if (inner.Contains("<link") || InsideLink(s, m.Index)) return m.Value;
            string word = Tags.Replace(inner, "").Trim();
            (string tab, string id)? page = PageOf(word);
            return page != null && !IsHere(page.Value) ? "<b><link=\"kw:" + word + "\">" + inner + "</link></b>" : m.Value;
        });
    }

    private static bool InsideLink(string s, int at) =>
        s.LastIndexOf("<link", at, StringComparison.Ordinal) > s.LastIndexOf("</link>", at, StringComparison.Ordinal);

    // a word with no glossary entry shows its page's name in its colour over the first lines of its text
    private (string title, Color col, string body) PageTip((string tab, string id) page)
    {
        if (IsTitle(page.id)) return (page.id.Substring(1), Hex(TitleGold), "");
        EncyEntry e = Entries(page.tab).Find(x => x.id == page.id);
        if (e == null) return ("", Cream, "");
        string name = Tags.Replace(e.name ?? "", "");
        string col = e is EncyPlant plant ? Txt(plant.element)
            : e is EncyElement element && element.kind == "element" ? Txt(name)
            : string.IsNullOrEmpty(e.color) ? "#FFF1D6" : e.color;
        return (name, Hex(col), Glossary.FirstLines(e));
    }

    // a word that names a page opens it; true when it did
    private bool OnLinkClick(EncyclopediaLinkText source, int index)
    {
        TMP_Text text = source.Text;
        if (index < 0 || index >= text.textInfo.linkCount) return false;
        string id = text.textInfo.linkInfo[index].GetLinkID();
        if (!id.StartsWith("kw:")) return false;
        (string tab, string id)? page = PageOf(id.Substring(3));
        if (page == null || IsHere(page.Value)) return false;
        HideTip();
        Jump(page.Value.tab, page.Value.id);
        return true;
    }

    // a page opened from another page (a word, a chip, a box): where the screen was goes on the trail first
    private void Jump(string t, string id)
    {
        if (Array.IndexOf(TabIds, t) < 0 || id == null) return;
        if (!IsTitle(id) && !Entries(t).Any(e => e.id == id)) return;
        if (t == tab && id == Sel(t)) return;
        trail.Add(new Place
        {
            tab = tab,
            pick = Sel(tab),
            rarity = rarity,
            left = gridScroll.content != null ? gridScroll.content.anchoredPosition.y : 0f,
            right = detailScroll.content != null ? detailScroll.content.anchoredPosition.y : 0f,
        });
        if (trail.Count > TrailMax) trail.RemoveAt(0);
        ShowOnLeft(t, id);
        Go(t, id);
    }

    // the Back to button and its key: the last place on the trail, its tab, pick, rarity and both scrolls as they were
    private void Return()
    {
        if (trail.Count == 0) return;
        Place p = trail[trail.Count - 1];
        trail.RemoveAt(trail.Count - 1);
        tab = p.tab;
        if (p.pick != null) sel[p.tab] = p.pick;
        ShowOnLeft(p.tab, p.pick);
        rarity = p.rarity;
        HideTip();
        leftAt = p.left;
        rightAt = p.right;
        try
        {
            DrawFind();
            RenderLeft();
            RenderDetail();
            DrawTabs();
        }
        finally
        {
            leftAt = rightAt = null;
        }
    }

    private string PlaceName(Place p)
    {
        if (IsTitle(p.pick)) return p.pick.Substring(1);
        EncyEntry e = p.pick != null ? Entries(p.tab).Find(x => x.id == p.pick) : null;
        if (e == null) return TabLabels[Array.IndexOf(TabIds, p.tab)];
        return e is EncyPlant plant && plant.locked ? "???" : Tags.Replace(e.name ?? "", "");
    }

    // the Back to button: a tab plank left of the name plate, at its height, while the trail has a place, saying "Back
    // to" and that page's name, or just Back when the name would reach the plate (Claude's look, proposal)
    private void DrawReturn()
    {
        if (returnBox != null)
        {
            returnBox.gameObject.SetActive(false);
            Destroy(returnBox.gameObject);
            returnBox = null;
        }
        if (trail.Count == 0) return;
        const float x = 860f;
        string label = "Back to " + PlaceName(trail[trail.Count - 1]);
        if (x + PlankWidth(label) > plateLeft - 16f) label = "Back";
        float w = PlankWidth(label);
        returnBox = Plank(screen, label, Hex("#F0B42A"), Hex("#4A2814"), w, 1f, Return).Rect;
        TopLeft(returnBox, x, 233f, w, 40f);
    }

    // tooltips

    private void ClearTip()
    {
        Clear(tip);
        tip.gameObject.SetActive(true);
        tip.SetAsLastSibling();
    }

    private void HideTip()
    {
        if (tip != null) tip.gameObject.SetActive(false);
        tipOwner = null;
    }

    // a card's name, over its top left corner
    private void ShowTip(string s, RectTransform anchor)
    {
        ClearTip();
        Text(tip, s, 20f, Cream, Hex("#1A1210"));
        Vector3[] corners = new Vector3[4];
        anchor.GetWorldCorners(corners);
        Vector2 topLeft = ToScreen(corners[1]);
        LayoutRebuilder.ForceRebuildLayoutImmediate(tip);
        tip.anchoredPosition = new Vector2(topLeft.x + 10f, -(topLeft.y - 58f));
    }

    // a glossary word's tooltip: its name in its colour over its meaning, 440 units wide at most, under the word
    // (over it when there's no room below); a word that opens a page adds a line saying so in grey green
    private void ShowKeyword(string title, Color col, string body, Rect anchor, string hint = null)
    {
        ClearTip();
        Color sh = Hex("#160E08");
        Text(tip, title, 20f, col, sh);
        float width = Mathf.Ceil(Mathf.Min(440f, Mathf.Max(Width(title, 20f), Mathf.Max(Width(body, 20f), Width(hint, 20f)))));
        if (!string.IsNullOrEmpty(body)) Fixed(Holder(Text(tip, body, 20f, Cream, sh, 2f, true)), width, -1f);
        if (!string.IsNullOrEmpty(hint)) Fixed(Holder(Text(tip, hint, 20f, Hex("#C9D6C2"), sh, 2f, true)), width, -1f);
        LayoutRebuilder.ForceRebuildLayoutImmediate(tip);
        Vector2 size = tip.rect.size;
        float x = anchor.xMin, y = anchor.yMax + 10f;
        if (x + size.x > 1900f) x = 1900f - size.x;
        if (y + size.y > 1070f) y = anchor.yMin - size.y - 10f;
        tip.anchoredPosition = new Vector2(x, -y);
    }

    private void OnLink(EncyclopediaLinkText source, int index)
    {
        if (index < 0)
        {
            if (tipOwner == source) HideTip();
            return;
        }
        TMP_Text text = source.Text;
        if (index >= text.textInfo.linkCount) return;
        TMP_LinkInfo info = text.textInfo.linkInfo[index];
        string id = info.GetLinkID();
        if (id.StartsWith("kw:"))
        {
            // its glossary meaning, or for a word with none the start of its page; a word that opens a page says so
            string word = id.Substring(3);
            EncyGloss g = data.Gloss(word);
            (string tab, string id)? page = PageOf(word);
            string hint = page != null && !IsHere(page.Value) ? OpenHint : null;
            if (g != null) ShowKeyword(g.title, Hex(g.color), g.body, LinkRect(text, info), hint);
            else if (page != null)
            {
                (string title, Color col, string body) = PageTip(page.Value);
                ShowKeyword(title, col, body, LinkRect(text, info), hint);
            }
            else return;
        }
        else if (id.StartsWith("mlb:"))
        {
            // which path it is, for its colour, and what it is called
            string[] mlb = id.Split(':');
            string path = mlb[2];
            string col = mlb[1] == "attack" ? "#5ED45E" : mlb[1] == "passive" ? "#FFD84A" : "#33E6FF";
            ShowKeyword("Max Level Bonus", Gold, "Bonus effect unlocked when the <b><color=" + col + ">" + path + "</color></b> tree is maxed out.", LinkRect(text, info));
        }
        else return;
        tipOwner = source;
    }

    // where a link's letters are drawn, in screen units from the screen's top left
    private Rect LinkRect(TMP_Text text, TMP_LinkInfo info)
    {
        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        TMP_TextInfo ti = text.textInfo;
        for (int i = 0; i < info.linkTextLength; i++)
        {
            int ci = info.linkTextfirstCharacterIndex + i;
            if (ci < 0 || ci >= ti.characterCount) break;
            TMP_CharacterInfo c = ti.characterInfo[ci];
            Vector2 a = ToScreen(text.transform.TransformPoint(new Vector3(c.bottomLeft.x, c.descender, 0f)));
            Vector2 b = ToScreen(text.transform.TransformPoint(new Vector3(c.topRight.x, c.ascender, 0f)));
            xMin = Mathf.Min(xMin, a.x, b.x);
            xMax = Mathf.Max(xMax, a.x, b.x);
            yMin = Mathf.Min(yMin, a.y, b.y);
            yMax = Mathf.Max(yMax, a.y, b.y);
        }
        if (xMin > xMax) return new Rect(ToScreen(text.transform.position), Vector2.zero);
        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    // a rect's corners in screen units
    private Rect ScreenRect(RectTransform r)
    {
        Vector3[] corners = new Vector3[4];
        r.GetWorldCorners(corners);
        Vector2 a = ToScreen(corners[0]), b = ToScreen(corners[2]);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    // a world point in screen units: x from the screen's left, y down from its top
    private Vector2 ToScreen(Vector3 world)
    {
        Vector3 local = screen.InverseTransformPoint(world);
        return new Vector2(local.x + 960f, 540f - local.y);
    }
}
