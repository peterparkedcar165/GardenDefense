using UnityEngine;

// what the water shows and how (Tommy, 2026-12-27, GD - Water Reflections Prompt: "medium strength, something even softer than
// soft ripples, sky on, no moon during night time, but perhaps stars", then "let's keep it still"). the numbers are those of the
// page he picked it on, at Medium, Still and Sky on; one pixel is a 64th of a tile. WaterReflections reads it. lives at
// Resources/WaterReflectionStyle.asset; every number changes live while playing, but for how many stars there are and which
// tiles are never mirrored (those are read as the level starts), and a plant's shadow (read as a plant gets its tile)
[CreateAssetMenu(fileName = "WaterReflectionStyle", menuName = "Scriptable Objects/Water Reflection Style")]
public class WaterReflectionStyle : ScriptableObject
{
    private static WaterReflectionStyle _instance;
    public static WaterReflectionStyle Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<WaterReflectionStyle>("WaterReflectionStyle");
            if (_instance == null) _instance = CreateInstance<WaterReflectionStyle>();
            return _instance;
        }
    }

    // a water sheet's flat colours: what stands by the water and the clouds show only on these
    [System.Serializable]
    public class FlatWater
    {
        [Tooltip("the colour most of the water has; every reflection is partly this colour")]
        public Color main = new Color32(0x2C, 0xA6, 0xB2, 255);
        public Color second = new Color32(0x1E, 0x80, 0x9E, 255);
        public Color third = new Color32(0x14, 0x70, 0x96, 255);
        [Tooltip("how far off one of them a pixel may be, of 255: more for a sheet that is imported compressed")]
        [Range(0f, 40f)] public float reach = 3f;
    }

    [Tooltip("off: the water as it was before, with nothing in it, at once and while playing (to see what it costs)")]
    public bool on = true;

    [Header("Shaders")]
    [Tooltip("GardenDefense/WaterSurface, worn by the level's Water map: the clouds, and the mark on the flat water")]
    public Shader surfaceShader;
    [Tooltip("GardenDefense/WaterReflection, a mirrored plant, insect or obstacle")]
    public Shader reflectionShader;
    [Tooltip("GardenDefense/WaterStar")]
    public Shader starShader;
    [Tooltip("GardenDefense/WaterMarkClear, takes the mark off again")]
    public Shader clearShader;

    [Header("Water (not the bank, the shore's light edge or the glints)")]
    [Tooltip("the day, night and desert sheets, all with the same flat colours")]
    public FlatWater water = new FlatWater();
    [Tooltip("the cave's")]
    public FlatWater caveWater = new FlatWater
    {
        main = new Color32(0x52, 0xD2, 0xFF, 255), second = new Color32(0x41, 0xB2, 0xE3, 255),
        third = new Color32(0x41, 0xB2, 0xE3, 255), reach = 14f
    };

    [Header("Reflections")]
    [Tooltip("how strong they are (Tommy: medium)")]
    [Range(0f, 1f)] public float strength = 0.5f;
    [Tooltip("how much of the water's own colour is in them")]
    [Range(0f, 1f)] public float waterInThem = 0.28f;
    [Tooltip("the four even steps they fade in further down, as shares of the strength; the last one goes on")]
    public Vector4 steps = new Vector4(1f, 0.85f, 0.65f, 0.4f);
    [Tooltip("pixels under the feet the four steps take")]
    [Min(4f)] public float fadePixels = 66f;
    [Tooltip("the same for a tree, or whatever else is more than a tile high")]
    [Min(4f)] public float tallFadePixels = 128f;
    [Tooltip("an obstacle's own shadow is drawn into its sprite, see through: pixels under this alpha (of 255) aren't mirrored")]
    [Range(0f, 255f)] public float obstacleAlpha = 200f;
    [Tooltip("how many pixels over the lowest pixel drawn of a plant it turns over (Claude's number): a plant's base is round, its " +
        "front reaches a little lower than where it stands. the Waterlily and the Poison Shroom have their own line (GroundLine)")]
    [Range(0f, 10f)] public float plantRise = 2f;
    [Tooltip("tiles on an obstacle map that aren't mirrored: cliffs, and the pole of a lamp whose light is a tile of its own")]
    public Sprite[] neverMirrored = new Sprite[0];

    [Header("The shadow of a plant that stands on water")]
    [Tooltip("its round ground shadow, as a share of what it has on the ground: the water shows its reflection in the same place " +
        "(Tommy, 2026-12-28: half as strong). read as a plant is planted, moved or revived")]
    [Range(0f, 1f)] public float plantShadow = 0.5f;

    [Header("Clouds (day and desert levels; their shapes, number and drift are the cloud shadows', CloudShadowStyle)")]
    [Range(0f, 1f)] public float clouds = 0.3f;

    [Header("Stars (night levels)")]
    [Tooltip("about how many to a water tile, and how many of them lie in its middle, where a single puddle has its water")]
    [Range(0, 40)] public int stars = 8;
    [Range(0, 40)] public int starsInMiddle = 4;
    public Color starColour = new Color32(0xCF, 0xE0, 0xFF, 255);
    public Color brightStarColour = Color.white;
    [Tooltip("seconds from nothing to its brightest and back, each star its own between the two (Claude's numbers)")]
    [Min(0.5f)] public float shortestTwinkle = 3f;
    [Min(0.5f)] public float longestTwinkle = 9f;
    [Tooltip("pixels: a star that a body or its reflection comes this close to fades out, and in again after it")]
    [Range(0f, 32f)] public float starDistance = 4f;
    [Tooltip("seconds that takes")]
    [Min(0.01f)] public float starHideSeconds = 0.25f;

    // the four shaders are here and this graphics card can draw them
    public bool Ready => Good(surfaceShader) && Good(reflectionShader) && Good(starShader) && Good(clearShader);
    private static bool Good(Shader shader) => shader != null && shader.isSupported;
}
