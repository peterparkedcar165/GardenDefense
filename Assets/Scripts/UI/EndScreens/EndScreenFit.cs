using UnityEngine;

// keeps an end screen's 1920 by 1080 screen whole in a smaller window
public class EndScreenFit : MonoBehaviour
{
    public RectTransform screen;

    private void LateUpdate()
    {
        if (screen == null) return;
        Rect area = ((RectTransform)transform).rect;
        float k = Mathf.Min(1f, area.width / 1920f, area.height / 1080f);
        if (k > 0f && !Mathf.Approximately(screen.localScale.x, k)) screen.localScale = new Vector3(k, k, 1f);
    }
}
