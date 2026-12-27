using UnityEngine;
using System.Collections.Generic;

// the aloe vera's Hydrating Tsunami (Tommy, 2026-12-11, GD - Aloe Vera Water Gun Prompt; in place of Soothing Rain): a wave
// of aloe water rolls out from her along the aimed line. each insect it reaches takes its damage and, walking, is knocked
// back along the wave (flyers are hit but not knocked back); each plant it reaches is healed and gets a puddle under it
// (AloePuddle, outside her puddle count). with Cleansing Tide (Plant Growth) those plants lose their debuffs, Fire ones
// first. at max Skill level the overhealing becomes Drizzle Barrier. it rolls on even if she is frozen solid or gone
public class AloeTsunami : MonoBehaviour
{
    private static readonly DamageTag[] WaveTags = { DamageTag.SkillDamage, DamageTag.AoE };
    // how much of an insect's or plant's own size counts toward being in the wave (as the Saguaro's line)
    private const float Body = 0.2f;
    // a walking insect's push for each tile of knockback: momentum fades at 5 a second (Insect.Move), so it slides
    // about speed / 5 tiles
    private const float PushPerTile = 5f;
    private const float FadeTime = 0.25f;
    private const float SprayEvery = 0.06f;
    // its hit sound plays as it reaches an insect or plant, but no more often than this (proposal)
    private const float HitSoundEvery = 0.1f;
    private float lastHitSound = -1f;

    private AloeVera source;
    private AloeVeraData data;
    private Vector2 origin;
    private Vector2 dir;
    private float width;
    private float length;
    private float speed;
    private float damage;
    private float heal;
    private float knockback;
    private float puddleRadius;
    private float puddleDuration;
    private bool barrier;
    private bool cleansing;
    private DamageType damageType;
    private ElementalType elementalType;

    private float travelled;
    private float fade = -1f;
    private float sprayTimer;
    private SpriteRenderer sr;
    private readonly HashSet<Entity> reached = new HashSet<Entity>();
    private readonly List<Insect> insectSnapshot = new List<Insect>();
    private readonly List<Plant> plantSnapshot = new List<Plant>();

    public static AloeTsunami Cast(AloeVera source, Vector2 dir)
    {
        if (source == null) return null;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        dir.Normalize();
        GameObject go = new GameObject("AloeTsunami");
        go.transform.position = source.transform.position;
        AloeTsunami wave = go.AddComponent<AloeTsunami>();
        wave.source = source;
        wave.data = source.data as AloeVeraData;
        wave.origin = source.transform.position;
        wave.dir = dir;
        wave.width = source.TsunamiWidth;
        wave.length = source.TsunamiLength;
        wave.speed = Mathf.Max(0.5f, source.TsunamiSpeed);
        wave.damage = source.TsunamiDamage;
        wave.heal = source.TsunamiHeal;
        wave.knockback = source.TsunamiKnockback;
        wave.puddleRadius = source.TsunamiPuddleRadius;
        wave.puddleDuration = source.TsunamiPuddleDuration;
        wave.barrier = source.IsPath3Maxed;
        wave.cleansing = SkillTreeManager.HasUnlock(source, AloeVera.CleansingTideUnlock);
        wave.damageType = source.damageType;
        wave.elementalType = source.elementalType;
        // she is behind the wave, not in it
        wave.reached.Add(source);
        wave.sr = AloeArt.AddRenderer(go, AloeArt.Wave, source, AloeArt.WaveLayer, AloeArt.WaveOrder);
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        // the sprite is three tiles across
        go.transform.localScale = new Vector3(1f, wave.width / 3f, 1f);
        return wave;
    }

    // inside the band the wave has swept so far: ahead of her along dir, no further than it has rolled, within half its width
    private bool Swept(Vector2 at)
    {
        Vector2 offset = at - origin;
        float along = Vector2.Dot(offset, dir);
        float across = Mathf.Abs(offset.x * dir.y - offset.y * dir.x);
        return along >= -Body && along <= travelled + Body && across <= width * 0.5f + Body;
    }

    private void Update()
    {
        if (fade >= 0f)
        {
            fade += Time.deltaTime;
            Color c = sr.color;
            c.a = Mathf.Clamp01(1f - fade / FadeTime);
            sr.color = c;
            if (fade >= FadeTime) Destroy(gameObject);
            return;
        }

        travelled = Mathf.Min(length, travelled + speed * Time.deltaTime);
        transform.position = origin + dir * travelled;
        Reach();
        Spray();
        if (travelled >= length) fade = 0f;
    }

    private void Reach()
    {
        bool sourceAlive = source != null;

        insectSnapshot.Clear();
        insectSnapshot.AddRange(Insect.allInsects);
        foreach (Insect insect in insectSnapshot)
        {
            if (insect == null || !insect.IsAlive || insect.isBurrowed || reached.Contains(insect)) continue;
            if (!Swept(insect.transform.position)) continue;
            reached.Add(insect);
            HitSound(insect.transform.position);
            if (sourceAlive) insect.Damage(damage, damageType, elementalType, source, false, WaveTags);
            else insect.Damage(damage, damageType, elementalType, WaveTags);
            if (insect == null) continue;
            if (insect.isFlying || insect.carriedBy != null || insect.tenacity >= 1f) continue;
            float tenacityScale = Mathf.Sqrt(Mathf.Max(0f, 1f - insect.tenacity));
            // knocked back even when the wave killed it, its body sliding before it fades (Tommy, 2026-12-11)
            insect.windVelocity += dir * knockback * PushPerTile * tenacityScale;
            if (insect.IsAlive) insect.ApplyEffect(new DisplacedEffect(insect, 0.5f, 1, sourceAlive ? source : null));
        }

        // friendly minions are healed too (no puddle)
        insectSnapshot.Clear();
        insectSnapshot.AddRange(Insect.friendlyInsects);
        foreach (Insect ally in insectSnapshot)
        {
            if (ally == null || !ally.IsAlive || reached.Contains(ally)) continue;
            if (!Swept(ally.transform.position)) continue;
            reached.Add(ally);
            ally.Heal(heal, sourceAlive ? source : null);
        }

        plantSnapshot.Clear();
        plantSnapshot.AddRange(Plant.allPlants);
        foreach (Plant plant in plantSnapshot)
        {
            if (plant == null || !plant.IsAlive || reached.Contains(plant)) continue;
            if (!Swept(plant.transform.position)) continue;
            reached.Add(plant);
            HitSound(plant.transform.position);
            if (cleansing) Cleanse(plant);
            float overflow = sourceAlive ? source.HealCatchingOverflow(plant, heal) : 0f;
            if (!sourceAlive) plant.Heal(heal, null);
            if (barrier && sourceAlive && plant.IsAlive) Shield(plant, overflow);
            if (sourceAlive) AloePuddle.Make(source, null, plant.transform.position, puddleRadius, puddleRadius, puddleDuration, false);
        }
    }

    // Tommy, 2026-12-11: aloeVeraTsunamiHit (AloeVeraData.tsunamiHitSound)
    private void HitSound(Vector3 at)
    {
        if (data == null || Time.time - lastHitSound < HitSoundEvery) return;
        lastHitSound = Time.time;
        SfxPlayer.Play(data.tsunamiHitSound, at);
    }

    // max Skill level: the overhealing becomes Drizzle Barrier, renewed by every wave that reaches the plant
    private void Shield(Plant plant, float overflow)
    {
        DrizzleBarrierEffect shield = plant.GetEffect<DrizzleBarrierEffect>();
        if (overflow > 0f && shield == null)
        {
            plant.ApplyEffect(new DrizzleBarrierEffect(plant, source));
            shield = plant.GetEffect<DrizzleBarrierEffect>();
        }
        if (overflow > 0f) shield?.AddShield(overflow);
        shield?.RefreshDuration();
    }

    // Cleansing Tide: every debuff goes, Fire ones first (Scorch among them). the weather's own climate effects stay,
    // as the temperature puts them straight back
    private static void Cleanse(Plant plant)
    {
        List<StatusEffect> effects = plant.activeEffects;
        for (int pass = 0; pass < 2; pass++)
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                if (i >= effects.Count) continue;
                StatusEffect effect = effects[i];
                if (effect.effectType != StatusEffect.Type.negative || effect.climate) continue;
                if (pass == 0 && effect.elementalType != ElementalType.Fire) continue;
                effects.RemoveAt(i);
                effect.OnExpire();
            }
    }

    // spray thrown up along the crest as it rolls
    private void Spray()
    {
        if (data == null) return;
        sprayTimer += Time.deltaTime;
        while (sprayTimer >= SprayEvery)
        {
            sprayTimer -= SprayEvery;
            Vector2 side = new Vector2(-dir.y, dir.x) * Random.Range(-width * 0.5f, width * 0.5f);
            AloeSplash.Play(transform.position + (Vector3)side, 0.4f, data, sr, 3);
        }
    }
}
