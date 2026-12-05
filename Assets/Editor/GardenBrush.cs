using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;

// the tile palette's default brush (Tommy, 2026-12-05: "when hovering over the tiles, we can see a preview of what will be
// changed, same thing for all the other brushes"). it paints exactly like Unity's own; only its hover preview is more
// (GardenBrushEditor): it also shows what the editor hooks change right after a stroke on other maps and cells
[CustomGridBrush(false, false, true, "Garden Brush")]
public class GardenBrush : GridBrush
{
}
