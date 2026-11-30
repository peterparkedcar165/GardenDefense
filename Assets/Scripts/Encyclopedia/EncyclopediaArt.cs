using UnityEngine;

// the art the Encyclopedia draws that no style asset in Resources holds: every InsectData (their sprites; the
// assets live outside Resources) and the sun icon of the plant cards' cost. written by
// Tools/EncyclopediaExport/export_mockup.py to Resources/Encyclopedia/EncyclopediaArt.asset; the rest of the
// screen's sprites come from the UI styles (InsectShowcaseStyle, PlantInfoPanelStyle, SkillTreeStyle,
// GameControlsStyle, MulchRegistry) and the plants from PlantRegistry
[CreateAssetMenu(fileName = "EncyclopediaArt", menuName = "Scriptable Objects/Encyclopedia Art")]
public class EncyclopediaArt : ScriptableObject
{
    public InsectData[] insects;
    // the first level each of those insects is in, in the same order, 0 for none (from the LevelData assets' waves and
    // elites when the exporter last ran): Discoveries' First seen for an insect the save met before it noted the level
    public int[] firstLevels;
    public Sprite sun;

    public const string ResourcePath = "Encyclopedia/EncyclopediaArt";

    // an insect by the mockup's id: its asset's name without "Data" (WorkerAnt is WorkerAntData)
    public InsectData Insect(string id)
    {
        if (insects == null || string.IsNullOrEmpty(id)) return null;
        foreach (InsectData data in insects)
            if (data != null && data.name == id + "Data") return data;
        return null;
    }

    public int FirstLevel(string id)
    {
        if (insects == null || firstLevels == null || string.IsNullOrEmpty(id)) return 0;
        for (int i = 0; i < insects.Length && i < firstLevels.Length; i++)
            if (insects[i] != null && insects[i].name == id + "Data") return firstLevels[i];
        return 0;
    }
}
