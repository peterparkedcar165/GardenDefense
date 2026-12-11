using UnityEngine;

// the splash of an aloe vera holy water burst (Tommy, 2026-12-10, a droplet's burst then, a water shot's after): droplets thrown out round the burst in little arcs that
// fall back and fade, in her water's blues, made in code (its numbers on her data). one short lived system a burst, gone after
public static class AloeSplash
{
    // droplets: how many to throw, or below 0 the data's own count for this radius. colorA and colorB: other colours than
    // the data's (the burst's sparkles), lift: times the data's throw up
    public static void Play(Vector3 at, float radius, AloeVeraData data, SpriteRenderer like, int droplets = -1,
        Color? colorA = null, Color? colorB = null, float lift = 1f)
    {
        if (data == null || data.splashMaterial == null) return;
        GameObject go = new GameObject("AloeSplash");
        go.transform.position = at;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        float longest = Mathf.Max(data.splashLifetime.x, data.splashLifetime.y);
        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = longest;
        main.startLifetime = new ParticleSystem.MinMaxCurve(data.splashLifetime.x, longest);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(data.splashSize.x, Mathf.Max(data.splashSize.x, data.splashSize.y));
        main.startColor = new ParticleSystem.MinMaxGradient(colorA ?? data.splashColorA, colorB ?? data.splashColorB);
        // pulled back down after the throw up, so each droplet makes a little arc
        main.gravityModifier = 0.55f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 128;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        // they shrink a little and fade out over the last part of their life
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.6f)));
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = data.splashMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        if (like != null)
        {
            renderer.sortingLayerID = like.sortingLayerID;
            renderer.sortingOrder = like.sortingOrder + 1;
        }

        ps.Play();
        int count = droplets >= 0 ? Mathf.Max(1, droplets)
            : Mathf.Max(1, data.splashDroplets + Mathf.RoundToInt(data.splashDropletsPerRadius * Mathf.Max(0f, radius)));
        float reachMin = Mathf.Max(0f, data.splashReach.x), reachMax = Mathf.Max(reachMin, data.splashReach.y);
        float liftMin = Mathf.Max(0f, data.splashLift.x) * lift, liftMax = Mathf.Max(liftMin, data.splashLift.y * lift);
        ParticleSystem.EmitParams drop = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float life = Random.Range(data.splashLifetime.x, longest);
            // across the ground at its share of the radius over its life, flattened top to bottom like the map; thrown up on top
            float speed = radius * Random.Range(reachMin, reachMax) / Mathf.Max(0.05f, life);
            drop.position = at + (Vector3)(dir * Random.Range(0f, 0.1f));
            drop.velocity = new Vector3(dir.x * speed, dir.y * speed * 0.55f + Random.Range(liftMin, liftMax), 0f);
            drop.startLifetime = life;
            ps.Emit(drop, 1);
        }
    }
}
