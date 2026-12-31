using UnityEngine;

// attack growth, passive growth and skill growth: one class, three assets, each naming its path.
// the levels go on the path's effective level, not its point level (Tommy, 2026-11-21)
[CreateAssetMenu(fileName = "PathGrowthMulch", menuName = "Scriptable Objects/Mulch/Path Growth")]
public class PathGrowthMulchData : MulchData
{
    public enum GrowthPath { Attack = 1, Passive = 2, Skill = 3 }

    [Tooltip("the tree whose bonus levels go up (Bonus Attack, Passive or Skill Tree Level)")]
    public GrowthPath path = GrowthPath.Attack;
    [Tooltip("Bonus Tree Levels added to that tree")]
    public TierValue levels = new TierValue(1f, 2f, 4f);

    public override MulchEffect CreateEffect(MulchItem item) => new PathGrowthMulchEffect(this, item);

    // Tommy, 2026-11-28: worded like the skill tree's insight nodes, +1 Bonus Attack Tree Level
    public override string GetDescription(MulchItem item)
    {
        int n = levels.GetInt(item.rarity);
        // the second path is called Special (Tommy, 2026-12-31)
        string tree = path == GrowthPath.Passive ? "Special" : path.ToString();
        return $"{Green("+" + n)} Bonus {tree} Tree Level{(n == 1 ? "" : "s")}";
    }
}
