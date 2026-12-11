using UnityEngine;

// a hit's area shown for a moment where it happened (Tommy, 2026-12-11: the saguaro's club swing shows its hitbox), then
// fading out. drawn on the Indicators layer with the aim indicators' half circle (SkillTargetingManager.HalfCircleSprite)
public class HitboxFlash : MonoBehaviour
{
    private SpriteRenderer _sr;
    private Color _color;
    private float _duration;
    private float _elapsed;

    // the half of a circle of this radius round at that faces angle degrees (0 right, 180 left)
    public static void HalfCircle(Vector3 at, float angle, float radius, Color color, float duration = 0.3f)
    {
        GameObject go = new GameObject("HitboxFlash");
        go.transform.position = new Vector3(at.x, at.y, 0f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        go.transform.localScale = new Vector3(radius, radius, 1f);
        HitboxFlash flash = go.AddComponent<HitboxFlash>();
        flash._sr = go.AddComponent<SpriteRenderer>();
        flash._sr.sprite = SkillTargetingManager.HalfCircleSprite;
        flash._sr.sortingLayerName = "Indicators";
        flash._color = color;
        flash._sr.color = color;
        flash._duration = Mathf.Max(0.05f, duration);
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float left = 1f - Mathf.Clamp01(_elapsed / _duration);
        Color c = _color;
        c.a *= left * left;
        _sr.color = c;
        if (_elapsed >= _duration) Destroy(gameObject);
    }
}
