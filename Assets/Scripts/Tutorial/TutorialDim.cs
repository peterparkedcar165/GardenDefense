using UnityEngine;
using UnityEngine.UI;

// the tutorial's screen dim (Tommy, 2026-11-29): the full screen blocker under the popup darkens the game smoothly while a
// page is read and clicked through, and brightens again smoothly when a page waits for the player to do something, or
// the popup closes. it blocks clicks only while it is on; it fades in real time (tutorials pause the game) and switches
// its object off once it is clear. it lives on the blocker, not the popup, so it can still fade out after the popup is gone
[RequireComponent(typeof(Image))]
public class TutorialDim : MonoBehaviour
{
    private Image _image;
    private float _maxAlpha = 0.75f;
    private float _fadeTime = 0.25f;
    // 0 clear to 1 fully dimmed, eased on the way
    private float _amount;
    private bool _on;

    // the blocker's dim, made the first time it is asked for
    public static TutorialDim On(GameObject blocker)
    {
        if (blocker == null) return null;
        TutorialDim dim = blocker.GetComponent<TutorialDim>();
        return dim != null ? dim : blocker.AddComponent<TutorialDim>();
    }

    private void Awake() => _image = GetComponent<Image>();

    // on: dim and block clicks; off: let clicks through at once and brighten, then switch off
    public void Set(bool on, float maxAlpha, float fadeTime)
    {
        if (_image == null) _image = GetComponent<Image>();
        _maxAlpha = Mathf.Clamp01(maxAlpha);
        _fadeTime = Mathf.Max(0.01f, fadeTime);
        _on = on;
        _image.raycastTarget = on;
        if (on && !gameObject.activeSelf)
        {
            _amount = 0f;
            Apply();
            gameObject.SetActive(true);
        }
    }

    private void Update()
    {
        float target = _on ? 1f : 0f;
        _amount = Mathf.MoveTowards(_amount, target, Time.unscaledDeltaTime / _fadeTime);
        Apply();
        if (!_on && _amount <= 0f) gameObject.SetActive(false);
    }

    private void Apply()
    {
        Color c = _image.color;
        c.a = _maxAlpha * Mathf.SmoothStep(0f, 1f, _amount);
        _image.color = c;
    }
}
