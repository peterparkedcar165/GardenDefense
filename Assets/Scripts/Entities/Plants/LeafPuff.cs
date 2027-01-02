using UnityEngine;

// a puff of leaves where the Leaf Assassin lands from a leap (a proposal of GD - Leaf Assassin Prompt, 2026-12-29; where he teleports there is
// none since 2027-01-02): a few small leaves that burst out of a point, turn, sink and fade. an object of its own that is gone after half a second
public class LeafPuff : MonoBehaviour
{
    // Claude's numbers
    private const float Seconds = 0.5f, Spread = 1.5f, Sink = 1.6f, Drag = 3.5f, Turn = 420f;

    private SpriteRenderer[] leaves;
    private Vector2[] speed;
    private float[] turn;
    private float age;

    // like: the body it comes from, for how it is sorted and lit
    public static void Show(Vector3 at, Sprite leaf, SpriteRenderer like, int count)
    {
        if (leaf == null || like == null || count <= 0) return;
        GameObject go = new GameObject("Leaf Puff");
        go.layer = like.gameObject.layer;
        go.transform.position = at;
        LeafPuff puff = go.AddComponent<LeafPuff>();
        puff.leaves = new SpriteRenderer[count];
        puff.speed = new Vector2[count];
        puff.turn = new float[count];
        Entity owner = like.GetComponentInParent<Entity>();
        Material lit = owner != null && owner.NormalSpriteMaterial != null ? owner.NormalSpriteMaterial : like.sharedMaterial;
        for (int i = 0; i < count; i++)
        {
            float angle = (i + Random.Range(0.1f, 0.9f)) / count * Mathf.PI * 2f;
            Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f + 0.35f);
            GameObject one = new GameObject("Leaf");
            one.layer = go.layer;
            one.transform.SetParent(go.transform, false);
            one.transform.localPosition = way * 0.08f;
            one.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            SpriteRenderer drawn = one.AddComponent<SpriteRenderer>();
            drawn.sprite = leaf;
            drawn.sharedMaterial = lit;
            drawn.sortingLayerID = like.sortingLayerID;
            drawn.sortingOrder = like.sortingOrder + 1;
            puff.leaves[i] = drawn;
            puff.speed[i] = way * Spread * Random.Range(0.6f, 1.1f);
            puff.turn[i] = Random.Range(-Turn, Turn);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age >= Seconds) { Destroy(gameObject); return; }
        Color colour = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - age / Seconds) * 2f));
        for (int i = 0; i < leaves.Length; i++)
        {
            speed[i] *= Mathf.Exp(-Drag * dt);
            speed[i].y -= Sink * dt;
            Transform leaf = leaves[i].transform;
            leaf.localPosition += (Vector3)(speed[i] * dt);
            leaf.Rotate(0f, 0f, turn[i] * dt);
            leaves[i].color = colour;
        }
    }
}
