using UnityEngine;

// how the dandelion's cyclone looks (Tommy, 2027-01-01, GD - Dandelion Tornado Prompt: "his skill should be a tornado, out of particles", his
// Tornado 1): specks, streaks, seeds and dust (no leaves, Tommy, 2027-01-02) going round a funnel, and more of them drawn in from the edge of its reach. the
// shader works out every one of them from its number and the time (DandelionTornado.hlsl, his numbers), so all there is here is one mesh
// for every cyclone. it is drawn twice: the far half under the insects it carries, the near half over them. with Hurricane all of it
// is drawn a second time, as thick at its size; the particles are never scaled. its shadow lies on the ground, and lightning that is
// only for looks runs inside it (TornadoBolts). it goes where its cyclone is, and flies apart where that ended
[DefaultExecutionOrder(205)]
public class DandelionTornado : MonoBehaviour
{
    // TN_ALL in DandelionTornado.hlsl
    private const int Bits = 8544;
    private const float LeaveSeconds = 0.8f;
    // what is drawn again with Hurricane: another set of particles, and how many of them
    private const float SecondSeed = 500f, SecondShare = 0.35f;
    // its shadow, in rows of game pixels. 30% solid where the page mixes screen colours is this much here (Claude's number)
    private const int ShadowRows = 3;
    private const float ShadowReach = 39f, ShadowSolid = 0.46f;
    private static readonly Color ShadowColor = new Color32(8, 24, 12, 255);
    // on the layer under every plant and insect: the shadow, the insects' own, then its far half and the lightning in it
    private const string UnderLayer = "Insects";
    private const int ShadowOrder = -2, HalfOrder = 0, InsideOrder = 1;

    private static readonly int BitsId = Shader.PropertyToID("_Bits"), PlaceId = Shader.PropertyToID("_Place"), TurnId = Shader.PropertyToID("_Turn");
    private static readonly int SizeId = Shader.PropertyToID("_Size"), TintId = Shader.PropertyToID("_Tint");
    private static Mesh mesh;
    private static Material look;

    private MeshRenderer[] halves;
    private readonly SpriteRenderer[] shadow = new SpriteRenderer[2 * ShadowRows + 1];
    private readonly WindPiece[] inside = new WindPiece[TornadoBolts.Inside];
    private MaterialPropertyBlock numbers;
    private float chargeTime, area, size, age, gone;
    private bool leaving;
    private int under;

    // white, or the element's colour with Elemental Vortex. some: are there insects in it
    public Color tint = Color.white;
    public bool some;

    // its place on the ground, on the game's pixels, in the world
    private Vector2 Place => new Vector2(Mathf.Round(transform.position.x * GlowArt.PixelsPerTile), Mathf.Round(transform.position.y * GlowArt.PixelsPerTile));
    private float Grown => Mathf.SmoothStep(0f, 1f, age / chargeTime);

    public static void Load()
    {
        if (look == null)
        {
            Material kept = Resources.Load<Material>("DandelionTornado");
            if (kept == null) return;
            look = new Material(kept) { name = "DandelionTornado" };
            look.SetTexture(BitsId, Resources.Load<Texture2D>("Dandelion/TornadoBits"));
        }
        if (mesh != null) return;
        // every corner has the number of its particle, and which corner it is
        Vector3[] corners = new Vector3[Bits * 4];
        int[] order = new int[Bits * 6];
        for (int i = 0; i < Bits; i++)
        {
            int c = i * 4, o = i * 6;
            for (int k = 0; k < 4; k++) corners[c + k] = new Vector3(i, k & 1, k >> 1);
            order[o] = c; order[o + 1] = c + 2; order[o + 2] = c + 1;
            order[o + 3] = c + 1; order[o + 4] = c + 2; order[o + 5] = c + 3;
        }
        mesh = new Mesh { name = "DandelionTornado", vertices = corners, triangles = order };
        // the shader puts them where they are, so it is never left out for being out of sight
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        mesh.UploadMeshData(true);
    }

    // radius: how far it drags insects in, with Hurricane. size: 1, 1.35 with Hurricane
    public static DandelionTornado On(GameObject cyclone, float chargeTime, float radius, float size)
    {
        Load();
        DandelionTornado made = cyclone.AddComponent<DandelionTornado>();
        made.chargeTime = Mathf.Max(0.01f, chargeTime);
        made.area = radius * GlowArt.PixelsPerTile / size;
        made.size = size;
        made.Build();
        return made;
    }

    private void Build()
    {
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
        under = SortingLayer.NameToID(UnderLayer);
        numbers = new MaterialPropertyBlock();
        halves = new MeshRenderer[size > 1f ? 4 : 2];
        for (int i = 0; i < halves.Length; i++)
        {
            GameObject go = new GameObject(i % 2 == 0 ? "Far" : "Near") { layer = gameObject.layer };
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer half = go.AddComponent<MeshRenderer>();
            half.sharedMaterial = look;
            half.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            half.receiveShadows = false;
            half.sortingLayerID = i % 2 == 0 ? under : DandelionLights.Air;
            half.sortingOrder = HalfOrder;
            half.enabled = false;
            halves[i] = half;
        }
        for (int i = 0; i < shadow.Length; i++)
        {
            shadow[i] = GlowArt.Make("Shadow", transform, under, gameObject.layer);
            shadow[i].sprite = PixelLight.Flat;
            shadow[i].sortingOrder = ShadowOrder;
            shadow[i].enabled = false;
        }
    }

    // where strike number n leaves it, in game pixels in the world
    public Vector2 StrikeFrom(int n) => Place + TornadoBolts.StrikeFrom(n, age, Grown, size);

    // its cyclone is over: it flies apart where it is, and then it is gone with it
    public void Leave() => leaving = true;

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        age += seconds;
        if (leaving) gone += seconds / LeaveSeconds;
        if (gone >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        float grown = Grown;
        Vector2 place = Place;
        for (int i = 0; i < halves.Length; i++)
        {
            numbers.SetVector(PlaceId, new Vector4(place.x, place.y, 0f, 0f));
            numbers.SetVector(TurnId, new Vector4(i % 2 == 0 ? -1f : 1f, age, grown, gone));
            numbers.SetVector(SizeId, new Vector4(area, size, i < 2 ? 0f : SecondSeed, i < 2 ? 1f : SecondShare));
            // in screen colours
            numbers.SetVector(TintId, new Vector4(tint.r, tint.g, tint.b, 1f));
            halves[i].SetPropertyBlock(numbers);
            halves[i].enabled = look != null;
        }
        for (int i = 0; i < shadow.Length; i++)
        {
            int j = i - ShadowRows;
            float reach = Mathf.Round(ShadowReach * grown * size * Mathf.Sqrt(1f - j / 3.6f * (j / 3.6f)));
            shadow[i].transform.position = new Vector3(place.x - reach, place.y + j, 0f) / GlowArt.PixelsPerTile;
            shadow[i].transform.localScale = new Vector3(2f * reach, 1f, GlowArt.PixelsPerTile) / GlowArt.PixelsPerTile;
            shadow[i].color = new Color(ShadowColor.r, ShadowColor.g, ShadowColor.b, ShadowSolid * (1f - gone));
            shadow[i].enabled = reach > 0f;
        }
        DrawInside(place, grown);
    }

    private void DrawInside(Vector2 place, float grown)
    {
        for (int i = 0; i < inside.Length; i++)
        {
            if (leaving || !TornadoBolts.InsideBolt(i, age, grown, size, some, out Vector2 a, out Vector2 b, out float since, out int number, out bool near))
            {
                DandelionLights.Give(ref inside[i]);
                continue;
            }
            int layer = near ? DandelionLights.Air : under;
            if (inside[i] == null) inside[i] = DandelionLights.Take(layer, InsideOrder, tint);
            else inside[i].Begin(layer, InsideOrder, tint);
            inside[i].Bolt(place + a, place + b, since, age, number);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < inside.Length; i++) DandelionLights.Give(ref inside[i]);
    }
}
