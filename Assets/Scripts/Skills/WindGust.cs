using UnityEngine;
using System.Collections.Generic;

// a single, slow-moving pollen-seed projectile with a huge hitbox (Dandelion's skill). flies
// in a straight line: insects it touches take damage once and get swept along with the wind
// (WindDisplacedEffect), while allied plants it touches gain Pollen Haste once - never hitting
// the same entity twice, and never buffing Dandelion herself
public class WindGust : MonoBehaviour
{
    private Vector2 direction;
    private float speed;
    private float hitboxRadius;
    private float damage;
    private Plant source;
    private float maxDistance;
    private float distanceTraveled;

    private float trapDuration;
    private float hasteBonus;
    private float hasteDuration;
    private float cooldownRefundPercent;
    private bool seedBomb;

    private readonly HashSet<Insect> hitInsects = new HashSet<Insect>();
    private readonly HashSet<Plant> hitPlants = new HashSet<Plant>();

    // reused copies of the insect and plant lists, refilled each time so changes to the live lists mid loop are safe
    private readonly List<Insect> insectSnapshot = new List<Insect>();
    private readonly List<Plant> plantSnapshot = new List<Plant>();

    [SerializeField] private SpriteRenderer visualRenderer;

    private static readonly DamageTag[] damageTags = { DamageTag.AoE, DamageTag.SkillDamage };

    public void Initialize(Vector2 origin, Vector2 direction, float hitboxSize, float speed, float damage, Plant source, float maxDistance,
        float trapDuration, float hasteBonus, float hasteDuration, float cooldownRefundPercent, bool seedBomb = false)
    {
        transform.position = origin;
        this.direction = direction.normalized;
        this.hitboxRadius = hitboxSize * 0.5f;
        this.speed = speed;
        this.damage = damage;
        this.source = source;
        this.maxDistance = maxDistance;
        this.trapDuration = trapDuration;
        this.hasteBonus = hasteBonus;
        this.hasteDuration = hasteDuration;
        this.cooldownRefundPercent = cooldownRefundPercent;
        this.seedBomb = seedBomb;

        float angle = Mathf.Atan2(this.direction.y, this.direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        if (visualRenderer != null)
            visualRenderer.transform.localScale = new Vector3(hitboxSize, hitboxSize, 1f);
    }

    private void Update()
    {
        if (source == null || !source.IsAlive) { Destroy(gameObject); return; }

        float step = speed * Time.deltaTime;
        Vector3 stepFrom = transform.position;
        transform.position += (Vector3)(direction * step);
        distanceTraveled += step;
        // line of sight (Tommy, 2026-11-27): the gust stops at the first obstacle its middle runs into (from low
        // ground any obstacle or cliff, from high ground only an obstacle on high ground) and ends there, Seed Bomb and all
        bool blocked = LineOfSight.Blocked(stepFrom, transform.position, source.OnHighground, out Vector2 blockedAt);
        if (blocked) transform.position = new Vector3(blockedAt.x, blockedAt.y, transform.position.z);

        Vector2 windVelocity = direction * speed;
        Vector2 center = transform.position;
        float hitboxRadiusSqr = hitboxRadius * hitboxRadius;

        insectSnapshot.Clear();
        insectSnapshot.AddRange(Insect.allInsects);
        for (int i = 0; i < insectSnapshot.Count; i++)
        {
            Insect insect = insectSnapshot[i];
            if (insect == null || !insect.IsAlive || hitInsects.Contains(insect)) continue;
            if (((Vector2)insect.transform.position - center).sqrMagnitude > hitboxRadiusSqr) continue;

            hitInsects.Add(insect);
            insect.Damage(damage, source.damageType, source.elementalType, source, true, damageTags);
            insect.ApplyEffect(new WindDisplacedEffect(insect, trapDuration, source, windVelocity));
        }

        plantSnapshot.Clear();
        plantSnapshot.AddRange(Plant.allPlants);
        for (int i = 0; i < plantSnapshot.Count; i++)
        {
            Plant plant = plantSnapshot[i];
            if (plant == null || !plant.IsAlive || plant == source || hitPlants.Contains(plant)) continue;
            if (((Vector2)plant.transform.position - center).sqrMagnitude > hitboxRadiusSqr) continue;

            hitPlants.Add(plant);
            plant.ApplyEffect(new PollenHasteEffect(plant, hasteDuration, source, hasteBonus));
            if (cooldownRefundPercent > 0f)
                plant.ReduceSkillCooldown(plant.skillCooldown * cooldownRefundPercent, source);
        }

        if (blocked || distanceTraveled >= maxDistance)
        {
            // Seed Bomb (skill tree): one last damage pass over everything still caught in the
            // hitbox at the moment it expires - including insects it already hit earlier
            if (seedBomb)
            {
                insectSnapshot.Clear();
                insectSnapshot.AddRange(Insect.allInsects);
                for (int i = 0; i < insectSnapshot.Count; i++)
                {
                    Insect insect = insectSnapshot[i];
                    if (insect == null || !insect.IsAlive) continue;
                    if (((Vector2)insect.transform.position - center).sqrMagnitude > hitboxRadiusSqr) continue;
                    insect.Damage(damage, source.damageType, source.elementalType, source, true, damageTags);
                }
            }
            Destroy(gameObject);
        }
    }
}
