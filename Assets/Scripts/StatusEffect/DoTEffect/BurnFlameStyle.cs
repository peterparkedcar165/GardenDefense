using UnityEngine;

// the flames on whatever burns (Tommy, 2027-01-01, GD - Burn Flame Prompt: the numbers from the bars of his page, "perfect as they
// are"). BurnFlames reads it. lives at Resources/BurnFlameStyle.asset; everything on it changes live while playing, the number of
// flames and the oval from the next Burn on. pixels are 64 a tile
[CreateAssetMenu(fileName = "BurnFlameStyle", menuName = "Scriptable Objects/Burn Flame Style")]
public class BurnFlameStyle : ScriptableObject
{
    private static BurnFlameStyle _instance;
    public static BurnFlameStyle Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<BurnFlameStyle>("BurnFlameStyle");
            if (_instance == null) _instance = CreateInstance<BurnFlameStyle>();
            return _instance;
        }
    }

    [Tooltip("unlit, as the embers before them were, so they are as bright at night")]
    public Material material;

    [Header("How many")]
    [Tooltip("flames a second on a target whose drawn width and height add up to For Pixels. a smaller one gets fewer, a bigger one more")]
    public float flamesASecond = 10f;
    public float forPixels = 110f;

    [Header("Each flame")]
    [Tooltip("seconds it lasts")]
    public float seconds = 1f;
    [Tooltip("how far up it goes in that time, in pixels, at an even speed")]
    public float rise = 14f;
    [Tooltip("its size, 1 = its 32 pixel picture, and how much bigger or smaller than that it may be (0.6 = 60%)")]
    public float size = 0.65f;
    public float sizeVariation = 0.6f;
    [Tooltip("how much of its size is left at the end")]
    public float sizeAtEnd = 0.35f;
    [Tooltip("the first part of its time, over which it fades in, and the last part, over which it fades out")]
    public float fadeIn = 0.15f;
    public float fadeOut = 0.2f;
    [Tooltip("seconds each of its 9 frames shows")]
    public float frameSeconds = 0.13f;

    [Header("Where they start")]
    [Tooltip("the oval on the target's middle, as a part of its drawn width and height")]
    public float ovalWidth = 0.9f;
    public float ovalHeight = 0.8f;
    [Tooltip("how much of the oval's middle stays clear")]
    public float clearMiddle = 0.1f;
}
