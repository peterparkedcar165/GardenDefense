using System.Collections.Generic;
using UnityEngine;

// the look of the Iris's Tidal Aegis on a plant: a water bubble in front of it, 20% bigger than the plant is drawn and 35% opaque for
// as long as the shield holds (Tommy, 2026-12-31). it isn't a part of the plant, so nothing that goes through the plant's sprites
// (outlines, hit shake, the push aside) finds it; it only follows its body
public class AegisLook : MonoBehaviour
{
    // how long it takes to come up and to go, in seconds (Claude's numbers)
    private const float ComesIn = 0.25f, Goes = 0.25f;

    private static readonly List<AegisLook> shown = new List<AegisLook>();

    private Plant _on;
    private TidalAegisEffect _aegis;
    private SpriteRenderer _sprite;
    // where the middle of the drawn plant is from its body's own place, and how large and how opaque the bubble is
    private Vector2 _middle;
    private float _size, _opacity;
    private float _age, _gone;

    public static void Show(Plant on, TidalAegisEffect aegis, IrisData data, Material material)
    {
        if (on == null || data == null || data.aegisBubble == null || on.MainRenderer == null) return;
        // cast again while one still holds: its bubble stays for the new one, so a plant never has two
        foreach (AegisLook there in shown)
            if (there._on == on && there._gone <= 0f) { there._aegis = aegis; return; }

        AegisLook look = new GameObject("TidalAegis").AddComponent<AegisLook>();
        look._on = on;
        look._aegis = aegis;
        look._opacity = data.aegisBubbleOpacity;
        look.Measure(data);
        look._sprite = look.gameObject.AddComponent<SpriteRenderer>();
        look._sprite.sprite = data.aegisBubble;
        if (material != null) look._sprite.sharedMaterial = material;
        look.LateUpdate();
    }

    private void OnEnable() => shown.Add(this);
    private void OnDisable() => shown.Remove(this);

    // round on every plant, by the longer side of what is drawn of it. measured once, on the art it rests in (its prefab's, the idle's
    // first frame), or the bubble would change its size with every frame of an animation
    private void Measure(IrisData data)
    {
        SpriteRenderer body = _on.MainRenderer;
        Sprite rest = body.sprite;
        GameObject prefab = _on.selfPrefab;
        Transform same = prefab == null ? null : body.transform == _on.transform ? prefab.transform : prefab.transform.Find(body.name);
        if (same != null && same.TryGetComponent(out SpriteRenderer stands) && stands.sprite != null) rest = stands.sprite;

        Rect plant = PixelMask.DrawnBox(rest), bubble = PixelMask.DrawnBox(data.aegisBubble);
        Vector2 scale = new Vector2(Mathf.Abs(body.transform.lossyScale.x), Mathf.Abs(body.transform.lossyScale.y));
        float longer = Mathf.Max(plant.width * scale.x, plant.height * scale.y);
        _middle = plant.center * scale;
        _size = longer * data.aegisBubbleSize / Mathf.Max(bubble.width, bubble.height, 0.01f);
    }

    private void LateUpdate()
    {
        SpriteRenderer body = _on != null ? _on.MainRenderer : null;
        if (body == null) { Destroy(gameObject); return; }
        _age += Time.deltaTime;
        if (_gone > 0f || !_on.activeEffects.Contains(_aegis)) _gone += Time.deltaTime;
        if (_gone >= Goes) { Destroy(gameObject); return; }

        // the bubble doesn't turn over with the plant, only its place does, and it stays still when a hit shakes the plant
        Vector3 middle = new Vector3(body.flipX ? -_middle.x : _middle.x, _middle.y);
        transform.position = body.transform.position + middle + Vector3.left * HitShake.ShiftOf(body.transform);
        float comes = Mathf.Clamp01(_age / ComesIn), goes = Mathf.Clamp01(_gone / Goes);
        transform.localScale = Vector3.one * (_size * (1f + 0.4f * (1f - comes) * (1f - comes) + 0.2f * goes));
        _sprite.color = new Color(1f, 1f, 1f, _opacity * comes * (1f - goes));
        _sprite.sortingLayerID = body.sortingLayerID;
        _sprite.sortingOrder = body.sortingOrder + 1;
    }
}
