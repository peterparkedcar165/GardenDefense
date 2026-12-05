using UnityEngine;

public class WaterZone : MonoBehaviour
{
    private void Start()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        if (col == null) return;

        // Each edge starts at the tile centre (0) and only extends toward water neighbours.
        // Non-neighbour sides stay at 0, so the collider lives entirely on the interior side.
        float minX = 0f, maxX = 0f;
        float minY = 0f, maxY = 0f;

        Vector3 p = transform.parent != null ? transform.parent.position : transform.position;

        if (Tile.allTiles.TryGetValue(Tile.TileKey(p + Vector3.right), out Tile r) && r.tileType == TileType.Water) maxX =  0.5f;
        if (Tile.allTiles.TryGetValue(Tile.TileKey(p + Vector3.left),  out Tile l) && l.tileType == TileType.Water) minX = -0.5f;
        if (Tile.allTiles.TryGetValue(Tile.TileKey(p + Vector3.up),    out Tile u) && u.tileType == TileType.Water) maxY =  0.5f;
        if (Tile.allTiles.TryGetValue(Tile.TileKey(p + Vector3.down),  out Tile d) && d.tileType == TileType.Water) minY = -0.5f;

        // Isolated tile with no water neighbours: fall back to a small centred trigger
        if (minX == 0f && maxX == 0f) { minX = -0.25f; maxX = 0.25f; }
        if (minY == 0f && maxY == 0f) { minY = -0.25f; maxY = 0.25f; }

        col.size   = new Vector2(maxX - minX, maxY - minY);
        col.offset = new Vector2((maxX + minX) * 0.5f, (maxY + minY) * 0.5f);
    }

    // the insect each overlapping collider belongs to (null for anything that is not an insect),
    // looked up once when it enters instead of on every physics step it stays
    private readonly System.Collections.Generic.Dictionary<Collider2D, Insect> insectByCollider =
        new System.Collections.Generic.Dictionary<Collider2D, Insect>();

    private void OnTriggerEnter2D(Collider2D other) => Check(other);
    private void OnTriggerStay2D(Collider2D other) => Check(other);
    private void OnTriggerExit2D(Collider2D other) => insectByCollider.Remove(other);

    private void Check(Collider2D other)
    {
        if (!insectByCollider.TryGetValue(other, out Insect insect))
        {
            insect = other.GetComponentInParent<Insect>();
            insectByCollider[other] = insect;
        }
        if (insect == null || insect.isFlying || insect.HasEffect<Airborne>()) return;
        if (insect.visual != null && insect.visual.localPosition.y > 0.4f) return;
        // only water on the ground the insect stands on drowns it (Tommy, 2026-12-02): one on low ground whose hitbox
        // reaches the water of a highground beside it lives
        Tile underFeet = Tile.At(insect.transform.position);
        if (Level(WaterTile) != Level(underFeet)) return;
        // and only where its shadow touches the water (Tommy, 2026-12-05: the Snail since it's 1.25x drowned when its body
        // reached the water tile above its path; "check for if their shadows touch the water"). with no shadow showing, only
        // the water its feet are in
        Rect? shadow = insect.ShadowRect;
        if (shadow.HasValue) { if (!shadow.Value.Overlaps(ZoneRect)) return; }
        else if (underFeet != null && WaterTile != null && underFeet != WaterTile) return;
        // an insect drawn bigger than 96 map pixels (the Queen Ant) wades through it (Tommy, 2026-12-02); the Snail still drowns (Insect.TooBigToDrown)
        if (insect.TooBigToDrown) return;

        insect.Kill(insect.lastSource);
    }

    // the water this zone covers on the ground, as a rect (its trigger box), compared flat so depth never matters
    private BoxCollider2D zoneBox;
    private Rect ZoneRect
    {
        get
        {
            if (zoneBox == null) zoneBox = GetComponent<BoxCollider2D>();
            if (zoneBox == null) return new Rect(transform.position.x - 0.25f, transform.position.y - 0.25f, 0.5f, 0.5f);
            Bounds b = zoneBox.bounds;
            return new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
        }
    }

    // the water tile this zone covers
    private Tile waterTile;
    private Tile WaterTile => waterTile != null ? waterTile : (waterTile = GetComponentInParent<Tile>());

    // a tile's ground level: lowground 0, the ground 1, highground 2 (off the grid counts as the ground)
    private static int Level(Tile tile) => tile == null ? 1 : tile.isHighground ? 2 : tile.isLowground ? 0 : 1;
}
