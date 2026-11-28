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
// title and Back planks, eight tabs, the tall panel on the left with the cards (plants, insects, elements; five a row,
// a plant row shown once one of its plants is unlocked) or the rows (tags, status effects, mulches, fertilizers,
// weather), and the wood panel on the right with its name plate and the page of what is picked. bold glossary words
// show their meaning when hovered; Shift shows a plant's detailed texts; Esc and Back go a tab back, from Plants to
// the main menu. NEW leaves an entry once it is opened, for as long as the game runs
public class EncyclopediaScreen : MonoBehaviour
{
    private static readonly string[] TabIds = { "plants", "insects", "elements", "tags", "effects", "mulches", "fertilizers", "weather" };
    private static readonly string[] TabLabels = { "Plants", "Insects", "Elements", "Tags", "Status Effects", "Mulches", "Fertilizers", "Weather" };

    // the mockup's colours: a panel's wood per element, the element's own colour, its text colour, a mulch kind's wood
    private static readonly Dictionary<string, string> PanelHex = new Dictionary<string, string>
    {
        { "Fire", "#B86E00" }, { "Water", "#2A6DB0" }, { "Ice", "#1F9FBF" }, { "Wind", "#4F9484" },
        { "Grass", "#3A8A2E" }, { "Poison", "#7A3592" }, { "Insect", "#7A3B2A" }, { "Neutral", "#6B6B6B" },
    };
    private static readonly Dictionary<string, string> ElementHex = new Dictionary<string, string>
    {
        { "Fire", "#FFA500" }, { "Water", "#4FC3F7" }, { "Ice", "#00FFFF" }, { "Wind", "#B2EBF2" }, { "Grass", "#008000" }, { "Poison", "#800080" },
    };
    private static readonly Dictionary<string, string> TextHex = new Dictionary<string, string>
    {
        { "Fire", "#FF8000" }, { "Water", "#4FC3F7" }, { "Ice", "#00FFFF" }, { "Wind", "#B2EBF2" }, { "Grass", "#00FF00" }, { "Poison", "#A020F0" },
    };
    private static readonly Dictionary<string, string> CategoryHex = new Dictionary<string, string>
    {
        { "Heal", "#3A8A2E" }, { "Defense", "#5B6B7A" }, { "Attack", "#B86E00" }, { "Affliction", "#7A3592" }, { "Sun", "#A8861C" }, { "Time", "#2A6DB0" },
    };
    private static readonly string[] TierNames = { "Common", "Rare", "Epic" };
    private static readonly string[] TierHex = { "#4DFF33", "#3380FF", "#FF4DCC" };
    private static readonly string[] MulchKinds = { "Heal", "Defense", "Attack", "Affliction", "Sun", "Time", null };
    private const string LeftWood = "#965C3C";
    private const string LockedWood = "#7D4429";
    // made when used, not in the class's static fields: unity calls (a RectOffset's setters) aren't allowed while it
    // rebuilds this component after a script reload in play mode
    private static Color Gold => Hex("#FFD700");
    private static RectOffset BoxPad => new RectOffset(20, 20, 16, 16);
    private static readonly Regex Tags = new Regex("<[^>]+>", RegexOptions.Compiled);

    // what was opened stays opened (its NEW gone) while the game runs
    private static readonly HashSet<string> Opened = new HashSet<string>();

    private EncyclopediaData data;
    private EncyclopediaArt art;
    private Action exit;
    private readonly Dictionary<string, PlantData> plantData = new Dictionary<string, PlantData>();
    private readonly Dictionary<string, List<EncyEntry>> entries = new Dictionary<string, List<EncyEntry>>();
    private readonly Dictionary<string, string> sel = new Dictionary<string, string>();
    private string tab = "plants";
    private int rarity;
    private string descMode = "standard";
    private bool shift;

    private Canvas canvas;
    private Camera eventCamera;
    private RectTransform root, screen, tabsBox, plateBox, gridContent, detailContent, tip;
    private ScrollRect gridScroll, detailScroll;
    private Image rightWood;
    private GameObject scrollHint;
    private Material silhouette;
    private EncyclopediaLinkText tipOwner;

    // the screen on a canvas, or null when there is no data to show
    public static EncyclopediaScreen Create(Canvas canvas, Action exit)
    {
        if (canvas == null) return null;
        EncyclopediaData data = EncyclopediaData.Load();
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
        HideTip();
        int i = Array.IndexOf(TabIds, tab);
        if (i > 0) Go(TabIds[i - 1]);
        else exit?.Invoke();
    }

    private void Build()
    {
        eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        art = Resources.Load<EncyclopediaArt>(EncyclopediaArt.ResourcePath);
        PlantRegistry registry = Resources.Load<PlantRegistry>("PlantRegistry");
        if (registry != null && registry.plants != null)
            foreach (PlantData p in registry.plants)
                if (p != null) plantData[p.name.EndsWith("Data") ? p.name.Substring(0, p.name.Length - 4) : p.name] = p;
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

        PlankButton title = Plank(screen, "Encyclopedia", Hex("#F0B42A"), Hex("#4A2814"), 0f, 2f, null, true);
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
        gridScroll = Scroll("Grid", 85f, 274f, 690f, 734f);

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
        Keyboard kb = Keyboard.current;
        bool held = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        if (held == shift) return;
        shift = held;
        if (tab == "plants")
        {
            HideTip();
            RenderDetail();
        }
    }

    // state

    private static string Key(string t, string id) => t + ":" + id;
    private string Sel(string t) => sel.TryGetValue(t, out string id) ? id : null;
    private static bool IsList(string t) => t == "tags" || t == "effects" || t == "mulches" || t == "fertilizers" || t == "weather";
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
            _ => Enumerable.Empty<EncyEntry>(),
        };
        List<EncyEntry> made = list.ToList();
        entries[t] = made;
        return made;
    }

    private void Go(string t, string id = null)
    {
        if (Array.IndexOf(TabIds, t) < 0) return;
        if (id != null && !Entries(t).Any(e => e.id == id)) return;
        if (t != tab || id != Sel(t)) rarity = 0;
        tab = t;
        if (id != null) sel[t] = id;
        string picked = Sel(t);
        if (picked != null) Opened.Add(Key(t, picked));
        HideTip();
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
                return e.id == "Sunny" ? PanelOf("Fire") : PanelOf("Water");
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
                }
                return Hex("#6B6B6B");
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
        const float gap = 10f;
        float[] widths = TabLabels.Select(PlankWidth).ToArray();
        float x = Mathf.Round((1920f - (widths.Sum() + gap * (TabIds.Length - 1))) / 2f);
        for (int i = 0; i < TabIds.Length; i++)
        {
            string id = TabIds[i];
            bool on = tab == id;
            PlankButton plank = Plank(tabsBox, TabLabels[i], Hex(on ? "#62B83C" : "#F0B42A"), Hex(on ? "#1D3D12" : "#4A2814"), widths[i], 1f, () => Go(id));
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
        gridContent = NewContent(gridScroll);
        if (IsList(tab))
        {
            RenderList();
            return;
        }
        List<EncyEntry> list = Entries(tab);
        if (tab == "plants")
        {
            List<EncyEntry> shown = new List<EncyEntry>();
            for (int i = 0; i < list.Count; i += 5)
            {
                List<EncyEntry> row = list.Skip(i).Take(5).ToList();
                if (row.Any(e => !((EncyPlant)e).locked)) shown.AddRange(row);
            }
            list = shown;
        }
        for (int i = 0; i < list.Count; i++) Card(list[i], i);
        int rows = (list.Count + 4) / 5;
        gridContent.sizeDelta = new Vector2(0f, rows * 176f + 8f);
    }

    private void Card(EncyEntry e, int i)
    {
        PlantInfoPanelStyle ps = PlantInfoPanelStyle.Instance;
        string t = tab;
        bool selected = Sel(t) == e.id;
        bool locked = e is EncyPlant lp && lp.locked;
        RectTransform card = NewRect("Card " + e.id, gridContent);
        TopLeft(card, (i % 5) * 138f, (i / 5) * 176f + 8f - (selected ? 6f : 0f), 138f, 176f);
        Color wood = TintOf(e, t);
        if (selected)
        {
            wood = Mul(wood, 1.15f);
            GoldEdge(card, ps.plantCardBase, 138f, 175.5f);
        }
        Image woodImage = Img(card, "Wood", ps.plantCardBase, wood);
        TopLeft(woodImage.rectTransform, 0f, 0f, 138f, 175.5f);
        woodImage.raycastTarget = true;
        Image trim = Img(card, "Trim", ps.plantCardTrim, Color.white);
        TopLeft(trim.rectTransform, 0f, 0f, 138f, 175.5f);
        RectTransform window = NewRect("Window", card);
        TopLeft(window, 22.5f, 22.5f, 93f, 99f);
        window.gameObject.AddComponent<RectMask2D>();
        RectTransform slot = Row(card, 4f, TextAnchor.MiddleCenter);
        TopLeft(slot, 24f, 133.5f, 90f, 21f);

        if (t == "plants" || t == "insects")
        {
            Portrait(window, t, e.id, 96f, locked, selected);
            if (locked) Text(slot, "???", 20f, Hex("#C8C8C8"), Hex("#3A3A3A"));
            else if (e is EncyPlant p)
            {
                Icon(slot, "Sun", Sun, 21f, 21f);
                Text(slot, p.sun, 20f, Hex("#FFD700"), Hex("#3A2A00"));
            }
            else if (e is EncyInsect insect) Text(slot, "Lv. " + (insect.seen ?? "").Replace("Level ", ""), 20f, Cream, Hex("#2A1A0E"));
        }
        else if (t == "elements")
        {
            EncyElement el = (EncyElement)e;
            if (el.kind == "element")
            {
                Image icon = Icon(window, "Element", ElementSprite(el.name), 96f, 96f);
                BottomCentre(icon.rectTransform, 96f, 96f, 2f);
            }
            else
            {
                RectTransform pair = Row(window, 0f, TextAnchor.LowerCenter);
                Icon(pair, "A", ElementSprite(el.a), 46f, 46f);
                if (el.b != "Any") Icon(pair, "B", ElementSprite(el.b), 46f, 46f);
                BottomCentre(pair, el.b != "Any" ? 92f : 46f, 46f, 26f);
            }
            Text(slot, el.name, 15f, el.kind == "element" ? Hex(Txt(el.name)) : Gold, Hex("#101010"), 1.5f);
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
    // 2026-11-28)
    private Image Portrait(RectTransform window, string kind, string id, float size, bool dark, bool animate = true)
    {
        Sprite sprite = null;
        PlantData plant = null;
        if (kind == "plants")
        {
            plantData.TryGetValue(id, out plant);
            if (plant != null) sprite = plant.icon;
        }
        else if (kind == "insects")
        {
            InsectData insect = art != null ? art.Insect(id) : null;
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

        List<EncyEntry> list = Entries(tab);
        List<(string header, List<EncyEntry> items)> groups = new List<(string, List<EncyEntry>)>();
        if (tab == "tags")
        {
            groups.Add(("Damage tags", list.Where(e => ((EncyTag)e).group == "Damage").ToList()));
            groups.Add(("Heal tags", list.Where(e => ((EncyTag)e).group == "Heal").ToList()));
            groups.Add(("Status effect tags", list.Where(e => ((EncyTag)e).group == "Status").ToList()));
        }
        else if (tab == "effects")
        {
            foreach ((string type, string header) in new[] { ("Buff", "Buffs"), ("Debuff", "Debuffs"), ("Primer", "Primers"), ("Weather", "Weather") })
                groups.Add((header, list.Where(e => ((EncyEffect)e).type == type).ToList()));
        }
        else if (tab == "mulches")
        {
            foreach (string kind in MulchKinds)
                groups.Add((kind != null ? kind + " mulches" : "No symbol yet", list.Where(e => (((EncyMulch)e).cat ?? "") == (kind ?? "")).ToList()));
        }
        else groups.Add((null, list));

        bool big = tab == "mulches" || tab == "fertilizers";
        float rowGap = big ? 8f : 6f;
        bool first = true;
        foreach ((string header, List<EncyEntry> items) in groups)
        {
            if (items.Count == 0) continue;
            if (header != null)
            {
                // the mockup's header margins, the row gap above it already counted
                Spacer(gridContent, 0f, first ? 2f : 14f - rowGap);
                RectTransform line = Row(gridContent, 0f, TextAnchor.MiddleLeft, new RectOffset(4, 4, 0, 0));
                Text(line, header, 20f, Hex("#FFD84A"), Hex("#2A1A0E"));
                Spacer(gridContent, 0f, 8f);
            }
            first = false;
            foreach (EncyEntry e in items)
            {
                ListRow(e, big);
                Spacer(gridContent, 0f, rowGap);
            }
        }
    }

    private void ListRow(EncyEntry e, bool big)
    {
        string t = tab;
        bool selected = Sel(t) == e.id;
        float h = big ? 80f : 50f;
        RectTransform holder = NewRect("Row " + e.id, gridContent);
        Fixed(holder, -1f, h);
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
        if (t == "weather") Icon(row, "Weather", ElementSprite(((EncyWeather)e).icon == "fire" ? "Fire" : "Water"), 32f, 32f);
        if (t == "effects" && ((EncyEffect)e).type == "Primer") Icon(row, "Primer", ElementSprite(e.name.Split(' ')[0]), 32f, 32f);
        Text(row, e.name, big ? 30f : 20f, Hex(e.color), Hex("#160E08"), big ? 3f : 2f);
        if (t == "effects")
        {
            EncyEffect effect = (EncyEffect)e;
            Spacer(row, 0f, 0f, true);
            Text(row, string.Join(", ", effect.tags.Where(x => x != effect.type)), 15f, Hex("#C9D6C2"), Hex("#160E08"), 1.5f);
            if (IsNew(e, t)) NewBadge(row, false);
        }
        else if (IsNew(e, t))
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
        TopLeft(plateBox, 844f + 518f - w / 2f, 224f, w, 58f);
        Stretch(Img(plateBox, "Wood", st.namePlate, Mul(wood, st.namePlateShade), Image.Type.Sliced).rectTransform);
        if (st.namePlateTrim != null) Stretch(Img(plateBox, "Trim", st.namePlateTrim, Color.white, Image.Type.Sliced).rectTransform);
        TextMeshProUGUI label = Text(plateBox, name, 30f, col, Hex("#160E08"), 3f, false, TextAlignmentOptions.Top);
        TopLeft(Holder(label), 0f, 10f, w, 40f);
    }

    private void RenderDetail()
    {
        detailContent = NewContent(detailScroll);
        VerticalLayoutGroup column = detailContent.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(6, 6, 6, 40);
        column.spacing = 22f;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        ContentSizeFitter fit = detailContent.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        List<EncyEntry> list = Entries(tab);
        EncyEntry e = list.Find(x => x.id == Sel(tab)) ?? (list.Count > 0 ? list[0] : null);
        if (e == null)
        {
            scrollHint.SetActive(false);
            return;
        }
        Opened.Add(Key(tab, e.id));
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
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(detailContent);
        scrollHint.SetActive(detailContent.rect.height > detailScroll.viewport.rect.height + 4f);
    }

    // page parts

    // the page's top: the portrait (when it has one), and beside it the chips over the description box
    private void Top(RectTransform w, Color element, Action<RectTransform> portrait, Action<RectTransform> chips, string desc, Color panel, Color sh)
    {
        RectTransform row = Row(w, 24f, TextAnchor.UpperLeft);
        if (portrait != null) portrait(PortraitFrame(row, element));
        RectTransform right = Column(row, 14f);
        Fill(right);
        RectTransform chipRow = Row(right, 10f);
        chips?.Invoke(chipRow);
        Desc(Box(right, panel, BoxPad), desc, sh);
    }

    private TextMeshProUGUI Desc(Transform parent, string s, Color sh)
    {
        TextMeshProUGUI text = Para(parent, s, 20f, Cream, sh);
        if (!string.IsNullOrEmpty(s) && s.Contains("<link"))
        {
            text.raycastTarget = true;
            EncyclopediaLinkText links = text.gameObject.AddComponent<EncyclopediaLinkText>();
            links.eventCamera = eventCamera;
            links.onLink = OnLink;
        }
        return text;
    }

    private static TextMeshProUGUI Title(Transform parent, string s, Color sh) => Text(parent, s, 30f, Cream, sh, 3f);

    private static TextMeshProUGUI ChipText(Transform row, Color panel, string s, Color col, Color sh) => Text(Chip(row, panel), s, 20f, col, sh);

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
        }
    }

    // plank switches: the Descriptions and the Rarity rows
    private void Switch(RectTransform row, string label, bool on, Action pick)
    {
        float width = PlankWidth(label);
        PlankButton plank = Plank(row, label, Hex(on ? "#62B83C" : "#F0B42A"), Hex(on ? "#1D3D12" : "#4A2814"), width, 1f, pick);
        Fixed(plank, width, 40f);
    }

    private void SourceList(RectTransform parent, List<EncySource> sources, int more, Color panel, Color sh)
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
            Text(chip, s.name, 20f, Hex(SourceColor(s)), Hex("#160E08"));
            string kind = s.kind, id = s.id;
            Clickable(chip, () => Go(kind, id));
            if (!string.IsNullOrEmpty(s.detail)) Desc(line, s.detail, sh);
        }
        if (more > 0) ChipText(Row(list, 12f), panel, "???", Hex("#C8C8C8"), Hex("#3A3A3A"));
    }

    private void EffectLink(RectTransform row, EncyEffect effect, Color panel, Color sh)
    {
        RectTransform chip = Chip(row, panel);
        Text(chip, "Status effect: <color=" + effect.color + ">" + effect.name + "</color>", 20f, Cream, sh);
        string id = effect.id;
        Clickable(chip, () => Go("effects", id));
    }

    private void ElementIconIn(RectTransform window, string element, float size)
    {
        Image icon = Icon(window, element, ElementSprite(element), size, size);
        BottomCentre(icon.rectTransform, size, size);
    }

    // the pages

    private void PlantPage(EncyPlant e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Ecol(e.element), win => Portrait(win, "plants", e.id, 128f, false), row =>
        {
            RectTransform element = Chip(row, panel);
            Icon(element, "Element", ElementSprite(e.element), 30f, 30f);
            Text(element, e.element, 20f, Hex(Txt(e.element)), sh);
            ChipText(row, panel, e.damage == "Physical" ? "<color=#A0522D>Physical</color>" : "<color=#FFB6C1>Magic</color>", Cream, sh);
            RectTransform sun = Chip(row, panel);
            Icon(sun, "Sun", Sun, 24f, 24f);
            Text(sun, e.sun, 20f, Hex("#FFD700"), Hex("#3A2A00"));
            if (!string.IsNullOrEmpty(e.unlock)) ChipText(row, panel, e.unlock, Hex("#C9D6C2"), sh);
        }, e.desc, panel, sh);
        StatGrid(w, e.stats.Select(s => (s.icon, s.label, s.value, "#00FF00")), panel);

        string mode = shift ? "detailed" : descMode;
        RectTransform switches = Row(w, 10f);
        Text(switches, "Descriptions:", 20f, Cream, sh);
        foreach ((string id, string label) in new[] { ("brief", "Brief"), ("standard", "Standard"), ("detailed", "Detailed") })
            Switch(switches, label, mode == id, () => { descMode = id; RenderDetail(); });
        Text(switches, "hold <color=#FFD700>Shift</color> for Detailed", 15f, Hex("#C9D6C2"), sh, 1.5f);

        AbilityBox(w, "attack", "Attack", e, e.attack, mode, panel, sh, false);
        AbilityBox(w, "passive", "Passive", e, e.passive, mode, panel, sh, false);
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
        string heading = lab + (k == "skill" ? (locked ? ": ?" : ": <color=" + Txt(e.element) + ">" + e.skillName + "</color>") : "");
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
        Desc(bonus, "<link=\"mlb:" + lab + "\"><color=#FFD700>Max Level Bonus:</color></link> " + max, sh);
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
        Top(w, Hex("#6B6B6B"), win => Portrait(win, "plants", e.id, 128f, true), row =>
        {
            ChipText(row, panel, "?", grey, sh);
            ChipText(row, panel, "?", grey, sh);
            RectTransform sun = Chip(row, panel);
            Icon(sun, "Sun", Sun, 24f, 24f);
            Text(sun, "?", 20f, grey, sh);
        }, "?", panel, sh);
        (string, string)[] stats = { ("heart", "Health"), ("st_ad", "Attack Damage"), ("st_as", "Attack Speed"), ("st_rng", "Attack Range"), ("st_arm", "Armor"), ("st_mr", "Magic Armor") };
        StatGrid(w, stats.Select(s => (s.Item1, s.Item2, "?", "#C8C8C8")), panel);
        AbilityBox(w, "attack", "Attack", e, null, null, panel, sh, true);
        AbilityBox(w, "passive", "Passive", e, null, null, panel, sh, true);
        AbilityBox(w, "skill", "Skill", e, null, null, panel, sh, true);
    }

    private void InsectPage(EncyInsect e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Hex("#B0A090"), win => Portrait(win, "insects", e.id, 128f, false), row =>
        {
            if (e.flying) ChipText(row, panel, "Flying", Hex("#B2EBF2"), sh);
            ChipText(row, panel, e.aggro, Hex(e.aggro == "Passive" ? "#C9D6C2" : "#FF9C6B"), sh);
            ChipText(row, panel, "First seen: " + e.seen, Hex("#C9D6C2"), sh);
        }, e.desc, panel, sh);
        string S(int i) => i < e.stats.Count ? e.stats[i] : "?";
        (string, string, string)[] stats =
        {
            ("heart", "Health", S(0)), ("st_arm", "Armor", S(2)), ("st_ad", "Attack Damage", S(4)),
            ("st_ms", "Speed", S(1)), ("st_mr", "Magic Armor", S(3)), ("st_as", "Attack Speed", S(5)),
        };
        StatGrid(w, stats.Select(s => (s.Item1, s.Item2, s.Item3, "#00FF00")), panel);
        RectTransform ability = Box(w, panel, BoxPad);
        Title(ability, "Ability", sh);
        Desc(ability, e.ability, sh);
        if (e.res.Count == 0) return;
        RectTransform resist = Box(w, panel, BoxPad);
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

    private void ElementPage(EncyElement e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Ecol(e.name), win => ElementIconIn(win, e.name, 128f), row => ChipText(row, panel, "Element", Hex("#C9D6C2"), sh), e.desc, panel, sh);
        RectTransform box = Box(w, panel, BoxPad);
        Title(box, "Reactions", sh);
        RectTransform list = Column(box, 10f);
        foreach (EncyElement r in data.reactions.Where(r => r.a == e.name || r.b == e.name))
        {
            RectTransform line = Row(list, 10f, TextAnchor.UpperLeft);
            RectTransform icons = Row(line, 2f);
            Icon(icons, "A", ElementSprite(r.a), 30f, 30f);
            if (r.b != "Any") Icon(icons, "B", ElementSprite(r.b), 30f, 30f);
            Desc(line, "<color=#FFD700>" + r.name + "</color>: " + r.desc, sh);
            string id = r.id;
            Clickable(line, () => Go("elements", id));
        }
        if (data.allPairs.Any(p => (p.a == e.name || p.b == e.name) && !data.reactions.Any(r => r.name == p.name)))
            ChipText(Row(list, 10f), panel, "???", Hex("#C8C8C8"), Hex("#3A3A3A"));
    }

    private void ReactionPage(EncyElement e, RectTransform w, Color panel, Color sh)
    {
        bool pair = e.b != "Any";
        Color element = pair ? Mix(Ecol(e.a), Ecol(e.b), 0.5f) : Ecol(e.a);
        Top(w, element, win =>
        {
            RectTransform icons = Row(win, 0f, TextAnchor.LowerCenter);
            Icon(icons, "A", ElementSprite(e.a), 64f, 64f);
            if (pair) Icon(icons, "B", ElementSprite(e.b), 64f, 64f);
            BottomCentre(icons, pair ? 128f : 64f, 64f, 30f);
        }, row =>
        {
            ChipText(row, panel, "Reaction", Hex("#C9D6C2"), sh);
            ChipText(row, panel, "<color=" + Txt(e.a) + ">" + e.a + "</color> + <color=" + Txt(e.b) + ">" + e.b + "</color>", Cream, sh);
        }, e.desc, panel, sh);
        RectTransform how = Box(w, panel, BoxPad);
        Title(how, "How it works", sh);
        Para(how, "An insect carrying one primer is hit by the other: both primers are used up and <color=#FFD700>" + e.name + "</color> goes off.", 20f, Cream, sh);
        RectTransform links = Row(w, 10f);
        foreach (string x in new[] { e.a, e.b })
        {
            if (x == "Any") continue;
            RectTransform chip = Chip(links, panel);
            Icon(chip, x, ElementSprite(x), 30f, 30f);
            Text(chip, x, 20f, Hex(Txt(x)), sh);
            Clickable(chip, () => Go("elements", x));
        }
        EncyEffect effect = data.EffectNamed(e.name);
        if (effect != null) EffectLink(links, effect, panel, sh);
    }

    private void TagPage(EncyTag e, RectTransform w, Color panel, Color sh)
    {
        string group = e.group == "Damage" ? "Damage tag" : e.group == "Heal" ? "Heal tag" : "Status effect tag";
        Top(w, Cream, null, row => ChipText(row, panel, group, Hex("#C9D6C2"), sh), e.desc, panel, sh);
        RectTransform box = Box(w, panel, BoxPad);
        Title(box, e.group == "Status" ? "Effects with this tag" : "Comes from", sh);
        SourceList(box, e.sources, e.more, panel, sh);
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
                Clickable(chip, () => Go("tags", id));
            }
        }, e.desc, panel, sh);
        RectTransform box = Box(w, panel, BoxPad);
        Title(box, "Applied by", sh);
        SourceList(box, e.sources, e.more, panel, sh);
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
            Switch(switches, TierNames[i], tier == i, () => { rarity = pick; RenderDetail(); });
        }
        RectTransform box = Box(w, panel, BoxPad);
        Title(box, "Conditions to appear", sh);
        Desc(box, e.drops, sh);
    }

    private void FertilizerPage(EncyFertilizer e, RectTransform w, Color panel, Color sh)
    {
        Top(w, Hex("#C8A878"), win => BottomCentre(Bag(win, MulchIcon.FertilizerLabelColor, null, 4f), 128f, 128f),
            row => ChipText(row, panel, "Fertilizer", Hex("#C9D6C2"), sh), e.desc, panel, sh);
    }

    private void WeatherPage(EncyWeather e, RectTransform w, Color panel, Color sh)
    {
        string element = e.id == "Sunny" ? "Fire" : "Water";
        Top(w, Ecol(element), win => ElementIconIn(win, element, 128f), row => ChipText(row, panel, "Weather", Hex("#C9D6C2"), sh), e.desc, panel, sh);
        RectTransform box = Box(w, panel, BoxPad);
        Title(box, "Seen on", sh);
        RectTransform list = Column(box, 6f);
        foreach (string x in e.where) Text(list, "- " + x, 20f, Cream, sh);
        EncyEffect effect = data.Effect(e.effect);
        if (effect != null) EffectLink(Row(w, 10f), effect, panel, sh);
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
    // (over it when there's no room below)
    private void ShowKeyword(string title, Color col, string body, Rect anchor)
    {
        ClearTip();
        Color sh = Hex("#160E08");
        Text(tip, title, 20f, col, sh);
        TextMeshProUGUI text = Text(tip, body, 20f, Cream, sh, 2f, true);
        float width = Mathf.Ceil(Mathf.Min(440f, Mathf.Max(Width(title, 20f), Width(body, 20f))));
        Fixed(Holder(text), width, -1f);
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
            EncyGloss g = data.Gloss(id.Substring(3));
            if (g == null) return;
            ShowKeyword(g.title, Hex(g.color), g.body, LinkRect(text, info));
        }
        else if (id.StartsWith("mlb:"))
        {
            string path = id.Substring(4);
            string col = path == "Attack" ? "#5ED45E" : path == "Passive" ? "#FFD84A" : "#33E6FF";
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

    // a world point in screen units: x from the screen's left, y down from its top
    private Vector2 ToScreen(Vector3 world)
    {
        Vector3 local = screen.InverseTransformPoint(world);
        return new Vector2(local.x + 960f, 540f - local.y);
    }
}
