using UnityEngine;

// a shadow of the Leaf Assassin, his Plant Growth 10.1 Shadow Clones (Tommy, 2026-12-30): dark, it appears beside another insect as
// he appears beside his, dashes through it with him, and fades past it. LeafAssassin.SendShadow sends it and ShadowStrike is its hit
public class LeafShadow : MonoBehaviour
{
    // how dark it is, over his own colours, how much of it shows, and how long it takes to fade (Claude's numbers)
    private static readonly Color Dark = new Color(0.12f, 0.24f, 0.2f, 0.85f);
    private const float FadeSeconds = 0.12f;

    private LeafAssassin owner;
    private Insect insect;
    private SpriteRenderer drawn;
    private Sprite[] pictures;
    private LeafAssassinData.StabStep[] steps;
    private float scale, age, stabAt, endAt;
    private Vector3 lift;
    private Vector2 way;
    private bool stabbed, passes;
    private Vector3 passFrom, passTo;
    private Vector2 struckFrom;   // its place on the ground, up to its strike
    private float slide;

    // way: where it dashes. steps, scale: his own strike's. lift: how high his body is over the ground he stands on
    public static void Send(LeafAssassin owner, SpriteRenderer body, Material normal, Insect insect, Vector2 way, Sprite[] pictures,
        LeafAssassinData.StabStep[] steps, float scale, Vector3 lift, int order)
    {
        if (steps == null || steps.Length == 0) return;
        GameObject go = new GameObject("Leaf Shadow");
        go.layer = body.gameObject.layer;
        go.transform.rotation = body.transform.rotation;
        go.transform.localScale = body.transform.lossyScale;
        LeafShadow shadow = go.AddComponent<LeafShadow>();
        shadow.owner = owner;
        shadow.insect = insect;
        shadow.pictures = pictures;
        shadow.steps = steps;
        shadow.scale = scale;
        shadow.lift = lift;
        shadow.way = way;
        shadow.stabAt = LeafAssassin.SecondsOf(steps, LeafAssassin.StabFrame) * scale;
        shadow.endAt = LeafAssassin.SecondsOf(steps, int.MaxValue) * scale;
        shadow.drawn = go.AddComponent<SpriteRenderer>();
        shadow.drawn.sharedMaterial = normal != null ? normal : body.sharedMaterial;
        shadow.drawn.sortingLayerID = body.sortingLayerID;
        shadow.drawn.sortingOrder = insect.isFlying ? order + 1 : order;
        shadow.drawn.flipX = way.x > 0f;
        shadow.GoAlong();
        shadow.Draw();
    }

    private void Update()
    {
        if (owner == null) { Destroy(gameObject); return; }
        age += Time.deltaTime;
        if (!stabbed)
        {
            // the insect is gone before the stab: it only fades
            if (!LeafAssassin.Strikable(insect)) { stabbed = true; endAt = age; }
            else
            {
                GoAlong();
                if (age >= stabAt)
                {
                    stabbed = passes = true;
                    passFrom = transform.position;
                    passTo = passFrom + (Vector3)(owner.PassPoint(insect, way, out slide) - struckFrom);
                    owner.ShadowStrike(insect, way);
                }
            }
        }
        if (passes) PassOn();
        if (age >= endAt + FadeSeconds) { Destroy(gameObject); return; }
        Draw();
    }

    private void GoAlong()
    {
        Vector2 at = struckFrom = owner.DashPoint(insect, way, stabAt > 0f ? Mathf.Clamp01(age / stabAt) : 1f, true, out float height);
        transform.position = new Vector3(at.x, at.y + height, owner.transform.position.z) + lift;
    }

    // on through the insect as he does, and a little further as it fades
    private void PassOn()
    {
        float left = 1f - Mathf.Clamp01((age - endAt) / FadeSeconds);
        transform.position = Vector3.Lerp(passFrom, passTo, endAt > stabAt ? (age - stabAt) / (endAt - stabAt) : 1f)
            + (Vector3)way * (slide * (1f - left * left * left));
    }

    private void Draw()
    {
        drawn.sprite = LeafAssassin.PictureAt(pictures, steps, age, scale);
        Color now = Dark;
        now.a *= 1f - Mathf.Clamp01((age - endAt) / FadeSeconds);
        drawn.color = now;
    }
}
