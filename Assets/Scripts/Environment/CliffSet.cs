using UnityEngine;
using UnityEngine.Tilemaps;

// one biome's cliff art for CliffBuilder (Tommy, 2026-11-27, gd_cliffs_border): the tiles in the order the
// art's lookup tables count them, left to right and top to bottom on each sheet
[CreateAssetMenu(fileName = "CliffSet", menuName = "Scriptable Objects/Cliff Set")]
public class CliffSet : ScriptableObject
{
    [Tooltip("the 77 cliff top pieces (cliff_tops.png): they go on raised cells")]
    public TileBase[] topTiles;
    [Tooltip("the 17 rock face pieces (cliff_faces.png): they go on low cells under a cliff")]
    public TileBase[] faceTiles;

    // a set whose art came with its own lookup tables (Tommy's cobble cliffs, 2026-12-19, GD - Cobble Elevation Cliffs
    // Prompt): the piece for each of the 256 neighbour patterns (CliffBuilder's bits), -1 none. empty: CliffBuilder's own
    // tables, the ones the first cliff art came with
    [Tooltip("the top piece for each of the 256 neighbour patterns, -1 none; empty for CliffBuilder's own table")]
    public int[] topLut;
    [Tooltip("the face piece for each of the 256 neighbour patterns, -1 none; empty for CliffBuilder's own table")]
    public int[] faceLut;

    // TEMPORARY (Tommy, 2026-12-19: "let's try the new cliffs for both the grassy and desert terrain for now"): every
    // level drawn with this set draws this other one instead. clear it to bring this set back. remove once Tommy decides
    [Tooltip("TEMPORARY: levels using this set draw that one instead (the cobble cliffs on trial). empty: this set")]
    public CliffSet useInstead;

    // the set a level using this one draws
    public CliffSet Drawn => useInstead != null && useInstead != this ? useInstead : this;

#if UNITY_EDITOR
    // changing a set (its trial set, say) redraws the open scenes' cliffs that use it, once the editor is free
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            foreach (CliffBuilder builder in FindObjectsByType<CliffBuilder>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (builder != null && builder.cliffSet != null && (builder.cliffSet == this || builder.cliffSet.Drawn == this))
                    builder.Rebuild();
        };
    }
#endif
}
