using UnityEngine;

// the thin line round every plant and insect on the map: its colours, how wide it is and how strong (Tommy, 2026-12-27, GD - Friend
// and Foe Outlines Prompt; the numbers are those of the page he picked it on, "like this is what i want": plants and insects, green,
// bright red, 1 px, 60%). FriendFoeOutlines reads it. lives at Resources/FriendFoeOutlineStyle.asset; everything on it changes live
// while playing
[CreateAssetMenu(fileName = "FriendFoeOutlineStyle", menuName = "Scriptable Objects/Friend And Foe Outline Style")]
public class FriendFoeOutlineStyle : ScriptableObject
{
    private static FriendFoeOutlineStyle _instance;
    public static FriendFoeOutlineStyle Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<FriendFoeOutlineStyle>("FriendFoeOutlineStyle");
            if (_instance == null) _instance = CreateInstance<FriendFoeOutlineStyle>();
            return _instance;
        }
    }

    [Tooltip("off: no lines at all, at once and while playing (to see what they cost). a player has a switch of their own for them, " +
        "Settings > Accessibility > Friend and foe outlines")]
    public bool on = true;
    [Tooltip("GardenDefense/FriendFoeOutline")]
    public Shader shader;

    [Header("Colours")]
    [Tooltip("plants, and insects that fight for the garden")]
    public Color friend = new Color32(0x8F, 0xE3, 0x6B, 255);
    [Tooltip("insects that attack it")]
    public Color foe = new Color32(0xFF, 0x30, 0x30, 255);
    [Tooltip("the same two while Colour-blind friendly colours is on: the blue and the orange of its health bars (a proposal of the prompt)")]
    public Color friendColourBlind = new Color32(0x56, 0xB4, 0xE9, 255);
    public Color foeColourBlind = new Color32(0xD5, 0x5E, 0x00, 255);

    [Header("The line")]
    [Tooltip("how wide it is, in pixels of the map (64 to a tile), the same round every body whatever the size of its art. drawn in " +
        "whole pixels of the screen, at least one")]
    [Range(0.5f, 4f)] public float thickness = 1f;
    [Tooltip("how strong it is; a body that fades takes it along")]
    [Range(0f, 1f)] public float strength = 0.6f;
    [Tooltip("only what a body's art draws at least this solid (of 255) counts as body: a shadow drawn into the art is see through and " +
        "gets no line. for painted insects and plants it is read once a level")]
    [Range(1f, 255f)] public float bodyAlpha = 200f;

    public Color Friend => GameSettings.ColourBlind ? friendColourBlind : friend;
    public Color Foe => GameSettings.ColourBlind ? foeColourBlind : foe;
    // the shader is here and this graphics card can draw it
    public bool Ready => shader != null && shader.isSupported;
}
