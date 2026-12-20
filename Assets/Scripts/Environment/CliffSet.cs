using UnityEngine;
using UnityEngine.Tilemaps;

// one biome's cliff art for CliffBuilder (Tommy, 2026-11-27, gd_cliffs_border): the tiles in the order the
// art's lookup tables count them, left to right and top to bottom on each sheet. since 2026-12-19 (Tommy's ledge shadows,
// option B, GD - Cliff Ledge Shadows Prompt) the day and desert sets carry their art's own tables
[CreateAssetMenu(fileName = "CliffSet", menuName = "Scriptable Objects/Cliff Set")]
public class CliffSet : ScriptableObject
{
    [Tooltip("the cliff top pieces (103 in the ledge shadow sheets, cliff_tops_ledge.png): they go on raised cells")]
    public TileBase[] topTiles;
    [Tooltip("the rock face and shadow pieces (31 in the ledge shadow sheets, cliff_faces_ledge.png): they go on low cells beside or under a cliff")]
    public TileBase[] faceTiles;

    // the art's own lookup tables: the piece for each of the 256 neighbour patterns (CliffBuilder's bits), -1 none. empty:
    // CliffBuilder's built in tables, the ones the first cliff art came with (77 tops, 17 faces)
    [Tooltip("the top piece for each of the 256 neighbour patterns, -1 none; empty for CliffBuilder's own table")]
    public int[] topLut;
    [Tooltip("the face piece for each of the 256 neighbour patterns, -1 none; empty for CliffBuilder's own table")]
    public int[] faceLut;
}
