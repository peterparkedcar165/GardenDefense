using UnityEngine;

public class BubblePrisonEffect : Airborne
{
    private Transform visual;
    private float knockUpHeight;
    private float storedVisualY;
    private float baseY;
    private float phase;
    private const float bobSpeed = 2f;
    private const float bobAmplitude = 0.08f;
    private bool _rising;
    // extra damage the imprisoned insect takes from every source while trapped (Entity.damageTakenBonus)
    private float _damageTakenBonus;
    // waterlily skill max bonus: on pop, the insect is left at this waterlily's full Soaked stacks (null: no max bonus)
    private Waterlily _soaker;
    private const float riseSpeed = 0.5f;

    // skill tree nodes 5.1/5.2
    private const float BacktrackSpeed = 0.3f;
    private bool _hasBacktrack;
    // node 5.2, Drowning Prison (Tommy, 2026-12-03, replaced Bursting Pressure's 10% max health pop):
    // the trapped insect takes 4% of its max health a second while the bubble holds it, on the shared
    // over time timing (OverTimeTicker): one tick a second, and the part of a tick it was partway
    // through when the bubble runs out on its own. a bubble burst early pays nothing more
    private const float DrownPercentMaxHealthPerSecond = 0.04f;
    private bool _drowns;
    private readonly OverTimeTicker _drownTicks = new OverTimeTicker(1f);
    private static readonly DamageTag[] drownTags = { DamageTag.SkillDamage, DamageTag.DoT };

    // a hit that is one of these ticks (Waterlily's Lingering Tide leaves them out)
    public static bool IsDrowningTick(DamageTag[] tags) => ReferenceEquals(tags, drownTags);

    // the bubble round the insect (InsectBubble; Tommy, 2027-01-01, GD - Waterlily Water Prompt). it holds the insect for its whole time and
    // bursts as it lets go, and the same where it was when it ends early. a prison that takes this one's place takes its bubble over
    private InsectBubble _bubble;
    // a new prison on this insect took this one's place: no burst, its bubble stays round the insect
    private bool _replaced;
    // it landed on an insect already in a bubble (OnReapply)
    private bool _extends;
    // echo seed's copy of a bubble (Entity.ApplyEffect puts it in the bubble's place): it adds no time
    private bool _echoCopy;

    public BubblePrisonEffect(Entity target, float duration, int level, Entity source, bool rising = false, float damageTakenBonus = 0f, bool popSoak = false)
        : base(target, duration, level, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Water;
        _rising = rising;
        _damageTakenBonus = damageTakenBonus;
        _soaker = popSoak ? source as Waterlily : null;
        Plant sourcePlant = source as Plant;
        _hasBacktrack = sourcePlant != null && SkillTreeManager.HasUnlock(sourcePlant, Waterlily.BubbleBacktrackUnlock);
        _drowns = sourcePlant != null && SkillTreeManager.HasUnlock(sourcePlant, Waterlily.DrowningPrisonUnlock);
    }

    // one drowning tick, share 1 for a whole one, less for the bit left when the bubble runs out
    private void Drown(float share)
    {
        if (target == null || target.health <= 0f) return;
        float amount = target.maxHealth * DrownPercentMaxHealthPerSecond * _drownTicks.baseInterval * share;
        if (source is Plant sourcePlant)
            target.Damage(amount, sourcePlant.damageType, sourcePlant.elementalType, source, sourcePlant.DotCanCrit, drownTags);
        else
            target.Damage(amount, DamageType.Physical, elementalType, drownTags);
    }

    // a bubble on an insect already in one makes it last longer (Tommy, 2026-12-30: "waterlily skill bubbles should extend
    // the duration of each other, if it hits an insect that's already being bubbled"): what the old one had left is added
    // to the new one's time, whichever waterlily each is from. no text says so, on purpose (Tommy: "don't mention it in
    // tooltip"). it goes on as one bubble: the insect hangs where it was, the drowning keeps its place in the tick, the pop
    // and what comes with it (the soak, the ground) wait for the end, and a weaker bubble takes nothing away from a
    // stronger one (Claude's picks)
    public override void OnReapply(StatusEffect previous)
    {
        if (previous is not BubblePrisonEffect prev) return;
        prev._replaced = true;
        _extends = true;
        if (!_echoCopy) duration += Mathf.Max(0f, prev.duration);
        _drownTicks.CarryFrom(prev._drownTicks);
        _damageTakenBonus = Mathf.Max(_damageTakenBonus, prev._damageTakenBonus);
        _rising |= prev._rising;
        _hasBacktrack |= prev._hasBacktrack;
        _drowns |= prev._drowns;
        if (_soaker is null) _soaker = prev._soaker;
        knockUpHeight = prev.knockUpHeight;
        storedVisualY = prev.storedVisualY;
        baseY = prev.baseY;
        phase = prev.phase;
        _bubble = prev._bubble;
        prev._bubble = null;
    }

    protected override void OnCopiedForEcho() => _echoCopy = true;

    public override void OnNaturalExpire()
    {
        if (!_drowns) return;
        float share = _drownTicks.LeftoverShare(duration);
        if (share > 0.0001f) Drown(share);
    }

    public override string GetName() => "<color=#4FC3F7>Bubble Prison</color>";
    public override string GetDescription() =>
        $"Hanging in the air, imprisoned within a bubble. Takes <color=red><b>{_damageTakenBonus * 100f:F0}%</b></color> increased damage from all sources.";

    public override void OnApply()
    {
        // a shared slot where the stronger water vulnerability wins (see
        // Entity.SetWaterVulnerability)
        target.SetWaterVulnerability(this, _damageTakenBonus);

        Insect insect = target as Insect;
        if (insect == null) return;
        visual = insect.transform.Find("Visual");

        SpriteRenderer insectSR = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (insectSR != null && (!_extends || _bubble == null))
        {
            // in front of every part of the insect drawn with its body
            int front = insectSR.sortingOrder;
            foreach (SpriteRenderer part in visual.GetComponentsInChildren<SpriteRenderer>())
                if (part.sortingLayerID == insectSR.sortingLayerID && part.sortingOrder > front) front = part.sortingOrder;
            WaterlilyData data = (source as Plant)?.data as WaterlilyData;
            _bubble = InsectBubble.Round(insect, insectSR, front + 1, data != null ? data.prisonTrappedExtraSize : 0.4375f,
                1f - Mathf.Clamp01(data != null ? data.prisonBubbleTransparency : 0.65f));
        }

        if (target is FlyingInsect fi)
        {
            if (!_extends) storedVisualY = visual != null ? visual.localPosition.y : 0f;
            fi.SetFlight(false);
        }
        else if (!_extends)
        {
            // how high a ground insect hangs in the bubble (Tommy, 2026-11-28: 0.5 to 0.6, was 0.3 to 0.5)
            knockUpHeight = Random.Range(0.5f, 0.6f);
        }

        if (_rising && target is Insect ri)
            ri.fallDamageSource = source;
    }

    public override void OnTick(float deltaTime)
    {
        if (_hasBacktrack && target is Insect backtrackInsect)
            backtrackInsect.PullBackTowardPreviousWaypoint(BacktrackSpeed);

        if (_drowns)
        {
            int due = _drownTicks.Advance(deltaTime);
            for (int i = 0; i < due; i++) Drown(1f);
        }

        if (visual == null) return;

        Insect insect = target as Insect;
        if (insect != null && insect.verticalVelocity != 0f)
        {
            if (target is FlyingInsect)
                storedVisualY = visual.localPosition.y;
            else
            {
                baseY = visual.localPosition.y;
                knockUpHeight = visual.localPosition.y;
            }

            if (insect.HasEffect<KnockUpEffect>()) return; // geyser overrides , let ApplyGravity control Y
            if (insect.affectedByGravity) return;
            insect.verticalVelocity = 0f;          // bubble caught at apex: snap vV so bob runs
        }

        if (_rising)
        {
            if (target is FlyingInsect)
                storedVisualY += riseSpeed * deltaTime;
            else
                knockUpHeight += riseSpeed * deltaTime;
        }

        phase += bobSpeed * deltaTime;
        float bob = Mathf.Sin(phase) * bobAmplitude;

        Vector3 pos = visual.localPosition;
        if (target is FlyingInsect)
            pos.y = storedVisualY + bob;
        else
        {
            baseY = Mathf.MoveTowards(baseY, knockUpHeight, 8f * deltaTime);
            pos.y = baseY + bob;
        }
        visual.localPosition = pos;
    }

    public override void OnExpire()
    {
        // a bubble taken over by the next prison isn't here any more
        _bubble?.Burst();
        _bubble = null;

        // taken back only now, so the last drowning tick (OnNaturalExpire, just before this) still gets the bonus
        target.ClearWaterVulnerability(this);

        // another bubble holds it on: nothing popped yet
        if (_replaced) return;

        if (_soaker is not null && target is Insect soakInsect && soakInsect.IsAlive)
            _soaker.ApplyFullSoak(soakInsect);

        if (visual == null) return;

        if (target is FlyingInsect)
        {
            // never shorten a longer ground that is already running (e.g. the pop soak above)
            GroundedEffect existingGround = target.GetEffect<GroundedEffect>();
            if (existingGround == null || existingGround.duration < 5f)
                target.ApplyEffect(new GroundedEffect(target, 5f, 1, source));
        }
        else
        {
            // gravity takes over naturally from current visual height
        }
    }
}
