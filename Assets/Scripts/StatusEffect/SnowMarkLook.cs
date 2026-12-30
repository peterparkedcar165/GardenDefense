using UnityEngine;

// the Snow Mark on a marked insect (Tommy's art, 2026-12-28): his loop, resting on the insect's middle as Germinate's bulb does and
// under that one (Tommy, 2026-12-28; it stood over the health bar at first), at its own size, for as long as the mark lasts. its
// frame goes by the clock, so a mark that is renewed plays on. seen while the insect's sprite is, at its fade. the Leaf Assassin's
// Death Mark is shown the same way, over this one
public class SnowMarkLook : MonoBehaviour
{
    private SpriteRenderer sr;
    private SpriteRenderer body;
    private Sprite[] frames;
    private float frameTime;

    public static SnowMarkLook Attach(Entity target, Sprite[] frames, float frameTime, string name = "SnowMark", int orderAbove = 1)
    {
        if (target == null || frames == null || frames.Length == 0) return null;
        SpriteRenderer drawn = GerminateBulb.StickTo(target, name, orderAbove, out SpriteRenderer body);
        SnowMarkLook look = drawn.gameObject.AddComponent<SnowMarkLook>();
        look.sr = drawn;
        look.body = body;
        look.frames = frames;
        look.frameTime = Mathf.Max(0.01f, frameTime);
        look.LateUpdate();
        return look;
    }

    public void Remove()
    {
        if (this != null) Destroy(gameObject);
    }

    private void LateUpdate()
    {
        sr.sprite = frames[Mathf.FloorToInt(Time.time / frameTime) % frames.Length];
        if (body == null) return;
        sr.enabled = body.enabled;
        Color c = sr.color;
        c.a = body.color.a;
        sr.color = c;
    }
}
