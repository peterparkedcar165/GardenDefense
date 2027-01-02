using UnityEngine;

// one piece of light whose shader works out every game pixel by itself (RhodiolaHealLight, RhodiolaRegenLight, RhodiolaReviveLight): a flat square stretched
// over whole game pixels, its corner on the 64 a tile grid and never turned, so at any angle and size the light on it has no pixel of
// another size. it has its own copy of the material for its numbers; whoever makes one lets it go (Gone)
public class PixelLight
{
    private static readonly int QuadId = Shader.PropertyToID("_Quad");
    private static Sprite flat;

    public readonly SpriteRenderer drawn;
    public readonly Material look;

    public PixelLight(string name, Transform group, Material light, int sortingLayer, int order)
    {
        if (flat == null)
        {
            Texture2D white = Texture2D.whiteTexture;
            flat = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), Vector2.zero, white.width, 0, SpriteMeshType.FullRect);
            flat.name = "PixelLight";
        }
        drawn = new GameObject(name) { layer = group.gameObject.layer }.AddComponent<SpriteRenderer>();
        drawn.transform.SetParent(group, false);
        look = new Material(light) { name = name };
        drawn.sprite = flat;
        drawn.sharedMaterial = look;
        drawn.sortingLayerID = sortingLayer;
        drawn.sortingOrder = order;
        drawn.enabled = false;
    }

    // corner: its bottom left, in game pixels in the world. size: whole game pixels. a, b: the two numbers of its light that go with
    // the size (_Quad)
    public void Draw(Vector2 corner, Vector2 size, float a, float b) => Place(corner / GlowArt.PixelsPerTile, size / GlowArt.PixelsPerTile, size, a, b);

    // the same for one that goes by another picture's pixels: its corner and how wide and high it is in the world, and in pixels
    public void Place(Vector3 corner, Vector2 wide, Vector2 pixels, float a, float b)
    {
        drawn.transform.position = corner;
        drawn.transform.localScale = new Vector3(wide.x, wide.y, 1f);
        look.SetVector(QuadId, new Vector4(pixels.x, pixels.y, a, b));
        drawn.enabled = true;
    }

    public void Gone() => Object.Destroy(look);
}
