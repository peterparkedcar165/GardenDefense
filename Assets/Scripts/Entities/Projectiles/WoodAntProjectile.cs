using UnityEngine;

// the Wood Ant's acid spray (Tommy, 2026-11-30, GD - Wood Ant Prompt; the Poison Shroom's projectile sprite, Tommy): a
// freestanding projectile like the Bombardier Beetle's (the Projectile base class is plant only), but straight, no lob. its
// root slides along the ground from the ant to the plant, the blob going from the abdomen's height to the plant's middle
// above its shadow. on arrival, if the plant is still alive: the ant's damage (Poison Magic) and Corrosion (a share of its
// armor cut at once on the first spray only, then a flat cut every second; CorrosionEffect)
public class WoodAntProjectile : MonoBehaviour
{
    private static readonly DamageTag[] Tags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.SingleTarget };
    // how high the blob ends, at the plant's middle
    private const float TargetHeight = 0.25f;

    [SerializeField] private Transform visual;

    private Vector3 start, end;
    private float launchHeight, travelTime, elapsed;
    private Plant target;
    private float damage, corrosionDuration, corrosionInitialShare, corrosionPerSecond;
    private DamageType damageType;
    private ElementalType elementalType;
    private Entity source;
    private bool flying;

    // the blob's sprite, for the charge on the ant's abdomen
    public static Sprite SpriteOf(GameObject prefab)
    {
        WoodAntProjectile spray = prefab != null ? prefab.GetComponent<WoodAntProjectile>() : null;
        SpriteRenderer drawn = spray != null && spray.visual != null ? spray.visual.GetComponent<SpriteRenderer>() : null;
        return drawn != null ? drawn.sprite : null;
    }

    public void Initialize(Vector3 from, float fromHeight, Plant at, float damage, DamageType damageType, ElementalType elementalType,
        Entity source, float speed, float corrosionDuration, float corrosionInitialShare, float corrosionPerSecond)
    {
        start = new Vector3(from.x, from.y, 0f);
        end = new Vector3(at.transform.position.x, at.transform.position.y, 0f);
        launchHeight = fromHeight;
        target = at;
        this.damage = damage;
        this.damageType = damageType;
        this.elementalType = elementalType;
        this.source = source;
        this.corrosionDuration = corrosionDuration;
        this.corrosionInitialShare = corrosionInitialShare;
        this.corrosionPerSecond = corrosionPerSecond;
        travelTime = Mathf.Max(0.05f, Vector3.Distance(start, end) / Mathf.Max(0.01f, speed));
        elapsed = 0f;
        flying = true;
        transform.position = start;
        Place(0f);
    }

    private void Update()
    {
        if (!flying) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / travelTime);
        Place(t);
        if (t < 1f) return;
        flying = false;
        Hit();
        Destroy(gameObject);
    }

    private void Place(float t)
    {
        transform.position = Vector3.Lerp(start, end, t);
        if (visual == null) return;
        Vector3 local = visual.localPosition;
        local.y = Mathf.Lerp(launchHeight, TargetHeight, t);
        visual.localPosition = local;
    }

    private void Hit()
    {
        if (target == null || !target.IsAlive) return;
        target.Damage(damage, damageType, elementalType, source, false, Tags);
        if (target != null && target.IsAlive && corrosionDuration > 0f)
            target.ApplyEffect(new CorrosionEffect(target, corrosionDuration, 1, source, corrosionInitialShare, corrosionPerSecond, false));
    }
}
