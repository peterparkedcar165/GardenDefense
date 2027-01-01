using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class Sunray : MonoBehaviour
{
    private float damagePerSecond;
    private float aoeRadius;
    private float duration;
    private Plant source;
    private const float tickInterval = 0.25f;
    private const float shrinkDuration = 0.2f;

    private Vector3 targetScale;

    private SoundEffect endSound;
    private float endLeadTime;
    private AudioSource activeLoop;

    // the screen shakes for as long as the beam is down (Tommy, 2026-12-24: "a strength 1 shake for the sunray skill, for
    // the duration of it", then "reduce the strength of the sunflower shake to half": 0.5, a whole pixel about half as
    // often as 1, see ScreenShake): from when it appears until its time is up or its sunflower dies, then it eases out as
    // the beam shrinks (ScreenShake.Begin and End). two beams at once (max level) shake no harder, the strongest shows
    [Header("Screen Shake")]
    [Tooltip("how hard the view shakes, in game pixels, for as long as the beam is down (under 1: a pixel, less often)")]
    [SerializeField] private float shakePixels = 0.5f;
    private int _shake;

    [Header("Light")]
    [Tooltip("the rings of light that fall down the beam and spread on the ground. pixels are 64 a tile, for a Sunray at Skill level 0")]
    [SerializeField] private SunrayLight.Numbers rays = new SunrayLight.Numbers();
    private SunrayLight _light;

    private static readonly DamageTag[] damageTags = new DamageTag[] { DamageTag.SkillDamage, DamageTag.AoE, DamageTag.DoT };


    // skill tree nodes 3.1, 6.1, 6.2
    private const float HomingSpeed = 0.6f;
    private const float KillRefreshDuration = 3f;
    private bool _ambientSunProc;
    private bool _homing;
    private bool _refreshOnKill;
    // Heatstroke (skill tree): insects inside the beam are slowed, put on every tick and lasting this long, a little
    // more than a tick, so it holds while they're inside and goes soon after they leave
    private bool _heatstroke;
    private const float HeatstrokeLinger = 0.35f;
    private Insect _trackedInsect;
    // insects hit this tick, cleared and refilled every tick instead of a new list
    private readonly List<Insect> _inRange = new List<Insect>();

    private void Awake() => targetScale = transform.localScale;

    // Tommy's animated beam: 32 frames of 64 pixels' height, the light flowing down, a seamless loop, tiled up to the beam's whole
    // height. drawn for each Skill level's area since 2027-01-01 (GD - Sunray Light Prompt, "no mixels": one drawing was stretched to
    // every size before), so it is never scaled, and it stands on the 1/64 tile grid. the frames step on game time, so the beam pauses
    // with the game
    // Tommy: 144 (the sheet was made for 30, so the light flows about 5 times as fast, a loop every 0.22 s;
    // a screen slower than 144 Hz shows only some of the frames)
    private const float BeamFps = 144f;
    private Sprite[] beamFrames;
    private SpriteRenderer beam;
    private bool beamScaleReported;
    private float beamTime;
    private int beamFrame = -1;
    // how tall the beam stands, in tiles, however wide it is (Tommy, 2026-12-26: "increase the height of the sunray's sprite, i
    // know we have it repeat multiple times but make it more, such that it can fit the entire height of the screen, and even
    // further"). 40 is twice the tallest view there is (20 in the cave and snow levels, 17 or less in the others; Claude's number),
    // so its tip, where the rings of light come in, is off the screen wherever its foot is
    private const float BeamHeight = 40f;

    private void SetUpBeam()
    {
        Transform visual = transform.Find("Visual");
        SpriteRenderer sr = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        beamFrames = SunrayLight.BeamFrames(aoeRadius);
        if (beamFrames.Length == 0 || sr == null) return;
        sr.sprite = beamFrames[0];
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        // it stands at its foot, so it comes down in front of the plants behind it. it sorted by its middle until 2026-12-26, so
        // the plants up to 5 or 7 tiles behind its foot were drawn over it, and as tall as it is now all of them would be
        sr.spriteSortPoint = SpriteSortPoint.Pivot;
        Vector2 frame = beamFrames[0].bounds.size;
        sr.size = new Vector2(frame.x, Mathf.Ceil(BeamHeight / frame.y) * frame.y);
        beam = sr;
        beamFrame = 0;
        PlaceBeam("spawn");
    }

    // on the pixel grid, its foot on the sunray's spot (it hung 0.4 tiles under it until 2027-01-01, a proposal of the prompt), at its
    // own size: something once set it 3.2 times bigger after it was made (Tommy saw a 3 tile beam), which is logged if it happens again
    private void PlaceBeam(string when)
    {
        if (beam == null) return;
        Transform v = beam.transform;
        v.position = SunrayLight.OnGrid(transform.position);
        if (v.localScale == Vector3.one) return;
        if (!beamScaleReported)
        {
            beamScaleReported = true;
            Debug.Log($"[Sunray] the beam's scale was {v.localScale} at {when}, not 1; set back");
        }
        v.localScale = Vector3.one;
    }

    private void LateUpdate() => PlaceBeam("a frame");

    private void Update()
    {
        if (beam == null) return;
        beamTime += Time.deltaTime;
        int frame = (int)(beamTime * BeamFps) % beamFrames.Length;
        if (frame == beamFrame) return;
        beamFrame = frame;
        beam.sprite = beamFrames[frame];
    }

    // aoeRadius also picks the pictures: the beam and its rings are drawn for each Skill level's area (SunrayLight.LevelOf)
    // the spawn sound itself is played by the caller shortly before this object is even
    // instantiated (see Sunflower.SpawnSunray) - this only owns the sunray's own lifetime, so it
    // just picks up the loop/end sounds
    public void Initialize(float damagePerSecond, float aoeRadius, float duration, Plant source,
        SoundEffect loopSound = null, SoundEffect endSound = null, float endLeadTime = 0.2f)
    {
        this.damagePerSecond = damagePerSecond;
        this.aoeRadius = aoeRadius;
        this.duration = duration;
        this.source = source;
        this.endSound = endSound;
        this.endLeadTime = endLeadTime;

        SetUpBeam();
        _light = SunrayLight.Begin(transform, beam, rays, aoeRadius, BeamHeight);

        if (source is Sunflower sunflower)
        {
            _ambientSunProc = SkillTreeManager.HasUnlock(sunflower, Sunflower.AmbientSunProcUnlock);
            _refreshOnKill  = SkillTreeManager.HasUnlock(sunflower, Sunflower.SunrayRefreshUnlock);
            _homing         = SkillTreeManager.HasUnlock(sunflower, Sunflower.HomingSunrayUnlock);
            _heatstroke     = SkillTreeManager.HasUnlock(sunflower, Sunflower.HeatstrokeUnlock);
            if (_homing) _trackedInsect = FindNearestInsect();
        }

        activeLoop = SfxPlayer.PlayLooping(loopSound, transform);

        if (DarknessManager.instance != null)
        {
            var light = gameObject.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
            light.color = Color.white;
            light.intensity = 0f;
            light.falloffIntensity = 0.5f;
            light.pointLightOuterRadius = 5f;
            light.pointLightInnerRadius = 5f * 0.3f;

            var fader = gameObject.AddComponent<LightFader>();
            fader.Setup(light, 1f);
            fader.FadeIn(0.3f);

            DarknessManager.RegisterLightSource(transform, 5f);
        }
        _shake = ScreenShake.Begin(shakePixels);
        StartCoroutine(SunrayRoutine());
    }

    private void EndShake()
    {
        ScreenShake.End(_shake);
        _shake = 0;
    }

    // gone some other way (its scene unloading): its shake ends with it, and its light
    private void OnDestroy()
    {
        EndShake();
        EndLight();
    }

    // the rings of light in the air fade as the beam shrinks, the ones on the ground finish
    private void EndLight()
    {
        if (_light != null) _light.Stop();
        _light = null;
    }

    private IEnumerator SunrayRoutine()
    {
        float elapsed = 0f;
        float nextTick = 0f;
        bool endSoundPlayed = false;

        while (elapsed < duration && source != null && source.IsAlive)
        {
            elapsed += Time.deltaTime;
            // the beam holds still (Tommy, 2026-11-26): it used to rock 40 degrees about its upright axis,
            // about 6 times a second, which made its width jitter

            if (_homing)
            {
                if (_trackedInsect == null || !_trackedInsect.IsAlive)
                    _trackedInsect = FindNearestInsect();
                if (_trackedInsect != null)
                {
                    Vector3 toTarget = _trackedInsect.transform.position - transform.position;
                    float dist = toTarget.magnitude;
                    if (dist > 0.01f)
                        transform.position += toTarget.normalized * Mathf.Min(HomingSpeed * Time.deltaTime, dist);
                }
            }

            if (elapsed >= nextTick)
            {
                // this pass only reads, so the live insect list is walked directly. the damage
                // below goes over inRange, its own reused list
                List<Insect> inRange = _inRange;
                inRange.Clear();
                List<Insect> allInsects = Insect.allInsects;
                for (int i = 0; i < allInsects.Count; i++)
                {
                    Insect insect = allInsects[i];
                    if (insect == null || !insect.IsAlive) continue;
                    // its hitbox, not just its position (Tommy, 2026-11-26): the circle round its feet the
                    // projectiles use (Insect.BaseHitboxRadius) only has to touch the damage area
                    if (Vector3.Distance(transform.position, insect.transform.position) <= aoeRadius + insect.BaseHitboxRadius)
                        inRange.Add(insect);
                }

                // every insect in the beam takes the full damage, however many there are (Tommy, 2026-11-27: the
                // falloff, 10% less per other insect down to 50%, is gone)
                foreach (Insect insect in inRange)
                {
                    insect.Damage(damagePerSecond * tickInterval, source.damageType, source.elementalType, source, true, damageTags);
                    if (_ambientSunProc && source is Sunflower ambientSunflower)
                        ambientSunflower.TryReduceSunTimerSmall();
                    if (_refreshOnKill && !insect.IsAlive)
                        duration += KillRefreshDuration;
                    if (_heatstroke && insect.IsAlive)
                        insect.ApplyEffect(new HeatstrokeEffect(insect, HeatstrokeLinger, source));
                }
                nextTick += tickInterval;
            }

            if (!endSoundPlayed && elapsed >= duration - endLeadTime)
            {
                endSoundPlayed = true;
                SfxPlayer.StopLooping(activeLoop);
                SfxPlayer.Play(endSound, transform.position);
            }

            yield return null;
        }

        // covers an early exit (source died before reaching the lead window above) - the loop and
        // end sound still need to resolve exactly once regardless of how the sunray ended
        if (!endSoundPlayed)
        {
            SfxPlayer.StopLooping(activeLoop);
            SfxPlayer.Play(endSound, transform.position);
        }
        EndShake();
        EndLight();

        // mechanical illumination ends the instant the skill's duration is up, independent of
        // however long the visual fade-out animation below takes to finish - LightFader.FadeOut
        // runs its own coroutine in parallel on this same GameObject and (without
        // destroyOnComplete) disables it rather than destroying it once done, which would
        // otherwise race this coroutine and kill it mid-cleanup if the fade finishes first,
        // leaving this object disabled forever instead of unregistered and destroyed
        DarknessManager.UnregisterLightSource(transform);

        // shrink X to 0 and fade light out together
        var fader = GetComponent<LightFader>();
        if (fader != null) fader.FadeOut(shrinkDuration, destroyOnComplete: true);
        else Destroy(gameObject, shrinkDuration);

        float t = 0f;
        while (t < shrinkDuration)
        {
            t += Time.deltaTime;
            float scaleX = Mathf.Lerp(targetScale.x, 0f, t / shrinkDuration);
            transform.localScale = new Vector3(scaleX, targetScale.y, targetScale.z);
            yield return null;
        }
    }

    private Insect FindNearestInsect()
    {
        Insect nearest = null;
        float nearestDist = float.MaxValue;
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly) continue;
            float dist = Vector3.Distance(transform.position, insect.transform.position);
            if (dist < nearestDist) { nearestDist = dist; nearest = insect; }
        }
        return nearest;
    }
}
