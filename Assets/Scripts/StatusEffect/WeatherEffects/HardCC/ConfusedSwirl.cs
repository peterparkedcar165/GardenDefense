using UnityEngine;

// the small swirl turning over a Confused insect's head (Tommy, 2026-12-25: placeholder until his art): a violet and teal
// spiral drawn in code, SwirlPixels across at 64 a unit, in Turns frames so its pixels stay whole as it turns, on game time.
// an object of its own that follows the insect's sprite, hidden while that is, and gone with it
public class ConfusedSwirl : MonoBehaviour
{
    private const int SwirlPixels = 15;
    private const int Turns = 8;
    private const float FrameTime = 0.07f;
    // how far its middle is over the top of the drawn insect
    private const float Gap = 0.06f;
    private static readonly Color Violet = new Color32(0xB0, 0x7C, 0xFF, 0xFF);
    private static readonly Color Teal = new Color32(0x6F, 0xE0, 0xD8, 0xFF);

    private static Sprite[] frames;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => frames = null;

    private SpriteRenderer body, drawn;
    private float clock;

    public static ConfusedSwirl Over(Insect insect)
    {
        SpriteRenderer body = insect != null && insect.visual != null ? insect.visual.GetComponent<SpriteRenderer>() : null;
        if (body == null) return null;
        GameObject go = new GameObject("Confused Swirl");
        go.layer = body.gameObject.layer;
        ConfusedSwirl swirl = go.AddComponent<ConfusedSwirl>();
        swirl.body = body;
        swirl.drawn = go.AddComponent<SpriteRenderer>();
        if (insect.NormalSpriteMaterial != null) swirl.drawn.sharedMaterial = insect.NormalSpriteMaterial;
        swirl.Place();
        return swirl;
    }

    private void LateUpdate()
    {
        if (body == null) { Destroy(gameObject); return; }
        clock += Time.deltaTime;
        Place();
    }

    private void Place()
    {
        drawn.sprite = Frames[(int)(clock / FrameTime) % Turns];
        float top = body.sprite != null ? PixelMask.DrawnBox(body.sprite).yMax * Mathf.Abs(body.transform.lossyScale.y) : 0.3f;
        transform.position = body.transform.position + new Vector3(0f, top + Gap, 0f);
        drawn.sortingLayerID = body.sortingLayerID;
        drawn.sortingOrder = body.sortingOrder + 2;
        drawn.enabled = body.enabled;
        drawn.forceRenderingOff = body.forceRenderingOff;
    }

    // two arms winding out from the middle, one of each colour, flattened a little as seen from above
    private static Sprite[] Frames
    {
        get
        {
            if (frames != null && frames[0] != null) return frames;
            frames = new Sprite[Turns];
            float c = (SwirlPixels - 1) * 0.5f;
            for (int f = 0; f < Turns; f++)
            {
                Texture2D tex = new Texture2D(SwirlPixels, SwirlPixels, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(new Color[SwirlPixels * SwirlPixels]);
                float turn = -f * Mathf.PI / Turns * 2f;
                for (int arm = 0; arm < 2; arm++)
                    for (float t = 0f; t <= 1f; t += 0.01f)
                    {
                        float angle = turn + arm * Mathf.PI + t * Mathf.PI * 1.6f;
                        float reach = 1f + t * (c - 1f);
                        int x = Mathf.RoundToInt(c + Mathf.Cos(angle) * reach), y = Mathf.RoundToInt(c + Mathf.Sin(angle) * reach * 0.6f);
                        if (x >= 0 && y >= 0 && x < SwirlPixels && y < SwirlPixels) tex.SetPixel(x, y, arm == 0 ? Violet : Teal);
                    }
                tex.Apply();
                frames[f] = Sprite.Create(tex, new Rect(0, 0, SwirlPixels, SwirlPixels), new Vector2(0.5f, 0.5f), 64f);
            }
            return frames;
        }
    }
}
