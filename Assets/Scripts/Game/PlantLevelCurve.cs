using UnityEngine;

// exp-to-level curve for a plant's persistent, per-species meta level (SaveData.PlantExpRecord).
// each level costs a little more than the one before (8%, Tommy 2026-12-03; 5% from 2026-11-27, when the 15% curve made
// the last levels a grind of hundreds of wins), so maxing a plant is still a long "the more you use it,
// the more it grows" goal. tune BaseExp/GrowthRate here if the pacing needs adjusting - nothing else
// needs to change
public static class PlantLevelCurve
{
    // level 1 starts at 0 skill points (no level up has happened yet), and each level up grants exactly 1 point, so
    // the max level is one more than a full tree's points: 29 since every rank 3 node went to 5 (Tommy, 2026-11-29; it was
    // 25 points, level 26)
    public const int MaxLevel = 30;
    // level 1 to 2, which every level after it grows from, so the cost of all of them moves with it. 1265 since 2026-12-28, 15%
    // more (Tommy: "increase the exp requirement scaling by 15%, every level should cost a lil bit extra"; that it comes on top
    // of the 1100 of earlier that day and not in its place: Claude's reading). 1000 from 2026-12-02, 750 from 2026-11-29, after
    // 500 and 2500 earlier that day, 3000 before, and 3500 before 2026-11-27
    private const int BaseExp = 1265;
    // each level costs this times the one before (Tommy, 2026-12-03: 1.08; 1.05 from 2026-11-27, 1.15 before)
    private const float GrowthRate = 1.08f;

    // exp needed to go from `level` to `level + 1` - this is also the amount a plant's totalExp
    // (progress within the current level, reset to 0 on every level-up) must reach, since exp
    // is never cumulative across levels
    public static int ExpForNextLevel(int level) => Mathf.RoundToInt(BaseExp * Mathf.Pow(GrowthRate, level - 1));
}
