using UnityEngine;
using UnityEngine.Rendering.Universal;

// slow cave healer. stops in place to cast a single-target heal at the most injured insect nearby, or once it is Mind
// Controlled at the most injured of the garden's insects and plants (Tommy, 2026-12-26, Insect.OwnSide).
// set aggressivity to Low in InsectData so it never attacks plants
public class Glowworm : Insect
{
    private GlowwormData GData => data as GlowwormData;

    private float   _healTimer;
    private float   _castTimer;
    private bool    _isCasting;
    private Entity  _currentTarget;
    private Light2D _light;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        _healTimer = GData?.healCooldown ?? 3f;
    }

    // it had no description before (Tommy, 2026-11-24: every insect has an ability). the numbers are
    // the ones FinishCast and UpdateStats use
    public override string GetAbilityDescription() =>
        $"Every <b>{(GData?.healCooldown ?? 3f):0.#}</b> seconds, stops for <b>{(GData?.castDuration ?? 1.5f):0.#}</b> seconds to heal the most injured {(team == Team.Friendly ? "allied insect or plant" : "insect")} " +
        $"within a <b>{(GData?.healRange ?? 4f):0.#}</b>-radius for <color=green><b>{(GData?.healAmount ?? 20f):F0}</b></color> + " +
        $"<color=green><b>{(GData?.healPercent ?? 0.1f) * 100f:0.#}%</b></color> max health, and grants it <color=#99FF1A><b>Regenerative Glow</b></color>: " +
        $"<color=green><b>{(GData?.regenerationHealing ?? 8f):F0}</b></color> + <color=green><b>{(GData?.regenerationPercent ?? 0.01f) * 100f:0.#}%</b></color> " +
        $"max health per second for <b>{(GData?.regenerationDuration ?? 6f):F0}</b> seconds. Glows in the dark (<b>{(GData?.glowRadius ?? 2f):0.#}</b>-radius light).";

    public override void UpdateStats()
    {
        baseLightEmissionRange = GData?.glowRadius ?? 2f;
        base.UpdateStats();

        if (_light == null && visual != null)
        {
            _light = visual.gameObject.AddComponent<Light2D>();
            _light.lightType        = Light2D.LightType.Point;
            _light.color            = RegenerativeGlowEffect.GlowColor;
            _light.falloffIntensity = 0.5f;
        }

        if (_light != null)
        {
            _light.pointLightOuterRadius = GData?.glowRadius    ?? 2f;
            _light.pointLightInnerRadius = (GData?.glowRadius   ?? 2f) * 0.3f;
            _light.intensity             = GData?.glowIntensity ?? 0.8f;
            _light.enabled               = DarknessManager.instance != null && DarknessManager.instance.isDark;
        }
    }

    protected override void Move()
    {
        if (_isCasting) return;
        base.Move();
    }

    // it stands for the rest of its cast
    protected override float OwnStop => _isCasting ? Mathf.Max(0f, _castTimer) : base.OwnStop;

    protected override void Update()
    {
        base.Update();

        if (HasEffect<HardCrowdControl>())
        {
            if (_isCasting)
            {
                _isCasting = false;
                _currentTarget = null;
                _healTimer = GData?.healCooldown ?? 3f;
            }
            return;
        }

        if (_isCasting)
        {
            _castTimer -= Time.deltaTime;
            if (_castTimer <= 0f)
                FinishCast();
        }
        else
        {
            _healTimer -= Time.deltaTime;
            if (_healTimer <= 0f)
            {
                _currentTarget = FindMostInjuredInRange();
                if (_currentTarget != null)
                    BeginCast();
                else
                    _healTimer = GData?.healCooldown ?? 3f;
            }
        }
    }

    // returns the injured one on its side with the lowest health percentage within heal range and in sight, or null
    private Entity FindMostInjuredInRange()
    {
        float  range    = GData?.healRange ?? 4f;
        Entity best     = null;
        float  bestFrac = 1f;   // only consider < 1 (injured)

        void Consider(Entity ally)
        {
            if (!Living(ally)) return;
            if (Vector3.Distance(transform.position, ally.transform.position) > range) return;
            float frac = ally.health / ally.maxHealth;
            if (frac < bestFrac && SeesTarget((IAttackable)ally)) { bestFrac = frac; best = ally; }
        }

        foreach (Insect insect in OwnSide) Consider(insect);
        if (team == Team.Friendly)
            foreach (Plant plant in Plant.allPlants) Consider(plant);
        return best;
    }

    // a plant and an insect each have their own IsAlive
    private static bool Living(Entity ally) => ally != null && ally is IAttackable living && living.IsAlive;

    private void BeginCast()
    {
        _isCasting = true;
        _castTimer = GData?.castDuration ?? 1.5f;
    }

    private void FinishCast()
    {
        _isCasting = false;
        _healTimer = GData?.healCooldown ?? 3f;

        // one of the two changed sides during the cast: no heal for the other side
        bool parted = _currentTarget is Insect other && other != null && other.team != team;
        if (!IsAlive || !Living(_currentTarget) || parted)
        {
            _currentTarget = null;
            return;
        }

        float flat        = GData?.healAmount            ?? 20f;
        float pct         = GData?.healPercent           ?? 0.1f;
        float regenDur    = GData?.regenerationDuration  ?? 6f;
        float regenHeal   = GData?.regenerationHealing   ?? 8f;
        float regenPct    = GData?.regenerationPercent   ?? 0.01f;
        float glowRadius  = GData?.glowRadius            ?? 2f;
        float glowIntens  = GData?.glowIntensity         ?? 0.8f;

        _currentTarget.Heal(flat + _currentTarget.maxHealth * pct, this);
        _currentTarget.ApplyEffect(new RegenerativeGlowEffect(
            _currentTarget, regenDur, 1, this, regenHeal, regenPct, glowRadius, glowIntens));

        _currentTarget = null;
    }
}
