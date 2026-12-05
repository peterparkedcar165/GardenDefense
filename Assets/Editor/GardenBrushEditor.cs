using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

// the Garden Brush's hover preview (Tommy, 2026-12-05): Unity's own preview shows the brush's tiles on the map it paints,
// and the neighbours on that map that change with them. this adds what the editor hooks do right after a stroke, so the
// preview is what the map will be:
// - painting on Collider or LowCollider clears that cell on the other one (ColliderExclusivity)
// - a pine painted on Collider moves to the Trees map and joins the forest there (PineForestTrees)
// - anything else painted on Collider or LowCollider over a pine takes that cell off the forest, tree tops excepted
//   (PineForestTrees.ClearPinesUnder)
// - painting or erasing raised ground redraws the cliffs round it (CliffBuilder)
// and every changed cell's neighbours are redrawn, so forests, paths and water show their new shapes for an erase too.
// a cell that will be emptied shows empty (PreviewBlankTile). flood fill keeps Unity's own preview
[CustomEditor(typeof(GardenBrush))]
public class GardenBrushEditor : GridBrushEditor
{
    // how far a cell's look reaches its neighbours: pines read 1 across and 2 up and down, paths and water 1 round
    private const int Reach = 2;

    // the previews this editor added on other maps, and the cells it redrew, to put back when the preview goes
    private readonly List<KeyValuePair<Tilemap, Vector3Int>> _added = new List<KeyValuePair<Tilemap, Vector3Int>>();
    private readonly HashSet<KeyValuePair<Tilemap, Vector3Int>> _redrawn = new HashSet<KeyValuePair<Tilemap, Vector3Int>>();

    public override void PaintPreview(GridLayout gridLayout, GameObject brushTarget, Vector3Int position)
    {
        base.PaintPreview(gridLayout, brushTarget, position);
        Vector3Int min = position - brush.pivot;
        AddConsequences(brushTarget, new BoundsInt(min, brush.size), false);
    }

    public override void BoxFillPreview(GridLayout gridLayout, GameObject brushTarget, BoundsInt position)
    {
        base.BoxFillPreview(gridLayout, brushTarget, position);
        AddConsequences(brushTarget, position, false);
    }

    public override void ErasePreview(GridLayout gridLayout, GameObject brushTarget, Vector3Int position)
    {
        base.ErasePreview(gridLayout, brushTarget, position);
        Vector3Int min = position - brush.pivot;
        AddConsequences(brushTarget, new BoundsInt(min, brush.size), true);
    }

    public override void ClearPreview()
    {
        base.ClearPreview();
        foreach (KeyValuePair<Tilemap, Vector3Int> added in _added)
            if (added.Key != null) added.Key.SetEditorPreviewTile(added.Value, null);
        _added.Clear();
        foreach (KeyValuePair<Tilemap, Vector3Int> cell in _redrawn)
            if (cell.Key != null) cell.Key.RefreshTile(cell.Value);
        _redrawn.Clear();
    }

    // what the stroke previewed on map within bounds does once it's made
    private void AddConsequences(GameObject brushTarget, BoundsInt bounds, bool erase)
    {
        Tilemap map = brushTarget != null ? brushTarget.GetComponent<Tilemap>() : null;
        if (map == null || EditorApplication.isPlayingOrWillChangePlaymode) return;

        // the cells the stroke changes, and the tile each gets (null for an erase)
        var stroke = new List<KeyValuePair<Vector3Int, TileBase>>();
        foreach (Vector3Int cell in bounds.allPositionsWithin)
        {
            TileBase previewed = map.GetEditorPreviewTile(cell);
            if (previewed == null) continue;
            stroke.Add(new KeyValuePair<Vector3Int, TileBase>(cell, erase ? null : previewed));
        }
        if (stroke.Count == 0) return;

        if (!erase && (map.name == "Collider" || map.name == "LowCollider")) ObstacleConsequences(map, stroke);
        CliffConsequences(map, stroke, erase);

        foreach (KeyValuePair<Vector3Int, TileBase> s in stroke) Redraw(map, s.Key);
    }

    private void ObstacleConsequences(Tilemap map, List<KeyValuePair<Vector3Int, TileBase>> stroke)
    {
        Tilemap other = GridTilemaps.Sibling(map, map.name == "Collider" ? "LowCollider" : "Collider");
        Tilemap trees = GridTilemaps.Sibling(map, PineForestTile.TreesMap);
        Tilemap collider = map.name == "Collider" ? map : other;

        // the other collider map's cells and the pine cells this stroke clears, judged on the maps as they are now
        var clear = new List<KeyValuePair<Tilemap, Vector3Int>>();
        var pines = new List<KeyValuePair<Vector3Int, TileBase>>();
        foreach (KeyValuePair<Vector3Int, TileBase> s in stroke)
        {
            if (s.Value is PineForestTile)
            {
                if (map.name == "Collider") pines.Add(s);
                continue;
            }
            if (other != null && other.HasTile(s.Key)) clear.Add(new KeyValuePair<Tilemap, Vector3Int>(other, s.Key));
            if (GridTilemaps.ForestAt(trees, collider, s.Key, out Tilemap holder) == GridTilemaps.Forest.Trunk && holder != null && holder != map)
                clear.Add(new KeyValuePair<Tilemap, Vector3Int>(holder, s.Key));
        }
        foreach (KeyValuePair<Tilemap, Vector3Int> c in clear) Show(c.Key, c.Value, PreviewBlankTile.Instance);

        // a pine painted on Collider lands on the Trees map, leaving its Collider cell empty
        if (trees == null) return;
        foreach (KeyValuePair<Vector3Int, TileBase> p in pines)
        {
            map.SetEditorPreviewTile(p.Key, PreviewBlankTile.Instance);
            Show(trees, p.Key, p.Value);
        }
    }

    private void CliffConsequences(Tilemap map, List<KeyValuePair<Vector3Int, TileBase>> stroke, bool erase)
    {
        foreach (CliffBuilder builder in Object.FindObjectsByType<CliffBuilder>(FindObjectsInactive.Exclude))
        {
            if (builder == null || builder.raisedMaps == null || System.Array.IndexOf(builder.raisedMaps, map) < 0) continue;
            var cells = new List<Vector3Int>();
            foreach (KeyValuePair<Vector3Int, TileBase> s in stroke) cells.Add(s.Key);
            var tops = new Dictionary<Vector3Int, TileBase>();
            var faces = new Dictionary<Vector3Int, TileBase>();
            builder.PreviewChanges(cells, !erase, tops, faces);
            foreach (KeyValuePair<Vector3Int, TileBase> t in tops) Show(builder.tops, t.Key, t.Value != null ? t.Value : PreviewBlankTile.Instance);
            foreach (KeyValuePair<Vector3Int, TileBase> f in faces) Show(builder.faces, f.Key, f.Value != null ? f.Value : PreviewBlankTile.Instance);
        }
    }

    // a preview tile on another map, its neighbours redrawn round it
    private void Show(Tilemap map, Vector3Int cell, TileBase tile)
    {
        if (map == null) return;
        map.SetEditorPreviewTile(cell, tile);
        map.SetEditorPreviewTransformMatrix(cell, Matrix4x4.identity);
        map.SetEditorPreviewColor(cell, Color.white);
        _added.Add(new KeyValuePair<Tilemap, Vector3Int>(map, cell));
        Redraw(map, cell);
    }

    // a cell and its neighbours redrawn with the preview in place (their tiles read the preview tiles), and again when it goes
    private void Redraw(Tilemap map, Vector3Int cell)
    {
        for (int dx = -Reach; dx <= Reach; dx++)
            for (int dy = -Reach; dy <= Reach; dy++)
            {
                Vector3Int q = new Vector3Int(cell.x + dx, cell.y + dy, cell.z);
                if (!map.HasTile(q) && map.GetEditorPreviewTile(q) == null) continue;
                map.RefreshTile(q);
                _redrawn.Add(new KeyValuePair<Tilemap, Vector3Int>(map, q));
            }
    }
}
