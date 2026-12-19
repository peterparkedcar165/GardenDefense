using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// the wave timer bar under the game controls, made a button like the start and speed buttons
// (Tommy, 2026-11-21): clicking it calls the next wave early (ProceduralLevel.CallNextWave), the way
// Kingdom Rush does, and the wave already running keeps playing.
// - "Skip" sits in the middle of the bar, between the wave number and the countdown: white while a
//   skip is open (half time, or a clear field), grey while it isn't, hidden when there's no next wave
// - while a skip is open the fill turns the start button's green, lighter under the pointer and
//   darker while pressed; otherwise it keeps its blue and ignores the pointer, like a disabled button
// - pressing drops the whole bar 2 art pixels and does nothing yet; letting go over it calls the wave
// under the pointer the info panel's tooltip says which wave comes next and in how long, and what calling it
// now gives: the sun and the skill cooldown it refunds (Tommy, 2026-11-28)
// GameHUD attaches it at runtime to the bar holding the countdown fill
public class WaveCallBar : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    // canvas units per art pixel
    private const float Px = 2f;
    private static readonly Color LabelOff = new Color(0.62f, 0.62f, 0.62f, 1f);

    private RectTransform rect;
    private Vector2 restPosition;
    private Image fill;
    private Color fillIdle;
    private TMP_Text label;
    private bool labelPlaced;
    private bool hovered, pressed;

    public static WaveCallBar Attach(RectTransform bar, Image fill, TMP_Text labelTemplate)
    {
        if (bar == null) return null;
        WaveCallBar call = bar.GetComponent<WaveCallBar>();
        if (call == null) call = bar.gameObject.AddComponent<WaveCallBar>();
        call.Build(fill, labelTemplate);
        return call;
    }

    private void Build(Image barFill, TMP_Text labelTemplate)
    {
        rect = (RectTransform)transform;
        restPosition = rect.anchoredPosition;
        // the bar's frame catches the pointer; the fill and texts inside it don't
        Image frame = GetComponent<Image>();
        if (frame != null) frame.raycastTarget = true;
        fill = barFill;
        if (fill != null) fillIdle = fill.color;

        // "Skip": a copy of the wave number text, so it has the same font, size and outline
        if (label == null && labelTemplate != null)
        {
            GameObject copy = Instantiate(labelTemplate.gameObject, transform, false);
            copy.name = "SkipLabel";
            label = copy.GetComponent<TMP_Text>();
            label.raycastTarget = false;
            label.text = "Skip";
            copy.SetActive(false);
        }
    }

    private void OnDisable()
    {
        if (hovered) PlantUpgradeUI.instance?.HideTooltip();
        WavePreviewPanel.Hide();
        hovered = pressed = false;
        if (rect != null) rect.anchoredPosition = restPosition;
        if (fill != null) fill.color = fillIdle;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        ShowTip();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
        PlantUpgradeUI.instance?.HideTooltip();
        WavePreviewPanel.Hide();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) pressed = false;
    }

    // the key does nothing while a menu is over the level
    // never from behind an open menu, popup or tutorial (Tommy, 2026-12-19: Enter, which a popup's button may also answer to)
    private void CallFromKey()
    {
        if (SettingsManager.instance != null && SettingsManager.instance.IsOpen) return;
        if (GameManager.instance != null && !GameManager.instance.MenusClosed) return;
        if (TutorialManager.instance != null && TutorialManager.instance.IsAnyTutorialActive) return;
        if (GameManager.instance == null || GameManager.instance.IsLevelOver) return;
        ProceduralLevel level = ProceduralLevel.Instance;
        if (level == null || !level.CallNextWave()) return;
        if (GameManager.instance.buttonClick != null)
            GameManager.instance.PlaySound(GameManager.instance.buttonClick);
    }

    // Unity sends the click on release, only when the pointer is still over the bar it pressed
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        ProceduralLevel level = ProceduralLevel.Instance;
        if (level == null || !level.CallNextWave()) return;
        if (GameManager.instance != null && GameManager.instance.buttonClick != null)
            GameManager.instance.PlaySound(GameManager.instance.buttonClick);
    }

    // the tooltip
    // what it shows, made again only when one of its numbers changes (at most once a game second): the
    // seconds as the bar counts them (rounded up), the cooldown in half seconds (rounded down)
    private enum TipPhase { None, BeforeStart, NextWave, FinalWave }
    private (TipPhase phase, int wave, int max, int seconds, int sun, int cutHalves, int opensIn, bool ready) tipShown;
    private string tipTitle, tipFooter;
    private string[] tipSections = new string[0];

    private const string SunWord = "<color=yellow><b>Sun</b></color>";

    private static string Good(string s) => $"<color=green><b>{s}</b></color>";

    // what each second skipped is worth (ProceduralLevel.SecondsPerSun and SecondsPerCooldownSecond)
    private static string RateLine()
    {
        float sun = ProceduralLevel.SecondsPerSun, cooldown = ProceduralLevel.SecondsPerCooldownSecond;
        return Mathf.Approximately(sun, cooldown)
            ? $"1 Sun and 1s of cooldown for every {sun:0.#}s skipped"
            : $"1 Sun for every {sun:0.#}s skipped, 1s of cooldown for every {cooldown:0.#}s";
    }

    private void ShowTip()
    {
        PlantUpgradeUI ui = PlantUpgradeUI.instance;
        ProceduralLevel level = ProceduralLevel.Instance;
        GameManager gm = GameManager.instance;
        if (ui == null || level == null || gm == null) return;

        var now = (phase: TipPhase.None, wave: level.CurrentWave, max: level.MaxWaves, seconds: 0, sun: 0, cutHalves: 0, opensIn: 0, ready: false);
        if (!gm.HasStarted) now.phase = TipPhase.BeforeStart;
        else if (level.HasNextWave)
        {
            now.phase = TipPhase.NextWave;
            now.wave = level.NextWaveNumber;
            now.seconds = Mathf.CeilToInt(level.SecondsSkipped);
            now.sun = level.CallSunReward;
            now.cutHalves = Mathf.FloorToInt(level.CallCooldownCut * 2f);
            now.ready = level.CanCallNextWave;
            now.opensIn = now.ready ? 0 : Mathf.CeilToInt(level.SecondsToHalfTime);
        }
        else if (level.CurrentWave >= level.MaxWaves && level.MaxWaves > 0)
        {
            now.phase = TipPhase.FinalWave;
            float lastSpawn = GameHUD.instance != null ? GameHUD.instance.NextWaveCountdown : 0f;
            now.seconds = float.IsInfinity(lastSpawn) || lastSpawn <= 0f ? 0 : Mathf.CeilToInt(lastSpawn);
        }
        if (now.phase == TipPhase.None) { ui.HideTooltip(); WavePreviewPanel.Hide(); return; }

        if (now != tipShown || tipTitle == null)
        {
            tipShown = now;
            BuildTip(now.phase, now.wave, now.max, now.seconds, now.sun, now.cutHalves * 0.5f, now.opensIn, now.ready);
        }
        ui.ShowSectionedTooltip(tipTitle, tipSections, tipFooter);
        // the next wave's insects beside it (Tommy, 2026-11-30): wave 1 before the start, Final wave during the last
        WavePreviewPanel.Show(now.phase == TipPhase.BeforeStart ? 1 : now.wave, now.phase == TipPhase.FinalWave);
    }

    private void BuildTip(TipPhase phase, int wave, int max, int seconds, int sun, float cut, int opensIn, bool ready)
    {
        switch (phase)
        {
            case TipPhase.BeforeStart:
                tipTitle = "Next Wave";
                tipSections = new[] { $"Wave <b>1</b> of {max} begins when you press Start." };
                tipFooter = null;
                break;
            case TipPhase.NextWave:
                tipTitle = "Next Wave";
                tipSections = new[]
                {
                    $"Wave <b>{wave}</b> of {max} comes in <b>{seconds}s</b>.",
                    $"Calling it now gives {Good(sun.ToString())} {SunWord} and refunds {Good(cut.ToString("0.#") + "s")} " +
                    $"of every plant's Skill Cooldown.\n<color=#BBBBBB>{RateLine()}</color>"
                };
                tipFooter = ready ? $"<color=grey>[{CallHint} to call it now]</color>"
                    : opensIn > 0 ? $"<color=grey>[Can be called in {opensIn}s, at half time, or once the field is clear]</color>"
                    : null;
                break;
            case TipPhase.FinalWave:
                tipTitle = "Final Wave";
                tipSections = new[]
                {
                    $"Wave <b>{wave}</b> of {max} is the last one." +
                    (seconds > 0 ? $"\nIts last insect comes in <b>{seconds}s</b>." : "\nEvery insect is out: clear the field to win.")
                };
                tipFooter = null;
                break;
        }
    }

    // the footer's way to call it: the click, and the player's key when one is set
    private static string CallHint => KeyBindings.Get(KeyAction.CallNextWave) == UnityEngine.InputSystem.Key.None
        ? "Left click" : $"Left click or {KeyBindings.Name(KeyAction.CallNextWave)}";

    private void Update()
    {
        if (hovered) ShowTip();
        // the Call Next Wave key, Enter unless rebound (Tommy, 2026-12-19; nothing set before): as a click on the bar
        if (KeyBindings.Pressed(KeyAction.CallNextWave)) CallFromKey();
        ProceduralLevel level = ProceduralLevel.Instance;
        bool hasNext = level != null && level.HasNextWave;
        bool ready = hasNext && level.CanCallNextWave;
        bool down = pressed && ready;
        bool over = hovered && ready;

        if (fill != null)
        {
            GameControlsStyle.ButtonColors green = GameControlsStyle.Instance.start;
            Color c = !ready ? fillIdle : down ? green.facePressed : over ? green.faceHover : green.face;
            if (fill.color != c) fill.color = c;
        }
        Vector2 at = restPosition + (down ? new Vector2(0f, -2f * Px) : Vector2.zero);
        if (rect.anchoredPosition != at) rect.anchoredPosition = at;

        if (label == null) return;
        if (label.gameObject.activeSelf != hasNext) label.gameObject.SetActive(hasNext);
        if (!hasNext) return;
        Color text = ready ? Color.white : LabelOff;
        if (label.color != text) label.color = text;
        // centred by its drawn pixels, once the font has drawn it
        if (!labelPlaced && PixelLayout.Ink(label, Px, out _, out _))
        {
            PixelLayout.CentreByInk(label, Px);
            labelPlaced = true;
        }
    }
}
