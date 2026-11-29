using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;
using static EncyclopediaUI;
using static EndScreenKit;

// the Game Over screen (Tommy, 2026-11-29, GD - End Screens Prompt), over the lost level with time stopped: the red title,
// the level, and a panel with how far the level got (the wave reached, a percent and a bar with a tick between waves),
// then Restart and Main Menu. the percent and Restart are proposals: progress is the waves before the one reached plus
// that wave's share of insects gone, over the level's waves, and Restart plays the level again as if started from Level Select
public class GameOverScreen : MonoBehaviour
{
    public static GameOverScreen Show()
    {
        ProceduralLevel level = ProceduralLevel.Instance;
        int number = ProceduralLevel.CurrentConfig != null ? ProceduralLevel.CurrentConfig.levelNumber : 0;
        int waves = level != null ? Mathf.Max(1, level.MaxWaves) : 1;
        int reached = level != null ? Mathf.Clamp(level.CurrentWave, 1, waves) : 1;
        float progress = level != null ? level.Progress : 0f;

        GreyOutLevel();
        RectTransform root = NewCanvas("Game Over Screen", 500, out RectTransform screen);
        GameOverScreen self = root.gameObject.AddComponent<GameOverScreen>();
        self.Build(root, screen, number, reached, waves, progress);
        return self;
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
    }

    private bool leaving;

    private void Build(RectTransform root, RectTransform screen, int number, int reached, int waves, float progress)
    {
        Image overlay = Img(root, "Overlay", null, new Color(34f / 255f, 6f / 255f, 6f / 255f, 0.74f));
        Stretch(overlay.rectTransform);
        overlay.raycastTarget = true;
        overlay.transform.SetAsFirstSibling();

        Title(screen, "Game Over", Hex("#C8503C"), Hex("#4A1410"), 5f, 640f, 88f, 60f);
        LabelAt(screen, "Level " + number, 30f, Cream, 960f, 256f, 600f);

        Panel(screen, 470f, 312f, 980f, 420f);
        Plate(screen, "Level Progress", 530f, 346f, 860f);

        int percent = Mathf.Clamp(Mathf.RoundToInt(progress * 100f), 0, 100);
        // the progress line, both texts on one middle line: the wave reached on the left, the percent on the right
        TextMeshProUGUI wave = Label(screen, "Wave <color=#FFD84A>" + reached + "</color> of " + waves, 40f, Cream, null, TextAlignmentOptions.TopLeft);
        TopLeft(Holder(wave), 540f, 430f + 13f, 600f, 52f);
        TextMeshProUGUI share = Label(screen, percent + "%", 60f, Gold, Hex("#4A2814"), TextAlignmentOptions.TopRight);
        TopLeft(Holder(share), 1380f - 300f, 430f, 300f, 78f);

        // the plants' exp bar, the kit's bar, kept yellow, no words (Tommy, round 2)
        KitBar bar = new KitBar(screen, 840f, 40f, Hex("#F0B42A"), 0f);
        TopLeft(bar.root, 540f, 508f, 840f, 40f);
        bar.Set(progress);
        // a tick between every two waves, inside the frame (proposal): 2 to 38 down, on the inner 836
        for (int i = 1; i < waves; i++)
        {
            Image tick = Img(bar.root, "Tick", null, new Color(Ink.r, Ink.g, Ink.b, 0.75f));
            TopLeft(tick.rectTransform, 2f + Mathf.Round(836f * i / waves) - 1.5f, 2f, 3f, 36f);
        }
        Color note = Hex("#D9C7A8");
        TopLeft(Holder(Label(screen, "Wave 1", 20f, note, null, TextAlignmentOptions.TopLeft)), 540f, 556f, 200f, 26f);
        TopLeft(Holder(Label(screen, "Wave " + waves, 20f, note, null, TextAlignmentOptions.TopRight)), 1380f - 200f, 556f, 200f, 26f);
        LabelAt(screen, "The insects got through with <color=#FFD84A>" + (100 - percent) + "%</color> of the level left.", 20f, Cream, 960f, 616f, 900f);

        // Restart and Main Menu, 30 apart, centred
        float half = ButtonWidth / 2f + 15f;
        Button(screen, "Restart", GreenFace, Hex("#1D3D12"), 960f - half, 772f, () => Leave(() => GameManager.instance?.Restart()));
        Button(screen, "Main Menu", YellowFace, Hex("#4A2814"), 960f + half, 772f, () => Leave(() => GameManager.instance?.GoToMainMenu()));
    }

    private void Leave(System.Action go)
    {
        if (leaving) return;
        leaving = true;
        go();
    }
}
