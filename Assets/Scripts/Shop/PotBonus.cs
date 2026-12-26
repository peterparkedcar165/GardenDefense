using UnityEngine;

// a placed pot's look (Tommy, 2026-11-30, GD - Nursery Prompt): the pot shows its equipped look's sprite, and the plant
// standing in it gets the look's bonus, only while it stands there. added by the tile when a pot is placed
public class PotBonus : MonoBehaviour
{
    private Tile tile;
    private PotLook look;
    private Plant holder;
    private float healTimer;

    public static void Dress(GameObject pot, Tile tile, PotKind kind)
    {
        if (pot == null) return;
        PotLook look = PotLooks.Instance.Equipped(kind);
        Transform visual = pot.transform.Find("Visual");
        SpriteRenderer sr = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (sr != null && look != null && look.sprite != null) sr.sprite = look.sprite;
        // its shape, so an aloe vera's puddle shows over it (Tommy, 2026-12-22)
        AloePuddle.PotMask(pot, tile != null && tile.underTreeTop);
        if (look == null || look.stat == PotBonusKind.None) return;
        PotBonus bonus = pot.AddComponent<PotBonus>();
        bonus.tile = tile;
        bonus.look = look;
    }

    private void Update()
    {
        Plant now = Plant.GetPlantOnTile(tile);
        if (now != holder)
        {
            if (holder != null) Give(holder, -1f);
            holder = now;
            healTimer = 0f;
            if (holder != null) Give(holder, 1f);
        }
        if (holder == null || look.stat != PotBonusKind.HealPerSecond) return;
        // the Coral look: a heal from the pot once a second, a share of the plant's max health
        healTimer += Time.deltaTime;
        if (healTimer < 1f) return;
        healTimer -= 1f;
        if (holder.health < holder.maxHealth) holder.Heal(holder.maxHealth * look.value);
    }

    private void OnDestroy()
    {
        if (holder != null) Give(holder, -1f);
        holder = null;
    }

    // sign 1 gives the bonus, -1 takes the same amount back
    private void Give(Plant plant, float sign)
    {
        float v = look.value * sign;
        switch (look.stat)
        {
            case PotBonusKind.AttackSpeed: PlantStatApplier.Apply(plant, StatType.AttackSpeed, v); break;
            case PotBonusKind.DamageResistance: PlantStatApplier.Apply(plant, StatType.DamageResistance, v); break;
            case PotBonusKind.SkillCooldown: PlantStatApplier.Apply(plant, StatType.SkillCooldown, v); break;
            case PotBonusKind.AttackRange: PlantStatApplier.Apply(plant, StatType.AttackRange, v); break;
            // no stat for it: the plant's own field, which nothing recomputes (effects add and take back the same way)
            case PotBonusKind.Exp: plant.expBoost += v; break;
        }
    }
}
