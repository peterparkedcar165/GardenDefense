using System.Collections.Generic;
using UnityEngine;

// the dust where an insect falls to the ground, whatever brought it down (Tommy, 2027-01-02, GD - Leaf Assassin Cuts Prompt: "i think that should apply to
// all insects that fall regardless of the source"). Insect.ApplyGravity says when one lands. its puffs are LandingDust's, his numbers, and
// its picture LandingDust.hlsl's: one square that holds them all. places are in game pixels in the world. one a level, game time,
// everything kept and used again
[DefaultExecutionOrder(214)]
public class FallDust : MonoBehaviour
{
    // over the ground and the shadows on it, under every body
    private const string Layer = "Insects";
    private const int Order = 1;

    private class Cloud
    {
        public readonly LandingDust dust = new LandingDust();
        public SpriteRenderer drawn;
    }

    private static readonly int QuadId = Shader.PropertyToID("_Quad"), FromId = Shader.PropertyToID("_From"), PuffsId = Shader.PropertyToID("_Puffs");
    private static readonly Vector4[] puffs = new Vector4[LandingDust.Most];
    private static FallDust shared;

    private readonly List<Cloud> clouds = new List<Cloud>();
    private readonly Stack<Cloud> spare = new Stack<Cloud>();
    private MaterialPropertyBlock numbers;
    private Material look;
    private int layer;
    private float clock;

    private static FallDust Shared => shared != null ? shared
        : shared = new GameObject("FallDust") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<FallDust>();

    private void Awake()
    {
        layer = SortingLayer.NameToID(Layer);
        look = Resources.Load<Material>("LandingDust");
        numbers = new MaterialPropertyBlock();
    }

    // it has just come down. none in the water, and none of one the player can't see
    public static void Raise(Insect insect)
    {
        if (!BodySpot.Shows(insect)) return;
        Tile tile = Tile.At(insect.transform.position);
        if (tile != null && tile.tileType == TileType.Water) return;
        Shared.Land(LowestOf(insect), BodySpot.Wide(insect) * 0.5f);
    }

    // the lowest pixel of its body where it is right now, in the middle of it: its feet when it stands on the ground
    public static Vector2 LowestOf(Insect insect)
    {
        SpriteRenderer body = insect.MainRenderer, stands = insect.Standing;
        Rect box = PixelMask.DrawnBox(stands != null ? stands.sprite : body.sprite);
        Transform at = body.transform;
        Vector3 big = at.lossyScale;
        Vector2 feet = at.position + new Vector3((body.flipX ? -box.center.x : box.center.x) * big.x, box.yMin * Mathf.Abs(big.y), 0f);
        return feet * GlowArt.PixelsPerTile;
    }

    private void Land(Vector2 feet, float wide)
    {
        Cloud one = spare.Count > 0 ? spare.Pop() : new Cloud { drawn = New() };
        one.dust.Land(feet, wide);
        clouds.Add(one);
    }

    private SpriteRenderer New()
    {
        SpriteRenderer drawn = GlowArt.Make("Dust", transform, layer, gameObject.layer, look);
        drawn.sprite = PixelLight.Flat;
        drawn.sortingOrder = Order;
        drawn.enabled = false;
        return drawn;
    }

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        clock += seconds;
        for (int i = clouds.Count - 1; i >= 0; i--)
        {
            Cloud one = clouds[i];
            one.dust.Step(seconds);
            if (one.dust.Count > 0) { Draw(one); continue; }
            one.drawn.enabled = false;
            spare.Push(one);
            clouds[i] = clouds[clouds.Count - 1];
            clouds.RemoveAt(clouds.Count - 1);
        }
    }

    private void Draw(Cloud one)
    {
        int count = one.dust.Fill(puffs);
        Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
        for (int i = 0; i < count; i++)
        {
            Vector2 at = puffs[i], half = Vector2.one * puffs[i].z;
            low = Vector2.Min(low, at - half);
            high = Vector2.Max(high, at + half);
        }
        low = new Vector2(Mathf.Floor(low.x), Mathf.Floor(low.y));
        Vector2 size = new Vector2(Mathf.Ceil(high.x), Mathf.Ceil(high.y)) - low;
        one.drawn.transform.position = low / GlowArt.PixelsPerTile;
        one.drawn.transform.localScale = new Vector3(size.x / GlowArt.PixelsPerTile, size.y / GlowArt.PixelsPerTile, 1f);
        numbers.SetVector(QuadId, new Vector4(size.x, size.y, count, clock));
        numbers.SetVector(FromId, new Vector4(low.x, low.y, 0f, 0f));
        numbers.SetVectorArray(PuffsId, puffs);
        one.drawn.SetPropertyBlock(numbers);
        one.drawn.enabled = true;
    }
}
