using UnityEngine;
using UnityEngine.UI;

// the Brightness setting (Tommy, 2026-11-30, GD - Settings Menu Prompt): an overlay over the whole screen, menus too, that
// multiplies the picture by 0.5 at 0% up to 1.5 at 100% (1 at the 50% it starts at; the range is a proposal). only what
// is on screen changes: darkness, sight and every rule of a dark level stay as they are. it exists only while the
// setting is off 50%
public class ScreenBrightness : MonoBehaviour
{
    private static ScreenBrightness instance;
    private Image image;
    private Material material;

    public static void Apply()
    {
        float b = GameSettings.Brightness;
        bool needed = Mathf.Abs(b - 0.5f) > 0.001f;
        if (instance == null)
        {
            if (!needed) return;
            Shader shader = MenuPanelStyle.Instance.brightnessShader;
            if (shader == null) return;
            GameObject go = new GameObject("Screen Brightness", typeof(RectTransform), typeof(Canvas));
            DontDestroyOnLoad(go);
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            instance = go.AddComponent<ScreenBrightness>();
            GameObject imageObject = new GameObject("Overlay", typeof(RectTransform));
            imageObject.transform.SetParent(go.transform, false);
            RectTransform r = (RectTransform)imageObject.transform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            instance.image = imageObject.AddComponent<Image>();
            instance.image.raycastTarget = false;
            instance.material = new Material(shader);
            instance.image.material = instance.material;
        }
        instance.gameObject.SetActive(needed);
        if (!needed) return;
        float factor = 0.5f + b;
        if (factor < 1f)
        {
            instance.material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            instance.image.color = Grey(factor);
        }
        else
        {
            float extra = factor - 1f;
            instance.material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            instance.image.color = Grey(extra);
        }
    }

    // the canvas turns a ui colour to linear in a linear project (this one), so the factor is handed over in gamma
    private static Color Grey(float linear)
    {
        float v = QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.LinearToGammaSpace(linear) : linear;
        return new Color(v, v, v, 1f);
    }
}
