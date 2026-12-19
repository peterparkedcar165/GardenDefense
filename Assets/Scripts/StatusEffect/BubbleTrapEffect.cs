using UnityEngine;

public class BubblePrisonEffect : Airborne
{
    private Transform visual;
    private float knockUpHeight;
    private float storedVisualY;
    private float baseY;
    private float phase;
    private GameObject bubbleVisual;
    private const float bobSpeed = 2f;
    private const float bobAmplitude = 0.08f;
    private readonly bool _rising;
    // extra damage the imprisoned insect takes from every source while trapped (Entity.damageTakenBonus)
    private readonly float _damageTakenBonus;
    // waterlily skill max bonus: on pop, the insect is left at its source's full Soaked stacks
    private readonly bool _popSoak;
    private const float riseSpeed = 0.5f;

    // skill tree nodes 5.1/5.2
    private const float BacktrackSpeed = 0.3f;
    private readonly bool _hasBacktrack;
    // node 5.2, Drowning Prison (Tommy, 2026-12-03, replaced Bursting Pressure's 10% max health pop):
    // the trapped insect takes 4% of its max health a second while the bubble holds it, on the shared
    // over time timing (OverTimeTicker): one tick a second, and the part of a tick it was partway
    // through when the bubble runs out on its own. a bubble burst early pays nothing more
    private const float DrownPercentMaxHealthPerSecond = 0.04f;
    private readonly bool _drowns;
    private readonly OverTimeTicker _drownTicks = new OverTimeTicker(1f);
    private static readonly DamageTag[] drownTags = { DamageTag.SkillDamage, DamageTag.DoT };

    // a hit that is one of these ticks (Waterlily's Lingering Tide leaves them out)
    public static bool IsDrowningTick(DamageTag[] tags) => ReferenceEquals(tags, drownTags);
    private static Sprite _bubbleSprite;

    // the bubble round the insect, Tommy's big bubble (2026-12-18) from its waterlily's data: the hold frames loop while
    // it's trapped, 64 PPU at scale 1, and when the prison ends (it runs out or bursts early) the pop frames play once
    // where it was. without them it keeps the old 16 px bubble at scale 4, with no pop
    private SpriteRenderer _bubbleRenderer;
    private Sprite[] _holdFrames, _popFrames;
    private float _frameTime = 0.1f;
    private float _animTimer;
    // a new prison on this insect took this one's place: no pop, the new bubble is already round it
    private bool _replaced;

    public BubblePrisonEffect(Entity target, float duration, int level, Entity source, bool rising = false, float damageTakenBonus = 0f, bool popSoak = false)
        : base(target, duration, level, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Water;
        _rising = rising;
        _damageTakenBonus = damageTakenBonus;
        _popSoak = popSoak;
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

    // a new bubble on the same insect keeps the old one's place in the tick
    public override void OnReapply(StatusEffect previous)
    {
        if (previous is BubblePrisonEffect prev)
        {
            _drownTicks.CarryFrom(prev._drownTicks);
            prev._replaced = true;
        }
    }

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

        WaterlilyData data = (source as Plant)?.data as WaterlilyData;
        bool bigBubble = data != null && data.prisonHoldFrames != null && data.prisonHoldFrames.Length > 0;
        if (bigBubble)
        {
            _holdFrames = data.prisonHoldFrames;
            _popFrames = data.prisonPopFrames;
            _frameTime = Mathf.Max(0.01f, data.animationFrameTime);
        }
        // the old sprite is looked up once for every bubble
        else if (_bubbleSprite == null) _bubbleSprite = Resources.Load<Sprite>("bubblePrisonTrapped");
        Sprite bubbleSprite = bigBubble ? _holdFrames[0] : _bubbleSprite;
        if (bubbleSprite != null && visual != null)
        {
            bubbleVisual = new GameObject("BubblePrisonVisual");
            bubbleVisual.transform.SetParent(visual);
            bubbleVisual.transform.localPosition = Vector3.zero;
            if (bigBubble)
            {
                // scale 1 in the world, whatever the insect's own scale
                Vector3 parent = visual.lossyScale;
                bubbleVisual.transform.localScale = new Vector3(
                    1f / Mathf.Max(0.0001f, Mathf.Abs(parent.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(parent.y)), 1f);
            }
            else bubbleVisual.transform.localScale = Vector3.one * 4f; // SIZE OF BUBBLE
            SpriteRenderer sr = bubbleVisual.AddComponent<SpriteRenderer>();
            sr.sprite = bubbleSprite;
            _bubbleRenderer = sr;
            SpriteRenderer insectSR = visual.GetComponent<SpriteRenderer>();
            if (insectSR != null)
            {
                sr.sortingLayerID = insectSR.sortingLayerID;
                sr.sortingOrder = insectSR.sortingOrder + 1;
            }
        }

        if (target is FlyingInsect fi)
        {
            storedVisualY = visual != null ? visual.localPosition.y : 0f;
            fi.SetFlight(false);
        }
        else
        {
            // how high a ground insect hangs in the bubble (Tommy, 2026-11-28: 0.5 to 0.6, was 0.3 to 0.5)
            knockUpHeight = Random.Range(0.5f, 0.6f);
        }

        if (_rising && target is Insect ri)
            ri.fallDamageSource = source;
    }

    public override void OnTick(float deltaTime)
    {
        if (_bubbleRenderer != null && _holdFrames != null)
        {
            _animTimer += deltaTime;
            Sprite frame = _holdFrames[Mathf.FloorToInt(_animTimer / _frameTime) % _holdFrames.Length];
            if (_bubbleRenderer.sprite != frame) _bubbleRenderer.sprite = frame;
        }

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
        if (bubbleVisual != null)
        {
            // it bursts where it was, its pop frames playing out on their own
            if (!_replaced && _popFrames != null && _popFrames.Length > 0)
                SpriteStripPlayer.PlayOnce(_popFrames, _frameTime, bubbleVisual.transform.position, _bubbleRenderer);
            UnityEngine.Object.Destroy(bubbleVisual);
        }

        // taken back only now, so the last drowning tick (OnNaturalExpire, just before this) still gets the bonus
        target.ClearWaterVulnerability(this);

        if (_popSoak && source is Waterlily popWaterlily && target is Insect soakInsect && soakInsect.IsAlive)
            popWaterlily.ApplyFullSoak(soakInsect);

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
