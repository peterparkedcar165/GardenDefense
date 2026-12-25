using UnityEngine;

// the ripple from the Poison Shroom to the insect he takes over (Tommy's Mind Control, 2026-12-25; placeholder art, the
// prompt: "a short psychic ripple from him to it"): Rings thin rings made in code, violet and teal in turn, leaving his eyes
// one after another and growing as they fly to the insect's middle, over game time, following it as it walks
public class MindRipple : MonoBehaviour
{
    private const int Rings = 3;
    private const float Flight = 0.28f, Stagger = 0.09f;
    private const float StartSize = 0.25f, EndSize = 1f;
    private const int RingPixels = 40;
    private static readonly Color Violet = new Color32(0xB0, 0x7C, 0xFF, 0xD8);
    private static readonly Color Teal = new Color32(0x6F, 0xE0, 0xD8, 0xD8);

    private static Sprite ring;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => ring = null;

    private readonly SpriteRenderer[] rings = new SpriteRenderer[Rings];
    private Vector3 from, to;
    private Insect target;
    private float age;

    public static void Send(Vector3 from, Insect target, int sortingLayer, int sortingOrder)
    {
        if (target == null) return;
        MindRipple ripple = new GameObject("Mind Ripple").AddComponent<MindRipple>();
        ripple.from = from;
        ripple.target = target;
        ripple.to = target.GetAimPoint();
        for (int i = 0; i < Rings; i++)
        {
            GameObject go = new GameObject("Ring");
            go.transform.SetParent(ripple.transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Ring;
            sr.sortingLayerID = sortingLayer;
            sr.sortingOrder = sortingOrder;
            sr.enabled = false;
            ripple.rings[i] = sr;
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (target != null) to = target.GetAimPoint();
        bool any = false;
        for (int i = 0; i < Rings; i++)
        {
            float u = (age - i * Stagger) / Flight;
            bool shown = u >= 0f && u < 1f;
            rings[i].enabled = shown;
            any |= u < 1f;
            if (!shown) continue;
            rings[i].transform.position = Vector3.Lerp(from, to, u);
            rings[i].transform.localScale = Vector3.one * Mathf.Lerp(StartSize, EndSize, u);
            Color colour = i % 2 == 0 ? Violet : Teal;
            colour.a *= Mathf.Clamp01((1f - u) * 3f);
            rings[i].color = colour;
        }
        if (!any) Destroy(gameObject);
    }

    // a ring one game pixel thick at full size
    private static Sprite Ring
    {
        get
        {
            if (ring != null) return ring;
            Texture2D tex = new Texture2D(RingPixels, RingPixels, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            float c = (RingPixels - 1) * 0.5f;
            for (int y = 0; y < RingPixels; y++)
                for (int x = 0; x < RingPixels; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Abs(d - (c - 1f)) <= 1f ? 1f : 0f));
                }
            tex.Apply();
            ring = Sprite.Create(tex, new Rect(0, 0, RingPixels, RingPixels), new Vector2(0.5f, 0.5f), 64f);
            return ring;
        }
    }
}
