using UnityEngine;

// exp-to-level curve for a plant's persistent, per-species meta level (SaveData.PlantExpRecord).
// each level costs a little more than the one before (11%, Tommy 2027-01-01, after 16% and 13% earlier that day; 11% from 2026-12-29 too, 8% from 2026-12-03, 5% from 2026-11-27, when the 15% curve made
// the last levels a grind of hundreds of wins), so maxing a plant is still a long "the more you use it,
// the more it grows" goal. tune BaseExp/GrowthRate here if the pacing needs adjusting - nothing else
// needs to change
public static class PlantLevelCurve
{
    // level 1 starts at 0 skill points (no level up has happened yet), and each level up grants exactly 1 point, so
    // the max level is one more than a full tree's points: 29 since every rank 3 node went to 5 (Tommy, 2026-11-29; it was
    // 25 points, level 26)
    public const int MaxLevel = 30;
    // level 1 to 2, which every level after it grows from, so the cost of all of them moves with it. 1500 since 2026-12-29
    // (Tommy: "let's start at 1500 from 1265"). 1265 and 1100 on 2026-12-28, 1000 from 2026-12-02, 750 from 2026-11-29, after
    // 500 and 2500 earlier that day, 3000 before, and 3500 before 2026-11-27
    private const int BaseExp = 1500;
    // each level costs this times the one before (Tommy, 2027-01-01: "reduce the coefficient for the exp plant growth to 1.11"; 1.16 and 1.13 earlier that day, 1.11 from 2026-12-29, 1.08 from 2026-12-03, 1.05 from 2026-11-27, 1.15 before)
    private const float GrowthRate = 1.11f;

    // exp needed to go from `level` to `level + 1` - this is also the amount a plant's totalExp
    // (progress within the current level, reset to 0 on every level-up) must reach, since exp
    // is never cumulative across levels
    public static int ExpForNextLevel(int level) => Mathf.RoundToInt(BaseExp * Mathf.Pow(GrowthRate, level - 1));
}
