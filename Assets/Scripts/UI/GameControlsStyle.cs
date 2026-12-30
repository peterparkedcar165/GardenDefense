using UnityEngine;

// sprites and button colours of the game controls under the plant info panel (GameHUD,
// GameControlButton): the start, pause and resume button and the speed button. lives at
// Resources/GameControlsStyle.asset so tuning it in the inspector changes them in every level.
// spec: Downloads\gd_game_controls\README.md. the wave text, the countdown bar and its text keep
// their colours on their own objects in the Canvas prefab. layout: Bigger Planks (2026-11-21): two long
// buttons side by side, icon beside word, over a timer bar as wide as both, with the wave number at
// its left end and the countdown at its right end
[CreateAssetMenu(fileName = "GameControlsStyle", menuName = "Scriptable Objects/Game Controls Style")]
public class GameControlsStyle : ScriptableObject
{
    private static GameControlsStyle _instance;
    public static GameControlsStyle Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<GameControlsStyle>("GameControlsStyle");
            if (_instance == null) _instance = CreateInstance<GameControlsStyle>();
            return _instance;
        }
    }

    [System.Serializable]
    public struct ButtonColors
    {
        [Tooltip("tint of the greyscale button sprite while idle")]
        public Color face;
        [Tooltip("the label and the icon")]
        public Color text;
        [Tooltip("the copy 1 pixel under the label and the icon. about the face colour times 0.3 looks right")]
        public Color shadow;
        [Tooltip("the face's tint while hovered and while pressed (each state also has its own sprite)")]
        public Color faceHover;
        public Color facePressed;

        public ButtonColors(Color face, Color faceHover, Color facePressed, Color text, Color shadow)
        {
            this.face = face;
            this.faceHover = faceHover;
            this.facePressed = facePressed;
            this.text = text;
            this.shadow = shadow;
        }
    }

    [Header("Button sprites (Sprites/UI/GameControls)")]
    [Tooltip("Tommy's grass button (2026-12-29, button_slim_base): the whole button in greys, tinted with the state's colour, 54 by 40, " +
        "its corners kept (borders 10 8 10 8) and the rest repeated both ways and cut to the button (always Tiled, never " +
        "stretched). it has one look, so hover and pressed use the same sprites in their own colours")]
    public Sprite buttonIdle;
    [Tooltip("its highlights (button_slim_trim), see-through white, drawn over it untinted")]
    public Sprite buttonIdleShine;
    public Sprite buttonHover;
    public Sprite buttonHoverShine;
    [Tooltip("the icon and label drop 2 pixels while pressed")]
    public Sprite buttonPressed;
    public Sprite buttonPressedShine;
    [Tooltip("art pixels: every button's height, and the room at each end the word keeps clear of (the frame is 9 px " +
        "deep at the ends, 5 at the top and bottom)")]
    public int buttonHeight = 20;
    public int buttonSidePad = 20;

    [Header("Large button (the main menu's, Tommy 2026-11-25)")]
    [Tooltip("the large grass button (Tommy, 2026-12-29, button_full_base): the whole button in greys, tinted with the state's colour " +
        "like the slim one, 66 by 72, its corners kept (borders 16 13 16 13) and the rest repeated both ways")]
    public Sprite largeButton;
    [Tooltip("its highlights (button_full_trim), see-through white, drawn over it untinted")]
    public Sprite largeButtonTrim;
    [Tooltip("art pixels: its height, the narrowest it's drawn, the room at each end the word keeps clear of (the frame is " +
        "13 px deep), and the word's cap top (centred between the frame's edges, rows 7 to 23)")]
    public int largeButtonHeight = 31;
    public int largeButtonWidth = 119;
    public int largeButtonSidePad = 22;
    public int largeLabelTop = 12;

    [Header("Icons")]
    public Sprite playIcon;
    public Sprite pauseIcon;
    public Sprite speedIcon;

    [Header("Inside the buttons (art pixels from the button's top; everything 2 lower while pressed)")]
    [Tooltip("the icon, this gap, then the word: one group centred on the button by their drawn pixels")]
    public int iconGap = 6;
    [Tooltip("centred on the word's capitals (rows 6 to 12 of the 20 px button), like the speed icon: play and " +
        "pause are 9 px tall (play_small, pause_small; Tommy 2026-11-25: the 15 px ones were too big for the frame)")]
    public int playIconTop = 5;
    public int pauseIconTop = 5;
    public int speedIconTop = 5;
    [Tooltip("cap top of the word (Start, Pause, Resume, 1x, and every plank button's word)")]
    public int labelTop = 6;

    [Header("Timer")]
    [Tooltip("art pixels from each end of the timer bar to the drawn pixels of \"Wave 3/8\" (left) and " +
        "\"Next wave 24s\" (right)")]
    public int timerTextInset = 6;

    [Header("Button colours")]
    [Tooltip("before the first wave")]
    public ButtonColors start = new ButtonColors(
        new Color32(0x6C, 0xC6, 0x40, 0xFF), new Color32(0x8F, 0xE8, 0x58, 0xFF), new Color32(0x51, 0xA2, 0x30, 0xFF),
        new Color32(0xF4, 0xFF, 0xE6, 0xFF), new Color32(0x1E, 0x4A, 0x14, 0xFF));
    [Tooltip("while the game runs")]
    public ButtonColors pause = new ButtonColors(
        new Color32(0xF8, 0xB4, 0x2E, 0xFF), new Color32(0xFF, 0xCF, 0x4F, 0xFF), new Color32(0xCF, 0x8F, 0x1D, 0xFF),
        new Color32(0xFF, 0xFB, 0xE8, 0xFF), new Color32(0x5E, 0x3C, 0x06, 0xFF));
    [Tooltip("while paused")]
    public ButtonColors resume = new ButtonColors(
        new Color32(0x6C, 0xC6, 0x40, 0xFF), new Color32(0x8F, 0xE8, 0x58, 0xFF), new Color32(0x51, 0xA2, 0x30, 0xFF),
        new Color32(0xF4, 0xFF, 0xE6, 0xFF), new Color32(0x1E, 0x4A, 0x14, 0xFF));
    [Tooltip("a plank that leaves or undoes: the main menu's Exit (proposal: a brick red)")]
    public ButtonColors danger = new ButtonColors(
        new Color32(0xE5, 0x63, 0x42, 0xFF), new Color32(0xFF, 0x85, 0x63, 0xFF), new Color32(0xB9, 0x4A, 0x2F, 0xFF),
        new Color32(0xFF, 0xF1, 0xE8, 0xFF), new Color32(0x4E, 0x17, 0x0C, 0xFF));
    [Tooltip("a plank that can't be clicked: a locked level, Next with nothing picked (Tommy, 2026-11-25: grey, " +
        "not faded): a green grey since 2026-12-29 (GD - Grass Buttons Prompt)")]
    public ButtonColors locked = new ButtonColors(
        new Color32(0x83, 0x8D, 0x7A, 0xFF), new Color32(0x83, 0x8D, 0x7A, 0xFF), new Color32(0x83, 0x8D, 0x7A, 0xFF),
        new Color32(0xD3, 0xD8, 0xCC, 0xFF), new Color32(0x2A, 0x30, 0x24, 0xFF));
    [Tooltip("the speed button, always")]
    public ButtonColors speed = new ButtonColors(
        new Color32(0x4C, 0xA6, 0xEB, 0xFF), new Color32(0x77, 0xC8, 0xFF, 0xFF), new Color32(0x37, 0x84, 0xC6, 0xFF),
        new Color32(0xF0, 0xFA, 0xFF, 0xFF), new Color32(0x18, 0x3A, 0x66, 0xFF));
    [Tooltip("the Auto Cast button while on (Tommy, 2026-12-24, GD - Auto Cast Prompt: lit green; the Start button's greens)")]
    public ButtonColors autoOn = new ButtonColors(
        new Color32(0x6C, 0xC6, 0x40, 0xFF), new Color32(0x8F, 0xE8, 0x58, 0xFF), new Color32(0x51, 0xA2, 0x30, 0xFF),
        new Color32(0xF4, 0xFF, 0xE6, 0xFF), new Color32(0x1E, 0x4A, 0x14, 0xFF));
    [Tooltip("the Auto Cast button while off: dim (the prompt), a dark green with greyed words (proposal)")]
    public ButtonColors autoOff = new ButtonColors(
        new Color32(0x4E, 0x6B, 0x45, 0xFF), new Color32(0x62, 0x86, 0x56, 0xFF), new Color32(0x3E, 0x56, 0x37, 0xFF),
        new Color32(0xB4, 0xC4, 0xAA, 0xFF), new Color32(0x1A, 0x26, 0x17, 0xFF));

    [Header("The main menu's and the level select's old look (Tommy, 2026-12-29)")]
    [Tooltip("his medium button (ui_button_medium_base, 83 by 20): the level select's planks, greyscale wood tinted with the button's " +
        "colour, its 20 px ends kept and the plain middle stretched")]
    public Sprite menuButton;
    [Tooltip("its gold trim (ui_button_medium_trim), drawn over the wood untinted")]
    public Sprite menuButtonTrim;
    [Tooltip("his large leafy button (ui_button_leafy_large_base, 119 by 31): the main menu's planks, its 25 px leafy ends kept and " +
        "the middle repeated")]
    public Sprite menuLargeButton;
    [Tooltip("its gold border and vines (ui_button_leafy_large_trim), drawn over the wood untinted")]
    public Sprite menuLargeButtonTrim;
    [Tooltip("the main menu's Play, in the colours from before the grass button")]
    public ButtonColors menuStart = new ButtonColors(
        new Color32(0x62, 0xB8, 0x3C, 0xFF), new Color32(0x94, 0xDC, 0x5A, 0xFF), new Color32(0x42, 0x90, 0x2A, 0xFF),
        new Color32(0xF4, 0xFF, 0xE6, 0xFF), new Color32(0x1E, 0x4A, 0x14, 0xFF));
    [Tooltip("the main menu's other buttons and the level select's Test, in the colours from before the grass button")]
    public ButtonColors menuPause = new ButtonColors(
        new Color32(0xF0, 0xB4, 0x2A, 0xFF), new Color32(0xFF, 0xD8, 0x4A, 0xFF), new Color32(0xC8, 0x8A, 0x18, 0xFF),
        new Color32(0xFF, 0xFB, 0xE8, 0xFF), new Color32(0x5E, 0x3C, 0x06, 0xFF));
    [Tooltip("the main menu's Exit, in the colours from before the grass button")]
    public ButtonColors menuDanger = new ButtonColors(
        new Color32(0xD0, 0x58, 0x3A, 0xFF), new Color32(0xEE, 0x7C, 0x5C, 0xFF), new Color32(0xA8, 0x40, 0x2A, 0xFF),
        new Color32(0xFF, 0xF1, 0xE8, 0xFF), new Color32(0x4E, 0x17, 0x0C, 0xFF));
    [Tooltip("a locked level, in the colours from before the grass button")]
    public ButtonColors menuLocked = new ButtonColors(
        new Color32(0x8D, 0x8D, 0x8D, 0xFF), new Color32(0x8D, 0x8D, 0x8D, 0xFF), new Color32(0x8D, 0x8D, 0x8D, 0xFF),
        new Color32(0xC8, 0xC8, 0xC8, 0xFF), new Color32(0x3A, 0x3A, 0x3A, 0xFF));
}
