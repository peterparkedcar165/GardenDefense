using UnityEngine;

// shared base for the six elemental Primers. also owns the square icon shown above the insect
// for as long as a Primer is active: right above its health bar and in front of it, whether the
// bar shows or not (Tommy, 2026-12-18), the newest primer's if it ever carries two. it fades in as the primer
// lands and out as it is used up or runs out (Tommy, 2027-01-02, GD - Elemental Reactions Prompt); the primer itself is
// gone at once. one that reacts the moment it lands never shows its own.
//
// OnApply/OnExpire are sealed here specifically so the icon can never go missing because a
// subclass's own override forgot to call base.OnApply()/base.OnExpire() - subclasses implement
// OnPrimerApply/OnPrimerExpire instead, which always run alongside the icon logic automatically
public abstract class ElementalDebuff : StatusEffect
{
    private static PrimerIconSet _iconSet;
    private static bool _iconSetLoaded;
    // the icon object's name per element and the Insects sorting layer, worked out once instead
    // of on every primer
    private static readonly System.Collections.Generic.Dictionary<ElementalType, string> _iconNames =
        new System.Collections.Generic.Dictionary<ElementalType, string>();
    private static int _insectsLayerId;
    private static bool _insectsLayerIdSet;

    private PrimerIconFade _icon;
    // the insect whose health bar shows this primer's icon
    private Insect _iconOnBar;

    public ElementalDebuff(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        effectType = Type.primer;
    }

    // a renewed one keeps the icon as it is (over the new health bar PlantWidget sees to that)
    public sealed override void OnReapply(StatusEffect previous)
    {
        if (previous is not ElementalDebuff old) return;
        _icon = old._icon;
        old._icon = null;
    }

    public sealed override void OnApply()
    {
        SpawnIcon();
        OnPrimerApply();

        // level 2's tutorial on primers and reactions, about the icon this primer leaves, so only while it stays (one
        // that reacted at once is already gone, icon and all)
        if (ProceduralLevel.CurrentConfig != null && ProceduralLevel.CurrentConfig.levelNumber == 2 && target != null
            && target.activeEffects.Contains(this))
            ShowPrimerTutorial();

        // Waterlily's first Water primer: her own primer tutorial (Tommy, Level3WaterPrimer)
        if (this is WaterPrimer && source is Plant plant && plant.data != null && plant.data.plantName == "Waterlily"
            && target != null && TutorialManager.instance != null && !TutorialManager.instance.HasSeen(TutorialIds.Level3WaterPrimer))
            target.StartCoroutine(DelayedWaterPrimerTutorial());
    }

    // 1 second after the primer lands, and only when no other tutorial is up (a later primer tries
    // again)
    private System.Collections.IEnumerator DelayedWaterPrimerTutorial()
    {
        yield return new UnityEngine.WaitForSeconds(1f);
        if (TutorialManager.instance == null || TutorialManager.instance.IsAnyTutorialActive) yield break;
        if (TutorialManager.instance.TryShow(TutorialIds.Level3WaterPrimer, TutorialContent.Level3WaterPrimer,
                TutorialSpeaker.Waterlily, () => GameManager.instance.SetPause(false)))
            GameManager.instance.SetPause(true);
    }

    // the moment the primer lands, its icon already up (Tommy, 2026-11-30: "begin the very moment an insect obtains a
    // primer, rather than waiting a delay"; it came 1 second later), game paused. not over another tutorial: a later
    // primer tries again
    private void ShowPrimerTutorial()
    {
        TutorialManager tutorials = TutorialManager.instance;
        if (tutorials == null || tutorials.HasSeen(TutorialIds.Level2Primers) || tutorials.IsAnyTutorialActive) return;
        if (!tutorials.TryShow(TutorialIds.Level2Primers, TutorialContent.Level2Primers, TutorialSpeaker.AcornKnight,
                () => GameManager.instance?.SetPause(false))) return;
        GameManager.instance?.SetPause(true);
        // it is about the icon, which can't fade in while the game is paused
        if (_iconOnBar != null) _iconOnBar.FinishTopIcon(this);
        if (_icon != null) _icon.Finish();
    }

    public sealed override void OnExpire()
    {
        if (_iconOnBar != null) _iconOnBar.ClearTopIcon(this);
        if (_icon != null) _icon.Leave(target);
        OnPrimerExpire();
    }

    public sealed override void OnTick(float deltaTime) { }

    protected virtual void OnPrimerApply() {}
    protected virtual void OnPrimerExpire() {}

    private void SpawnIcon()
    {
        if (!(target is Insect insect)) return;

        if (!_iconSetLoaded)
        {
            _iconSet = Resources.Load<PrimerIconSet>("PrimerIconSet");
            _iconSetLoaded = true;
        }
        Sprite sprite = _iconSet != null ? _iconSet.Get(elementalType) : null;
        if (sprite == null) return;

        // on its health bar widget: right above the bar, in front of it, shown even while the bar is hidden
        if (insect.ShowTopIcon(this, sprite, _iconSet.iconScale, _iconSet.gapAboveBar))
        {
            _iconOnBar = insect;
            return;
        }

        // the old health bar: a sprite at a fixed height over the body
        if (_icon != null) return;
        Transform parent = insect.visual != null ? insect.visual : insect.transform;
        if (!_iconNames.TryGetValue(elementalType, out string iconName))
        {
            iconName = "PrimerIcon_" + elementalType;
            _iconNames[elementalType] = iconName;
        }
        GameObject made = new GameObject(iconName);
        made.transform.SetParent(parent, false);
        made.transform.localPosition = new Vector3(0f, _iconSet.iconHeight, 0f);
        made.transform.localScale = Vector3.one * _iconSet.iconScale;

        SpriteRenderer sr = made.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (!_insectsLayerIdSet)
        {
            _insectsLayerId = SortingLayer.NameToID("Insects");
            _insectsLayerIdSet = true;
        }
        sr.sortingLayerID = _insectsLayerId;
        sr.sortingOrder = 10;
        _icon = PrimerIconFade.On(sr);
    }
}
