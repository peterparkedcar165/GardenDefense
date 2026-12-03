using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// the Game Over screen (Tommy, 2026-11-29, GD - End Screens Prompt), over the lost level with time stopped and greyed:
// since round 3 it's the Victory screen's lost mode (VictoryScreen, result.lost): the red title, the Garden Health chip,
// the panel with every loadout plant's exp (25% of what it earned, the Wisdom Leaf bonus on all of it), and under them how
// far the level got on one bar across the panel, then Restart and Main Menu
public static class GameOverScreen
{
    public static VictoryScreen Show(VictoryScreen.Result result)
    {
        GreyOutLevel();
        return VictoryScreen.Show(result);
    }

    // the grey comes in over GreySeconds of real time (Tommy, 2026-12-03: it popped in; make it smooth), and goes with the
    // rest of the screen while Show Map is held (FadeGrey, driven by the screen's Update)
    private const float GreySeconds = 1f;
    private static Volume grey;
    private static float greyIn;

    public static void FadeGrey(float seconds, float share)
    {
        if (grey == null) return;
        greyIn = Mathf.MoveTowards(greyIn, 1f, seconds / GreySeconds);
        grey.weight = greyIn * share;
    }

    // the level behind at 60% grey: the camera's post processing on, with a saturation volume (the overlay canvas is drawn
    // after it, so the screen keeps its colours)
    private static void GreyOutLevel()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        UniversalAdditionalCameraData extra = cam.GetUniversalAdditionalCameraData();
        if (extra != null) extra.renderPostProcessing = true;
        GameObject go = new GameObject("Game Over Grey");
        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1000f;
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        ColorAdjustments adjust = profile.Add<ColorAdjustments>(true);
        adjust.saturation.Override(-60f);
        volume.profile = profile;
        // from nothing, faded in by FadeGrey
        volume.weight = 0f;
        grey = volume;
        greyIn = 0f;
    }
}
