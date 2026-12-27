using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// click anywhere on the box tutorial dialogue: shows one page at a time from the array passed to
// Show(). a normal page advances on click; a page with TutorialPage.waitForEventId set stays up
// without consuming clicks (see RefreshPage) and only advances when TutorialManager.NotifyEvent
// is called with that id. clicking the last page's click (or its matching event) closes the
// popup and fires onComplete (TutorialManager uses that to mark the tutorial seen).
// its look is Tommy's vine frames (2026-11-29, GD - Tutorial Popup Vine Frames Prompt): ApplyLook lays the
// popup out from the screen's bottom left, the same every time, when it is shown and in the editor's Bake Everything.
// a page types out letter by letter with the speaker's voice (Tommy, 2026-12-04, GD - Tutorial Typewriter and Voices
// Prompt): the Big Honcho blip every few letters, pitched by the speaking plant (PlantData.voicePitchSemitones). a click,
// or the Start / Pause key (Space), while it types shows the whole page; a click then goes on as before
public class TutorialPopupUI : MonoBehaviour, IPointerClickHandler
{
    // the text window's vine frame, the click target. the popup's own GameObject only parents
    // Portrait, TextBox and Nameplate
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private TMP_Text continueHintText;
    // shown once per Show() call (every page within one tutorial is always the same speaker, see
    // TutorialManager.ResolveSpeaker), not set again per page. portraitIconImage is the plant
    // inside PortraitFrame
    [SerializeField] private Image portraitFrameImage;
    [SerializeField] private Image portraitIconImage;
    [SerializeField] private Image nameplateImage;
    [SerializeField] private TMP_Text nameplateText;
    // full screen panel, siblings with this popup under TutorialSystem (not a child of it, so it
    // isn't confined to the popup's own small rect). on a non waiting ("click to continue") page it
    // dims the game and blocks it, so nothing else on screen is clickable while that text is up; a
    // waiting page brightens it away so the player can freely interact with the game underneath
    // (TutorialDim, Tommy 2026-11-29: dim smoothly while reading, undim smoothly for an action)
    [SerializeField] private GameObject screenBlocker;
    [Tooltip("how dark the game gets behind a page the player reads and clicks through (0 clear, 1 black)")]
    [Range(0f, 1f)] [SerializeField] private float dimAlpha = 0.75f;
    [Tooltip("seconds the dim takes to fade in or out (real time, tutorials pause the game)")]
    [SerializeField] private float dimFadeTime = 0.25f;

    [Header("Typing (Tommy, 2026-12-04)")]
    [Tooltip("letters a second, on real time (tutorials pause the game)")]
    [SerializeField] private float lettersPerSecond = 60f;
    [Tooltip("a blip on the first letter or digit of a page and every this many after it; spaces and punctuation don't count")]
    [SerializeField] private int lettersPerBlip = 3;
    [Tooltip("the blip's volume, under the sound effects volume")]
    [Range(0f, 1f)] [SerializeField] private float blipVolume = 0.5f;

    [Header("Look (Tommy's vine frames)")]
    [Tooltip("the square vine frame (48 px, 12 px border): the text window, tiled, and the portrait frame, whole, both at 3x")]
    [SerializeField] private Sprite vineFrame;
    [Tooltip("the long wooden bar with gold ends (168 by 24 px, 32 px ends) under the name, at 2x")]
    [SerializeField] private Sprite nameBar;

    // the GardenDefense font asset has this glyph baked in specifically for this. blinks on and off
    // at a fixed real time interval (WaitForSecondsRealtime, not Update/Time.deltaTime) so it
    // keeps blinking even while a tutorial has the game paused (Time.timeScale = 0)
    private const string ContinueHintGlyph = "▼";
    private const float ContinueHintBlinkInterval = 0.5f;
    private Coroutine _blinkRoutine;

    // the layout, in canvas units (the 1920 by 1080 canvas) from the bottom left: the popup 600 by 324 at (12, 16); in it the
    // text window 600 by 192 at its bottom; the portrait 144 square, 16 in from the window's left and overlapping its top
    // by 12; the name bar 48 tall, its right end 24 in from the window's right and its bottom 20 under the window's top
    private static readonly Vector2 PopupPos = new Vector2(12f, 16f);
    private static readonly Vector2 PopupSize = new Vector2(600f, 324f);
    private const float WindowHeight = 192f;
    private const float PortraitSize = 144f;
    private const float PortraitLeft = 16f;
    private const float PlantSize = 96f;
    private const float BarHeight = 48f;
    private const float BarRightInset = 24f;
    private const float BarDrop = 20f;
    // the name bar is the name's width and 100, rounded up to even, at least 160
    private const float BarPad = 100f;
    private const float BarMinWidth = 160f;
    // the text box inside the window: 40 in at the sides, 36 under the top, 32 over the bottom (520 by 124, six lines)
    private const float TextSide = 40f, TextTop = 36f, TextBottom = 32f;
    private const float TextSize = 16f;
    // 0.01 em units added to the font's own 1.2 line height: 16 x 1.2 = 19.2, so 5 more makes 20 a line
    private const float TextLineSpacing = 5f;
    private const float NameSize = 20f;
    private const float HintSize = 22f;
    // canvas units per art pixel: the vine frame at 3x, the bar at 2x
    private const float VineScale = 3f, BarScale = 2f;
    private static readonly Color Cream = new Color32(0xFF, 0xF1, 0xD6, 0xFF);
    private static readonly Color Ink = new Color32(0x12, 0x0C, 0x08, 0xFF);
    private static readonly Color HintGold = new Color32(0xFF, 0xD8, 0x4A, 0xFF);

    private TutorialPage[] pages;
    private int pageIndex;
    private System.Action onComplete;

    // the page typing out: letters shown of all of them, letters and digits shown (for the blips), seconds to the next one
    private int _shown, _total, _letters;
    private float _wait;
    private bool Typing => _shown < _total;
    // short stops in the typing (proposal, from the demo page): after a sentence, a comma, at a new line
    private const float SentencePause = 6f, CommaPause = 3f, LinePause = 2f;
    private const string BlipClip = "Sounds/UI/blip_big_honcho";
    private static AudioClip _blip;
    private AudioSource _voice;
    private float _voicePitch = 1f;

    public bool IsShowing => pages != null && gameObject.activeSelf;
    public string CurrentWaitEventId => (pages != null && pageIndex < pages.Length) ? pages[pageIndex].waitForEventId : null;

    private void OnEnable()
    {
        _blinkRoutine = StartCoroutine(BlinkContinueHint());
    }

    private void OnDisable()
    {
        if (_blinkRoutine != null) StopCoroutine(_blinkRoutine);
        _blinkRoutine = null;
        // leave it visible rather than possibly disabled mid blink the next time this is enabled again
        if (continueHintText != null) continueHintText.enabled = true;
    }

    private IEnumerator BlinkContinueHint()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(ContinueHintBlinkInterval);
            // the settings' Reduce flashing (Tommy, 2026-11-30): the hint stays shown instead of blinking
            if (continueHintText != null) continueHintText.enabled = GameSettings.ReduceFlashing || !continueHintText.enabled;
        }
    }

    // the speaker's name in their element's text colour (the frames keep their own colours); the plant's idle
    // animation, facing right, in the portrait
    public void Show(TutorialPage[] pages, PlantData speaker, System.Action onComplete)
    {
        string speakerName = speaker != null ? speaker.displayName : "";
        Debug.Log($"[Tutorial] Popup.Show - {pages.Length} page(s), speaker='{speakerName}'");
        this.pages = pages;
        this.onComplete = onComplete;
        _voicePitch = Mathf.Pow(2f, (speaker != null ? speaker.voicePitchSemitones : 0f) / 12f);

        ApplyLook();
        if (nameplateText != null)
        {
            nameplateText.text = speakerName;
            nameplateText.color = speaker != null ? NameColor(speaker.elementalType) : Cream;
        }
        if (portraitIconImage != null)
        {
            Sprite icon = speaker != null ? speaker.icon : null;
            portraitIconImage.sprite = icon;
            portraitIconImage.enabled = icon != null;
        }

        pageIndex = 0;
        gameObject.SetActive(true);
        // once the popup is active: the name measured for its bar, the idle started on its Animator
        SizeNameBar();
        if (portraitIconImage != null) PlantPortraitAnimator.ShowIdle(portraitIconImage, speaker);
        RefreshPage();
    }

    // the name colours of the element texts (Tommy's table); Physical is cream
    private static Color NameColor(ElementalType element)
    {
        string hex = element switch
        {
            ElementalType.Grass => "#00FF00",
            ElementalType.Fire => "#FF8000",
            ElementalType.Water => "#4FC3F7",
            ElementalType.Ice => "#00FFFF",
            ElementalType.Wind => "#B2EBF2",
            ElementalType.Poison => "#A020F0",
            _ => null,
        };
        return hex != null && ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Cream;
    }

    // the bar as wide as the name needs: its width and 100, rounded up to even, at least 160; only its plain middle tiles
    private void SizeNameBar()
    {
        if (nameplateText == null || nameplateImage == null) return;
        RectTransform bar = (RectTransform)nameplateImage.transform.parent;
        float name = nameplateText.GetPreferredValues(nameplateText.text).x;
        float width = Mathf.Max(BarMinWidth, Mathf.Ceil((name + BarPad) / 2f) * 2f);
        bar.sizeDelta = new Vector2(width, BarHeight);
    }

    // the vine frame look on the popup's own pieces. running it again changes nothing, so the editor's bake (Tools > Garden
    // Defense > Bake Everything) and the popup being shown agree
    public void ApplyLook()
    {
        RectTransform root = (RectTransform)transform;
        Place(root, PopupPos, PopupSize);

        // the text window: the vine frame tiled to 600 by 192 at 3x, drawn first (its middle is dark and solid), the
        // text box and the arrow over it
        if (background != null)
        {
            RectTransform window = (RectTransform)background.transform.parent;
            Place(window, Vector2.zero, new Vector2(PopupSize.x, WindowHeight));
            HideChild(window, "Background");
            Dress(background, vineFrame, Image.Type.Tiled, VineScale);
            Stretch((RectTransform)background.transform);
            background.transform.SetAsFirstSibling();
        }
        if (bodyText != null)
        {
            RectTransform r = bodyText.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(TextSide, TextBottom);
            r.offsetMax = new Vector2(-TextSide, -TextTop);
            r.localScale = Vector3.one;
            bodyText.fontSize = TextSize;
            bodyText.lineSpacing = TextLineSpacing;
            bodyText.color = Cream;
            bodyText.margin = Vector4.zero;
            Shadow(bodyText);
        }
        if (continueHintText != null)
        {
            // at the text box's bottom right corner, its right edge on the box's, hanging 6 under it like the preview
            RectTransform r = continueHintText.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(1f, 0f);
            r.pivot = new Vector2(1f, 1f);
            r.anchoredPosition = new Vector2(-TextSide, TextBottom + 16f);
            r.sizeDelta = new Vector2(HintSize, HintSize);
            r.localScale = Vector3.one;
            continueHintText.fontSize = HintSize;
            continueHintText.fontStyle = FontStyles.Bold;
            continueHintText.alignment = TextAlignmentOptions.TopRight;
            continueHintText.textWrappingMode = TextWrappingModes.NoWrap;
            continueHintText.color = HintGold;
            Shadow(continueHintText);
        }

        // the portrait: the vine frame whole at 3x, its dark middle the backdrop, the plant 96 square in its middle,
        // facing right
        if (portraitFrameImage != null)
        {
            RectTransform frame = (RectTransform)portraitFrameImage.transform.parent;
            Place(frame, new Vector2(PortraitLeft, WindowHeight - 12f), new Vector2(PortraitSize, PortraitSize));
            HideChild(frame, "Background");
            Dress(portraitFrameImage, vineFrame, Image.Type.Simple, VineScale);
            Stretch((RectTransform)portraitFrameImage.transform);
            portraitFrameImage.transform.SetAsFirstSibling();
        }
        if (portraitIconImage != null)
        {
            RectTransform r = portraitIconImage.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(PlantSize, PlantSize);
            r.localScale = new Vector3(-1f, 1f, 1f);
            portraitIconImage.preserveAspect = true;
            portraitIconImage.color = Color.white;
            portraitIconImage.transform.SetAsLastSibling();
        }

        // the name bar on the right of the window's top edge, its plain middle tiled at 2x, the name centred on it
        if (nameplateImage != null)
        {
            RectTransform bar = (RectTransform)nameplateImage.transform.parent;
            foreach (LayoutGroup group in bar.GetComponents<LayoutGroup>()) group.enabled = false;
            foreach (ContentSizeFitter fitter in bar.GetComponents<ContentSizeFitter>()) fitter.enabled = false;
            bar.anchorMin = bar.anchorMax = Vector2.zero;
            bar.pivot = new Vector2(1f, 0f);
            bar.anchoredPosition = new Vector2(PopupSize.x - BarRightInset, WindowHeight - BarDrop);
            bar.sizeDelta = new Vector2(Mathf.Max(BarMinWidth, bar.sizeDelta.x), BarHeight);
            bar.localScale = Vector3.one;
            HideChild(bar, "Background");
            Dress(nameplateImage, nameBar, Image.Type.Tiled, BarScale);
            Stretch((RectTransform)nameplateImage.transform);
            nameplateImage.transform.SetAsFirstSibling();
        }
        if (nameplateText != null)
        {
            // centred in the bar's top 46, as the preview draws it
            RectTransform r = nameplateText.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(0f, 2f);
            r.offsetMax = Vector2.zero;
            r.localScale = Vector3.one;
            nameplateText.fontSize = NameSize;
            nameplateText.fontStyle = FontStyles.Bold;
            nameplateText.alignment = TextAlignmentOptions.Center;
            nameplateText.textWrappingMode = TextWrappingModes.NoWrap;
            nameplateText.enableAutoSizing = false;
            Shadow(nameplateText);
            SizeNameBar();
        }
    }

    // (x, y) from the parent's bottom left, w by h
    private static void Place(RectTransform r, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        r.localScale = Vector3.one;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = r.offsetMax = Vector2.zero;
        r.localScale = Vector3.one;
    }

    // a kit sprite drawn at whole art pixels: scale canvas units an art pixel, its own colours (no element tint)
    private static void Dress(Image image, Sprite sprite, Image.Type type, float scale)
    {
        if (sprite != null) image.sprite = sprite;
        image.type = type;
        image.color = Color.white;
        image.preserveAspect = false;
        image.fillCenter = true;
        float ppu = image.sprite != null ? image.sprite.pixelsPerUnit : 100f;
        image.pixelsPerUnitMultiplier = 100f / ppu / scale;
    }

    // the old white backdrops: the vine frame's own dark middle is the backdrop now
    private static void HideChild(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null) child.gameObject.SetActive(false);
    }

    // the dark shadow 2 units under a text, whole pixels (PixelTextEffect)
    private static void Shadow(TMP_Text text)
    {
        PixelTextEffect shadow = text.GetComponent<PixelTextEffect>();
        if (shadow == null) shadow = text.gameObject.AddComponent<PixelTextEffect>();
        shadow.Color = Ink;
    }

    // the game behind the popup: dimmed and blocked while the player reads, clear for an action or once the popup is gone
    private void Dim(bool on)
    {
        TutorialDim dim = TutorialDim.On(screenBlocker);
        if (dim != null) dim.Set(on, dimAlpha, dimFadeTime);
    }

    private void RefreshPage()
    {
        TutorialPage page = pages[pageIndex];
        bool waitsForEvent = !string.IsNullOrEmpty(page.waitForEventId);

        // a rebound key shows as the player's own (KeyBindings)
        if (bodyText != null) bodyText.text = KeyBindings.InText(page.text);
        StartTyping();

        // a page waiting on a specific game event doesn't consume clicks: they pass through
        // to whatever's underneath (a plant slot, the confirm button, etc) instead of this popup
        // swallowing the click and advancing itself
        if (background != null) background.raycastTarget = !waitsForEvent;
        // and when it's NOT waiting on an event, block the rest of the screen too, so the only
        // thing clickable is the popup itself
        Dim(!waitsForEvent);

        ShowContinueHint();

        Debug.Log($"[Tutorial] Popup page {pageIndex + 1}/{pages.Length} - waitsForEvent={(waitsForEvent ? page.waitForEventId : "none")} - \"{page.text}\"");
    }

    // the ▼ only once the page is all shown, and never on a page waiting for an action
    private void ShowContinueHint()
    {
        if (continueHintText == null || pages == null || pageIndex >= pages.Length) return;
        bool show = string.IsNullOrEmpty(pages[pageIndex].waitForEventId) && !Typing;
        continueHintText.gameObject.SetActive(show);
        continueHintText.text = show ? ContinueHintGlyph : "";
    }

    // the page starts hidden and types out from its first letter (TMP's maxVisibleCharacters keeps the rich text whole)
    private void StartTyping()
    {
        _shown = _total = _letters = 0;
        _wait = 0f;
        if (bodyText == null) return;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate();
        _total = bodyText.textInfo.characterCount;
        if (lettersPerSecond <= 0f) FinishTyping();
    }

    private void FinishTyping()
    {
        _shown = _total;
        if (bodyText != null) bodyText.maxVisibleCharacters = 99999;
        ShowContinueHint();
    }

    private void Update()
    {
        if (pages == null || !Typing || bodyText == null) return;
        if (KeyBindings.Pressed(KeyAction.StartPause))
        {
            FinishTyping();
            return;
        }

        float letterTime = 1f / lettersPerSecond;
        bool blipped = false;
        _wait -= Time.unscaledDeltaTime;
        TMP_CharacterInfo[] characters = bodyText.textInfo.characterInfo;
        while (_wait <= 0f && Typing)
        {
            char c = characters[_shown].character;
            _shown++;
            if (char.IsLetterOrDigit(c))
            {
                _letters++;
                // the first of a page, then every lettersPerBlip, at most one a frame
                if (!blipped && (_letters - 1) % Mathf.Max(1, lettersPerBlip) == 0)
                {
                    Blip();
                    blipped = true;
                }
            }
            char next = Typing ? characters[_shown].character : ' ';
            _wait += letterTime * PauseAfter(c, next);
        }
        bodyText.maxVisibleCharacters = _shown;
        if (!Typing) FinishTyping();
    }

    // a stop after a sentence's end or a comma (not one inside a number like 1.5), and at a new line
    private static float PauseAfter(char c, char next)
    {
        if (c == '\n') return LinePause;
        bool ends = char.IsWhiteSpace(next);
        if (c == '.' || c == '!' || c == '?') return ends ? SentencePause : 1f;
        if (c == ',') return ends ? CommaPause : 1f;
        return 1f;
    }

    // the speaker's voice: one source on the popup, the sound effects' mixer group, heard while the game is paused
    private void Blip()
    {
        if (_blip == null) _blip = Resources.Load<AudioClip>(BlipClip);
        if (_blip == null) return;
        if (_voice == null)
        {
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0f;
            _voice.ignoreListenerPause = true;
        }
        AudioSource sfx = GameManager.instance != null ? GameManager.instance.audioSource : null;
        _voice.outputAudioMixerGroup = sfx != null ? sfx.outputAudioMixerGroup : null;
        _voice.pitch = _voicePitch;
        _voice.PlayOneShot(_blip, blipVolume);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // only left click advances the popup: right click is used elsewhere (deselecting a
        // plant, canceling skill targeting) and shouldn't double as a way to click through this
        if (eventData.button != PointerEventData.InputButton.Left) return;

        // pages can go null if a script recompile (domain reload) happened while this popup was
        // still showing (editing a .cs file mid Play session resets fields that aren't serialized like
        // this one, but doesn't deactivate the GameObject or clear its stale text), so just hide it
        // instead of throwing on a click against that leftover state
        if (pages == null)
        {
            Debug.LogWarning("[Tutorial] Popup clicked with no active page data (likely a stale popup after a script reload) - hiding it");
            gameObject.SetActive(false);
            Dim(false);
            return;
        }
        // a click while the page types shows all of it; the next click goes on
        if (Typing)
        {
            FinishTyping();
            return;
        }
        Debug.Log("[Tutorial] Popup clicked");
        Advance();
    }

    // called by TutorialManager whenever a named in game action fires: only advances if the
    // current page is actually waiting on this exact event, otherwise ignored
    public void NotifyEvent(string eventId)
    {
        if (pages == null || pageIndex >= pages.Length) return;
        // no log for an ignored event: every hover and click lands here while a popup is up
        if (pages[pageIndex].waitForEventId != eventId)
            return;
        Debug.Log($"[Tutorial] Popup.NotifyEvent('{eventId}') matched current page - advancing");
        Advance();
    }

    private void Advance()
    {
        if (pages == null) { gameObject.SetActive(false); return; } // see OnPointerClick's guard
        pageIndex++;
        if (pageIndex >= pages.Length)
        {
            Debug.Log("[Tutorial] Popup closed - last page reached");
            gameObject.SetActive(false);
            Dim(false);
            System.Action callback = onComplete;
            onComplete = null;
            callback?.Invoke();
            return;
        }
        RefreshPage();
    }
}
