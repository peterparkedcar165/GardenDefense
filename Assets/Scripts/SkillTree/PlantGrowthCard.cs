using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// one plant in the Plant Growth row (Tommy, 2026-12-24, GD - Plant Growth Roots Prompt): the square portrait (PortraitFrameLook, as on
// the plant info panel and the loadout tooltip; Tommy, 2026-12-24: "the square one", no level) at 2 canvas units an art pixel, 160 by
// 160: the backdrop in the element's backdrop colour, the plant's still icon in the 128 opening (its idle playing while picked), the band
// in the element's colour with its gold brackets. each card takes a slot 184 wide in the row. resting it is 80% big and half see
// through; hovered it springs to full size and full colour in 0.2 s, overshooting a little (the mockup's cubic-bezier(.34,1.56,.64,1)),
// on unscaled time; picked it stays so with a 3 unit gold outline round the frame. the points dot at its top right shows the plant's unspent Growth Points
// (hidden at 0), the NEW badge at its top left a plant this screen hasn't shown before, and a +N tag left of the dot the points it earned
// since (proposal)
public class PlantGrowthCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public const float Scale = PortraitFrameLook.Px;
    public static readonly Vector2 Size = new Vector2(PortraitFrameLook.Size, PortraitFrameLook.Size);
    // the room one card takes in the row: the frame and 12 each side (a resting card, 128 across, has 28 each side)
    public const float Slot = PortraitFrameLook.Size + 24f;
    private const float RestScale = 0.8f, RestAlpha = 0.5f, SpringTime = 0.2f, FadeTime = 0.15f;
    private const float Outline = 3f;
    private static readonly Color Gold = new Color32(0xFF, 0xE3, 0x8A, 0xFF);
    private static readonly Color DotText = new Color32(0x1E, 0x4A, 0x14, 0xFF);
    private const float DotSize = 48f;
    private static readonly Vector2 DotCentre = new Vector2(-10f, -8f);

    public PlantData Data { get; private set; }
    public RectTransform Rect => (RectTransform)transform;

    private RectTransform body;
    private CanvasGroup group;
    private GameObject outline;
    private Image icon;
    private Image dot;
    private TextMeshProUGUI dotText;
    private RectTransform gainTag;
    private Action<PlantGrowthCard> onPick;
    private bool hovered, picked;
    private float scaleFrom = RestScale, scaleTo = RestScale, scaleStart = -10f;
    private float alphaFrom = RestAlpha, alphaTo = RestAlpha, alphaStart = -10f;

    public static PlantGrowthCard Create(Transform parent, PlantData data, bool isNew, int gained, Action<PlantGrowthCard> onPick)
    {
        GameObject go = new GameObject("Card " + data.plantName, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        RectTransform root = (RectTransform)go.transform;
        root.SetParent(parent, false);
        root.sizeDelta = Size;
        // the hover and click area keeps the card's full size whatever its body's scale
        Image hit = go.GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        PlantGrowthCard card = go.AddComponent<PlantGrowthCard>();
        card.Data = data;
        card.onPick = onPick;
        card.Build(isNew, gained);
        return card;
    }

    private void Build(bool isNew, int gained)
    {
        PlantInfoPanelStyle look = PlantInfoPanelStyle.Instance;
        body = PlantGrowthText.NewRect("Body", transform);
        body.anchorMin = body.anchorMax = body.pivot = new Vector2(0.5f, 0.5f);
        body.sizeDelta = Size;
        group = body.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        // the gold outline: the frame's band four times, 3 units off to each side, behind the portrait
        outline = PlantGrowthText.NewRect("Outline", body).gameObject;
        PlantGrowthText.Stretch((RectTransform)outline.transform);
        Vector2[] offsets = { new Vector2(Outline, 0f), new Vector2(-Outline, 0f), new Vector2(0f, Outline), new Vector2(0f, -Outline) };
        foreach (Vector2 o in offsets)
        {
            Image copy = PlantGrowthText.NewImage("Edge", outline.transform, look.portraitFrameBand, Gold);
            PlantGrowthText.Stretch(copy.rectTransform);
            copy.rectTransform.anchoredPosition = o;
        }
        outline.SetActive(false);

        // the backdrop in the opening, the plant on it standing on its bottom edge, the frame over them
        Rect opening = PortraitFrameLook.Opening;
        Image backdrop = PlantGrowthText.NewImage("Backdrop", body, null, PlantData.ElementBackdropColor(Data.elementalType));
        PortraitFrameLook.MakeBackdrop(backdrop);
        PortraitFrameLook.TopLeft(backdrop.rectTransform, opening.x, opening.y, opening.width, opening.height);
        icon = PlantGrowthText.NewImage("Plant", backdrop.transform, Data.icon, Color.white);
        icon.preserveAspect = true;
        PlantGrowthText.Stretch(icon.rectTransform);
        Image frame = PlantGrowthText.NewImage("Frame", body, null, PlantData.ElementColor(Data.elementalType));
        PortraitFrameLook.MakeFrame(frame);
        PlantGrowthText.Stretch(frame.rectTransform);

        // the points dot, its middle 10 in from the card's right edge and 8 under its top. bigger than the mockup's (Tommy,
        // 2026-12-24: "make it bigger"): 48 across with its ring, the number at size 30
        dot = PlantGrowthText.NewImage("PointsDot", body, PlantGrowthArt.PointsDot(), Color.white);
        dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(1f, 1f);
        dot.rectTransform.sizeDelta = new Vector2(DotSize, DotSize);
        dot.rectTransform.anchoredPosition = DotCentre;
        dotText = PlantGrowthText.New("Points", dot.transform, "", 30f, DotText);
        dotText.rectTransform.anchorMin = dotText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        PlantGrowthText.CentreCaps(dotText, new Vector2(1f, 0f), DotSize);

        if (isNew)
        {
            RectTransform badge = InsectShowcase.AddBadge(body, "NEW", 20f);
            badge.anchorMin = badge.anchorMax = new Vector2(0f, 1f);
            badge.pivot = new Vector2(0f, 1f);
            badge.anchoredPosition = new Vector2(-6f, 8f);
        }
        if (gained > 0)
        {
            gainTag = InsectShowcase.AddBadge(body, "+" + gained, 20f);
            // left of the dot, level with it (it sat over the dot until the bar got lower, 2026-12-24, and would leave the screen there)
            gainTag.anchorMin = gainTag.anchorMax = new Vector2(1f, 1f);
            gainTag.pivot = new Vector2(1f, 0.5f);
            gainTag.anchoredPosition = DotCentre + new Vector2(-(DotSize * 0.5f + 2f), 0f);
        }
        dot.transform.SetAsLastSibling();
        if (gainTag != null) gainTag.SetAsLastSibling();
        Apply(true);
    }

    // the points as they are now
    public void Refresh(int points)
    {
        if (dot != null) dot.gameObject.SetActive(points > 0);
        if (dotText != null) dotText.text = points.ToString();
    }

    public void SetPicked(bool value)
    {
        if (picked == value) return;
        picked = value;
        if (outline != null) outline.SetActive(picked);
        // the picked plant plays its idle in the window, the others stand still (Tommy, 2026-12-24)
        if (icon != null)
        {
            if (picked) PlantPortraitAnimator.ShowIdle(icon, Data);
            else PlantPortraitAnimator.Stop(icon);
        }
        if (picked) transform.SetAsLastSibling();
        Apply(false);
    }

    private void Apply(bool instant)
    {
        bool up = picked || hovered;
        float s = up ? 1f : RestScale, a = up ? 1f : RestAlpha;
        float now = Time.unscaledTime;
        if (instant)
        {
            scaleFrom = scaleTo = s;
            alphaFrom = alphaTo = a;
            scaleStart = alphaStart = -10f;
        }
        else
        {
            if (!Mathf.Approximately(s, scaleTo)) { scaleFrom = CurrentScale(now); scaleTo = s; scaleStart = now; }
            if (!Mathf.Approximately(a, alphaTo)) { alphaFrom = CurrentAlpha(now); alphaTo = a; alphaStart = now; }
        }
        Show(now);
    }

    private float CurrentScale(float now)
    {
        float t = Mathf.Clamp01((now - scaleStart) / SpringTime);
        return Mathf.LerpUnclamped(scaleFrom, scaleTo, Spring(t));
    }

    private float CurrentAlpha(float now) => Mathf.Lerp(alphaFrom, alphaTo, Mathf.Clamp01((now - alphaStart) / FadeTime));

    private void Show(float now)
    {
        if (body == null) return;
        float s = CurrentScale(now);
        body.localScale = new Vector3(s, s, 1f);
        group.alpha = CurrentAlpha(now);
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (now - scaleStart <= SpringTime + 0.05f || now - alphaStart <= FadeTime + 0.05f) Show(now);
    }

    // the css curve cubic-bezier(.34,1.56,.64,1): x as time, solved by a few Newton steps, then its y
    private static float Spring(float t)
    {
        const float x1 = 0.34f, y1 = 1.56f, x2 = 0.64f, y2 = 1f;
        float u = t;
        for (int i = 0; i < 8; i++)
        {
            float x = 3f * (1f - u) * (1f - u) * u * x1 + 3f * (1f - u) * u * u * x2 + u * u * u - t;
            float dx = 3f * x1 * (1f - u) * (1f - u) + 6f * (x2 - x1) * u * (1f - u) + 3f * (1f - x2) * u * u;
            if (Mathf.Abs(dx) < 1e-5f) break;
            u = Mathf.Clamp01(u - x / dx);
        }
        return 3f * (1f - u) * (1f - u) * u * y1 + 3f * (1f - u) * u * u * y2 + u * u * u;
    }

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; Apply(false); }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; Apply(false); }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || eventData.dragging) return;
        onPick?.Invoke(this);
    }
}
