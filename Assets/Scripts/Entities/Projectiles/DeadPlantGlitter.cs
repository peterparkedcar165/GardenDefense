using UnityEngine;

// sparkles rising from a tile where a plant has fallen, while a Rhodiola is on the field (Tommy, 2026-11-27; not only
// while one is selected since 2026-11-28): a sign there's a plant her skill can bring back. glints born over the tile and
// drifting up, on real time, paused or not (Tommy, 2026-12-06: it plays while the game is paused too; it froze then before). Stop lets
// the last ones fade
public class DeadPlantGlitter : MonoBehaviour
{
    // twice the first 5 (Tommy, 2026-11-28)
    private const float PerSecond = 10f;
    // in her projectile's glint like her skill's other glitter (Tommy, 2026-11-27), light green only without one.
    // both materials are unlit, so the night light never dims them
    // a lighter green (Tommy, 2026-11-29: the Lighter pick, 35% toward white; was 0.6, 1, 0.5)
    private static readonly Color SparkleColor = new Color(0.74f, 1f, 0.675f, 1f);
    // without a glint its system is this before the color above goes on it
    private static readonly Color GlitterColor = new Color(0.92f, 1f, 0.86f, 1f);
    private ParticleSystem _ps;
    private float _budget;
    private bool _stopping;

    public static DeadPlantGlitter Begin(Vector3 tileCenter, Material glint = null)
    {
        GameObject go = new GameObject("DeadPlantGlitter");
        go.layer = LayerMask.NameToLayer("Ignore Raycast");
        go.transform.position = tileCenter;
        DeadPlantGlitter glitter = go.AddComponent<DeadPlantGlitter>();
        glitter._ps = MakeSystem(go, glint);
        if (glint == null)
        {
            ParticleSystem.MainModule main = glitter._ps.main;
            main.startColor = SparkleColor;
        }
        return glitter;
    }

    // its particle system, playing, emitted by hand (Tommy, 2026-11-27; the old revive beam's glitter was one too). with a glint
    // material (her projectile's) its sparkles keep the glint's own colours, white otherwise tinted
    private static ParticleSystem MakeSystem(GameObject go, Material glint = null)
    {
        ParticleSystem made = go.AddComponent<ParticleSystem>();
        made.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = made.main;
        // emitted by hand (Update), so it just keeps running until its last sparkle is gone
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        // 1.5 times the first 0.6 to 1 s and 0.06 to 0.11 (Tommy: bigger and longer)
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.165f);
        main.startColor = glint != null ? Color.white : GlitterColor;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.useUnscaledTime = true;

        // emitted by hand below, each with its own way out
        ParticleSystem.EmissionModule emission = made.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = made.shape;
        shape.enabled = false;

        // they ease off sideways and are pushed gently upward
        ParticleSystem.LimitVelocityOverLifetimeModule limit = made.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.drag = 1.6f;
        ParticleSystem.ForceOverLifetimeModule force = made.forceOverLifetime;
        force.enabled = true;
        force.space = ParticleSystemSimulationSpace.World;
        force.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        force.y = new ParticleSystem.MinMaxCurve(0.45f, 0.45f);
        force.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        // each glint pops in, holds a moment and shrinks away: a twinkle
        ParticleSystem.SizeOverLifetimeModule size = made.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(0.6f, 0.8f), new Keyframe(1f, 0f)));
        ParticleSystem.ColorOverLifetimeModule color = made.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        MulchRegistry registry = Resources.Load<MulchRegistry>("MulchRegistry");
        if (glint != null) renderer.sharedMaterial = glint;
        else if (registry != null && registry.glitterMaterial != null) renderer.sharedMaterial = registry.glitterMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingLayerName = "Non-Colliders_Air";
        renderer.sortingOrder = 101;

        made.Play();
        return made;
    }

    public void Stop() => _stopping = true;

    private void Update()
    {
        if (_stopping)
        {
            if (_ps.particleCount == 0) Destroy(gameObject);
            return;
        }
        _budget += PerSecond * Time.unscaledDeltaTime;
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
        while (_budget >= 1f)
        {
            _budget -= 1f;
            p.position = transform.position + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.45f, 0.15f), 0f);
            p.velocity = new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(0.35f, 0.7f), 0f);
            _ps.Emit(p, 1);
        }
    }
}
