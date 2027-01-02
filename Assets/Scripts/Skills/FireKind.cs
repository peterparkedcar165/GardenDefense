using UnityEngine;

// a fire that is drawn from a list of round pieces which run into each other (the Calendula's and the Sunflower's; Tommy, 2027-01-01, GD -
// Calendula Fire Prompt and GD - Sunflower Fireball Attack Prompt): its look, and the list its pieces go in (CalendulaFire.cs and
// SunflowerFire.cs make them). one list each, filled and handed to the shader at once, so nothing is made anew for it
public class FireKind
{
    public static readonly FireKind Calendula = new FireKind("CalendulaFire", CalendulaFire.Most, 4, "Calendula/CalendulaEmbers");
    public static readonly FireKind Sunflower = new FireKind("SunflowerFire", SunflowerFire.Most, 5, "Sunflower/SunflowerEmbers");

    private static readonly int FireId = Shader.PropertyToID("_Fire"), FlowId = Shader.PropertyToID("_Flow"), FromId = Shader.PropertyToID("_From");

    // x and y in game pixels from a place on the pixel grid that stays where it is as long as the fire burns (the ragged edges run by it),
    // the radius, the heat
    public readonly Vector4[] list;
    private readonly string look, sheet;
    // how much room there is round the pieces, for their glow
    private readonly int room;
    private Material material;
    private MaterialPropertyBlock block;

    private FireKind(string look, int most, int room, string sheet)
    {
        this.look = look;
        this.room = room;
        this.sheet = sheet;
        list = new Vector4[most];
    }

    public Material Look => material != null ? material : material = Resources.Load<Material>(look);
    public Sprite[] Embers => GlowArt.Sheet(sheet);

    public void Load()
    {
        _ = Look;
        _ = Embers;
    }

    // the whole pixels this many pieces take. false when there is nothing to draw
    public bool Box(int count, out Vector2 corner, out Vector2 size)
    {
        Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
        for (int i = 0; i < count; i++)
        {
            Vector4 p = list[i];
            if (p.z <= 0.5f || p.w <= 0.05f) continue;
            low = Vector2.Min(low, new Vector2(p.x - p.z, p.y - p.z));
            high = Vector2.Max(high, new Vector2(p.x + p.z, p.y + p.z));
        }
        corner = size = default;
        if (low.x > high.x) return false;
        corner = new Vector2(Mathf.Floor(low.x) - room, Mathf.Floor(low.y) - room);
        size = new Vector2(Mathf.Ceil(high.x) + room, Mathf.Ceil(high.y) + room) - corner;
        return true;
    }

    // hands its square the list. corner: as Box gave it. flow: which way the ragged edges run, pixels a second. ragged: how ragged
    public void Fill(PixelLight light, Vector2 corner, Vector2 flow, float ragged)
    {
        light.look.SetVector(FlowId, new Vector4(flow.x, flow.y, ragged, 0f));
        light.look.SetVector(FromId, corner);
        // a list goes by the renderer: a material's own doesn't reach a shader that is drawn in batches
        if (block == null) block = new MaterialPropertyBlock();
        block.SetVectorArray(FireId, list);
        light.drawn.SetPropertyBlock(block);
    }
}
