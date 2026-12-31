using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// the Victory screen (Tommy, 2026-11-29, GD - End Screens Prompt), over the won level with time stopped: the title with
// its sparkles, the Garden Health chip, the panel with every loadout plant's card, level, exp bar and exp (its base, then
// the Garden Health bonus, the bar filling, then the First Clear bonus on a level's first win and the Wisdom Leaf bonus,
// each topping the bar up, all plants at once), what the win unlocked, and
// the Plant Growth, Main Menu and Next Level buttons. it always plays in full, a click skips nothing (Tommy, 2026-11-29);
// the buttons work once all three are shown. times are in ms after it opens, on real time.
// lost (Tommy, 2026-11-29): the Game Over screen is this screen with a red title, no Garden Health bonus (the Defeat cut of
// 75% stood there until 2026-12-30, Tommy: "remove the exp penalty when losing a level"), how far the level got (a line and one bar across the panel) where the unlocks go, and Plant Growth,
// Main Menu and Restart (Plant Growth since 2026-12-01, Tommy: upon defeat too)
public class VictoryScreen : MonoBehaviour
{
    public class PlantResult
    {
        public PlantData data;
        public string plantName;
        public int baseExp;
        public int healthBonus;
        public int wisdomBonus;
        public float wisdomShare;
        public int firstClearBonus;
        public int oldLevel = 1;
        public int oldExp;
    }

    public class Result
    {
        public int level;
        public int health;
        public int maxHealth;
        public float healthShare;
        // some plant's first win of the level: the First Clear bonus shows on those plants (ProceduralLevel sets it; each
        // plant's own since 2026-12-06, Tommy)
        public bool firstClear;
        public readonly List<PlantResult> plants = new List<PlantResult>();
        public PlantData newPlant;
        public bool slotOpened;
        // a lost level, and how far it got, 0 to 1 (ProceduralLevel.Progress)
        public bool lost;
        public float progress;

        public bool HasUnlocks => !lost && (newPlant != null || slotOpened);

        public void Unlocked(SaveManager.LevelCompletion done)
        {
            if (done == null) return;
            slotOpened = done.slotOpened;
            newPlant = done.newPlant != null ? FindPlant(done.newPlant) : null;
        }
    }

    private static PlantRegistry _registry;

    private static PlantData FindPlant(string plantName)
    {
        if (_registry == null) _registry = Resources.Load<PlantRegistry>("PlantRegistry");
        if (_registry == null || _registry.plants == null) return null;
        foreach (PlantData p in _registry.plants)
            if (p != null && p.plantName == plantName) return p;
        return null;
    }

    // every loadout plant (and any other that earned exp), with its exp parts and its level and exp before them. called
    // once the exp is saved (saved false: worked out without saving, a test level) and before its level ups are made
    public static Result Collect(int level, List<Plant.ExpGain> gains, bool saved = true)
    {
        Result r = new Result { level = level };
        GameManager gm = GameManager.instance;
        if (gm != null)
        {
            r.health = Mathf.Max(0, gm.playerHealth);
            r.maxHealth = gm.playerMaxHealth;
            r.healthShare = gm.GardenHealthExpShare;
        }
        List<string> names = new List<string>();
        if (SaveManager.instance != null)
            foreach (string n in SaveManager.instance.selectedLoadout)
                if (!string.IsNullOrEmpty(n) && !names.Contains(n)) names.Add(n);
        if (gains != null)
            foreach (Plant.ExpGain g in gains)
                if (!names.Contains(g.plantName)) names.Add(g.plantName);
        SaveData save = SaveManager.instance != null ? SaveManager.instance.saveData : null;
        foreach (string n in names)
        {
            Plant.ExpGain g = gains != null ? gains.Find(x => x.plantName == n) : null;
            PlantResult p = new PlantResult { plantName = n, data = FindPlant(n) };
            int total = 0;
            if (g != null)
            {
                p.baseExp = g.baseExp;
                p.healthBonus = g.healthBonus;
                p.wisdomBonus = g.wisdomBonus;
                p.wisdomShare = g.wisdomShare;
                p.firstClearBonus = g.firstClearBonus;
                total = g.Total;
            }
            if (save != null)
            {
                p.oldLevel = save.GetPlantLevel(n);
                p.oldExp = Mathf.Max(0, save.GetPlantExp(n) - (saved ? total : 0));
            }
            r.plants.Add(p);
        }
        return r;
    }

    public static VictoryScreen Show(Result result)
    {
        RectTransform root = NewCanvas("Victory Screen", 500, out RectTransform screen);
        VictoryScreen self = root.gameObject.AddComponent<VictoryScreen>();
        self.result = result;
        self.screen = screen;
        self.Build(root);
        return self;
    }

    // the timeline (Tommy's order)
    private const float BaseStart = 600f, BaseLength = 1400f;
    private const float HealthAt = 2200f;
    // the Garden Health and Wisdom Leaf popups last twice as long (Tommy, 2026-11-30: "i want them to be longer"): each
    // popup's fade in, hold and flight into the total (PopupAt), its bonus counting in and the total's swell take
    // PopupPace times as long, and the steps after them wait for them, the gaps between staying as they were
    private const float PopupPace = 2f;
    private const float CountIn = 770f * PopupPace, CountLength = 300f * PopupPace;
    private const float CountedIn = CountIn + CountLength;
    // the bar starts filling 80 after the Garden Health bonus has counted in, the Wisdom Leaf popup comes 100 after the
    // longest fill, growth points 80 and unlocks 510 after the longest Wisdom Leaf top up has ended (after the longest
    // fill when no plant has a Wisdom Leaf)
    private const float FillAfter = CountedIn + 80f;
    private const float WisdomAfterFill = 100f;
    // lost: there is no Garden Health popup to wait for, the bar fills 80 after the base has counted in
    private const float LostFillAt = BaseStart + BaseLength + 80f;
    // how many times as long the exp bars' fill lasts (Tommy, 2026-11-30: half speed, 2; then back to 1; then "lets use
    // the twice as long version")
    private const float FillPace = 2f;
    private const float GrowthAfter = 80f, UnlocksAfter = 510f, ButtonsAfterUnlocks = 900f;
    // lost: the progress line pops where the unlocks would, its bar 200 later, filling from 400 later over 1 s; the
    // buttons 300 after it's full (proposals)
    private const float ProgressBarAfter = 200f, ProgressFillAfter = 400f, ProgressFill = 1000f, ButtonsAfterProgress = 1700f;

    private class Popup
    {
        public RectTransform rect;
        public CanvasGroup group;
        public Vector2 rest;
    }

    private class Column
    {
        public PlantResult r;
        public int firstGain;
        // how long the fill and the Wisdom Leaf top up last (FillTime)
        public float fillTime, wisdomTime;
        // the fill on the bar as one number, the level plus how full that level's bar is (Progress): from where the plant
        // was to where base and Garden Health take it, which is fillLevel and fillExp
        public float fillFrom, fillTo;
        public int fillLevel, fillExp;
        // the First Clear bonus on the bar the same way, from where the fill left it (where the fill left it when there's none)
        public float firstTime, firstTo;
        public int firstLevel, firstExp;
        // the Wisdom Leaf bonus on the bar the same way, from where the First Clear bonus left it
        public float wisdomTo;
        public int wisdomLevel, wisdomExp;
        public readonly List<float> levelUps = new List<float>();
        public int levelsGained;
        public TextMeshProUGUI total;
        public TextMeshProUGUI levelText;
        public KitBar bar;
        public Popup health;
        public Popup firstClear;
        public Popup wisdom;
        public RectTransform levelUp;
        public CanvasGroup levelUpGroup;
        public TextMeshProUGUI levelUpText;
        public Vector2 levelUpRest;
        public RectTransform growth;
        public CanvasGroup growthGroup;
        public Vector2 growthRest;
    }

    private class Popped
    {
        public RectTransform rect;
        public CanvasGroup group;
        public Vector2 rest;
        public float at;
    }

    private Result result;
    private RectTransform screen;
    private readonly List<Column> columns = new List<Column>();
    private readonly List<Popped> pops = new List<Popped>();
    private readonly List<(Image image, float delay)> sparkles = new List<(Image, float)>();
    private readonly List<CanvasGroup> buttons = new List<CanvasGroup>();
    private float start;
    // Show Map (Tommy, 2026-12-03): once the screen has played through, hovering it fades everything else out (the
    // backdrop too, and the level's grey on a loss) so the map shows as it was, and leaving it brings the screen back, as
    // Show Map does on the loadout screen. faded: every part of the screen but that button, in one group
    private const float MapFadeTime = 250f;
    private float mapShare = 1f, mapTarget = 1f, lastReal;
    private RectTransform faded, mapButton;
    private CanvasGroup fadedGroup;
    // the backdrop fades in as the screen opens (Tommy, 2026-12-03: smooth), over this many real ms
    private const float OverlayFadeIn = 500f;
    private Image overlay;
    private float overlayAlpha;
    private float fillAt, firstAt, firstDone, wisdomAt, wisdomDone, growthAt, unlocksAt, buttonsAt, end;
    private bool leaving;
    private KitBar progressBar;

    // ms since the screen opened, on real time
    private float Real => (Time.unscaledTime - start) * 1000f;

    // where on the round 1 timeline (the times above) the screen is: round 2 runs it faster (Tommy, 2026-11-29), 40%
    // faster (x 0.6) except the exp part, from the base count's start until the last Wisdom Leaf top up has ended (the
    // longest fill, with no Wisdom Leaf), which takes 85% of its time (x 0.85). one clock mapped piecewise, so every time
    // and length in each part scales with it
    private const float FastShare = 0.6f, ExpShare = 0.85f;
    private float Now => Timeline(Real);

    private float Timeline(float real)
    {
        float expEnd = wisdomDone;
        float expStartReal = BaseStart * FastShare;
        if (real < expStartReal) return real / FastShare;
        float expEndReal = expStartReal + (expEnd - BaseStart) * ExpShare;
        if (real < expEndReal) return BaseStart + (real - expStartReal) / ExpShare;
        return expEnd + (real - expEndReal) / FastShare;
    }

    private void Build(RectTransform root)
    {
        start = Time.unscaledTime;

        // the level behind, darkened green (red when lost); it catches clicks, so none reach the level
        Color dim = result.lost ? new Color(34f / 255f, 6f / 255f, 6f / 255f, 0.74f) : new Color(8f / 255f, 16f / 255f, 10f / 255f, 0.66f);
        overlay = Img(root, "Overlay", null, dim);
        overlayAlpha = dim.a;
        Stretch(overlay.rectTransform);
        overlay.raycastTarget = true;
        overlay.transform.SetAsFirstSibling();

        int n = result.plants.Count;
        float col = n <= 6 ? 256f : n == 7 ? 212f : 200f;
        float gap = n <= 6 ? 24f : 12f;
        float rowWidth = n * col + Mathf.Max(0, n - 1) * gap;
        float panelWidth = 120f + Mathf.Max(1096f, rowWidth);
        float contentWidth = panelWidth - 120f;
        float bottom = result.lost ? 20f + 4f + 20f + ProgressHeight : result.HasUnlocks ? 20f + 4f + 20f + 176f : 0f;
        float panelHeight = 82f + 334f + bottom + 40f;

        // the column: title, chip, the panel with room for its plate, the buttons, 8 apart, centred on the screen
        const float titleHeight = 124f;
        float stack = titleHeight + 8f + 44f + 8f + 24f + panelHeight + 8f + ButtonHeight;
        float top = Mathf.Round((1080f - stack) / 2f);
        float chipY = top + titleHeight + 8f;
        float panelY = chipY + 44f + 8f + 24f;
        float buttonsY = panelY + panelHeight + 8f;
        float panelX = 960f - panelWidth / 2f;

        EndScreenStyle style = EndScreenStyle.Instance;
        if (result.lost) Title(screen, "Game Over", Hex("#C8503C"), Hex("#4A1410"), 4f, 560f, top, 50f);
        else
        {
            Title(screen, "Victory!", Hex("#F0B32A"), Hex("#4A2814"), 4f, 560f, top, 50f);
            // four sparkles round the title, from the plank's top left
            (Vector2 at, float delay)[] spots = { (new Vector2(-40f, 14f), 0f), (new Vector2(582f, 2f), 500f), (new Vector2(606f, 98f), 900f), (new Vector2(-62f, 106f), 1200f) };
            foreach ((Vector2 at, float delay) in spots)
            {
                Image sparkle = Img(screen, "Sparkle", style.sparkle, Color.white);
                TopLeft(sparkle.rectTransform, 680f + at.x, top + at.y, 20f, 20f);
                if (style.sparkle == null) sparkle.enabled = false;
                sparkles.Add((sparkle, delay));
            }
        }

        // the garden's health at the end
        RectTransform chip = Chip(screen, 960f, chipY, 44f);
        Icon(chip, "Heart", style.heart, 36f, 36f);
        Label(chip, "Garden Health", 20f, Cream);
        Label(chip, result.health + " / " + result.maxHealth, 20f, Hex("#FF6B81"));

        Panel(screen, panelX, panelY, panelWidth, panelHeight);
        Plate(screen, "Level " + result.level, 960f - 160f, panelY - 23f, 320f);
        RectTransform content = NewRect("Content", screen);
        TopLeft(content, panelX + 60f, panelY + 82f, contentWidth, panelHeight - 122f);

        float x0 = Mathf.Round((contentWidth - rowWidth) / 2f);
        for (int i = 0; i < n; i++)
        {
            RectTransform column = NewRect("Plant " + result.plants[i].plantName, content);
            TopLeft(column, x0 + i * (col + gap), 0f, col, 334f);
            columns.Add(BuildColumn(column, result.plants[i], col, n >= 7));
        }

        // the timeline from the columns: the bonuses and the fill, then growth points, unlocks and buttons
        float longestFill = FillPace * 1400f;
        foreach (Column c in columns) longestFill = Mathf.Max(longestFill, c.fillTime);
        fillAt = result.lost ? LostFillAt : HealthAt + FillAfter;
        float afterFill = fillAt + longestFill + WisdomAfterFill;
        // the First Clear popup comes 100 after the longest fill, its top ups like the Wisdom Leaf's, and the Wisdom Leaf
        // popup 100 after the longest of them (Tommy, 2026-12-03: "let it show before the wisdom leaf"); on a level won
        // before, the Wisdom Leaf comes where it always did
        firstAt = afterFill;
        float longestFirst = CountLength;
        foreach (Column c in columns)
            if (c.firstClear != null && c.firstTo > c.fillTo) longestFirst = Mathf.Max(longestFirst, c.firstTime);
        firstDone = result.firstClear ? firstAt + CountIn + longestFirst : fillAt + longestFill;
        wisdomAt = result.firstClear ? firstDone + 100f : afterFill;
        // the Wisdom Leaf top ups start as its bonus lands in the total, and the steps after wait for the longest; with
        // none moving, for the bonus's count in. with no Wisdom Leaf on any plant there is nothing to wait for, and the
        // steps after go from the end of the longest fill (Tommy, 2026-11-30: "if there is no wisdom leaf, don't pause";
        // they waited out its popup, flight and count in all the same, 2240 screen ms, about 1.9 s)
        bool anyWisdom = false;
        float longestWisdom = CountLength;
        foreach (Column c in columns)
        {
            if (c.wisdom == null) continue;
            anyWisdom = true;
            if (c.wisdomTo > c.firstTo) longestWisdom = Mathf.Max(longestWisdom, c.wisdomTime);
        }
        wisdomDone = anyWisdom ? wisdomAt + CountIn + longestWisdom : firstDone;
        growthAt = wisdomDone + GrowthAfter;
        unlocksAt = wisdomDone + UnlocksAfter;
        buttonsAt = result.lost ? unlocksAt + ButtonsAfterProgress
            : result.HasUnlocks ? unlocksAt + ButtonsAfterUnlocks : wisdomDone + UnlocksAfter;
        end = buttonsAt + 850f;
        foreach (Column c in columns) LevelUpTimes(c);

        if (result.lost) BuildProgress(content, contentWidth);
        else if (result.HasUnlocks) BuildUnlocks(content, contentWidth);
        BuildButtons(buttonsY);
        GroupForMap();
        Update();
    }

    // lost: the line, then the words over one bar across the panel (Tommy, 2026-11-29), its fill the level's progress
    private const float ProgressHeight = 39f + 16f + 40f;

    private void BuildProgress(RectTransform content, float width)
    {
        Image line = Img(content, "Divider", null, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
        TopLeft(line.rectTransform, 0f, 334f + 20f, width, 4f);
        float y = 334f + 20f + 4f + 20f;

        int percent = Mathf.Clamp(Mathf.RoundToInt(result.progress * 100f), 0, 100);
        string words = "You were <color=#FFD84A>" + percent + "%</color> through the level before you died lol";
        // 30 when it fits the panel, 20 otherwise
        float size = Width(words, 30f) <= width ? 30f : 20f;
        TextMeshProUGUI text = LabelAt(content, words, size, Cream, width / 2f, y + (size >= 30f ? 0f : 6f), width);
        RectTransform holder = Holder(text);
        CanvasGroup textGroup = holder.gameObject.AddComponent<CanvasGroup>();
        pops.Add(new Popped { rect = holder, group = textGroup, rest = holder.anchoredPosition, at = unlocksAt });

        // the plants' exp bar, the kit's bar, kept yellow, no words
        progressBar = new KitBar(content, width, 40f, Hex("#F0B42A"), 0f);
        TopLeft(progressBar.root, 0f, y + 39f + 16f, width, 40f);
        progressBar.Set(0f);
        CanvasGroup barGroup = progressBar.root.gameObject.AddComponent<CanvasGroup>();
        pops.Add(new Popped { rect = progressBar.root, group = barGroup, rest = progressBar.root.anchoredPosition, at = unlocksAt + ProgressBarAfter });
    }

    // how long a fill lasts: at least 1.4 s, longer for more exp (1500 a second past 2100), 4 s at most (Tommy; rate and
    // cap are proposals), times FillPace. the Wisdom Leaf bonus's top up goes by the same rule on its own exp (Tommy,
    // 2026-11-30: "it should be slowing down just like the regular bar"; it used to last its count in, 600)
    private static float FillTime(int gain) => FillPace * Mathf.Clamp(gain / 1.5f, 1400f, 4000f);

    private Column BuildColumn(RectTransform column, PlantResult r, float col, bool tight)
    {
        Column c = new Column { r = r };
        c.firstGain = Mathf.Max(0, r.baseExp + r.healthBonus);
        c.fillTime = FillTime(c.firstGain);
        Advance(r.oldLevel, r.oldExp, c.firstGain, out c.fillLevel, out c.fillExp);
        c.fillFrom = Progress(r.oldLevel, r.oldExp);
        c.fillTo = Progress(c.fillLevel, c.fillExp);
        c.firstTime = FillTime(Mathf.Max(0, r.firstClearBonus));
        Advance(c.fillLevel, c.fillExp, Mathf.Max(0, r.firstClearBonus), out c.firstLevel, out c.firstExp);
        c.firstTo = Progress(c.firstLevel, c.firstExp);
        c.wisdomTime = FillTime(Mathf.Max(0, r.wisdomBonus));
        Advance(c.firstLevel, c.firstExp, Mathf.Max(0, r.wisdomBonus), out c.wisdomLevel, out c.wisdomExp);
        c.wisdomTo = Progress(c.wisdomLevel, c.wisdomExp);

        RectTransform card = PlantCard(column, r.data);
        TopLeft(card, Mathf.Round((col - 138f) / 2f), 0f, 138f, 176f);

        c.levelUpText = LabelAt(column, "LEVEL UP!", 30f, Gold, col / 2f, -40f, col + 60f, Hex("#4A2814"));
        c.levelUp = Holder(c.levelUpText);
        c.levelUpGroup = c.levelUp.gameObject.AddComponent<CanvasGroup>();
        c.levelUpRest = c.levelUp.anchoredPosition;

        c.levelText = LabelAt(column, "Level " + r.oldLevel, 20f, Cream, col / 2f, 184f, col);
        c.bar = new KitBar(column, col, 30f, ExpBarFill, 15f);
        TopLeft(c.bar.root, 0f, 218f, col, 30f);
        c.total = LabelAt(column, "+0 EXP", 20f, ExpGreen, col / 2f, 256f, col);

        string share = (r.healthBonus >= 0 && result.healthShare >= 0f ? "+" : "") + Mathf.RoundToInt(result.healthShare * 100f) + "%";
        if (!result.lost)
            c.health = BuildPopup(column, col, r.healthBonus, "(" + share + " Garden Health)", tight);
        if (r.firstClearBonus > 0)
            c.firstClear = BuildPopup(column, col, r.firstClearBonus, "(+" + Mathf.RoundToInt(Plant.FirstClearExpShare * 100f) + "% First Clear)", tight);
        if (r.wisdomShare > 0f)
            c.wisdom = BuildPopup(column, col, r.wisdomBonus, "(+" + Mathf.RoundToInt(r.wisdomShare * 100f) + "% Wisdom Leaf)", tight);

        Advance(r.oldLevel, r.oldExp, c.firstGain + r.firstClearBonus + r.wisdomBonus, out int finalLevel, out _);
        c.levelsGained = finalLevel - r.oldLevel;
        if (c.levelsGained > 0)
        {
            c.growth = Chip(column, col / 2f, 256f + 32f, 36f);
            Label(c.growth, "+" + c.levelsGained + (c.levelsGained > 1 ? " Growth Points" : " Growth Point"), 20f, Gold);
            c.growthGroup = c.growth.gameObject.AddComponent<CanvasGroup>();
            c.growthRest = c.growth.anchoredPosition;
        }
        return c;
    }

    // a bonus popup: its amount (green, red for the penalty) over its bracket, under the total
    private static Popup BuildPopup(RectTransform column, float col, int amount, string bracket, bool tight)
    {
        RectTransform box = NewRect("Popup", column);
        Centred(box, col / 2f, 256f + 26f, col + 40f, 52f);
        string words = (amount < 0 ? "-" + (-amount) : "+" + amount) + " EXP";
        LabelAt(box, words, 20f, amount < 0 ? Penalty : ExpGreen, (col + 40f) / 2f, 0f, col + 40f);
        TextMeshProUGUI b = LabelAt(box, bracket, 20f, Cream, (col + 40f) / 2f, 26f, col + 40f);
        if (tight) Spacing(b, -1f);
        CanvasGroup group = box.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        return new Popup { rect = box, group = group, rest = box.anchoredPosition };
    }

    // what the win unlocked, under a line: a new plant, a plant slot
    private void BuildUnlocks(RectTransform content, float width)
    {
        Image line = Img(content, "Divider", null, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
        TopLeft(line.rectTransform, 0f, 334f + 20f, width, 4f);
        float y = 334f + 20f + 4f + 20f;

        List<(RectTransform tile, float w)> tiles = new List<(RectTransform, float)>();
        if (result.newPlant != null)
        {
            RectTransform tile = NewRect("New Plant", content);
            TopLeft(PlantCard(tile, result.newPlant), 0f, 0f, 138f, 176f);
            string name = result.newPlant.displayName;
            float textWidth = Mathf.Ceil(Mathf.Max(Width("Discovered New Plant!", 20f), Width(name, 30f)));
            float blockTop = Mathf.Round((176f - (26f + 8f + 39f)) / 2f);
            TopLeft(Holder(Label(tile, "Discovered New Plant!", 20f, Gold, null, TextAlignmentOptions.TopLeft)), 158f, blockTop, textWidth + 8f, 26f);
            TopLeft(Holder(Label(tile, name, 30f, ElementText(result.newPlant.elementalType), null, TextAlignmentOptions.TopLeft)),
                158f, blockTop + 34f, textWidth + 8f, 39f);
            tiles.Add((tile, 158f + textWidth));
        }
        if (result.slotOpened)
        {
            RectTransform tile = NewRect("Plant Slot", content);
            TopLeft(Card(tile, Hex("#A8861C"), out RectTransform window, out RectTransform slot), 0f, 0f, 138f, 176f);
            TextMeshProUGUI plus = Label(tile, "+1", 60f, Gold, null, TextAlignmentOptions.Center);
            TopLeft(Holder(plus), 22f, 22f, 94f, 100f);
            TextMeshProUGUI word = Label(slot, "Plant Slot", 15f, Cream, null, TextAlignmentOptions.Center);
            Stretch(Holder(word));
            float textWidth = Mathf.Ceil(Width("+1 Plant Slot", 30f));
            TopLeft(Holder(Label(tile, "+1 Plant Slot", 30f, Gold, null, TextAlignmentOptions.TopLeft)), 158f, Mathf.Round((176f - 39f) / 2f), textWidth + 8f, 39f);
            tiles.Add((tile, 158f + textWidth));
        }

        float total = -80f;
        foreach ((RectTransform _, float w) in tiles) total += w + 80f;
        float x = Mathf.Round((width - total) / 2f);
        for (int i = 0; i < tiles.Count; i++)
        {
            TopLeft(tiles[i].tile, x, y, tiles[i].w, 176f);
            x += tiles[i].w + 80f;
            CanvasGroup group = tiles[i].tile.gameObject.AddComponent<CanvasGroup>();
            pops.Add(new Popped { rect = tiles[i].tile, group = group, rest = tiles[i].tile.anchoredPosition, at = unlocksAt + i * 300f });
        }
    }

    private void BuildButtons(float y)
    {
        int level = result.level;
        bool next = !result.lost && GameManager.HasLevel(level + 1);
        List<(string word, Color face, Color shadow, System.Action click)> list = new List<(string, Color, Color, System.Action)>();
        // Plant Growth first, won or lost (Tommy, 2026-12-01: upon defeat too), then Main Menu, then the way on: Next Level
        // after a win, Restart after a loss (the old Game Over screen had Restart first; Claude's order, proposal)
        // every way out goes through the scene fade, which covers this screen too (Tommy, 2026-11-29)
        bool lost = result.lost;
        list.Add(("Plant Growth", GreenFace, Hex("#1D3D12"), () => Leave(() => OpenPlantGrowth(level, lost))));
        list.Add(("Main Menu", YellowFace, Hex("#4A2814"), () => Leave(() => GameManager.instance?.LeaveLevelTo("MainMenu"))));
        if (lost) list.Add(("Restart", GreenFace, Hex("#1D3D12"), () => Leave(() => GameManager.instance?.RestartLevelFaded())));
        else if (next) list.Add(("Next Level", BlueFace, Hex("#12305A"), () => Leave(() => GameManager.instance?.StartLevel(level + 1))));

        // Show Map last in the row (below)
        int count = list.Count + 1;
        float total = count * ButtonWidth + (count - 1) * 30f;
        float x = 960f - total / 2f + ButtonWidth / 2f;
        RectTransform first = null;
        for (int i = 0; i < list.Count; i++)
        {
            RectTransform holder = NewRect(list[i].word, screen);
            Centred(holder, x + i * (ButtonWidth + 30f), y, ButtonWidth, ButtonHeight);
            Button(holder, list[i].word, list[i].face, list[i].shadow, ButtonWidth / 2f, 0f, list[i].click);
            CanvasGroup group = holder.gameObject.AddComponent<CanvasGroup>();
            buttons.Add(group);
            pops.Add(new Popped { rect = holder, group = group, rest = holder.anchoredPosition, at = buttonsAt + i * 200f });
            if (i == 0) first = holder;
        }

        // Show Map, a hover only plank in wood (Claude's colour, proposal: Next Level is the blue), live once the screen has
        // played through like the others
        int m = list.Count;
        mapButton = NewRect("Show Map", screen);
        Centred(mapButton, x + m * (ButtonWidth + 30f), y, ButtonWidth, ButtonHeight);
        // an empty click, not null: without one the kit makes a title plank, which has no Button and doesn't catch the
        // pointer, so the hover never came (Tommy, 2026-12-03: "the showmap button doesn't seem to be working")
        PlankButton map = Button(mapButton, "Show Map", Hex("#A86E45"), Hex("#3C2518"), ButtonWidth / 2f, 0f, () => { });
        map.Pressable = false;
        UIHoverRelay hover = map.gameObject.AddComponent<UIHoverRelay>();
        hover.onEnter = () => { if (!leaving && Now >= end) mapTarget = 0f; };
        hover.onExit = () => mapTarget = 1f;
        CanvasGroup mapGroup = mapButton.gameObject.AddComponent<CanvasGroup>();
        buttons.Add(mapGroup);
        pops.Add(new Popped { rect = mapButton, group = mapGroup, rest = mapButton.anchoredPosition, at = buttonsAt + m * 200f });

        // Plant Growth's NEW when a plant earned a growth point: the Discoveries tabs' badge, 14 out and 18 up from its
        // top right corner
        bool grew = false;
        foreach (Column c in columns) grew |= c.levelsGained > 0;
        if (grew && first != null)
        {
            RectTransform badge = NewBadge(screen, true);
            badge.anchorMin = badge.anchorMax = new Vector2(0f, 1f);
            badge.pivot = new Vector2(1f, 1f);
            badge.anchoredPosition = new Vector2(first.anchoredPosition.x + ButtonWidth / 2f + 14f, -(y - 18f));
            CanvasGroup group = badge.gameObject.AddComponent<CanvasGroup>();
            pops.Add(new Popped { rect = badge, group = group, rest = badge.anchoredPosition, at = buttonsAt + 650f });
        }
    }

    // every part of the screen but Show Map moved into one stretched group (same size and place, so nothing moves), which
    // the map fade turns down
    private void GroupForMap()
    {
        faded = NewRect("Faded", screen);
        faded.anchorMin = Vector2.zero;
        faded.anchorMax = Vector2.one;
        faded.offsetMin = faded.offsetMax = Vector2.zero;
        fadedGroup = faded.gameObject.AddComponent<CanvasGroup>();
        List<Transform> parts = new List<Transform>();
        foreach (Transform child in screen)
            if (child != faded && child != mapButton) parts.Add(child);
        foreach (Transform part in parts) part.SetParent(faded, true);
        faded.SetAsFirstSibling();
    }

    // Plant Growth over this screen (Tommy, 2026-12-06: Escape there comes back here): its scene is added over the level,
    // which stays loaded and stopped under it, and this screen stays as it is; coming back lets its buttons work again.
    // Plant Growth's own Main Menu and Next Level (Restart) still leave the level
    private void OpenPlantGrowth(int level, bool lost)
    {
        SkillTreeUI.AfterLevel = level;
        SkillTreeUI.AfterLevelLost = lost;
        SkillTreeUI.OverLevelClosed = () => leaving = false;
        System.Action open = () => UnityEngine.SceneManagement.SceneManager.LoadScene("SkillTree", UnityEngine.SceneManagement.LoadSceneMode.Additive);
        SceneTransition t = FindAnyObjectByType<SceneTransition>();
        if (t != null) t.StartCoroutine(t.FadeThrough(open));
        else open();
    }

    private void Leave(System.Action go)
    {
        if (leaving || Now < end) return;
        leaving = true;
        go();
    }

    // a plant's level and exp into it after amount more exp (the save's own rule, PlantLevelCurve)
    private static void Advance(int level, int exp, int amount, out int newLevel, out int newExp)
    {
        newLevel = level;
        newExp = exp + Mathf.Max(0, amount);
        while (newLevel < PlantLevelCurve.MaxLevel && newExp >= PlantLevelCurve.ExpForNextLevel(newLevel))
        {
            newExp -= PlantLevelCurve.ExpForNextLevel(newLevel);
            newLevel++;
        }
    }

    // where the bar stands as one number: the level plus how full its bar is (a plant at the top level: that level)
    private static float Progress(int level, int exp)
    {
        if (level >= PlantLevelCurve.MaxLevel) return PlantLevelCurve.MaxLevel;
        return level + Mathf.Clamp01(exp / (float)Mathf.Max(1, PlantLevelCurve.ExpForNextLevel(level)));
    }

    // the bar's fill follows Tommy's own speed curve (2026-11-30, drawn and saved on his EXP Bar Curve page,
    // claude.ai/artifact/AhBwULSm6A2uEwPEAkZFcF): CurveX is a share of the fill's time and CurveY the bar's speed there,
    // joined by a smooth curve that never overshoots its points (a monotone cubic, as the page draws it). it runs on
    // Progress, not on exp, so every level it goes round moves the same way, and the Wisdom Leaf top up uses it too. his
    // curve: fast at the start, slowing all the way to a stop at 94% of the time, then still to the end. to change it, he
    // edits the page and these points are copied from what it saved
    private static readonly float[] CurveX = { 0f, 0.94f, 0.95f, 0.96f, 0.97f, 0.98f, 0.99f, 1f };
    private static readonly float[] CurveY = { 2.6174f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
    private const int CurveSteps = 1024;
    private static float[] fillCurve;

    // the share of the way done at each step of the time (the speed added up, so the bar always ends full), built once
    private static float[] FillCurve => fillCurve ??= BuildFillCurve();

    private static float[] BuildFillCurve()
    {
        int n = CurveX.Length;
        double[] slope = new double[n - 1], tangent = new double[n];
        for (int i = 0; i < n - 1; i++) slope[i] = (CurveY[i + 1] - CurveY[i]) / (double)(CurveX[i + 1] - CurveX[i]);
        for (int i = 0; i < n; i++)
            tangent[i] = i == 0 ? slope[0] : i == n - 1 ? slope[n - 2] : slope[i - 1] * slope[i] <= 0 ? 0 : (slope[i - 1] + slope[i]) / 2;
        // keeps the curve between its points (Fritsch and Carlson)
        for (int i = 0; i < n - 1; i++)
        {
            if (slope[i] == 0) { tangent[i] = 0; tangent[i + 1] = 0; continue; }
            double a = tangent[i] / slope[i], b = tangent[i + 1] / slope[i], s = a * a + b * b;
            if (s > 9) { double k = 3 / System.Math.Sqrt(s); tangent[i] = k * a * slope[i]; tangent[i + 1] = k * b * slope[i]; }
        }

        double Speed(double x)
        {
            if (x <= 0) return CurveY[0];
            if (x >= 1) return CurveY[n - 1];
            int i = 0;
            while (i < n - 2 && x > CurveX[i + 1]) i++;
            double h = CurveX[i + 1] - CurveX[i], t = (x - CurveX[i]) / h, t2 = t * t, t3 = t2 * t;
            return System.Math.Max(0, (2 * t3 - 3 * t2 + 1) * CurveY[i] + (t3 - 2 * t2 + t) * h * tangent[i]
                + (3 * t2 - 2 * t3) * CurveY[i + 1] + (t3 - t2) * h * tangent[i + 1]);
        }

        double[] sums = new double[CurveSteps + 1];
        double previous = Speed(0), total = 0;
        for (int k = 1; k <= CurveSteps; k++)
        {
            double speed = Speed(k / (double)CurveSteps);
            total += (previous + speed) / 2 / CurveSteps;
            sums[k] = total;
            previous = speed;
        }
        float[] table = new float[CurveSteps + 1];
        for (int k = 0; k <= CurveSteps; k++) table[k] = total > 0 ? (float)(sums[k] / total) : k / (float)CurveSteps;
        return table;
    }

    // the share of the way done at a share x of the fill's time
    private static float Cruise(float x)
    {
        float[] table = FillCurve;
        float k = Mathf.Clamp01(x) * CurveSteps;
        int i = Mathf.Min(CurveSteps - 1, Mathf.FloorToInt(k));
        return Mathf.Lerp(table[i], table[i + 1], k - i);
    }

    // Cruise turned round: the share of the time the fill needs to reach a share of the way (found by halving, the way
    // done only ever rises)
    private static float InverseCruise(float y)
    {
        y = Mathf.Clamp01(y);
        float low = 0f, high = 1f;
        for (int i = 0; i < 30; i++)
        {
            float mid = (low + high) * 0.5f;
            if (Cruise(mid) < y) low = mid;
            else high = mid;
        }
        return high;
    }

    // the bar spinning from one place to another (Cruise on Progress): the level and exp it shows at a share x of the time.
    // the fill (base and Garden Health) and the Wisdom Leaf bonus both move this way (Tommy, 2026-11-30)
    private static void Spin(float from, float to, int startLevel, int startExp, int endLevel, int endExp, float x, out int level, out int exp)
    {
        if (x >= 1f || to <= from)
        {
            level = x >= 1f ? endLevel : startLevel;
            exp = x >= 1f ? endExp : startExp;
            return;
        }
        float p = Mathf.Lerp(from, to, Cruise(x));
        level = Mathf.Min(Mathf.FloorToInt(p), endLevel);
        exp = level >= PlantLevelCurve.MaxLevel ? 0 : Mathf.RoundToInt((p - level) * PlantLevelCurve.ExpForNextLevel(level));
    }

    // the bar's level ups between two places, at their times on a spin starting at start and lasting length
    private static void SpinLevelUps(List<float> into, float from, float to, float start, float length)
    {
        if (to <= from) return;
        for (int k = Mathf.FloorToInt(from) + 1; k <= Mathf.FloorToInt(to) && k <= PlantLevelCurve.MaxLevel; k++)
            into.Add(start + InverseCruise((k - from) / (to - from)) * length);
    }

    // when the bar crosses each level: in the fill, then in the First Clear and the Wisdom Leaf top ups
    private void LevelUpTimes(Column c)
    {
        SpinLevelUps(c.levelUps, c.fillFrom, c.fillTo, fillAt, c.fillTime);
        if (c.firstClear != null) SpinLevelUps(c.levelUps, c.fillTo, c.firstTo, firstAt + CountIn, c.firstTime);
        if (c.wisdom != null) SpinLevelUps(c.levelUps, c.firstTo, c.wisdomTo, wisdomAt + CountIn, c.wisdomTime);
    }

    private void Update()
    {
        // the backdrop's fade in, and Show Map's fade out and back, on real time
        float realNow = Real;
        float realStep = Mathf.Max(0f, realNow - lastReal);
        lastReal = realNow;
        mapShare = Mathf.MoveTowards(mapShare, mapTarget, realStep / MapFadeTime);
        if (fadedGroup != null)
        {
            fadedGroup.alpha = mapShare;
            fadedGroup.interactable = fadedGroup.blocksRaycasts = mapShare >= 1f;
        }
        if (overlay != null)
        {
            Color dim = overlay.color;
            dim.a = overlayAlpha * EaseOut(realNow / OverlayFadeIn) * mapShare;
            overlay.color = dim;
        }
        if (result.lost) GameOverScreen.FadeGrey(realStep / 1000f, mapShare);

        float t = Now;
        foreach (Column c in columns) UpdateColumn(c, t);
        foreach (Popped p in pops) Pop(p.rect, p.group, p.rest, t - p.at);
        if (progressBar != null)
            progressBar.Set(result.progress * EaseOut((t - unlocksAt - ProgressFillAfter) / ProgressFill));
        bool ready = t >= end;
        foreach (CanvasGroup b in buttons)
        {
            b.interactable = ready;
            b.blocksRaycasts = ready;
        }
        // the sparkles twinkle on real time: a 1.6 s loop in 4 steps between full and 20%
        float real = Real;
        foreach ((Image image, float delay) in sparkles)
        {
            if (real < delay) continue;
            float phase = ((real - delay) % 1600f) / 1600f;
            int step = Mathf.Min(3, Mathf.FloorToInt(phase * 4f));
            float[] alphas = { 1f, 0.6f, 0.2f, 0.6f };
            Color colour = image.color;
            // the settings' Reduce flashing (Tommy, 2026-11-30): the sparkles shown still instead of twinkling
            colour.a = GameSettings.ReduceFlashing ? 1f : alphas[step];
            image.color = colour;
        }
    }

    private void UpdateColumn(Column c, float t)
    {
        PlantResult r = c.r;
        float healthIn = HealthAt + CountIn, firstIn = firstAt + CountIn, wisdomIn = wisdomAt + CountIn;

        // the total: the base counting up, then each bonus counting in as its popup lands
        float total = r.baseExp * EaseOut((t - BaseStart) / BaseLength)
            + r.healthBonus * EaseOut((t - healthIn) / CountLength)
            + (c.firstClear != null ? r.firstClearBonus * EaseOut((t - firstIn) / CountLength) : 0f)
            + (c.wisdom != null ? r.wisdomBonus * EaseOut((t - wisdomIn) / CountLength) : 0f);
        SetText(c.total, "+" + Mathf.Max(0, Mathf.RoundToInt(total)) + " EXP");
        bool penalty = r.healthBonus < 0 && t >= healthIn && t < healthIn + 500f;
        c.total.color = penalty ? Penalty : ExpGreen;
        float swell = Mathf.Max(c.health != null ? Swell(t - healthIn) : 0f, c.firstClear != null ? Swell(t - firstIn) : 0f, c.wisdom != null ? Swell(t - wisdomIn) : 0f);
        Holder(c.total).localScale = Vector3.one * (1f + 0.15f * swell);

        if (c.health != null) PopupAt(c.health, t - HealthAt);
        if (c.firstClear != null) PopupAt(c.firstClear, t - firstAt);
        if (c.wisdom != null) PopupAt(c.wisdom, t - wisdomAt);

        // the bar: base and Garden Health together from the fill, then the First Clear and the Wisdom Leaf bonuses from when
        // they land, each
        // spinning like a wheel over its own FillTime: a steady speed on every level, braking only at its end (Spin)
        int level = r.oldLevel, exp = r.oldExp;
        if (t >= fillAt)
            Spin(c.fillFrom, c.fillTo, r.oldLevel, r.oldExp, c.fillLevel, c.fillExp, (t - fillAt) / c.fillTime, out level, out exp);
        if (c.firstClear != null && t >= firstIn)
            Spin(c.fillTo, c.firstTo, c.fillLevel, c.fillExp, c.firstLevel, c.firstExp, (t - firstIn) / c.firstTime, out level, out exp);
        if (c.wisdom != null && t >= wisdomIn)
            Spin(c.firstTo, c.wisdomTo, c.firstLevel, c.firstExp, c.wisdomLevel, c.wisdomExp, (t - wisdomIn) / c.wisdomTime, out level, out exp);
        if (level >= PlantLevelCurve.MaxLevel) c.bar.Set(1f, "MAX");
        else
        {
            int need = PlantLevelCurve.ExpForNextLevel(level);
            c.bar.Set(exp / (float)need, exp + " / " + need);
        }
        SetText(c.levelText, "Level " + level);
        c.levelText.color = level > r.oldLevel ? Gold : Cream;

        // LEVEL UP!, popping again at each level crossed, x2 from the second
        int crossed = 0;
        foreach (float at in c.levelUps) if (t >= at) crossed++;
        if (crossed == 0) Pop(c.levelUp, c.levelUpGroup, c.levelUpRest, -1f);
        else
        {
            SetText(c.levelUpText, crossed == 1 ? "LEVEL UP!" : "LEVEL UP! x" + crossed);
            Pop(c.levelUp, c.levelUpGroup, c.levelUpRest, t - c.levelUps[crossed - 1]);
        }

        if (c.growth != null) Pop(c.growth, c.growthGroup, c.growthRest, t - growthAt);
    }

    // the total swelling to 115% and back over 250 ms (times PopupPace) as a bonus counts in
    private static float Swell(float u)
    {
        u /= PopupPace;
        return u < 0f || u > 250f ? 0f : Mathf.Sin(Mathf.PI * u / 250f);
    }

    // a bonus popup: fading in over 200 while rising 8, full until 650, then over 180 (ease in) rising 26 into the
    // total, shrinking to 65% and fading out; every time here times PopupPace
    private static void PopupAt(Popup p, float u)
    {
        u /= PopupPace;
        if (u < 0f || u >= 830f)
        {
            p.group.alpha = 0f;
            return;
        }
        if (u < 200f)
        {
            float k = u / 200f;
            p.group.alpha = k;
            p.rect.anchoredPosition = p.rest + new Vector2(0f, -8f * (1f - k));
            p.rect.localScale = Vector3.one;
        }
        else if (u < 650f)
        {
            p.group.alpha = 1f;
            p.rect.anchoredPosition = p.rest;
            p.rect.localScale = Vector3.one;
        }
        else
        {
            float k = EaseIn((u - 650f) / 180f);
            p.group.alpha = 1f - k;
            p.rect.anchoredPosition = p.rest + new Vector2(0f, 26f * k);
            p.rect.localScale = Vector3.one * Mathf.Lerp(1f, 0.65f, k);
        }
    }
}
