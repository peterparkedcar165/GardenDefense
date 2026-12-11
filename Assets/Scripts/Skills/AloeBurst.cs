using UnityEngine;
using System.Collections.Generic;

// the aloe vera's attack (Tommy, 2026-12-11, GD - Aloe Vera Holy Water Burst Prompt; numbers are Claude's proposals): no
// projectile. she summons a circle of holy water under her target that stays where it was cast and bursts a moment later.
// the burst hits every insect in the circle, flyers too (it rises), for her full Attack Damage and a share of her Max
// Health (Attack and Area, can crit), and heals every plant and friendly minion in it but her. it makes or grows her puddle
// there (AloePuddle). at max Attack level the circle bursts again a second later for half, renewing the puddle without
// growing it. once cast it runs on its own: her freezing or dying doesn't stop it. a placeholder look drawn in code (AloeArt)
public class AloeBurst : MonoBehaviour
{
    // SilentHit: the burst plays her hit sound once itself, not once per insect it hits
    private static readonly DamageTag[] BurstTags = { DamageTag.Attack, DamageTag.AoE, DamageTag.SilentHit };
    private const float ColumnTime = 0.35f;
    private const float FadeTime = 0.25f;
    private static readonly Color SparkleA = new Color(1f, 1f, 0.92f, 0.95f);
    private static readonly Color SparkleB = new Color(1f, 0.96f, 0.7f, 0.9f);

    private AloeVera source;
    private AloeVeraData data;
    private Entity target;
    private float radius;
    private float delay;
    private float damage;
    private float heal;
    private float missingHealthShare;
    private float scorchCut;
    private bool echo;
    private float echoDelay;
    private float echoShare;
    private DamageType damageType;
    private ElementalType elementalType;

    private float timer;
    private int bursts;
    private SpriteRenderer ring, disc, column;
    private float columnTimer = -1f;
    private float columnScale = 1f;
    private readonly List<Insect> insects = new List<Insect>();
    private readonly List<Plant> plants = new List<Plant>();

    public static void Cast(AloeVera source, Entity target, Vector3 at, float radius, float delay, float damage, float heal,
        float missingHealthShare, bool echo)
    {
        if (source == null) return;
        GameObject go = new GameObject("AloeBurst");
        go.transform.position = new Vector3(at.x, at.y, 0f);
        AloeBurst burst = go.AddComponent<AloeBurst>();
        burst.source = source;
        burst.data = source.data as AloeVeraData;
        burst.target = target;
        burst.radius = Mathf.Max(0.1f, radius);
        burst.delay = Mathf.Max(0f, delay);
        burst.damage = damage;
        burst.heal = heal;
        burst.missingHealthShare = missingHealthShare;
        burst.scorchCut = burst.data != null ? burst.data.burstScorchCut : 0.35f;
        burst.echo = echo;
        burst.echoDelay = burst.data != null ? burst.data.echoDelay : 1f;
        burst.echoShare = burst.data != null ? burst.data.echoShare : 0.5f;
        burst.damageType = source.damageType;
        burst.elementalType = source.elementalType;

        float across = burst.radius * 2f;
        burst.ring = burst.Child("Ring", AloeArt.Ring, AloeArt.PuddleLayer, AloeArt.RingOrder + 1, across);
        burst.disc = burst.Child("Disc", AloeArt.Disc, AloeArt.PuddleLayer, AloeArt.RingOrder, 0f);
        burst.column = burst.Child("Column", AloeArt.Column, AloeArt.ColumnLayer, AloeArt.ColumnOrder, 0f);
        burst.column.enabled = false;
        burst.ShowCharge(0f);
    }

    private SpriteRenderer Child(string name, Sprite sprite, string layer, int order, float scale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localScale = new Vector3(scale, scale, 1f);
        return AloeArt.AddRenderer(go, sprite, source, layer, order);
    }

    private void Update()
    {
        timer += Time.deltaTime;
        TickColumn();

        if (bursts == 0)
        {
            ShowCharge(delay > 0f ? Mathf.Clamp01(timer / delay) : 1f);
            if (timer >= delay) Burst(1f, true);
            return;
        }

        if (bursts == 1 && echo)
        {
            // the ring waits, dimmer, for the echo
            ShowCharge(Mathf.Clamp01(timer / Mathf.Max(0.01f, echoDelay)) * 0.6f);
            if (timer >= echoDelay) Burst(echoShare, false);
            return;
        }

        // done: the ring and disc fade out while the column finishes
        float fade = Mathf.Clamp01(1f - timer / FadeTime);
        SetAlpha(ring, fade);
        SetAlpha(disc, fade * 0.8f);
        if (timer >= Mathf.Max(FadeTime, ColumnTime)) Destroy(gameObject);
    }

    // the ring slowly turning and the disc filling it in, charge 0 to 1
    private void ShowCharge(float charge)
    {
        ring.transform.localRotation = Quaternion.Euler(0f, 0f, timer * 40f);
        float across = radius * 2f * Mathf.Lerp(0.15f, 1f, charge);
        disc.transform.localScale = new Vector3(across, across, 1f);
        SetAlpha(ring, Mathf.Lerp(0.55f, 1f, charge));
        SetAlpha(disc, Mathf.Lerp(0.3f, 0.9f, charge));
    }

    private static void SetAlpha(SpriteRenderer sr, float a)
    {
        Color c = sr.color;
        c.a = Mathf.Clamp01(a);
        sr.color = c;
    }

    // the column rising and fading over ColumnTime
    private void TickColumn()
    {
        if (columnTimer < 0f) return;
        columnTimer += Time.deltaTime;
        float t = Mathf.Clamp01(columnTimer / ColumnTime);
        float width = radius * 1.2f * columnScale;
        column.transform.localScale = new Vector3(width, Mathf.Lerp(0.3f, 1.4f, Mathf.Sqrt(t)) * columnScale, 1f);
        SetAlpha(column, 1f - t * t);
        if (t >= 1f) { column.enabled = false; columnTimer = -1f; }
    }

    private bool InCircle(Vector3 at, float extra) => Vector2.Distance(transform.position, at) <= radius + extra;

    // the burst: share of the damage and healing (1, or the echo's half), and whether it grows the puddle
    private void Burst(float share, bool grows)
    {
        bursts++;
        timer = 0f;
        Vector3 at = transform.position;
        bool sourceAlive = source != null;

        insects.Clear();
        insects.AddRange(Insect.allInsects);
        foreach (Insect insect in insects)
        {
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly || insect.isBurrowed) continue;
            if (!InCircle(insect.transform.position, insect.BaseHitboxRadius)) continue;
            if (sourceAlive) insect.Damage(damage * share, damageType, elementalType, source, true, BurstTags);
            else insect.Damage(damage * share, damageType, elementalType, BurstTags);
        }

        plants.Clear();
        plants.AddRange(Plant.allPlants);
        foreach (Plant plant in plants)
        {
            if (plant == null || !plant.IsAlive || ReferenceEquals(plant, source)) continue;
            if (!InCircle(plant.transform.position, 0f)) continue;
            HealOne(plant, share, sourceAlive);
            plant.GetEffect<ScorchEffect>()?.ReduceByFraction(scorchCut * share);
        }

        insects.Clear();
        insects.AddRange(Insect.friendlyInsects);
        foreach (Insect ally in insects)
        {
            if (ally == null || !ally.IsAlive || !InCircle(ally.transform.position, 0f)) continue;
            HealOne(ally, share, sourceAlive);
        }

        if (sourceAlive)
        {
            if (grows) AloePuddle.BurstLanded(source, target, at);
            else AloePuddle.Renew(source, target, at);
        }

        // the look and the sound: a column of water and sparkles bursting up, her hit sound once (Tommy: newDrop)
        columnScale = grows ? 1f : 0.7f;
        columnTimer = 0f;
        column.enabled = true;
        AloeSplash.Play(at, radius, data, column, data != null ? Mathf.RoundToInt(data.burstSplashDroplets * share) : 10);
        AloeSplash.Play(at + Vector3.up * 0.3f, radius * 0.6f, data, column, 8, SparkleA, SparkleB, 1.6f);
        if (data != null) SfxPlayer.Play(data.hitSound, at);
    }

    private void HealOne(Entity who, float share, bool sourceAlive)
    {
        float extra = missingHealthShare > 0f ? who.MissingHealth * missingHealthShare : 0f;
        who.Heal((heal + extra) * share, sourceAlive ? source : null);
    }
}
