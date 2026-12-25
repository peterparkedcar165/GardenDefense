using UnityEngine;

// every sprite and colour the Skill Tree screen's look adds (2026-11-24, Tommy's pixel kit), next to
// the kit pieces it borrows from InsectShowcaseStyle (panel, shine, seam, strips, bars, font) and
// PlantInfoPanelStyle (skill frames, plant bar portrait, padlock, sun, pips). lives at
// Resources/SkillTreeStyle.asset so tuning it in the inspector changes the screen the next time it
// opens. the screen's layout (where every plant row, text, node and button sits) is the scene's and the
// prefabs'; this only dresses it. 1 art pixel = 2 canvas units
[CreateAssetMenu(fileName = "SkillTreeStyle", menuName = "Scriptable Objects/Skill Tree Style")]
public class SkillTreeStyle : ScriptableObject
{
    private static SkillTreeStyle _instance;
    public static SkillTreeStyle Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<SkillTreeStyle>("SkillTreeStyle");
            if (_instance == null) _instance = CreateInstance<SkillTreeStyle>();
            return _instance;
        }
    }

    [Header("Sprites")]
    [Tooltip("1 by 1 white: the vine links between nodes, a node's window, the dimming over a locked node")]
    public Sprite white;
    [Tooltip("40 by 40, the round 6 locked skill vines: over a locked node's frame")]
    public Sprite vinesSquare;
    [Tooltip("a node whose stat is attack range shows this (the other stat icons come from InsectShowcaseStyle)")]
    public Sprite attackRange;

    [Header("Screen")]
    [Tooltip("the board behind everything, panel_base with its shine (proposal: the kit previews' dark slate, a little green)")]
    public Color board = Hex("#26302B");
    [Tooltip("the box around Unspent Points, Confirm and Reset (proposal: the neutral fertilizer card's earthy brown)")]
    public Color dock = Hex("#7A5230");
    [Tooltip("the scroll bars' track and handle")]
    public Color scrollTrack = Hex("#161C19");
    public Color scrollHandle = Hex("#C8A070");
    [Tooltip("Reset's plank (Confirm uses the game controls' green Start colours)")]
    public GameControlsStyle.ButtonColors resetPlank = new GameControlsStyle.ButtonColors(
        Hex("#D0583A"), Hex("#EE7C5C"), Hex("#A8402A"), Hex("#FFF1E8"), Hex("#4E170C"));

    [Header("Plant cards")]
    [Tooltip("the card (Tommy, 2026-11-27, Downloads/gd_wood_skill_panel): greyscale wood, tinted with the plant's element panel colour, Tiled (borders 47 47 71 48)")]
    public Sprite woodPanel;
    [Tooltip("the card's gold corners and leaves, over the wood, untinted")]
    public Sprite woodPanelTrim;
    [Tooltip("the name plate on the card's top border: its fill, greyscale, tinted (borders 44 32 14 15)")]
    public Sprite namePlate;
    [Tooltip("the name plate's gold rim, stamps and vines, untinted")]
    public Sprite namePlateTrim;
    [Tooltip("the name plate's fill: the element's panel colour times this (proposal: Tommy's original browns, plate #422921 to panel #A97350, about 0.4)")]
    [Range(0f, 1f)] public float namePlateShade = 0.4f;
    [Tooltip("the Exp bar's fill (proposal: the wave timer's blue)")]
    public Color expFill = Hex("#4FC3F7");
    [Tooltip("the number of points a plant can spend, and the Level number, when above 0")]
    public Color points = Hex("#FFD84A");
    [Tooltip("the word Points, and a plant's points at 0")]
    public Color mutedText = Hex("#D2BC9C");

    [Header("Nodes")]
    [Tooltip("the window in a node's vine frame, by state. one that can be picked takes its plant's portrait backdrop colour")]
    public Color windowLocked = Hex("#3A3A3A");
    public Color windowPending = Hex("#A8ECFF");
    public Color windowConfirmed = Hex("#FFE38A");
    [Tooltip("the rank under a node, by state")]
    public Color rankLocked = Hex("#9C9C9C");
    public Color rankAvailable = Hex("#FFF1D6");
    public Color rankPending = Hex("#33E6FF");
    public Color rankConfirmed = Hex("#FFD84A");
    [Tooltip("the 1 pixel shadow under the ranks and the outline round the links")]
    public Color outline = Hex("#1A1208");
    [Tooltip("no longer used (2026-11-25): a locked node's icon is darkened with " +
        "PlantInfoPanelStyle.lockedSlotTint, like a locked plant slot, instead of this black over them")]
    [Range(0f, 1f)] public float lockedDim = 0.58f;

    [Header("Links between nodes (2 art px wide with a 1 px outline)")]
    [Tooltip("a link into a node that can be picked, is picked or is bought (the round 6 vines' green)")]
    public Color linkLit = Hex("#8FD25C");
    [Tooltip("a link into a node still locked")]
    public Color linkDark = Hex("#4E5A50");

    [Header("Plant Growth roots screen")]
    [Tooltip("how far one wheel notch scrolls the ground up or down, canvas units. 42 is how Tommy's 5000 really scrolled (2026-12-24): the wheel " +
        "was read as 120 a notch while the Input System gives 1, so every setting moved 120 times less; 100, 200 and 800 before it were 1, 2 and 7")]
    public float soilScrollPerNotch = 42f;
    [Tooltip("how far one wheel notch scrolls the plant row sideways, canvas units; it scrolls round and round when the row loops (a card's slot is 184; " +
        "Tommy, 2026-12-24: the wheel scrolls it again; 920, a row of 5, proposal: his 5000 was for the straight row and would spin a loop nearly twice a notch)")]
    public float rowScrollPerNotch = 920f;

    public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
}
