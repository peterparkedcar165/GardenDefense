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
    // it's trapped (prisonFrameTime, half speed). running out, it pops round the insect while it still holds it, and
    // lets it go only once the pop has played (Tommy, 2026-12-22): the pop frames (animationFrameTime, 0.8 s for 8)
    // start that long before the prison's end, so it holds as long as before, and from then on nothing extends it.
    // ended any other way (burst early, the insect dying), it lets go at once and the pop plays where it was, as
    // before. since 2026-12-22 (Tommy) it is drawn in front of the insect, centred
    // on its drawn body and 15% wider than it (prisonTrappedExtraSize, the body's wider side), and as see through as
    // the data's transparency bar, read every tick, so the insect shows through it; the pop keeps its size and
    // transparency. without those frames it keeps the old 16 px bubble at scale 4, with no pop
    private SpriteRenderer _bubbleRenderer;
    private Sprite[] _holdFrames, _popFrames;
    private float _frameTime = 0.1f;
    private float _popFrameTime = 0.1f;
    private float _animTimer;
    private WaterlilyData _lookData;
    // the pop playing round the insect at the end of the prison, how long it has played
    private bool _popping;
    private float _popTimer;
    private float PopLength => _popFrames != null ? _popFrames.Length * _popFrameTime : 0f;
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
            _frameTime = Mathf.Max(0.01f, data.prisonFrameTime);
            _popFrameTime = Mathf.Max(0.01f, data.animationFrameTime);
            _lookData = data;
        }
        // the old sprite is looked up once for every bubble
        else if (_bubbleSprite == null) _bubbleSprite = Resources.Load<Sprite>("bubblePrisonTrapped");
        Sprite bubbleSprite = bigBubble ? _holdFrames[0] : _bubbleSprite;
        if (bubbleSprite != null && visual != null)
        {
            SpriteRenderer insectSR = visual.GetComponent<SpriteRenderer>();
            // in front of every part of the insect drawn with its body
            int front = insectSR != null ? insectSR.sortingOrder : 0;
            if (insectSR != null)
                foreach (SpriteRenderer part in visual.GetComponentsInChildren<SpriteRenderer>())
                    if (part.sortingLayerID == insectSR.sortingLayerID && part.sortingOrder > front) front = part.sortingOrder;

            bubbleVisual = new GameObject("BubblePrisonVisual");
            bubbleVisual.transform.SetParent(visual);
            bubbleVisual.transform.localPosition = Vector3.zero;
            if (bigBubble) FitToInsect(bubbleVisual.transform, insectSR, data, bubbleSprite);
            else bubbleVisual.transform.localScale = Vector3.one * 4f; // SIZE OF BUBBLE
            SpriteRenderer sr = bubbleVisual.AddComponent<SpriteRenderer>();
            sr.sprite = bubbleSprite;
            _bubbleRenderer = sr;
            if (insectSR != null)
            {
                sr.sortingLayerID = insectSR.sortingLayerID;
                sr.sortingOrder = front + 1;
            }
            ApplyTransparency();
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

    // the big bubble centred on the insect's drawn body and prisonTrappedExtraSize wider than its wider side, in the
    // world, whatever the insect's own scale, both measured by their drawn pixels (PixelMask.DrawnBox). scale 1 in the
    // world when either can't be measured
    private static void FitToInsect(Transform bubble, SpriteRenderer insectSR, WaterlilyData data, Sprite bubbleSprite)
    {
        Transform parent = bubble.parent;
        Vector3 scale = parent != null ? parent.lossyScale : Vector3.one;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(scale.x)), sy = Mathf.Max(0.0001f, Mathf.Abs(scale.y));
        Rect body = insectSR != null ? PixelMask.DrawnBox(insectSR.sprite) : new Rect();
        float bodyWidth = Mathf.Max(body.width * sx, body.height * sy);
        float drawn = PixelMask.DrawnBox(bubbleSprite).width;
        float world = 1f;
        if (bodyWidth > 0f && drawn > 0f)
        {
            world = bodyWidth * (1f + data.prisonTrappedExtraSize) / drawn;
            // the body box is in the insect sprite's own units, mirrored with it when it faces right (round its pivot)
            Vector2 middle = body.center;
            if (insectSR.flipX) middle.x = -middle.x;
            bubble.localPosition = new Vector3(middle.x, middle.y, 0f);
        }
        bubble.localScale = new Vector3(world / sx, world / sy, 1f);
    }

    private void ApplyTransparency()
    {
        if (_bubbleRenderer == null || _lookData == null) return;
        float alpha = 1f - Mathf.Clamp01(_lookData.prisonBubbleTransparency);
        Color tint = _bubbleRenderer.color;
        if (Mathf.Approximately(tint.a, alpha)) return;
        tint.a = alpha;
        _bubbleRenderer.color = tint;
    }

    public override void OnTick(float deltaTime)
    {
        if (_bubbleRenderer != null && _holdFrames != null)
        {
            // the last PopLength of the prison: it pops round the insect, which it lets go as the pop ends. a hit that
            // would add time (her node 10.2) can't once it has started
            if (!_popping && PopLength > 0f && duration <= PopLength) _popping = true;
            Sprite frame;
            if (_popping)
            {
                frame = _popFrames[Mathf.Min(Mathf.FloorToInt(_popTimer / _popFrameTime), _popFrames.Length - 1)];
                _popTimer += deltaTime;
                duration = Mathf.Min(duration, Mathf.Max(0f, PopLength - _popTimer + deltaTime));
            }
            else
            {
                _animTimer += deltaTime;
                frame = _holdFrames[Mathf.FloorToInt(_animTimer / _frameTime) % _holdFrames.Length];
            }
            if (_bubbleRenderer.sprite != frame) _bubbleRenderer.sprite = frame;
            ApplyTransparency();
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
            // ended early it bursts where it was, as big and as see through, its pop frames playing out on their own
            // (one that ran out has already popped round the insect)
            if (!_replaced && !_popping && _popFrames != null && _popFrames.Length > 0)
                SpriteStripPlayer.PlayOnce(_popFrames, _popFrameTime, bubbleVisual.transform.position, _bubbleRenderer, sameSizeAndTint: true);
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
