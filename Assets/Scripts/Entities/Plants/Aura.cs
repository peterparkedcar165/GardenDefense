using UnityEngine;
using System.Collections.Generic;

public abstract class Aura : Plant
{
    public override void UpdateStats()
    {
        base.UpdateStats();
        
    }

    protected override void Awake()
    {
        base.Awake();
    }

    protected override void Update()
    {
        base.Update();

        attackCooldown = 1 / attackSpeed;

    }
    
    protected override bool GetAttackBarVisible() => attackCooldown > 0f;

    protected virtual void Attack()
    {
        attackCooldownTimer = 0; // reset attack timer
        if (data != null && !PlaysOwnAttackSound) SfxPlayer.Play(data.attackSound, transform.position);
    }

    // a plant that plays data.attackSound itself at a later moment of its attack (the Acorn Knight's sword swish on its
    // strike frames) turns this on, so nothing plays the moment the attack starts (Shooter has the same switch)
    protected virtual bool PlaysOwnAttackSound => false;

    // one list per aura plant, filled again on every call instead of a new list each time. callers
    // loop over it straight away and must not keep it, the next call empties it
    private readonly List<Insect> _insectsInRange = new List<Insect>();

    protected List<Insect> GetInsectsInRange()
    {
        _insectsInRange.Clear();
        Vector2 center = transform.position;
        float rangeSqr = attackRange * attackRange;

        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || !insect.OnMap) continue;
            if (((Vector2)insect.transform.position - center).sqrMagnitude > rangeSqr) continue;
            // a plant that needs a clear line leaves out what it can't see (line of sight)
            if (NeedsLineOfSight && !InSight(insect)) continue;
            // a melee aura on high ground can't reach a grounded insect below (Saguaro)
            if (MeleeOutOfReach(insect)) continue;
            _insectsInRange.Add(insect);
        }
        return _insectsInRange;
    }

    protected bool HasInsectsInRange()
    {
        Vector2 center = transform.position;
        float rangeSqr = attackRange * attackRange;
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || !insect.OnMap) continue;
            if (((Vector2)insect.transform.position - center).sqrMagnitude > rangeSqr) continue;
            if (NeedsLineOfSight && !InSight(insect)) continue;
            if (MeleeOutOfReach(insect)) continue;
            return true;
        }
        return false;
    }
}
