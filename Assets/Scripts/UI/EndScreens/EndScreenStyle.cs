using UnityEngine;

// the end screens' own sprites (Tommy, 2026-11-29, GD - End Screens Prompt), loaded from Resources/EndScreenStyle: the
// sparkle round Victory's title and the garden health heart. everything else comes from the other UI styles
[CreateAssetMenu(fileName = "EndScreenStyle", menuName = "Garden Defense/End Screen Style")]
public class EndScreenStyle : ScriptableObject
{
    [Tooltip("the 10 by 10 sparkle that twinkles round Victory's title (drawn 2x)")]
    public Sprite sparkle;
    [Tooltip("the garden health heart (playerHealth), drawn 36 square")]
    public Sprite heart;

    private static EndScreenStyle _instance;

    public static EndScreenStyle Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<EndScreenStyle>("EndScreenStyle");
            if (_instance == null) _instance = CreateInstance<EndScreenStyle>();
            return _instance;
        }
    }
}
