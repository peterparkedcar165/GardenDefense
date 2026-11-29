using UnityEngine;

// exp-to-level curve for a plant's persistent, per-species meta level (SaveData.PlantExpRecord).
// each level costs a little more than the one before (5%, Tommy 2026-11-27: the 15% curve made the
// last levels a grind of hundreds of wins), so maxing a plant is still a long "the more you use it,
// the more it grows" goal. tune BaseExp/GrowthRate here if the pacing needs adjusting - nothing else
// needs to change
public static class PlantLevelCurve
{
    // level 1 starts at 0 skill points (no level-up has happened yet), and each level-up grants
    // exactly 1 point - so reaching 25 total points means leveling up 25 times, i.e. level 26
    public const int MaxLevel = 26;
    // level 1 to 2 (Tommy, 2026-11-29: 1500, after 750, 500 and 2500 earlier that day, 3000 before, and 3500 before 2026-11-27)
    private const int BaseExp = 1500;
    // each level costs this times the one before (Tommy, 2026-11-27: 1.05, was 1.15)
    private const float GrowthRate = 1.05f;

    // exp needed to go from `level` to `level + 1` - this is also the amount a plant's totalExp
    // (progress within the current level, reset to 0 on every level-up) must reach, since exp
    // is never cumulative across levels
    public static int ExpForNextLevel(int level) => Mathf.RoundToInt(BaseExp * Mathf.Pow(GrowthRate, level - 1));
}
