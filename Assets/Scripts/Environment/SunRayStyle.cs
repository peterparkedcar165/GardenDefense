using UnityEngine;

// the sun rays' look and numbers (Tommy, 2026-12-03: technique 3 of the God Ray Techniques page, the shader noise
// rays, shown while Sunny weather is active; SunRays). lives at Resources/SunRayStyle.asset; every number changes live
// while playing. the first numbers are the page's (proposal), in tiles and real seconds
[CreateAssetMenu(fileName = "SunRayStyle", menuName = "Scriptable Objects/Sun Ray Style")]
public class SunRayStyle : ScriptableObject
{
    private static SunRayStyle _instance;
    public static SunRayStyle Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<SunRayStyle>("SunRayStyle");
            if (_instance == null) _instance = CreateInstance<SunRayStyle>();
            return _instance;
        }
    }

    [Tooltip("Custom/SunRays (Shaders/SunRays)")]
    public Shader shader;

    [Header("Look")]
    [Tooltip("the light's colour; the rays colour dodge the scene with it (Tommy, 2026-12-04): scene / (1 - colour x min(0.92, noise x fade x strength))")]
    public Color color = new Color(1f, 0.88f, 0.58f, 1f);
    [Tooltip("how strongly the rays dodge the scene at their brightest (Tommy: 1; it was 0.5 when they were added on top)")]
    [Range(0f, 2f)] public float strength = 1f;
    [Tooltip("degrees the rays lean from straight down, toward the right (the light comes from the top left)")]
    [Range(-80f, 80f)] public float lean = 31f;
    [Tooltip("tiles from one wide ray to the next, about")]
    [Min(0.05f)] public float wideRayLength = 1.4f;
    [Tooltip("tiles from one thin ray to the next, about; they split and merge the wide ones")]
    [Min(0.05f)] public float thinRayLength = 0.55f;
    [Tooltip("how much of the noise becomes ray: higher is fewer, thinner rays")]
    [Range(0f, 0.95f)] public float threshold = 0.42f;
    [Tooltip("how much dimmer the rays get toward the bottom right, away from where the light comes in (0 even, 1 gone)")]
    [Range(0f, 1f)] public float fadeAcross = 0.75f;
    [Tooltip("the map's pixels a tile the rays are snapped to (64, Tommy: no mixels); 0 for smooth")]
    [Min(0f)] public float pixelsPerUnit = 64f;

    [Header("Movement (real seconds, like the weather)")]
    [Tooltip("how fast the wide rays drift sideways, in rays a second")]
    public float wideSpeed = 0.25f;
    [Tooltip("how fast the thin rays drift, in rays a second; the other way from the wide ones makes them shimmer")]
    public float thinSpeed = -0.42f;
    [Tooltip("real seconds to fade in or out when the sun comes or goes, or rain, snow or a sandstorm starts or ends")]
    [Min(0.01f)] public float fadeSeconds = 2f;

    [Header("Drawing")]
    [Tooltip("the unlit Weather layer, just under the cloud shadows (50) so a passing cloud dims them, over the rain and snow")]
    public string sortingLayer = "Weather";
    public int sortingOrder = 45;
}
