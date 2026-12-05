using UnityEngine;
using UnityEngine.Tilemaps;

// draws nothing: put as an editor preview tile on a cell, it shows the cell as it will be once a stroke has taken its tile
// away (GardenBrushEditor), the way Unity's own erase preview does
public class PreviewBlankTile : TileBase
{
    private static PreviewBlankTile _instance;

    public static PreviewBlankTile Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = CreateInstance<PreviewBlankTile>();
                _instance.hideFlags = HideFlags.HideAndDontSave;
            }
            return _instance;
        }
    }

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        tileData.sprite = null;
        tileData.color = Color.white;
        tileData.transform = Matrix4x4.identity;
        tileData.flags = TileFlags.None;
        tileData.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
    }
}
