using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

public class UnderwaterGridManager : MonoBehaviour
{
    public int rows, columns;
    public GameObject underwaterTilePrefab;

    [Header("Tilemaps")]
    [SerializeField] private Tilemap groundTilemap;
    [SerializeField] private Tilemap pathTilemap;
    [SerializeField] private Tilemap colliderTilemap;
    // obstacles that don't block sight (Tommy, 2026-11-28). left empty, the "LowCollider" tilemap beside Collider
    [SerializeField] private Tilemap lowColliderTilemap;
    [SerializeField] private Tilemap highgroundGroundTilemap;
    [SerializeField] private Tilemap lightColliderTilemap;
    [SerializeField] private Tilemap airBubbleTilemap;

    [Header("Lights")]
    private float lightRadius = 3f;
    private float lightInnerRadius = 1.2f;
    private float lightIntensity   = 0.35f;
    private float lightFalloff     = 0.2f;

    void Start()
    {
        GenerateGrid();
        SpawnLightTilemapLights();
    }

    void GenerateGrid()
    {
        if (lowColliderTilemap == null)
            lowColliderTilemap = GridTilemaps.Sibling(colliderTilemap != null ? colliderTilemap : groundTilemap, "LowCollider");
        // the pine forests' own map beside Collider (Tommy, 2026-11-29), found by its name
        Tilemap treesTilemap = GridTilemaps.Sibling(colliderTilemap != null ? colliderTilemap : groundTilemap, PineForestTile.TreesMap);
        GridTilemaps.DrawTreesOnTop(treesTilemap);
        Dictionary<Vector2Int, Tile> tileMap = new Dictionary<Vector2Int, Tile>();

        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                Vector3 worldPos = GridToWorld(x, y);
                GameObject tileGO = Instantiate(underwaterTilePrefab, worldPos, Quaternion.identity, transform);
                Tile t = tileGO.GetComponent<Tile>();
                tileMap[new Vector2Int(x, y)] = t;

                Vector3Int cell = groundTilemap.WorldToCell(worldPos);

                // LightCollider counts as a collider too, same as every other biome's campfire-style tile
                // the pine forest (its Trees map, or Collider on older maps): its very top row is open ground a plant can
                // stand under (Tommy, 2026-11-28), the rest an obstacle; a bush or stone on Collider is one either way
                GridTilemaps.Forest forest = GridTilemaps.ForestAt(treesTilemap, colliderTilemap, cell, out Tilemap forestMap);
                bool colliderIsForest    = forest != GridTilemaps.Forest.None && forestMap == colliderTilemap;
                bool hasCollider         = (colliderTilemap != null && colliderTilemap.HasTile(cell) && !colliderIsForest)
                                         || forest == GridTilemaps.Forest.Trunk
                                         || (lightColliderTilemap != null && lightColliderTilemap.HasTile(cell));
                bool hasLowCollider      = lowColliderTilemap      != null && lowColliderTilemap.HasTile(cell);
                bool hasPath             = pathTilemap             != null && pathTilemap.HasTile(cell);
                bool hasHighgroundGround = highgroundGroundTilemap != null && highgroundGroundTilemap.HasTile(cell);
                bool hasAirBubble        = airBubbleTilemap        != null && airBubbleTilemap.HasTile(cell);

                // priority: collider > low collider (sees through) > path > ground (default seafloor). air bubble is a
                // standalone flag, independent of tileType — a bubble can sit on any tile
                if      (hasCollider) t.tileType = TileType.Obstacle;
                else if (hasLowCollider) { t.obstacleBlocksSight = false; t.tileType = TileType.Obstacle; }
                else if (hasPath)     t.tileType = TileType.Path;
                else                  t.tileType = TileType.Seafloor;

                if (hasHighgroundGround) t.isHighground = true;
                // a ledge cell (the ledge brush, Tommy 2026-12-09) is cliff only: no plant stands there, and it blocks no sight
                // itself (its cliffs do). a boulder on it stays the obstacle it is
                if (!hasCollider && LedgeFloors.IsLedge(highgroundGroundTilemap, cell)) { t.obstacleBlocksSight = false; t.tileType = TileType.Obstacle; }
                t.underTreeTop = forest == GridTilemaps.Forest.Top;
                GridTilemaps.ShapeObstacle(t, cell, colliderIsForest ? null : colliderTilemap, lowColliderTilemap, lightColliderTilemap,
                    forest == GridTilemaps.Forest.Trunk ? forestMap : null);
                if (hasAirBubble) t.isAirBubble = true;
            }
        }

        // what a cell is once the pickaxe breaks its rock (Tommy, 2026-11-30): the order above without the rocks (a lamp
        // on LightCollider still blocks it)
        GridTilemaps.SetLevel(groundTilemap, colliderTilemap, lowColliderTilemap, cell =>
            LedgeFloors.IsLedge(highgroundGroundTilemap, cell) ? TileType.Obstacle
            : GridTilemaps.ForestAt(treesTilemap, colliderTilemap, cell, out _) == GridTilemaps.Forest.Trunk
                || GridTilemaps.Has(lightColliderTilemap, cell) ? TileType.Obstacle
            : GridTilemaps.Has(pathTilemap, cell) ? TileType.Path
            : TileType.Seafloor);
    }

    private void SpawnLightTilemapLights()
    {
        int[] sortingLayerIDs = GetAllSortingLayerIDs();
        SpawnLightsFrom(lightColliderTilemap, sortingLayerIDs);
    }

    private void SpawnLightsFrom(Tilemap lightTilemap, int[] sortingLayerIDs)
    {
        if (lightTilemap == null) return;

        BoundsInt bounds = lightTilemap.cellBounds;

        foreach (Vector3Int cell in bounds.allPositionsWithin)
        {
            if (!lightTilemap.HasTile(cell)) continue;

            Vector3 worldCenter = lightTilemap.GetCellCenterWorld(cell);

            GameObject lightGO = new GameObject("UnderwaterLight");
            lightGO.transform.SetParent(transform);
            lightGO.transform.position = worldCenter;

            Light2D light = lightGO.AddComponent<Light2D>();
            light.lightType            = Light2D.LightType.Point;
            light.pointLightOuterRadius = lightRadius;
            light.pointLightInnerRadius = Mathf.Min(lightInnerRadius, lightRadius);
            light.intensity            = lightIntensity;
            light.falloffIntensity     = lightFalloff;
            light.targetSortingLayers  = sortingLayerIDs;

            DarknessManager.RegisterLightSource(lightGO.transform, lightRadius);
        }
    }

    private int[] GetAllSortingLayerIDs()
    {
        var layers = SortingLayer.layers;
        int[] ids = new int[layers.Length];
        for (int i = 0; i < layers.Length; i++)
            ids[i] = layers[i].id;
        return ids;
    }

    private Vector3 GridToWorld(int x, int y)
    {
        return new Vector3(x - (columns + 4) / 2f, y - (rows - 1) / 2f, 0) + transform.position;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        GUIStyle labelStyle = new GUIStyle();
        labelStyle.normal.textColor = Color.black;
        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                Vector3 pos = GridToWorld(x, y);
                Gizmos.DrawWireCube(pos, Vector3.one);
                UnityEditor.Handles.Label(pos + new Vector3(-0.4f, -0.2f, 0), $"({x},{y})", labelStyle);
            }
        }
    }
#endif
}
