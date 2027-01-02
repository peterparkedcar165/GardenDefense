using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// every Nth attack of its plant: each debuff that attack puts on an insect is applied a second time.
// an attack is counted from the plant's Attack tagged hits (Entity.OnHit), several hits in the same
// frame (a splash, a multi target attack) being one attack. an attack whose hits land over several frames
// (Calendula's breath, Plant.RaiseGroupedAttack) is counted once when it is made, and on the echo every
// insect it hits is echoed (Tommy, 2026-12-02: every time she breathes is one attack). debuffs the hit put on before or after
// its damage in that frame both count. primers aren't doubled, so reactions don't cascade
// (proposal: Tommy's rule is "applies its on hit effects twice"). the plant's other on hit effects
// (waterlily's splash, Plant.RepeatOnHitEffects) happen again repeatDelay seconds later
// (Tommy, 2026-11-22: splash twice, with a little delay). a reaction its attack sets off begins a moment later (ReactionFlights): it counts
// with the attack that set it off, and its second one comes as it begins
public class EchoSeedMulchEffect : MulchEffect
{
    private readonly EchoSeedMulchData typedData;
    // the repeat's wait, made again only when the delay changes
    private WaitForSeconds repeatWait;
    private float repeatWaitDelay = -1f;
    private bool listening;
    private int attacks;
    // attacks it echoed this level
    private int echoes;
    private int lastAttackFrame = -1;
    private int echoFrame = -1;
    private bool echoing;
    // this frame's debuffs from this plant, per insect, and the insects this frame's echo covers
    private int recordFrame = -1;
    private readonly List<StatusEffect> recorded = new List<StatusEffect>();
    private readonly HashSet<Entity> echoTargets = new HashSet<Entity>();
    // the grouped attack (a breath) that is the echo, and the insects it has echoed so far
    private int echoGroup;
    private readonly HashSet<Entity> groupTargets = new HashSet<Entity>();
    // the insects echoed in this very frame, so debuffs their hit puts on after its damage are echoed too
    private int echoNowFrame = -1;
    private readonly HashSet<Entity> echoNow = new HashSet<Entity>();
    // reactions on their way that come a second time as they begin
    private readonly List<StatusEffect> coming = new List<StatusEffect>();

    public EchoSeedMulchEffect(EchoSeedMulchData data, MulchItem item) : base(item)
    {
        typedData = data;
    }

    public override void Activate()
    {
        if (listening) return;
        listening = true;
        Entity.OnHit += HandleHit;
        Entity.OnEffectApplied += HandleEffect;
        ReactionFlights.OnSetOff += Record;
        Plant.OnGroupedAttack += HandleGroupedAttack;
    }

    public override void Deactivate()
    {
        if (!listening) return;
        listening = false;
        Entity.OnHit -= HandleHit;
        Entity.OnEffectApplied -= HandleEffect;
        ReactionFlights.OnSetOff -= Record;
        coming.Clear();
        Plant.OnGroupedAttack -= HandleGroupedAttack;
    }

    public override string GetStatus()
    {
        int every = Mathf.Max(1, VI(typedData.everyAttacks));
        int left = every - attacks % every;
        string next = left == every ? "Next attack: normal" : $"Echo in {left} {(left == 1 ? "attack" : "attacks")}";
        return $"{next}\nEchoed attacks: {echoes}";
    }

    // a grouped attack of its plant (a breath) counts the moment it is made, whatever it goes on to hit
    private void HandleGroupedAttack(Plant plant, int id)
    {
        if (!OwnerAlive || plant != Owner) return;
        if (CountAttack())
        {
            echoGroup = id;
            groupTargets.Clear();
        }
    }

    // one more attack; true when it is the echo
    private bool CountAttack()
    {
        attacks++;
        int every = Mathf.Max(1, VI(typedData.everyAttacks));
        if (attacks % every != 0) return false;
        echoes++;
        return true;
    }

    private void HandleHit(EntityEventData hit)
    {
        if (!OwnerAlive || hit.source != Owner || hit.target is not Insect) return;
        // a damage over time tick that counts as an attack (Neurotoxin) is never counted (Tommy, 2026-12-25)
        if (Entity.IsAttackTick(hit.tags)) return;
        int frame = Time.frameCount;
        int group = Owner.GroupedHitId;
        if (group > 0)
        {
            // a hit of a grouped attack, counted when it was made: echoed when that attack is the echo
            if (group != echoGroup || !groupTargets.Add(hit.target)) return;
        }
        else
        {
            if (frame != lastAttackFrame)
            {
                lastAttackFrame = frame;
                if (CountAttack())
                {
                    echoFrame = frame;
                    echoTargets.Clear();
                }
            }
            if (echoFrame != frame || !echoTargets.Add(hit.target)) return;
        }
        if (echoNowFrame != frame)
        {
            echoNowFrame = frame;
            echoNow.Clear();
        }
        echoNow.Add(hit.target);

        // debuffs this hit already put on before its damage. no copy of the list: echoing is set
        // while a copy lands, so HandleEffect adds nothing to it, and only the debuffs that were
        // there when the loop began are echoed
        if (recordFrame == frame)
        {
            int count = recorded.Count;
            for (int i = 0; i < count && i < recorded.Count; i++)
            {
                StatusEffect effect = recorded[i];
                if (effect != null && effect.target == hit.target) Echo(effect);
            }
        }

        // the rest of its on hit effects (waterlily's splash) again, a moment later
        Insect insect = (Insect)hit.target;
        StartOnOwner(RepeatLater(insect, hit.position, insect.GetAimPoint()));
    }

    private IEnumerator RepeatLater(Insect target, Vector3 groundPoint, Vector3 aimPoint)
    {
        float delay = Mathf.Max(0f, typedData.repeatDelay);
        if (delay > 0f)
        {
            if (repeatWait == null || delay != repeatWaitDelay)
            {
                repeatWait = new WaitForSeconds(delay);
                repeatWaitDelay = delay;
            }
            yield return repeatWait;
        }
        if (!listening || !OwnerAlive) yield break;
        // the debuffs the repeat puts on are its own second application, not echoed again
        bool wasEchoing = echoing;
        echoing = true;
        try { Owner.RepeatOnHitEffects(target, groundPoint, aimPoint); }
        finally { echoing = wasEchoing; }
    }

    private void HandleEffect(StatusEffect effect)
    {
        if (effect == null || !ReferenceEquals(effect, ReactionFlights.Landing)) Record(effect);
        // counted as it was set off
        else if (coming.Remove(effect) && OwnerAlive) Echo(effect);
    }

    private void Record(StatusEffect effect)
    {
        if (echoing || !OwnerAlive || effect == null || effect.source != Owner) return;
        if (effect.target is not Insect || effect.effectType != StatusEffect.Type.negative) return;
        // what an insect under his Mind Control inflicts comes from its own hit, not from the Poison Shroom's attack
        if (effect.minion is not null) return;
        int frame = Time.frameCount;
        if (recordFrame != frame)
        {
            recordFrame = frame;
            recorded.Clear();
        }
        recorded.Add(effect);
        // debuffs the echo hit puts on after its damage
        if (echoNowFrame == frame && echoNow.Contains(effect.target)) Echo(effect);
    }

    // a copy of the debuff applied again, so it stacks or refreshes like a second hit would
    // (the copy replacing the original runs the original's OnExpire, then the copy's OnApply,
    // exactly as a second hit's debuff would)
    private void Echo(StatusEffect effect)
    {
        if (effect.target == null || effect.target.health <= 0f) return;
        if (ReactionFlights.Coming(effect))
        {
            // without those whose insect died before they began
            coming.RemoveAll(one => !ReactionFlights.Coming(one));
            coming.Add(effect);
            return;
        }
        // a direct copy (no reflection), with its own tick timer (StatusEffect.CopyForEcho)
        StatusEffect copy = effect.CopyForEcho();
        // the copy's duration was already scaled by the duration stats when the original landed
        copy.durationIsFinal = true;
        // kept as it was, so a copy landing inside another copy's landing doesn't switch it off early
        bool wasEchoing = echoing;
        echoing = true;
        try { effect.target.ApplyEffect(copy); }
        finally { echoing = wasEchoing; }
    }
}
