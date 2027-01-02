using UnityEngine;

// the Sunflower's fireball (Tommy, 2027-01-01, GD - Sunflower Fireball Attack Prompt: "for the sunflower, it's going to be a fireball"): it
// leaves the place it formed at (SunflowerCharge), flies with a tail of fire and embers behind it, and bursts where it hits or breaks.
// its pieces are SunflowerFire.cs. only its looks and where it starts are its own, the flight and the hits are every shot's
public class SunflowerProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into it
    private static readonly DamageTag[] HitTags = { DamageTag.SingleTarget, DamageTag.Attack, DamageTag.Projectile };

    private const float Ragged = 0.8f, EmbersASecond = 36f, Behind = 4.8f;
    private const int BurstEmbers = 16;
    // how fast it comes down from where it formed when nobody it follows is left, as a share of its speed
    private const float ComesDown = 0.5f;

    // the old picture's renderer: it is off, and says which layer the fire is on
    private SpriteRenderer _drawn;
    private FireLight _fire;
    private Vector2 _last;
    private float _age, _flown, _emberDebt, _bodyHeight;

    private Vector2 Pixel => (Vector2)visual.position * GlowArt.PixelsPerTile;

    protected override void Awake()
    {
        base.Awake();
        _drawn = visual.GetComponent<SpriteRenderer>();
        _drawn.enabled = false;
    }

    // from the middle of its ball, while it is over the ground she stands on
    public void LeaveFrom(Vector2 ball)
    {
        PlaceVisualAndShadow();
        VisualHeightOffset += ball.y - visual.position.y;
        PlaceVisualAndShadow();
        _last = Pixel;
        _fire = FireLights.Take(FireKind.Sunflower, _last, _drawn.sortingLayerID, _drawn.sortingOrder);
        Draw();
    }

    protected override void Update()
    {
        base.Update();
        // it has hit
        if (_fire == null || Time.deltaTime <= 0f) return;
        _age += Time.deltaTime;
        _flown += (Pixel - _last).magnitude;
        _last = Pixel;
        Shed();
        Draw();
    }

    // one that lost its insect comes down to the height of the body it flew at, so it doesn't go over everyone else's
    protected override void OnBaseMoved()
    {
        if (trackedInsect != null) _bodyHeight = trackedInsect.GetAimPoint().y - trackedInsect.transform.position.y;
        else if (VisualHeightOffset > _bodyHeight) VisualHeightOffset = Mathf.MoveTowards(VisualHeightOffset, _bodyHeight, projectileSpeed * ComesDown * Time.deltaTime);
    }

    private void Draw()
    {
        Vector2 way = VisualHeading;
        _fire.Draw(SunflowerFire.Ball(_fire.kind.list, 0, Pixel - _fire.From, way, _flown, _age), way * -40f + new Vector2(0f, 10f), Ragged, _age);
    }

    private void Shed()
    {
        Vector2 way = VisualHeading;
        _emberDebt += EmbersASecond * Time.deltaTime;
        while (_emberDebt >= 1f)
        {
            _emberDebt -= 1f;
            Vector2 at = Pixel - way * Behind + new Vector2(Random.Range(-3f, 3f), Random.Range(-3f, 3f));
            FireLights.Throw(FireKind.Sunflower, at, way * -Random.Range(0f, 24f) + Vector2.up * Random.Range(3f, 16f), 1.6f, 0f, Random.Range(0.35f, 0.9f), 0.1f, _drawn.sortingLayerID, _drawn.sortingOrder);
        }
    }

    protected override void OnHit(Insect insect)
    {
        insect.Damage(projectileDamage, damageType, elementalType, source, true, HitTags);
        if (source is Sunflower sunflower) sunflower.ReduceSunTimer();
    }

    // as it hits, and as it breaks on an obstacle. only a picture: the hit stays on one insect
    protected override void PlayHitParticles()
    {
        int layer = _drawn.sortingLayerID, order = _drawn.sortingOrder;
        FireLights.Play(FireLights.Puff.SunflowerBurst, Pixel, default, Random.Range(0f, 3f), layer, order);
        FireLights.Scatter(FireKind.Sunflower, BurstEmbers, Pixel, 50f, 190f, 18f, 3f, 80f, 0.35f, 0.85f, 0.3f, layer, order + 1);
    }

    protected override void OnBeforeDestroy()
    {
        FireLights.Give(ref _fire);
        base.OnBeforeDestroy();
    }

    private void OnDestroy() => FireLights.Give(ref _fire);
}
