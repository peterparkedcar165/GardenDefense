using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// the Iris's sigil on the tile she is planted on (Tommy, 2027-01-01, GD - Iris Light Prompt: "the sigil on the floor"): her emblem with
// its rings, runes, ripples and light, worked out by IrisLight.hlsl with his numbers, and specks of light that rise from it. it lies
// where the flat emblem lay. the specks are in the world: those of its far half behind her, those of its near half in front. game time,
// and it waits while she is Frozen Solid. once she is gone the specks that are out end on their own (IrisGuard.cs)
public class IrisSigil : MonoBehaviour
{
    private const int Square = 69;
    private const float SpecksASecond = 5f, From = 27f, Sways = 9f, Gold = 0.3f, FullOpacity = 0.5f;
    // over her body and behind it, in tiles nearer to the camera's side
    private const float InFront = 0.002f;

    private struct Speck
    {
        public SpriteRenderer drawn;
        public Vector2 at;
        public float rises, start, age, life, strong;
        public int row;
    }

    private static readonly int SheetId = Shader.PropertyToID("_Sheet"), LookId = Shader.PropertyToID("_Look");

    private PixelLight _light;
    private SpriteRenderer _ring;
    private SortingGroup _front, _behind;
    private readonly List<Speck> _specks = new List<Speck>();
    private readonly Stack<SpriteRenderer> _spare = new Stack<SpriteRenderer>();
    private float _time, _debt;
    private bool _over;

    // layer, order: where the emblem lies. ring: the white outline while she is selected, and what it is drawn with
    public static IrisSigil Lay(Sprite emblem, string layer, int order, Sprite ring, Material outline)
    {
        IrisSigil sigil = new GameObject("IrisSigil").AddComponent<IrisSigil>();
        SortingGroup group = sigil.Group("Floor");
        group.sortingLayerName = layer;
        group.sortingOrder = order;
        Material look = Resources.Load<Material>("IrisLight");
        if (look != null)
        {
            sigil._light = new PixelLight("Sigil", group.transform, look, group.sortingLayerID, 0);
            sigil._light.look.SetTexture(SheetId, emblem.texture);
        }
        sigil._ring = new GameObject("Outline").AddComponent<SpriteRenderer>();
        sigil._ring.transform.SetParent(group.transform, false);
        sigil._ring.sprite = ring;
        if (outline != null) sigil._ring.sharedMaterial = outline;
        sigil._ring.sortingLayerID = group.sortingLayerID;
        sigil._ring.sortingOrder = 1;
        sigil._ring.enabled = false;
        sigil._front = sigil.Group("Front");
        sigil._behind = sigil.Group("Behind");
        return sigil;
    }

    private SortingGroup Group(string name)
    {
        GameObject made = new GameObject(name);
        made.transform.SetParent(transform, false);
        return made.AddComponent<SortingGroup>();
    }

    // every frame she is planted. body: hers, while she stands on it, null while she is away: the specks stay sorted as they were.
    // tint: white, or the light blue while she picks a plant. opacity: half of it is Tommy's picture
    public void Show(Vector3 at, SpriteRenderer body, bool waits, Color tint, float opacity, bool selected)
    {
        if (transform.position != at) transform.position = at;
        if (body != null)
        {
            MindAfterimage.SortInFront(_front, body, InFront);
            MindAfterimage.SortInFront(_behind, body, -InFront);
        }
        _ring.enabled = selected;
        // the middle pixel of the emblem is the one right of its middle and under it
        Vector2 middle = new Vector2(Mathf.Round(at.x * GlowArt.PixelsPerTile), Mathf.Round(at.y * GlowArt.PixelsPerTile) - 1f);
        float seconds = waits ? 0f : Time.deltaTime;
        _time += seconds;
        _debt += SpecksASecond * seconds;
        for (; _debt >= 1f; _debt -= 1f) Shed(middle);
        Step(seconds);
        if (_light == null) return;
        _light.Draw(middle - Vector2.one * (Square / 2), Vector2.one * Square, 0f, _time);
        _light.look.SetVector(LookId, new Vector4(Mathf.Clamp01(opacity / FullOpacity), 0f, 0f, 0f));
        _light.drawn.color = tint;
    }

    // she is gone from the tile
    public void End()
    {
        _over = true;
        _ring.enabled = false;
        if (_light != null) _light.drawn.enabled = false;
    }

    private void Update()
    {
        if (!_over) return;
        Step(Time.deltaTime);
        if (_specks.Count == 0) Destroy(gameObject);
    }

    private void Shed(Vector2 middle)
    {
        Vector2 off = Random.insideUnitCircle * From;
        SortingGroup side = off.y > 0f ? _behind : _front;
        SpriteRenderer drawn = _spare.Count > 0 ? _spare.Pop() : GlowArt.Make("Speck", side.transform, 0, gameObject.layer);
        if (drawn.transform.parent != side.transform) drawn.transform.SetParent(side.transform, false);
        _specks.Add(new Speck
        {
            drawn = drawn,
            at = middle + Vector2.one * 0.5f + off,
            rises = Random.Range(7f, 20f),
            start = Random.Range(0f, Mathf.PI * 2f),
            life = Random.Range(0.9f, 1.9f),
            strong = Random.Range(0.4f, 1f),
            row = Random.value < Gold ? IrisSparkles.Gold : IrisSparkles.Violet,
        });
    }

    // placed anew every frame, as their groups go where she stands
    private void Step(float seconds)
    {
        Sprite[] cells = GlowArt.Sheet(IrisSparkles.Sheet);
        for (int i = _specks.Count - 1; i >= 0; i--)
        {
            Speck one = _specks[i];
            one.age += seconds;
            one.at += new Vector2(Mathf.Cos(5f * _time + one.start) * Sways, one.rises) * seconds;
            if (one.age >= one.life)
            {
                one.drawn.enabled = false;
                _spare.Push(one.drawn);
                _specks.RemoveAt(i);
                continue;
            }
            _specks[i] = one;
            one.drawn.enabled = true;
            GlowArt.Glide(one.drawn, cells, one.row + IrisSparkles.SizeRow(one.age / one.life, one.strong), one.at, IrisSparkles.Hangs);
        }
        if (_over) _time += seconds;
    }

    private void OnDestroy() => _light?.Gone();
}
