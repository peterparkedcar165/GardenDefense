using UnityEngine;
using UnityEngine.Rendering;

// the shadow of smoke round the Leaf Assassin's tile while his Thousand Cuts run (Tommy, 2027-01-02, GD - Leaf Assassin Cuts Prompt: "the darkness
// should be in a circle, which would show the player the area in which insects can be struck", "some sort of shadow with smoke that
// appear"). as wide as his range circle, round his tile wherever he is himself. the shadow is one square (LeafPiece), and its smoke
// (LeafSmoke, his numbers) three meshes of small squares, whose places the shader gets as a list. LeafLights runs it
public class LeafShade
{
    // on the ground: over the tiles, under boulders, trees and all that stands or walks. what rolls out in front of the edge is over the
    // insects and him, and under the health bars
    private const string GroundLayer = "Colliders", FrontLayer = "Plants";
    private const int ShadowOrder = -8, BackOrder = -7, WispOrder = -6, FrontOrder = 40;
    private const float TearSeconds = 0.6f;
    // by LeafSmoke's layers. half of what they were (Tommy, 2027-01-02: "half as dark"), as the shadow's own in LeafAssassinCuts.hlsl
    private static readonly float[] Solid = { 0.4f, 0.385f, 0.4f };

    private static readonly int PuffsId = Shader.PropertyToID("_Puffs"), SmokeId = Shader.PropertyToID("_Smoke");
    // one list for all of them, filled and handed to the shader at once
    private static readonly Vector4[] puffs = new Vector4[LeafSmoke.Most];
    private static Mesh mesh;
    private static Material look;

    private readonly LeafSmoke smoke = new LeafSmoke();
    private readonly MeshRenderer[] layers = new MeshRenderer[3];
    private readonly MaterialPropertyBlock numbers = new MaterialPropertyBlock();
    private readonly LeafPiece shadow;
    private LeafAssassin owner;
    private Vector2 middle;
    private float radius, age, since;

    // the squares of a whole mesh: the vertex shader takes the number of one and which corner it is, and puts it where its puff is
    public static void Load()
    {
        if (look == null) look = Resources.Load<Material>("LeafAssassinSmoke");
        if (mesh != null) return;
        Vector3[] corners = new Vector3[LeafSmoke.Most * 4];
        int[] order = new int[LeafSmoke.Most * 6];
        for (int i = 0; i < LeafSmoke.Most; i++)
        {
            int c = i * 4, o = i * 6;
            for (int k = 0; k < 4; k++) corners[c + k] = new Vector3(i, k & 1, k >> 1);
            order[o] = c; order[o + 1] = c + 2; order[o + 2] = c + 1;
            order[o + 3] = c + 1; order[o + 4] = c + 2; order[o + 5] = c + 3;
        }
        mesh = new Mesh { name = "LeafSmoke", vertices = corners, triangles = order };
        // it is never left out for being out of sight, as its corners aren't places
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        mesh.UploadMeshData(true);
    }

    public LeafShade(Transform group)
    {
        Load();
        int ground = SortingLayer.NameToID(GroundLayer);
        shadow = new LeafPiece(group);
        shadow.Sort(ground, ShadowOrder);
        for (int i = 0; i < layers.Length; i++)
        {
            GameObject go = new GameObject("Smoke") { layer = group.gameObject.layer };
            go.transform.SetParent(group, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer one = layers[i] = go.AddComponent<MeshRenderer>();
            one.sharedMaterial = look;
            one.shadowCastingMode = ShadowCastingMode.Off;
            one.receiveShadows = false;
            one.sortingLayerID = i == LeafSmoke.Front ? SortingLayer.NameToID(FrontLayer) : ground;
            one.sortingOrder = i == LeafSmoke.Front ? FrontOrder : i == LeafSmoke.Ground ? WispOrder : BackOrder;
            one.enabled = false;
        }
    }

    // his own is out already, and isn't going
    public bool IsOf(LeafAssassin who) => since <= 0f && ReferenceEquals(owner, who);

    public void Begin(LeafAssassin who)
    {
        owner = who;
        age = since = 0f;
        Place();
        smoke.Begin(middle, radius);
    }

    // where his tile is now, and how far he reaches from there
    private void Place()
    {
        if (owner == null || owner.occupiedTile == null) return;
        middle = (Vector2)owner.occupiedTile.transform.position * GlowArt.PixelsPerTile;
        radius = owner.CutsRadius * GlowArt.PixelsPerTile;
    }

    // seconds: of game time since the last frame. false once all of it is gone
    public bool Step(float seconds, float clock)
    {
        bool running = since <= 0f && owner != null && owner.IsAlive && owner.occupiedTile != null && owner.CutsRun;
        age += seconds;
        if (running) Place();
        else since += seconds;
        smoke.Step(seconds, middle, radius, age, running);
        if (since >= TearSeconds && smoke.Count == 0) { Hide(); return false; }
        shadow.Shadow(new Vector2(Mathf.Floor(middle.x), Mathf.Floor(middle.y)), radius, LeafSmoke.Grow(age), LeafSmoke.Left(since), clock);
        for (int i = 0; i < layers.Length; i++)
        {
            int count = smoke.Fill(i, puffs);
            layers[i].enabled = count > 0;
            if (count == 0) continue;
            numbers.SetVectorArray(PuffsId, puffs);
            numbers.SetVector(SmokeId, new Vector4(count, clock, Solid[i], 0f));
            layers[i].SetPropertyBlock(numbers);
        }
        return true;
    }

    private void Hide()
    {
        owner = null;
        shadow.Hide();
        foreach (MeshRenderer one in layers) one.enabled = false;
    }
}
