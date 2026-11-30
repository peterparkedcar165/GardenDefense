using System.Collections.Generic;
using UnityEngine;

// a short puff of dust where the pickaxe broke a rock (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt): a dozen small
// squares in the rocks' greys and browns thrown out from the cell's middle, slowing down, drifting up a little and fading
// over about half a second. drawn in the air over the ground (Non-Colliders_Air), on real time so a paused level shows it
// too. made from one generated white pixel (a sprite material on a mesh may draw nothing in this project)
public class DustPuff : MonoBehaviour
{
    private const int Count = 14;
    private const float Life = 0.5f;
    private static readonly Color[] Colours =
    {
        new Color32(0x9C, 0x8B, 0x78, 0xFF), new Color32(0xBF, 0xB0, 0x9A, 0xFF),
        new Color32(0x7A, 0x6A, 0x5A, 0xFF), new Color32(0xD8, 0xCB, 0xB5, 0xFF),
    };

    private static Sprite pixel;

    private class Mote
    {
        public SpriteRenderer sr;
        public Vector2 velocity;
        public float life, age;
        public Color colour;
    }

    private readonly List<Mote> motes = new List<Mote>();

    // one art pixel of the map (64 to a unit), white, to be tinted
    private static Sprite Pixel
    {
        get
        {
            if (pixel != null) return pixel;
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            pixel = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 64f);
            return pixel;
        }
    }

    public static void At(Vector3 position)
    {
        GameObject go = new GameObject("Dust Puff");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        go.AddComponent<DustPuff>().Burst();
    }

    private void Burst()
    {
        for (int i = 0; i < Count; i++)
        {
            GameObject m = new GameObject("Mote");
            m.transform.SetParent(transform, false);
            // from anywhere in the rock's lower middle, 2 to 4 art pixels square
            m.transform.localPosition = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(-0.2f, 0.1f), 0f);
            float size = Random.Range(2, 5);
            m.transform.localScale = new Vector3(size, size, 1f);
            SpriteRenderer sr = m.AddComponent<SpriteRenderer>();
            sr.sprite = Pixel;
            sr.sortingLayerName = "Non-Colliders_Air";
            sr.sortingOrder = 50;
            Color colour = Colours[Random.Range(0, Colours.Length)];
            sr.color = colour;
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float speed = Random.Range(0.8f, 2.2f);
            motes.Add(new Mote
            {
                sr = sr,
                velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.6f + 0.3f) * speed,
                life = Random.Range(Life * 0.7f, Life),
                colour = colour,
            });
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool alive = false;
        foreach (Mote m in motes)
        {
            if (m.sr == null) continue;
            m.age += dt;
            if (m.age >= m.life)
            {
                m.sr.enabled = false;
                continue;
            }
            alive = true;
            // slowing down fast, a little drift up
            m.velocity *= Mathf.Exp(-5f * dt);
            m.velocity.y += 0.4f * dt;
            m.sr.transform.localPosition += (Vector3)(m.velocity * dt);
            Color c = m.colour;
            c.a = 1f - m.age / m.life;
            m.sr.color = c;
        }
        if (!alive) Destroy(gameObject);
    }
}
