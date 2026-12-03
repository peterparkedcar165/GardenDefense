using UnityEngine;

// god rays while the sun is out (Tommy, 2026-12-03: "i love 3", the shader noise rays on the God Ray Techniques
// page, "add it for when sun is in effect"): thin shimmering beams worked out every frame by Custom/SunRays on one
// generated sprite over the camera's zoomed out view (CameraFit.ZoomedOutView, fixed once like the cloud shadows).
// shown while Sunny weather is active in any level, fading in and out, and out while it rains, snows or a sandstorm
// blows; on real time like the weather (moving while paused, no faster at a higher game speed). on the unlit Weather
// layer just under the cloud shadows. made by ProceduralLevel when the level starts; tuned on SunRayStyle
public class SunRays : MonoBehaviour
{
    private SunRayStyle style;
    private SpriteRenderer look;
    private Material material;
    private Texture2D texture;
    private Sprite sprite;
    private bool built;
    private float waited, clock, shown;

    public static SunRays Create(LevelConfig config)
    {
        if (config == null) return null;
        SunRayStyle style = SunRayStyle.Instance;
        Shader shader = style.shader != null ? style.shader : Shader.Find("Custom/SunRays");
        if (shader == null)
        {
            Debug.LogWarning("[SunRays] Resources/SunRayStyle.asset has no shader (Custom/SunRays) or didn't load. Right click it and Reimport.");
            return null;
        }
        SunRays rays = new GameObject("SunRays").AddComponent<SunRays>();
        rays.style = style;
        rays.material = new Material(shader) { name = "SunRays" };
        return rays;
    }

    // one sprite over the view: a white square a unit wide, its corner at the view's bottom left, stretched over it
    private void Build(Rect view)
    {
        texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] white = new Color32[16];
        for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
        texture.SetPixels32(white);
        texture.Apply();
        sprite = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), Vector2.zero, 4f);
        sprite.name = "SunRays";

        GameObject go = new GameObject("Rays");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(view.xMin, view.yMin, 0f);
        go.transform.localScale = new Vector3(view.width, view.height, 1f);
        look = go.AddComponent<SpriteRenderer>();
        look.sprite = sprite;
        look.sharedMaterial = material;
        shown = Wanted() ? 1f : 0f;
        Apply();
    }

    // Sunny weather is active and the sky isn't overcast
    private static bool Wanted()
    {
        WeatherManager weather = WeatherManager.instance;
        if (weather == null || !weather.HasWeather(WeatherType.Sunny)) return false;
        return !weather.HasWeather(WeatherType.Rain) && !weather.HasWeather(WeatherType.Snow) && !weather.HasWeather(WeatherType.Sandstorm);
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (!built)
        {
            // the camera centres in its own Start; without a CameraFit, half a second on, what it shows
            waited += dt;
            if (!CloudShadows.TryGetView(waited > 0.5f, out Rect view)) return;
            built = true;
            Build(view);
        }
        clock += dt;
        shown = Mathf.MoveTowards(shown, Wanted() ? 1f : 0f, dt / Mathf.Max(0.01f, style.fadeSeconds));
        Apply();
    }

    // the style's numbers onto the material every frame, so they change live while playing
    private void Apply()
    {
        if (look == null) return;
        look.enabled = shown > 0f;
        if (!look.enabled) return;
        look.sortingLayerName = style.sortingLayer;
        look.sortingOrder = style.sortingOrder;
        look.color = new Color(1f, 1f, 1f, shown);
        material.SetColor("_Color", style.color);
        material.SetFloat("_Strength", style.strength);
        material.SetFloat("_RayTime", clock);
        material.SetFloat("_Lean", style.lean * Mathf.Deg2Rad);
        material.SetVector("_Scale", new Vector4(1f / Mathf.Max(0.05f, style.wideRayLength), 1f / Mathf.Max(0.05f, style.thinRayLength), 0f, 0f));
        material.SetVector("_Speed", new Vector4(style.wideSpeed, style.thinSpeed, 0f, 0f));
        material.SetFloat("_Cut", style.threshold);
        material.SetFloat("_Fade", style.fadeAcross);
        material.SetFloat("_PixelsPerUnit", style.pixelsPerUnit);
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);
    }
}
