using UnityEngine;

// one piece of light whose shader works out every game pixel by itself (Rhodiola's, the Poison Shroom's): a flat square stretched over
// whole game pixels, its corner on the 64 a tile grid and never turned, so at any angle and size the light on it has no pixel of
// another size. it has its own copy of the material for its numbers; whoever makes one lets it go (Gone)
public class PixelLight
{
    private static readonly int QuadId = Shader.PropertyToID("_Quad");
    private static Sprite flat;

    // a white square a unit wide, by its bottom left corner
    public static Sprite Flat
    {
        get
        {
            if (flat != null) return flat;
            Texture2D white = Texture2D.whiteTexture;
            flat = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), Vector2.zero, white.width, 0, SpriteMeshType.FullRect);
            flat.name = "PixelLight";
            return flat;
        }
    }

    public readonly SpriteRenderer drawn;
    public readonly Material look;

    public PixelLight(string name, Transform group, Material light, int sortingLayer, int order)
    {
        drawn = new GameObject(name) { layer = group.gameObject.layer }.AddComponent<SpriteRenderer>();
        drawn.transform.SetParent(group, false);
        look = new Material(light) { name = name };
        drawn.sprite = Flat;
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

    private static readonly int SheetId = Shader.PropertyToID("_Sheet"), CellId = Shader.PropertyToID("_Cell"), SheetSizeId = Shader.PropertyToID("_SheetSize");
    private static readonly int ToCellId = Shader.PropertyToID("_ToCell"), FromId = Shader.PropertyToID("_From");

    // hands its shader the picture a body shows right now (BodyPicture.hlsl), whatever size its art has and however it is turned. corner:
    // as it was drawn with
    public void Read(SpriteRenderer body, Vector2 corner)
    {
        Sprite sprite = body.sprite;
        Transform on = body.transform;
        float unit = sprite.pixelsPerUnit, step = unit / GlowArt.PixelsPerTile;
        // one game pixel to the right and one up, and the corner, in the sprite's own pixels
        Vector3 right = on.InverseTransformVector(Vector3.right) * step, up = on.InverseTransformVector(Vector3.up) * step;
        Vector3 at = on.InverseTransformPoint(new Vector3(corner.x / GlowArt.PixelsPerTile, corner.y / GlowArt.PixelsPerTile, on.position.z)) * unit;
        float x = body.flipX ? -1f : 1f, y = body.flipY ? -1f : 1f;
        Rect cell = sprite.rect;
        Texture2D sheet = sprite.texture;
        look.SetTexture(SheetId, sheet);
        look.SetVector(SheetSizeId, new Vector4(1f / sheet.width, 1f / sheet.height, 0f, 0f));
        look.SetVector(CellId, new Vector4(cell.x, cell.y, cell.width, cell.height));
        look.SetVector(ToCellId, new Vector4(right.x * x, up.x * x, right.y * y, up.y * y));
        look.SetVector(FromId, new Vector4(at.x * x + sprite.pivot.x, at.y * y + sprite.pivot.y, 0f, 0f));
    }

    // the same for a picture nothing shows, drawn in a square of its own size, a pixel of it on every game pixel
    public void Read(Sprite sprite, bool flipped)
    {
        Rect cell = sprite.rect;
        Texture2D sheet = sprite.texture;
        look.SetTexture(SheetId, sheet);
        look.SetVector(SheetSizeId, new Vector4(1f / sheet.width, 1f / sheet.height, 0f, 0f));
        look.SetVector(CellId, new Vector4(cell.x, cell.y, cell.width, cell.height));
        look.SetVector(ToCellId, new Vector4(flipped ? -1f : 1f, 0f, 0f, 1f));
        look.SetVector(FromId, new Vector4(flipped ? cell.width : 0f, 0f, 0f, 0f));
    }

    public void Gone() => Object.Destroy(look);
}
