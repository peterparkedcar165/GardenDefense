public class Firefly : FlyingInsect
{
    private UnityEngine.Rendering.Universal.Light2D _light2D;

    // Glowing Swarm refreshes on every successful hit, so it stays lit for as long as the
    // Firefly keeps attacking the same plant (or insect, for one that was turned), fading out a few seconds after it stops
    private const float GlowingSwarmDuration = 6f;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
    }

    public override void Attack()
    {
        IAttackable current = target;
        if (current == null) return;
        bool hit = current.ReceiveAttack(attackDamage, this);
        if (hit && Iris.TakerOfEffects(current as Entity) is Entity victim)
            victim.ApplyEffect(new GlowingSwarmEffect(victim, GlowingSwarmDuration, 1, DamageCredit) { minion = AsMinion });
    }

    public override void UpdateStats()
    {
        base.UpdateStats();

        if (lightEmissionRange > 0f && _light2D == null && visual != null)
        {
            _light2D = visual.gameObject.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            _light2D.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
            _light2D.intensity = 0.5f;
            _light2D.falloffIntensity = 0.5f;
            _light2D.color = GlowingSwarmEffect.GlowColor;
        }

        if (_light2D != null)
        {
            _light2D.pointLightOuterRadius = lightEmissionRange;
            _light2D.pointLightInnerRadius = lightEmissionRange * 0.3f;
        }
    }

    public override string GetAbilityDescription() =>
        $"Emits a faint glow in a <b>{(data != null ? data.baseLightEmissionRange : lightEmissionRange):0.#}</b>-radius. " +
        $"Attacks inflict <color=#D9BB48><b>Glowing Swarm</b></color>, lighting up the target {(team == Team.Friendly ? "insect" : "plant")}.";
}
