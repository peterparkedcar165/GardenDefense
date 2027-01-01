using UnityEngine;

// every sprite, colour and timing of the plant info panel that isn't per element, shared by the
// panel (PlantUpgradeUI) and its buttons (PixelButton). lives at Resources/PlantInfoPanelStyle.asset
// so tuning it in the inspector changes the panel at once. spec: Downloads\gd_plant_info_panel\README.md
// (and Downloads\gd_upgrade_pips for the pips). the per element colours (panel, text shadow,
// portrait) are in PlantData next to the other element colours
[CreateAssetMenu(fileName = "PlantInfoPanelStyle", menuName = "Scriptable Objects/Plant Info Panel Style")]
public class PlantInfoPanelStyle : ScriptableObject
{
    private static PlantInfoPanelStyle _instance;
    public static PlantInfoPanelStyle Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<PlantInfoPanelStyle>("PlantInfoPanelStyle");
            if (_instance == null) _instance = CreateInstance<PlantInfoPanelStyle>();
            return _instance;
        }
    }

    [System.Serializable]
    public struct ButtonLook
    {
        public Color face;
        public Color text;
        [Tooltip("the 1 pixel shadow under the text and glyphs. alpha 0: no shadow")]
        public Color shadow;
        public Color sun;
        [Tooltip("off hides the sun glyph (max)")]
        public bool showSun;

        public ButtonLook(string face, string text, string shadow, string sun, bool showSun = true)
        {
            this.face = Hex(face);
            this.text = Hex(text);
            this.shadow = string.IsNullOrEmpty(shadow) ? Color.clear : Hex(shadow);
            this.sun = Hex(sun);
            this.showSun = showSun;
        }
    }

    [System.Serializable]
    public struct SkillFrame
    {
        public ElementalType element;
        [Tooltip("the 40 by 40 vine frame (Downloads\\gd_skill_frames)")]
        public Sprite frame;
        [Tooltip("shown in the frame when the plant's PlantData has no skill icon")]
        public Sprite fallbackIcon;
    }

    [Header("Tooltips")]
    [Tooltip("Tommy's flower frame (2026-11-26, ui_frame_flowers): every tooltip panel wears it, drawn as is, its " +
        "corners kept and its edges and inside repeated (TooltipFrameLook). empty: the panels keep their old look")]
    public Sprite tooltipFrame;
    [Tooltip("the same frame with no inside (ui_frame_flowers_hollow), drawn as is over tooltipInterior on the panels " +
        "whose inside takes a colour: the info panel's tooltips, in the element's colour (Tommy, 2026-11-26)")]
    public Sprite tooltipFrameHollow;
    [Tooltip("the frame's inside alone (ui_frame_flowers_interior), in the info panel wood's grey (148), tinted")]
    public Sprite tooltipInterior;

    [Header("Portrait frame (Tommy, 2026-11-26, Sprites/UI/PortraitFrame) and the vine mulch slots")]
    [Tooltip("the plant portraits' frame, 80 by 80 with an 8 px band and a clear 64 px opening: its grey wood band " +
        "(ui_frame_portrait_80_base_grey), tinted with the element's colour (PortraitFrameLook), on the info panel and " +
        "the loadout screen's plant tooltip")]
    public Sprite portraitFrameBand;
    [Tooltip("its gold corner brackets (ui_frame_portrait_80_trim), drawn over the band as they are")]
    public Sprite portraitFrameTrim;
    [Tooltip("the backdrop in the opening, behind the plant (portrait_backdrop_64: the old backdrop's four greys at 64 " +
        "px), tinted with the element's backdrop colour")]
    [UnityEngine.Serialization.FormerlySerializedAs("portraitInterior")]
    public Sprite portraitBackdrop;
    [Tooltip("the mulch slots' frame, the player's and a plant's (ui_frame_vines_square_original): its own colours, " +
        "stretched to the slot (Tommy's choice over changing the slot sizes)")]
    public Sprite mulchSlotFrame;

    [Header("Text")]
    [Tooltip("name, stats, path labels and \"Mulches\". the shadow under them is the element's (PlantData.ElementTextShadowColor)")]
    public Color text = Hex("#FFF1D6");
    [Tooltip("the numbers on the bars, with a 1 pixel outline")]
    public Color barText = Color.white;
    public Color barOutline = Hex("#141414");

    [Header("Pips (path colours are Tommy's)")]
    public Sprite pipEmpty;
    public Sprite pipNext;
    public Sprite pipFilled;
    public Sprite pipMax;
    public Color pathAttack = Hex("#5ED45E");
    public Color pathPassive = Hex("#FFD84A");
    public Color pathSkill = Hex("#33E6FF");
    [Tooltip("seconds for one pulse of the next buyable pip")]
    public float nextPulseSeconds = 1.2f;
    [Range(0f, 1f)] public float nextPulseMin = 0.45f;
    [Range(0f, 1f)] public float nextPulseMax = 1f;
    [Tooltip("a path that isn't unlocked yet shows its empty pips at this alpha")]
    [Range(0f, 1f)] public float lockedPathAlpha = 0.55f;
    [Tooltip("pips only reached through a temporary level bonus show filled at this alpha")]
    [Range(0f, 1f)] public float bonusPipAlpha = 0.35f;
    [Tooltip("seconds a just bought pip shows the max sprite")]
    public float buyFlashSeconds = 0.2f;
    [Tooltip("optional: at 5/5 the max pips breathe instead of staying solid")]
    public bool breatheMax = false;
    public float maxBreathSeconds = 1.4f;
    [Range(0f, 1f)] public float maxBreathMin = 0.55f;

    [Header("Buttons")]
    public Sprite button;
    public Sprite buttonPressed;
    [Tooltip("the 7 by 7 sun after a price drawn in code (the mulch Sell popup), tinted with the look's sun colour")]
    public Sprite sunGlyph;
    [Tooltip("Tommy's grass button (2026-12-29, button_slim_base): the whole button in greys, tinted with the state's face colour, for " +
        "the Attack, Special and Skill upgrade buttons and the others like them (the targeting button, Plant Growth's planks). " +
        "it repeats to any size (always Tiled), so the size is upgradeButtonSize, not the sprite's")]
    public Sprite upgradeButton;
    [Tooltip("its highlights (button_slim_trim), see-through white, drawn over it untinted")]
    public Sprite upgradeButtonTrim;
    [Tooltip("art pixels: an upgrade button's size; the others like it take its height")]
    public Vector2Int upgradeButtonSize = new Vector2Int(56, 19);
    [Tooltip("the upgrade and targeting buttons' own colours (Tommy, 2026-12-29, GD - Grass Buttons Prompt); at 5/5 they take max")]
    public ButtonLook upgradeNormal = new ButtonLook("#C68245", "#FFF6E2", "#44260F", "#FFC939");
    public ButtonLook upgradeHover = new ButtonLook("#E5A05F", "#FFF6E2", "#44260F", "#FFC939");
    public ButtonLook upgradePressed = new ButtonLook("#A06431", "#FFF6E2", "#44260F", "#FFC939");
    [Tooltip("the game controls' locked grey")]
    public ButtonLook upgradeLocked = new ButtonLook("#838D7A", "#D3D8CC", "#2A3024", "#9B9B9B");
    [Tooltip("can buy")]
    public ButtonLook normal = new ButtonLook("#FFB973", "#FFF1D6", "#4A2814", "#FFC939");
    [Tooltip("pointer over")]
    public ButtonLook hover = new ButtonLook("#FFDBA2", "#FFF1D6", "#4A2814", "#FFC939");
    [Tooltip("pointer down, with the pressed sprite")]
    public ButtonLook pressed = new ButtonLook("#FFB973", "#FFF1D6", "#4A2814", "#FFC939");
    [Tooltip("a blue side button (the Iris's Protect, Tommy, 2027-01-01). the speed button's blues, Claude's pick")]
    public ButtonLook blueNormal = new ButtonLook("#4CA6EB", "#F0FAFF", "#183A66", "#FFC939");
    public ButtonLook blueHover = new ButtonLook("#77C8FF", "#F0FAFF", "#183A66", "#FFC939");
    public ButtonLook bluePressed = new ButtonLook("#3784C6", "#F0FAFF", "#183A66", "#FFC939");
    [Tooltip("a purple side button (Relocate, Tommy, 2027-01-01: \"purple like the darkness color\"). lighter than Darkness's #6A5ACD, " +
        "as the button's grey art darkens it to about that")]
    public ButtonLook purpleNormal = new ButtonLook("#A68DFF", "#F6F1FF", "#2A2152", "#FFC939");
    public ButtonLook purpleHover = new ButtonLook("#C9B8FF", "#F6F1FF", "#2A2152", "#FFC939");
    public ButtonLook purplePressed = new ButtonLook("#8F78E6", "#F6F1FF", "#2A2152", "#FFC939");
    [Tooltip("path not unlocked yet, or can't afford")]
    public ButtonLook locked = new ButtonLook("#8D8D8D", "#9C9C9C", "#3A3A3A", "#9B9B9B");
    [Tooltip("path at 5/5")]
    public ButtonLook max = new ButtonLook("#E5E5E5", "#D0D0D0", "", "#9B9B9B", false);

    [Header("Skill")]
    [Tooltip("the per element vine frames (no longer drawn) and the icon each element shows when its plant has no skill icon")]
    public SkillFrame[] skillFrames;
    [Tooltip("the skill frame (Tommy, 2026-11-25): 46 by 46 greyscale wood, tinted with the element's panel colour")]
    public Sprite skillFrameBase;
    [Tooltip("its gold trim and the dark 33 by 33 window, untinted, drawn over the wood; the icon goes over both")]
    public Sprite skillFrameTrim;
    [Tooltip("darkens the skill icon while it recharges or is silenced")]
    public Color cooldownOverlay = new Color(0f, 0f, 0f, 0.55f);

    [Header("Locked skill (round 6): vines and a padlock over the Skill strip and the skill square")]
    public Color lockedVines = Hex("#8FD25C");
    [Tooltip("while the pointer is over the Skill strip")]
    public Color lockedVinesHover = Hex("#A5DB7C");
    [Tooltip("the padlocks and the unlock price. while the unlock can't be afforded the price and the sun take " +
        "the locked button look's text and sun colours; otherwise the sun is the normal look's")]
    public Color lockedText = Hex("#FFF1D6");
    public Color lockedTextHover = Color.white;
    [Tooltip("Tommy's padlock (2026-11-25, 22 by 26, drawn in its own colours), every padlock in the game: a locked " +
        "skill (the Skill strip, the skill square, the skill tree's locked nodes), the loadout's plants not unlocked " +
        "yet, and locked or empty slots (Current Loadout, the plant bar). without it they fall back to slotPadlock")]
    public Sprite skillPadlock;
    [Tooltip("the padlock's tint on a locked skill, a little dim so the pointer over it can brighten it " +
        "(lockedPadlockHover). elsewhere it's shown as drawn")]
    public Color lockedPadlock = Hex("#E6E6E6");
    public Color lockedPadlockHover = Color.white;

    public Sprite Padlock => skillPadlock != null ? skillPadlock : slotPadlock;
    public Color PadlockColor(bool hover) =>
        skillPadlock == null ? (hover ? lockedTextHover : lockedText) : hover ? lockedPadlockHover : lockedPadlock;

    [Header("Plant slots: the squares of the loadout screen and the plant bar (Tommy, 2026-11-22)")]
    [Tooltip("the bevel frame the plant bar's buttons use (portrait_bevel_grey)")]
    public Sprite slotFrame;
    [Tooltip("the backdrop in the frame's window (portrait_backdrop_grey)")]
    public Sprite slotBackdrop;
    [Tooltip("the old padlock (padlock_x3, tinted with lockedText), only used while skillPadlock is empty")]
    public Sprite slotPadlock;
    [Tooltip("the plant card (Tommy, 2026-11-25), the loadout screen's plant squares and the plant bar's: 92 by 117 " +
        "greyscale wood, tinted with the plant's element panel colour (PlantCardLook)")]
    public Sprite plantCardBase;
    [Tooltip("its vines, gold corners, the dark plant window and the cost slot, untinted, drawn over the wood; the " +
        "plant goes over both")]
    public Sprite plantCardTrim;
    [Tooltip("frame and backdrop of a slot that isn't unlocked yet")]
    public Color lockedSlotTint = new Color(0.35f, 0.35f, 0.35f, 1f);
    [Tooltip("the whole plant bar square (backdrop, plant and frame) while its plant costs more Sun than the player has")]
    public Color unaffordableSlotTint = new Color(0.45f, 0.45f, 0.45f, 1f);

    [Header("Level bars (the colours the old temperature and oxygen bars had)")]
    public Color oxygen = Hex("#B2EBF2");
    public Color oxygenEmpty = Color.red;
    public Color temperatureCold = Color.cyan;
    public Color temperatureComfort = Color.green;
    public Color temperatureHot = new Color(1f, 0.5f, 0f);
    [Tooltip("the two marks on the temperature bar where the plant's comfort range starts and ends")]
    public Color comfortMark = Hex("#141414");

    public Color PathColor(int path) => path == 0 ? pathAttack : path == 1 ? pathPassive : pathSkill;

    public SkillFrame FrameFor(ElementalType element)
    {
        if (skillFrames != null)
        {
            foreach (SkillFrame f in skillFrames)
                if (f.element == element) return f;
            // neutral and anything without its own frame borrows the first one
            if (skillFrames.Length > 0) return skillFrames[0];
        }
        return default;
    }

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
}
