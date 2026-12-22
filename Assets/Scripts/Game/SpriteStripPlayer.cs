using UnityEngine;

// a strip of sprite frames played once where something happened, then gone (Tommy, 2026-12-11: the waterlily's bubble
// popping). drawn like the renderer it is given (material, sorting, facing), and with sameSizeAndTint also at its size
// in the world and its colour (a trapped insect's Bubble Prison bursting, sized to the insect and see through)
public class SpriteStripPlayer : MonoBehaviour
{
    private SpriteRenderer _sr;
    private Sprite[] _frames;
    private float _frameTime;
    private float _elapsed;

    public static void PlayOnce(Sprite[] frames, float frameTime, Vector3 at, SpriteRenderer like, bool sameSizeAndTint = false)
    {
        if (frames == null || frames.Length == 0) return;
        GameObject go = new GameObject("SpriteStrip");
        go.transform.position = at;
        SpriteStripPlayer player = go.AddComponent<SpriteStripPlayer>();
        player._sr = go.AddComponent<SpriteRenderer>();
        if (like != null)
        {
            if (like.sharedMaterial != null) player._sr.sharedMaterial = like.sharedMaterial;
            player._sr.sortingLayerID = like.sortingLayerID;
            player._sr.sortingOrder = like.sortingOrder;
            player._sr.flipX = like.flipX;
            if (sameSizeAndTint)
            {
                Vector3 size = like.transform.lossyScale;
                go.transform.localScale = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 1f);
                player._sr.color = like.color;
            }
        }
        player._frames = frames;
        player._frameTime = Mathf.Max(0.01f, frameTime);
        player._sr.sprite = frames[0];
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        int frame = Mathf.FloorToInt(_elapsed / _frameTime);
        if (frame >= _frames.Length) { Destroy(gameObject); return; }
        _sr.sprite = _frames[frame];
    }
}
