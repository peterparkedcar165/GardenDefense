using UnityEngine;
using System.Collections.Generic;

// the waterlily's bubble. its look (Tommy, 2026-12-11, gd_waterlily_pack) is played in code from her data's frames: it
// appears at her mouth (Appear, frame by frame with her attack, holding still), flies with its travel frames looping, and
// pops wherever it ends (a hit, a blocker, its range), the pop left to play out on its own. once it has appeared it homes
// on its target like any shot (Tommy, 2026-12-18: she's no longer a Lobber, no rise and no lobbed descent), its height
// meeting the target's on the way, at full speed and at the normal projectile order
public class WaterlilyProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into it
    private static readonly DamageTag[] HitTags = { DamageTag.SingleTarget, DamageTag.Attack, DamageTag.Projectile };

    private Transform bubble1, bubble2, bubble3;
    private float bobPhase1, bobPhase2, bobPhase3;
    private const float bobSpeed = 6f;
    private const float bobAmplitude = 0.12f;

    // the look: its frames, how long each shows, and how long it still holds at her mouth appearing
    private Sprite[] _appearFrames, _travelFrames, _popFrames;
    private float _frameTime = 0.1f, _appearFrameTime = 0.1f;
    private float _appearLeft, _animTimer;
    private SpriteRenderer _visualRenderer;

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
        bubble1 = transform.Find("Bubble1");
        bubble2 = transform.Find("Bubble2");
        bubble3 = transform.Find("Bubble3");
        bobPhase1 = 0f;
        bobPhase2 = Mathf.PI * 0.66f;
        bobPhase3 = Mathf.PI * 1.33f;

        WaterlilyData data = source != null ? source.data as WaterlilyData : null;
        _appearFrames = data != null ? data.bubbleAppearFrames : null;
        _travelFrames = data != null ? data.bubbleTravelFrames : null;
        _popFrames = data != null ? data.bubblePopFrames : null;
        _frameTime = Mathf.Max(0.01f, data != null ? data.animationFrameTime : 0.1f);
        _visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        ShowFrame(_travelFrames, 0);
    }

    // it appears at her mouth first: its appear frames after the empty first one, frameTime each (her attack's own
    // frames), holding still meanwhile; then it flies
    public void Appear(float frameTime)
    {
        if (_appearFrames == null || _appearFrames.Length < 2) return;
        _appearFrameTime = Mathf.Max(0.01f, frameTime);
        _appearLeft = (_appearFrames.Length - 1) * _appearFrameTime;
        _animTimer = 0f;
        ShowFrame(_appearFrames, 1);
    }

    private void ShowFrame(Sprite[] frames, int index)
    {
        if (_visualRenderer == null || frames == null || frames.Length == 0) return;
        _visualRenderer.sprite = frames[Mathf.Clamp(index, 0, frames.Length - 1)];
    }

    private void Animate()
    {
        _animTimer += Time.deltaTime;
        if (_appearLeft > 0f)
        {
            _appearLeft -= Time.deltaTime;
            if (_appearLeft > 0f) { ShowFrame(_appearFrames, 1 + Mathf.FloorToInt(_animTimer / _appearFrameTime)); return; }
            _animTimer = 0f;
        }
        if (_travelFrames != null && _travelFrames.Length > 0)
            ShowFrame(_travelFrames, Mathf.FloorToInt(_animTimer / _frameTime) % _travelFrames.Length);
    }

    // wherever it ends, it pops there (its pop frames play out on their own)
    protected override void OnBeforeDestroy()
    {
        if (_popFrames != null && _popFrames.Length > 0)
            SpriteStripPlayer.PlayOnce(_popFrames, _frameTime, visual != null ? visual.position : transform.position, _visualRenderer);
        base.OnBeforeDestroy();
    }

    protected override void Update()
    {
        Animate();
        base.Update();
        bobPhase1 += bobSpeed * Time.deltaTime;
        bobPhase2 += bobSpeed * Time.deltaTime;
        bobPhase3 += bobSpeed * Time.deltaTime;
        SetBobY(bubble1, bobPhase1);
        SetBobY(bubble2, bobPhase2);
        SetBobY(bubble3, bobPhase3);
    }

    private void SetBobY(Transform bubble, float phase)
    {
        if (bubble == null) return;
        Vector3 pos = bubble.localPosition;
        pos.y = Mathf.Sin(phase) * bobAmplitude;
        bubble.localPosition = pos;
    }


    // the splash is an on hit effect of this hit now (Waterlily.Splash, called from
    // Entity.HandleOnHitEffects while the damage below lands), so an echo seed can repeat it
    protected override void OnHit(Insect insect) // to change for every plant
    {

        insect.Damage(projectileDamage, damageType, elementalType, source, true, HitTags);

        if (source is Waterlily waterlily)
            waterlily.ApplyStackingSoak(insect);
    }

    protected override void Move()
    {
        // still appearing at her mouth: it holds there
        if (_appearLeft > 0f) return;
        base.Move();
    }

    // the hit burst travels out exactly as far as her splash radius, with the same fit Calendula's
    // fire burst uses for her attack range. keeps the burst's own authored lifetime
    protected override void ConfigureHitParticles(ParticleSystem ps)
    {
        if (source is Waterlily waterlily)
            ParticleRadiusFit.FitBurstToRadius(ps, waterlily.AoERange, ps.main.startLifetime.constantMax);
    }

    // particle-trail detach-before-destroy is now handled generically by the base class
    // (Projectile.OnBeforeDestroy), for every child particle system automatically
}
