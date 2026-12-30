using UnityEngine;

// the small eye over an insect that has noticed the Leaf Assassin (a proposal of GD - Leaf Assassin Prompt, 2026-12-29). at the top
// right corner of what is drawn of it, beside the place its health bar and primer icon have, and hidden while its body is
public class NoticeEye : MonoBehaviour
{
    private Insect insect;
    private SpriteRenderer eye;

    public static NoticeEye Over(Insect insect, Sprite sprite)
    {
        if (insect == null || sprite == null) return null;
        GameObject go = new GameObject("Notice Eye");
        go.layer = insect.gameObject.layer;
        go.transform.SetParent(insect.transform, false);
        NoticeEye notice = go.AddComponent<NoticeEye>();
        notice.insect = insect;
        // it sorts on its own, over the insect and the tree tops, as the primer icon does
        UnityEngine.Rendering.SortingGroup group = go.AddComponent<UnityEngine.Rendering.SortingGroup>();
        group.sortAtRoot = true;
        notice.eye = go.AddComponent<SpriteRenderer>();
        notice.eye.sprite = sprite;
        PlantWidgetStyle style = PlantWidget.Style;
        if (style != null)
        {
            group.sortingLayerName = notice.eye.sortingLayerName = style.sortingLayer;
            group.sortingOrder = notice.eye.sortingOrder = style.sortingOrder + 1;
        }
        notice.Place();
        return notice;
    }

    private void LateUpdate() => Place();

    private void Place()
    {
        SpriteRenderer body = insect != null ? insect.MainRenderer : null;
        bool seen = body != null && body.sprite != null && insect.IsAlive && body.enabled && !body.forceRenderingOff
            && body.gameObject.activeInHierarchy;
        if (eye.enabled != seen) eye.enabled = seen;
        if (!seen) return;
        Rect box = PixelMask.DrawnBox(body.sprite);
        Vector3 corner = new Vector3(body.flipX ? -box.xMin : box.xMax, box.yMax, 0f);
        transform.position = body.transform.TransformPoint(corner);
        // as big over a small insect as over a big one
        Vector3 scale = insect.transform.lossyScale;
        transform.localScale = new Vector3(1f / Mathf.Max(0.01f, Mathf.Abs(scale.x)), 1f / Mathf.Max(0.01f, Mathf.Abs(scale.y)), 1f);
    }
}
