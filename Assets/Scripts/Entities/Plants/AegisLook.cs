using UnityEngine;

// the look of the Iris's Tidal Aegis on a plant: her emblem comes up in front of it, stays faint while the shield holds and goes as
// it breaks or runs out (Claude's pick, until Tommy has art for it). it isn't a part of the plant, so nothing that goes through the
// plant's sprites (outlines, hit shake, the push aside) finds it; it only follows its body
public class AegisLook : MonoBehaviour
{
    private const float ComesIn = 0.25f, Settles = 0.35f, Goes = 0.25f;
    private const float Size = 1.25f, Bright = 0.85f, Faint = 0.35f;

    private Plant _on;
    private TidalAegisEffect _aegis;
    private SpriteRenderer _sprite;
    private float _age, _gone;

    public static void Show(Plant on, TidalAegisEffect aegis, Sprite sprite, Material material)
    {
        if (on == null || sprite == null || on.MainRenderer == null) return;
        AegisLook look = new GameObject("TidalAegis").AddComponent<AegisLook>();
        look._on = on;
        look._aegis = aegis;
        look._sprite = look.gameObject.AddComponent<SpriteRenderer>();
        look._sprite.sprite = sprite;
        if (material != null) look._sprite.sharedMaterial = material;
        look.LateUpdate();
    }

    private void LateUpdate()
    {
        SpriteRenderer body = _on != null ? _on.MainRenderer : null;
        if (body == null) { Destroy(gameObject); return; }
        _age += Time.deltaTime;
        if (_gone > 0f || !_on.activeEffects.Contains(_aegis)) _gone += Time.deltaTime;
        if (_gone >= Goes) { Destroy(gameObject); return; }

        float comes = Mathf.Clamp01(_age / ComesIn), settles = Mathf.Clamp01((_age - ComesIn) / Settles), goes = Mathf.Clamp01(_gone / Goes);
        transform.position = body.transform.position;
        transform.localScale = Vector3.one * (Size * (1f + 0.4f * (1f - comes) * (1f - comes) + 0.2f * goes));
        _sprite.color = new Color(1f, 1f, 1f, comes * Mathf.Lerp(Bright, Faint, settles) * (1f - goes));
        _sprite.sortingLayerID = body.sortingLayerID;
        _sprite.sortingOrder = body.sortingOrder + 1;
    }
}
