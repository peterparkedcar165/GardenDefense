using UnityEngine;

// the big menu panel's own sprites (Tommy, 2026-11-30, GD - Settings Menu Prompt), loaded from Resources/MenuPanelStyle:
// his frame and its fill tile, and the kit pieces the settings rows use that no other style holds. the settings menu and
// the nursery are drawn with it (MenuPanel)
[CreateAssetMenu(fileName = "MenuPanelStyle", menuName = "Garden Defense/Menu Panel Style")]
public class MenuPanelStyle : ScriptableObject
{
    [Tooltip("Tommy's frame with the middle cut out, 1 art pixel = 1 unit, borders 125 125 135 135, drawn tiled")]
    public Sprite border;
    [Tooltip("the seamless inside, drawn tiled 61 in from every side, behind the border")]
    public Sprite fillTile;
    [Tooltip("InfoPanel slot: a toggle's box, tinted, 2x")]
    public Sprite slot;
    [Tooltip("InfoPanel arrow_button and its pressed look: a selector's arrows, 2x")]
    public Sprite arrowButton;
    public Sprite arrowButtonPressed;
    public Sprite glyphLeft;
    public Sprite glyphRight;
    [Tooltip("Shaders/ScreenBrightness: the Brightness setting's overlay (held here so builds keep it)")]
    public Shader brightnessShader;
    [Tooltip("the money's icon, Pollen (Tommy, 2026-11-30, GD - Nursery Prompt): 16 px, drawn 32 in the wallet, 24 on buttons")]
    public Sprite pollen;
    [Tooltip("the premium money's icon, Shining Petals: imported for later, nothing uses it yet")]
    public Sprite shiningPetal;

    private static MenuPanelStyle _instance;

    public static MenuPanelStyle Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<MenuPanelStyle>("MenuPanelStyle");
            if (_instance == null) _instance = CreateInstance<MenuPanelStyle>();
            return _instance;
        }
    }
}
