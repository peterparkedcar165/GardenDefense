using UnityEngine;

// a caught projectile's outline in the dandelion's laser colour (Tommy, 2026-12-04: while he holds it and on its way back),
// the same ring of coloured silhouettes round the sprite as the plants' and insects' highlight (Entity.SetHighlight). it
// sits on the projectile's own drawn sprite, follows its sprite, flip, layer and order, and takes itself off after its
// time (never, for an endless one: it goes with the projectile)
public class InterceptHighlight : MonoBehaviour
{
    private const int Copies = 8;
    // as wide as the plants' and insects' highlight, in the projectile's own size, but never more than 4 pixels of the
    // plants' art (64 a unit) past the projectile's edge (Tommy, 2026-12-08: the bombardier's drop, drawn 5 times its
    // size, had 16; the wood ant's has 3.2)
    private const float Width = 0.05f;
    private const float MaxPixels = 4f;
    private const float PixelsPerUnit = 64f;
    private static readonly Vector2[] Directions = MakeDirections();

    private static Vector2[] MakeDirections()
    {
        Vector2[] directions = new Vector2[Copies];
        for (int i = 0; i < Copies; i++)
        {
            float angle = i * (360f / Copies) * Mathf.Deg2Rad;
            directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return directions;
    }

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
            GameObject go = new GameObject("InterceptOutline");
            go.layer = drawn.gameObject.layer;
            go.transform.SetParent(drawn.transform, false);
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
        // the copies sit inside the projectile, so its scale stretches their distance: how far out they are in the world
        // is worked out first, then turned back into its own space
        Vector3 scale = _drawn.transform.lossyScale;
        float sx = Mathf.Max(Mathf.Abs(scale.x), 0.0001f), sy = Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
        float reach = Mathf.Min(Width * Mathf.Max(sx, sy), MaxPixels / PixelsPerUnit);
        for (int i = 0; i < _outline.Length; i++)
        {
            SpriteRenderer copy = _outline[i];
            if (copy == null) continue;
            copy.transform.localPosition = new Vector3(Directions[i].x * reach / sx, Directions[i].y * reach / sy, 0f);
            copy.sprite = _drawn.sprite;
            copy.sortingLayerID = _drawn.sortingLayerID;
            copy.sortingOrder = _drawn.sortingOrder - 1;
            copy.flipX = _drawn.flipX;
            copy.flipY = _drawn.flipY;
            copy.enabled = _drawn.enabled;
        }
    }
}
