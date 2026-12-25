using UnityEngine;
using UnityEngine.UI;

// smooth wheel scrolling for a ScrollRect (Tommy, 2026-12-24, GD - Plant Growth Roots Prompt): every wheel notch moves a target and
// the view eases toward it with an exponential time constant (0.11 s, unscaled time), with no snapping onto anything; a drag stops
// the glide and the ScrollRect takes over. vertical: a notch moves it `notch` units. horizontal: a vertical wheel scrolls it
// sideways `notch` units a notch, and a sideways trackpad moves it its own delta times `trackpad`
[RequireComponent(typeof(ScrollRect))]
public class GlideScroll : MonoBehaviour, UnityEngine.EventSystems.IScrollHandler, UnityEngine.EventSystems.IBeginDragHandler
{
    public bool horizontal;
    public float notch = 100f;
    public float trackpad = 1.25f;
    public float tau = 0.11f;

    private ScrollRect scroll;
    private bool gliding;
    private float target;

    // how far in the view is scrolled, canvas units from its start (top or left), and the most it can be
    public float Offset
    {
        get
        {
            if (Scroll.content == null) return 0f;
            return horizontal ? -Scroll.content.anchoredPosition.x : Scroll.content.anchoredPosition.y;
        }
        private set
        {
            if (Scroll.content == null) return;
            Vector2 p = Scroll.content.anchoredPosition;
            if (horizontal) p.x = -value; else p.y = value;
            Scroll.content.anchoredPosition = p;
        }
    }

    public float MaxOffset
    {
        get
        {
            RectTransform view = Scroll.viewport != null ? Scroll.viewport : (RectTransform)transform;
            if (Scroll.content == null) return 0f;
            float content = horizontal ? Scroll.content.rect.width : Scroll.content.rect.height;
            float shown = horizontal ? view.rect.width : view.rect.height;
            return Mathf.Max(0f, content - shown);
        }
    }

    private ScrollRect Scroll => scroll != null ? scroll : scroll = GetComponent<ScrollRect>();

    private void Awake()
    {
        // the wheel is this component's: the ScrollRect still drags
        Scroll.scrollSensitivity = 0f;
    }

    // glide to an offset (a picked plant's card to the row's middle, the soil back to its top)
    public void GlideTo(float offset)
    {
        target = Mathf.Clamp(offset, 0f, MaxOffset);
        gliding = true;
        Scroll.StopMovement();
    }

    public void JumpTo(float offset)
    {
        gliding = false;
        Scroll.StopMovement();
        Offset = Mathf.Clamp(offset, 0f, MaxOffset);
    }

    public void OnScroll(UnityEngine.EventSystems.PointerEventData eventData)
    {
        Vector2 raw = UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.scroll.ReadValue() : Vector2.zero;
        if (raw == Vector2.zero) raw = eventData.scrollDelta * 120f;
        float move;
        if (horizontal)
            move = Mathf.Abs(raw.y) >= Mathf.Abs(raw.x) ? -raw.y / 120f * notch : raw.x / 120f * 100f * trackpad;
        else
        {
            if (Mathf.Abs(raw.x) > Mathf.Abs(raw.y)) return;
            move = -raw.y / 120f * notch;
        }
        if (!gliding) target = Offset;
        target = Mathf.Clamp(target + move, 0f, MaxOffset);
        gliding = true;
        Scroll.StopMovement();
    }

    public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData eventData) => gliding = false;

    private void LateUpdate()
    {
        if (!gliding) return;
        float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
        float now = Offset;
        float d = target - now;
        if (Mathf.Abs(d) < 0.5f)
        {
            Offset = target;
            gliding = false;
            return;
        }
        Offset = now + d * (1f - Mathf.Exp(-dt / Mathf.Max(0.001f, tau)));
    }
}
