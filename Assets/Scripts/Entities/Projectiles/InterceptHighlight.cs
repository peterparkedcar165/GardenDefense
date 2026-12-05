using UnityEngine;

// a caught projectile's outline in the dandelion's laser colour (Tommy, 2026-12-04: while he holds it and on its way back),
// the same ring of coloured silhouettes round the sprite as the plants' and insects' highlight (Entity.SetHighlight). it
// sits on the projectile's own drawn sprite, follows its sprite, flip, layer and order, and takes itself off after its
// time (never, for an endless one: it goes with the projectile)
public class InterceptHighlight : MonoBehaviour
{
    private const int Copies = 8;
    // as wide as the plants' and insects' highlight
    private const float Width = 0.05f;

    private static Material _material;

    private SpriteRenderer _drawn;
    private SpriteRenderer[] _outline;
    private float _left;

    public static void Apply(SpriteRenderer drawn, Color color, float duration)
    {
        if (drawn == null || duration <= 0f) return;
        InterceptHighlight highlight = drawn.GetComponent<InterceptHighlight>();
        if (highlight == null)
        {
            highlight = drawn.gameObject.AddComponent<InterceptHighlight>();
            highlight.Build(drawn);
        }
        highlight._left = duration;
        foreach (SpriteRenderer copy in highlight._outline)
            if (copy != null) copy.color = color;
    }

    private void Build(SpriteRenderer drawn)
    {
        _drawn = drawn;
        if (_material == null)
        {
            Shader shader = Shader.Find("Custom/SpriteSilhouette");
            if (shader != null) _material = new Material(shader);
        }
        _outline = new SpriteRenderer[Copies];
        for (int i = 0; i < Copies; i++)
        {
            float angle = i * (360f / Copies) * Mathf.Deg2Rad;
            GameObject go = new GameObject("InterceptOutline");
            go.layer = drawn.gameObject.layer;
            go.transform.SetParent(drawn.transform, false);
            go.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * Width;
            SpriteRenderer copy = go.AddComponent<SpriteRenderer>();
            copy.sortingLayerID = drawn.sortingLayerID;
            copy.sortingOrder = drawn.sortingOrder - 1;
            if (_material != null) copy.sharedMaterial = _material;
            _outline[i] = copy;
        }
        Sync();
    }

    private void LateUpdate()
    {
        _left -= Time.deltaTime;
        if (_left <= 0f || _drawn == null)
        {
            foreach (SpriteRenderer copy in _outline)
                if (copy != null) Destroy(copy.gameObject);
            Destroy(this);
            return;
        }
        Sync();
    }

    private void Sync()
    {
        foreach (SpriteRenderer copy in _outline)
        {
            if (copy == null) continue;
            copy.sprite = _drawn.sprite;
            copy.sortingLayerID = _drawn.sortingLayerID;
            copy.sortingOrder = _drawn.sortingOrder - 1;
            copy.flipX = _drawn.flipX;
            copy.flipY = _drawn.flipY;
            copy.enabled = _drawn.enabled;
        }
    }
}
