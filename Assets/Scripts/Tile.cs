using UnityEngine;
using System.Collections.Generic;

public enum TileType
{
    Grass, Dirt, Water, Path, Potted, WaterPotted, Cave, Obstacle, Sand, Snow, Heat, Seafloor
    /* Grass-element plants will be able to be placed on Grass, others won't, except for Flower Pot
    Every plant that is non-aquatic will be placeable on Dirt and Potted
    Aquatic plants can be placed in Water, Pondplanters allow terrian plants to be placed on water
    Water Pot will allow aquatic plants to be placed on ground
    Cave ground requires Flower Pot and Water Pot */
}

public class Tile : MonoBehaviour
{
    // Global position → tile lookup so WaterZone can find neighbours at runtime
    public static readonly Dictionary<Vector2Int, Tile> allTiles = new Dictionary<Vector2Int, Tile>();
    public static Vector2Int TileKey(Vector3 pos) =>
        new Vector2Int(Mathf.RoundToInt(pos.x * 2), Mathf.RoundToInt(pos.y * 2));

    private void Awake()  => allTiles[TileKey(transform.position)] = this;

    // the tile a point is on, or null off the grid (the obstacle cell a line of sight starts in, LightMask.OwnCell)
    // whether a point stands on one of the map's tiles, inside its square (Tommy, 2026-12-04: insects count as on the map only
    // there). a scene with no tiles counts as all map
    public static bool OnATile(Vector3 point)
    {
        if (allTiles.Count == 0) return true;
        Tile tile = At(point);
        if (tile == null) return false;
        Vector2 apart = (Vector2)(point - tile.transform.position);
        float half = CellSize * 0.5f + 0.001f;
        return Mathf.Abs(apart.x) <= half && Mathf.Abs(apart.y) <= half;
    }

    public static Tile At(Vector3 point)
    {
        Tile best = null;
        float bestSqr = 0.51f;
        int kx = Mathf.FloorToInt(point.x * 2f), ky = Mathf.FloorToInt(point.y * 2f);
        for (int dx = -1; dx <= 2; dx++)
            for (int dy = -1; dy <= 2; dy++)
            {
                if (!allTiles.TryGetValue(new Vector2Int(kx + dx, ky + dy), out Tile t) || t == null) continue;
                float sqr = ((Vector2)(t.transform.position - point)).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = t; }
            }
        return best;
    }
    // only takes out its own entry: a tile of the next scene may already sit under the same key
    private void OnDestroy()
    {
        Vector2Int key = TileKey(transform.position);
        if (allTiles.TryGetValue(key, out Tile registered) && ReferenceEquals(registered, this))
            allTiles.Remove(key);
    }

    // world-space bounding box of every currently-registered tile, cached lazily and rebuilt
    // once per scene (tiles are level-authored and static once loaded, so the set of keys in
    // allTiles doesn't otherwise change mid-level). lets anything (e.g. projectiles) cheaply
    // check "am I still over the playable grid" without re-scanning allTiles every frame
    private static bool _boundsValid;
    private static float _minX, _maxX, _minY, _maxY;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetBoundsCacheOnLoad()
    {
        _boundsValid = false;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => _boundsValid = false;
    }

    private static void EnsureBounds()
    {
        if (_boundsValid || allTiles.Count == 0) return;

        _minX = _minY = float.MaxValue;
        _maxX = _maxY = float.MinValue;
        foreach (Vector2Int key in allTiles.Keys)
        {
            float x = key.x * 0.5f;
            float y = key.y * 0.5f;
            if (x < _minX) _minX = x;
            if (x > _maxX) _maxX = x;
            if (y < _minY) _minY = y;
            if (y > _maxY) _maxY = y;
        }
        _boundsValid = true;
    }

    // true if worldPos falls within the playable tile grid, plus a 2-tile grace margin beyond
    // its outer edge (so things don't despawn the instant they clip past the last row of
    // tiles). if no tiles are registered yet (e.g. called before the level finishes loading),
    // defaults to true so nothing gets destroyed prematurely
    private const float TileSize = 0.5f;

    // placement tiles sit this far apart in world units (the level grid's cell size, see
    // DaytimeGridManager.GridToWorld). how mulches and fertilizers turn a radius in tiles into a distance
    public const float CellSize = 1f;
    private const float GraceTiles = 2f;

    public static bool IsInsideGrid(Vector3 worldPos)
    {
        EnsureBounds();
        if (!_boundsValid) return true;

        const float margin = TileSize * 0.5f + GraceTiles * TileSize;
        return worldPos.x >= _minX - margin && worldPos.x <= _maxX + margin
            && worldPos.y >= _minY - margin && worldPos.y <= _maxY + margin;
    }

    public bool isOccupied = false, isHighground = false, isLowground = false;
    public DeadPlantRecord deadPlant;
    // a plant fell here and can be brought back. unity fills deadPlant with an empty record on every tile
    // (the class is serializable), so the record alone says nothing: a fallen plant's record has its prefab
    public bool HasDeadPlant => deadPlant != null && deadPlant.prefab != null;
    public bool isWaterAdjacent = false;
    public bool isHeatAdjacent  = false;
    // true if this exact tile radiates heat, independent of its resolved tileType — lets a
    // heat tile also be painted as a collider/path/water tile without losing its warmth
    public bool isHeatSource    = false;
    // true for Underwater levels' air bubble tiles: a plant standing here doesn't lose Air
    public bool isAirBubble     = false;
    // only the very top of pines covers this cell (GridTilemaps.IsTreeTop, Tommy 2026-11-28): it's open ground, and a
    // plant or pot standing here is drawn behind the trees (Plant.SortUnderTrees)
    public bool underTreeTop    = false;
    public FlowerPot flowerPot;
    public WaterPot  waterPot;

    // an obstacle that doesn't block sight: a LowCollider cell (Tommy, 2026-11-28). kept on its box (ObstacleZone)
    private bool _obstacleBlocksSight = true;
    public bool obstacleBlocksSight
    {
        get => _obstacleBlocksSight;
        set
        {
            _obstacleBlocksSight = value;
            ObstacleZone zone = GetComponentInChildren<ObstacleZone>();
            if (zone != null) zone.blocksSight = value;
            LightMask.MarkDirty();
        }
    }

    private TileType _tileType;
    public TileType tileType
    {
        get => _tileType;
        set
        {
            _tileType = value;
            if (value == TileType.Water || value == TileType.WaterPotted)
                SpawnWaterZone();
            if (value == TileType.Obstacle)
                SpawnObstacleZone();
        }
    }

    private void SpawnWaterZone()
    {
        if (GetComponentInChildren<WaterZone>() != null) return;

        GameObject zone = new GameObject("WaterZone");
        zone.transform.SetParent(transform);
        zone.transform.localPosition = Vector3.zero;
        zone.layer = LayerMask.NameToLayer("Ignore Raycast");

        BoxCollider2D col = zone.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(0.7f, 0.7f);

        zone.AddComponent<WaterZone>();
    }

    private void SpawnObstacleZone()
    {
        if (GetComponentInChildren<ObstacleZone>() != null) return;

        GameObject zone = new GameObject("ObstacleZone");
        zone.transform.SetParent(transform);
        zone.transform.localPosition = Vector3.zero;
        zone.layer = LayerMask.NameToLayer("Obstacle");

        BoxCollider2D col = zone.AddComponent<BoxCollider2D>();
        col.isTrigger = false;
        col.size = new Vector2(0.9f, 0.9f);

        zone.AddComponent<ObstacleZone>().blocksSight = _obstacleBlocksSight;
    }

    // an obstacle cell's final shape (Tommy, 2026-11-28; the grid managers call this once the cell's type is set). its
    // art's exact pixels are kept for line of sight (LightMask), and a boulder or bush cell pushes insects with that
    // outline instead of the box, a tree or forest cell keeping the box (Tommy chose the split so forest walls stay
    // solid). art without anything solid keeps the box
    public void ShapeObstacle(Sprite sprite, Matrix4x4 tileMatrix)
    {
        ObstacleZone zone = GetComponentInChildren<ObstacleZone>();
        if (zone == null) return;
        PixelMask.Shape art = PixelMask.Of(sprite);
        if (art == null || art.smooth.Count == 0) return;
        zone.art = art;
        zone.artMatrix = tileMatrix;
        if (OutlinedObstacle(sprite))
        {
            BoxCollider2D box = zone.GetComponent<BoxCollider2D>();
            if (box != null)
            {
                box.enabled = false;
                Destroy(box);
            }
            PolygonCollider2D shape = zone.gameObject.AddComponent<PolygonCollider2D>();
            shape.pathCount = art.smooth.Count;
            // where the tilemap draws the sprite: the cell's middle, through the tile's own matrix
            Matrix4x4 toWorld = Matrix4x4.Translate(zone.transform.position) * tileMatrix;
            for (int i = 0; i < art.smooth.Count; i++)
            {
                Vector2[] src = art.smooth[i];
                Vector2[] path = new Vector2[src.Length];
                for (int k = 0; k < src.Length; k++)
                    path[k] = zone.transform.InverseTransformPoint(toWorld.MultiplyPoint3x4(src[k]));
                shape.SetPath(i, path);
            }
        }
        LightMask.MarkDirty();
    }

    // the cells whose sight and push shape is their art's outline: boulders (the short LowCollider ones too) and bushes
    private static bool OutlinedObstacle(Sprite sprite)
    {
        string name = sprite.name.ToLowerInvariant();
        return name.Contains("boulder") || name.Contains("bush");
    }

    private void OnMouseDown()
    {
        if (UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;

        Debug.Log("Tile clicked");
        if (isOccupied){
            Debug.Log("Tile is occupied, cannot place");
            return;
        }

        PlantSelector selector = FindAnyObjectByType<PlantSelector>();
        if (selector == null) return;

        if (selector.uprootMode && tileType == TileType.Potted && flowerPot != null)
        {
            float refundRate = GameManager.instance.currentWave == 0 ? 1f : 0.5f;
            GameManager.instance.SunCount += Mathf.CeilToInt(FlowerPot.SunCost * refundRate);
            GameManager.instance.UpdateSun();
            tileType = flowerPot.originalTileType;
            Destroy(flowerPot.gameObject);
            flowerPot = null;
            return;
        }

        if (selector.uprootMode && tileType == TileType.WaterPotted && waterPot != null)
        {
            float refundRate = GameManager.instance.currentWave == 0 ? 1f : 0.5f;
            GameManager.instance.SunCount += Mathf.CeilToInt(WaterPot.SunCost * refundRate);
            GameManager.instance.UpdateSun();
            WaterZone wz = GetComponentInChildren<WaterZone>();
            if (wz != null) Destroy(wz.gameObject);
            tileType = waterPot.originalTileType;
            Destroy(waterPot.gameObject);
            waterPot = null;
            return;
        }

        if (selector.flowerPotMode)
        {
            if (tileType == TileType.Water || tileType == TileType.Path || tileType == TileType.Potted || tileType == TileType.WaterPotted || tileType == TileType.Obstacle || tileType == TileType.Heat) return;
            if (selector.flowerPotPrefab == null || GameManager.instance == null) return;
            if (GameManager.instance.SpendSun(FlowerPot.SunCost))
            {
                GameObject potObj = Instantiate(selector.flowerPotPrefab, transform.position, Quaternion.identity);
                flowerPot = potObj.GetComponent<FlowerPot>();
                flowerPot.originalTileType = tileType;
                // the pot look bought in the nursery: its sprite, and its bonus for the plant in it (Tommy, 2026-11-30)
                PotBonus.Dress(potObj, this, PotKind.FlowerPot);
                // under tree tops it's drawn behind the trees, under the plant it will hold
                if (underTreeTop) Plant.SortBehindTrees(potObj, Plant.UnderTreesOrder - 1);
                tileType = TileType.Potted;
                selector.flowerPotMode = false;
            }
            return;
        }

        if (selector.waterPotMode)
        {
            if (tileType == TileType.Water || tileType == TileType.Path || tileType == TileType.Potted || tileType == TileType.WaterPotted || tileType == TileType.Obstacle || tileType == TileType.Heat) return;
            if (selector.waterPotPrefab == null || GameManager.instance == null) return;
            if (GameManager.instance.SpendSun(WaterPot.SunCost))
            {
                GameObject potObj = Instantiate(selector.waterPotPrefab, transform.position, Quaternion.identity);
                waterPot = potObj.GetComponent<WaterPot>();
                waterPot.originalTileType = tileType;
                PotBonus.Dress(potObj, this, PotKind.WaterPot);
                if (underTreeTop) Plant.SortBehindTrees(potObj, Plant.UnderTreesOrder - 1);
                tileType = TileType.WaterPotted;
                selector.waterPotMode = false;
            }
            return;
        }

        if (selector.transplantMode)
        {
            Plant transplanting = selector.transplantingPlant;
            if (transplanting == null) { selector.CancelTransplantMode(); return; }
            if (System.Array.IndexOf(transplanting.allowedTiles, tileType) == -1)
            {
                Debug.Log("Cannot transplant here!");
                return;
            }
            transplanting.TriggerTransplant(this);
            selector.CancelTransplantMode();
            return;
        }

        if (selector.SelectedPlant == null)
        return;

        GameManager gm = FindAnyObjectByType<GameManager>();
        Debug.Log("Found game manager");
        if (gm == null)
        {
            Debug.Log("Gm is null");
            return;
        }


        Plant selectedPlant = selector.SelectedPlant.GetComponent<Plant>();
        if (System.Array.IndexOf(selectedPlant.allowedTiles, tileType) == -1)
        {
            Debug.Log("Cannot be planted here!");
            return;
        }

        if (selectedPlant.data.plantName == "AcornKnight" && TutorialManager.instance != null
            && TutorialManager.instance.BlocksAcornKnightPlacement(tileType))
        {
            Debug.Log("Tutorial: cannot place the Acorn Knight on this tile type right now");
            return;
        }

        int cost = FertilizerManager.GetPlacementCost(selectedPlant.data);
        Debug.Log("Cost of selected plant is: " + cost);

        if (gm.SpendSun(cost))
        {
            // the ghost here can't be revived any more, its exp is kept for the level
            Plant.DiscardDeadRecord(this);
            GameObject placedPlant = Instantiate(selector.SelectedPlant, transform.position, Quaternion.identity);
            GameManager.instance.PlaySound(GameManager.instance.plantPlace);
            Plant plant = placedPlant.GetComponent<Plant>();
            plant.selfPrefab = selector.SelectedPlant;
            plant.totalSunSpent += cost;
            plant.occupiedTile = this;
            Plant.ClearGhostsOfSameType(plant);
            plant.ApplyHighgroundBonus(isHighground);
            plant.SortUnderTrees();
            plant.SitInPot();
            isOccupied = true;
            GetComponent<Collider2D>().enabled = false;
            selector.ClearSelection();
            FertilizerManager.instance?.NotifyPlantBought(plant);
            Debug.Log("Spent " + cost);

            if (selectedPlant.data.plantName == "AcornKnight")
            {
                if (tileType == TileType.Dirt)
                    TutorialManager.instance?.NotifyEvent(TutorialEvents.PlaceAcornKnightOnDirt);
                else if (tileType == TileType.Grass)
                    TutorialManager.instance?.NotifyEvent(TutorialEvents.PlaceAcornKnightOnGrass);
            }
            else if (selectedPlant.data.plantName == "Sunflower" && tileType == TileType.Dirt)
            {
                TutorialManager.instance?.NotifyEvent(TutorialEvents.PlaceSunflowerOnDirt);
            }
            else if (selectedPlant.data.plantName == "Waterlily" && tileType == TileType.Water)
            {
                TutorialManager.instance?.NotifyEvent(TutorialEvents.PlaceWaterlilyOnWater);
            }
        }
    }
}
