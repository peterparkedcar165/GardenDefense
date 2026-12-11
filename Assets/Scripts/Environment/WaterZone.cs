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
        // and only when the middle of its shadow is in this water tile (Tommy, 2026-12-05: the Snail since it's 1.25x drowned
        // when its body reached the water tile above its path; "if at least the water tile touches the middle point of the
        // shadow"). with no shadow showing, its feet
        if (WaterTile != null && Tile.At(insect.ShadowMiddle) != WaterTile) return;
        // an insect drawn bigger than 96 map pixels (the Queen Ant) wades through it (Tommy, 2026-12-02); the Snail still drowns (Insect.TooBigToDrown)
        if (insect.TooBigToDrown) return;
        // it stays in the water while it fades: one splash, one kill
        if (!insect.IsAlive) return;

        PlaySplash(insect.transform.position);
        insect.Kill(insect.lastSource);
    }

    // an insect drowning (Tommy, 2026-12-11: his Water splash, Resources/Sounds/Insects/waterSplash; volume 0.3 and pitch
    // 0.9 to 1.1, proposal). once a frame at most, so insects drowning together splash once. loaded the first time it's
    // needed, like UISounds, so no scene or prefab holds it
    private static SoundEffect _splash;
    private static bool _splashLoaded;
    private static int _splashFrame = -1;

    private static void PlaySplash(Vector3 at)
    {
        if (_splashFrame == Time.frameCount) return;
        if (!_splashLoaded)
        {
            _splashLoaded = true;
            AudioClip clip = Resources.Load<AudioClip>("Sounds/Insects/waterSplash");
            if (clip != null)
                _splash = new SoundEffect { clips = new[] { new SoundClip { clip = clip, volume = 0.3f, minPitch = 0.9f, maxPitch = 1.1f } } };
        }
        if (_splash == null) return;
        _splashFrame = Time.frameCount;
        SfxPlayer.Play(_splash, at);
    }

    // the water tile this zone covers
    private Tile waterTile;
    private Tile WaterTile => waterTile != null ? waterTile : (waterTile = GetComponentInParent<Tile>());

    // a tile's ground level: lowground 0, the ground 1, highground 2 (off the grid counts as the ground)
    private static int Level(Tile tile) => tile == null ? 1 : tile.isHighground ? 2 : tile.isLowground ? 0 : 1;
}
