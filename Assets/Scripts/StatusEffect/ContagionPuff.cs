using UnityEngine;

// the little green spore puff Contagion sends from a dying insect to each insect its Neurotoxin spreads to (Tommy,
// 2026-12-25: "a small green spore puff flies to each", placeholder art): a soft dot made in code, flying in a low arc to
// the insect's middle over Flight seconds of game time, following it as it walks, and handing the Neurotoxin over as it
// lands (onArrive). gone without handing anything over if that insect dies on the way
public class ContagionPuff : MonoBehaviour
{
    private const float Flight = 0.3f;
    private const float ArcHeight = 0.25f;
    private const int DotPixels = 6;
    private static readonly Color Tint = new Color(0.55f, 0.9f, 0.35f, 0.85f);

    private static Sprite dot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => dot = null;

    private Vector3 start;
    private Insect target;
    private System.Action onArrive;
    private float age;

    public static void Launch(Vector3 from, Insect to, System.Action onArrive)
    {
        if (to == null) return;
        GameObject go = new GameObject("Contagion Puff");
        go.transform.position = from;
        ContagionPuff puff = go.AddComponent<ContagionPuff>();
        puff.start = from;
        puff.target = to;
        puff.onArrive = onArrive;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Dot;
        sr.color = Tint;
        // just in front of the insect it flies to, lit as that insect is
        SpriteRenderer body = to.visual != null ? to.visual.GetComponent<SpriteRenderer>() : null;
        if (body != null)
        {
            sr.sortingLayerID = body.sortingLayerID;
            sr.sortingOrder = body.sortingOrder + 2;
        }
        if (to.NormalSpriteMaterial != null) sr.sharedMaterial = to.NormalSpriteMaterial;
    }

    private void Update()
    {
        if (target == null || !target.IsAlive) { Destroy(gameObject); return; }
        age += Time.deltaTime;
        float u = Mathf.Clamp01(age / Flight);
        Vector3 end = target.GetAimPoint();
        Vector3 at = Vector3.Lerp(start, end, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * ArcHeight);
        at.z = start.z;
        transform.position = at;
        if (u < 1f) return;
        System.Action arrive = onArrive;
        onArrive = null;
        Destroy(gameObject);
        arrive?.Invoke();
    }

    // a soft round dot, DotPixels across at 64 a unit, point filtered: solid in the middle, half see through at the rim
    private static Sprite Dot
    {
        get
        {
            if (dot != null) return dot;
            Texture2D tex = new Texture2D(DotPixels, DotPixels, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            float c = (DotPixels - 1) * 0.5f;
            for (int y = 0; y < DotPixels; y++)
                for (int x = 0; x < DotPixels; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = d <= c - 0.6f ? 1f : d <= c + 0.3f ? 0.5f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            dot = Sprite.Create(tex, new Rect(0, 0, DotPixels, DotPixels), new Vector2(0.5f, 0.5f), 64f);
            return dot;
        }
    }
}
