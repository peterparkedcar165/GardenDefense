using UnityEngine;

// one of the Calendula's golden wisps (Tommy, 2026-12-01, GD - Calendula Rework Prompt). her own one circles her for as long as
// she lives; the one she sends with Floral Glow flies to a plant, circles it while it guards it and fades when the guard
// ends. both shoot her backfire bolts (CalendulaBolt). the look is Gloriosa's fiery wisp recoloured golden
// (goldenWisp.png), a placeholder until art exists
public class CalendulaWisp : MonoBehaviour
{
    // world units: how wide it circles, how high over the plant's feet, and how big it is drawn
    private const float OrbitRadius = 0.45f;
    private const float OrbitHeight = 0.75f;
    private const float OrbitSpeed = 2.2f;
    private const float BobAmount = 0.06f;
    private const float WispScale = 0.2f;
    private const float FadeTime = 0.35f;
    private const float ArrivalDistance = 0.1f;

    private Calendula owner;
    private Plant anchor;
    private SpriteRenderer sprite;
    private float angle;
    private bool travelling;
    private float travelSpeed;
    private System.Action<CalendulaWisp, Plant> onArrive;
    private float fade = -1f;

    public Plant Anchor => anchor;

    public static CalendulaWisp Create(Calendula owner, Sprite look, Vector3 at)
    {
        GameObject go = new GameObject("Golden Wisp");
        go.transform.position = at;
        go.transform.localScale = Vector3.one * WispScale;
        CalendulaWisp wisp = go.AddComponent<CalendulaWisp>();
        wisp.owner = owner;
        wisp.sprite = go.AddComponent<SpriteRenderer>();
        wisp.sprite.sprite = look;
        SpriteRenderer body = owner != null ? owner.MainRenderer : null;
        if (body != null)
        {
            wisp.sprite.sortingLayerID = body.sortingLayerID;
            wisp.sprite.sortingOrder = body.sortingOrder + 2;
        }
        wisp.angle = Random.Range(0f, Mathf.PI * 2f);
        return wisp;
    }

    // circles this plant from now on
    public void Orbit(Plant plant)
    {
        anchor = plant;
        travelling = false;
    }

    // flies to this plant, then calls onArrive (which decides whether it stays)
    public void SendTo(Plant plant, float speed, System.Action<CalendulaWisp, Plant> arrived)
    {
        anchor = plant;
        travelling = true;
        travelSpeed = speed;
        onArrive = arrived;
    }

    // fades out and goes
    public void Vanish()
    {
        if (fade >= 0f) return;
        fade = 0f;
        travelling = false;
    }

    public bool Gone => fade >= 0f;

    // a backfire bolt from here at the insect
    public void FireBolt(Insect insect, float damage, float speed)
    {
        if (Gone || owner == null || insect == null) return;
        CalendulaBolt.Create(owner, sprite.sprite, transform.position, insect, damage, speed, sprite.sortingLayerID, sprite.sortingOrder);
    }

    private Vector3 OrbitPoint(Plant plant)
    {
        float bob = Mathf.Sin(angle * 2.3f) * BobAmount;
        return plant.transform.position + new Vector3(Mathf.Cos(angle) * OrbitRadius, OrbitHeight + Mathf.Sin(angle) * OrbitRadius * 0.4f + bob, 0f);
    }

    private void Update()
    {
        if (fade >= 0f)
        {
            fade += Time.deltaTime;
            float a = Mathf.Clamp01(1f - fade / FadeTime);
            sprite.color = new Color(1f, 1f, 1f, a);
            if (fade >= FadeTime) Destroy(gameObject);
            return;
        }
        // a wisp goes with its Calendula, and with the plant it flies to or guards
        if (owner == null || !owner.IsAlive || anchor == null || !anchor.IsAlive)
        {
            Vanish();
            return;
        }

        angle += OrbitSpeed * Time.deltaTime;
        Vector3 goal = OrbitPoint(anchor);
        if (travelling)
        {
            transform.position = Vector3.MoveTowards(transform.position, goal, travelSpeed * Time.deltaTime);
            if (Vector3.Distance(transform.position, goal) <= ArrivalDistance)
            {
                travelling = false;
                onArrive?.Invoke(this, anchor);
            }
        }
        else transform.position = goal;
        // drawn in front of the plant on the near half of its circle, behind it on the far half
        SpriteRenderer body = anchor.MainRenderer;
        if (body != null) sprite.sortingOrder = body.sortingOrder + (Mathf.Sin(angle) < 0f ? 2 : -1);
    }
}
