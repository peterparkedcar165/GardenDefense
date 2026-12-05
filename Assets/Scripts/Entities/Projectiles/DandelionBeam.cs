using System.Collections.Generic;
using UnityEngine;

// the dandelion's wand beam, as it looks (Tommy, 2026-12-04: an instant beam, with dandelion particles). the beam is his
// laser (gd_dandelion_laser_anim_v2, Resources/DandelionLaser: 30 by 32 tiles, played once at 130 ms a frame, the full beam
// thinning to a line and then specks, frames 0 to 7; the sheet's empty frames 8 to 12 aren't sliced), tiled from a to b,
// shot out in ExtendTime (a chain's beams start each from the last one's tip as it lands, Dandelion.ChainRoutine); a few
// dandelion seeds (his old pollen seed sprite) come off along it and drift up and away. just for show: the hits are dealt
// by the dandelion the moment he casts it. drawn in the air over the ground (Non-Colliders_Air), so trees and plants never
// cover it
public class DandelionBeam : MonoBehaviour
{
    private const float FrameTime = 0.13f;
    // how long it takes to shoot out from a to b; a chain's next beam leaves when this one lands (Tommy, 2026-12-04:
    // shorter gaps between the bounces; was 0.06)
    private const float ExtendTime = 0.03f;
    // the frames are 32 px tall at 64 px a unit
    private const float BeamHeight = 32f / 64f;
    // drawn at half its thickness across, its length as before (Tommy, 2026-12-05: "half as wide"); a tiled sprite drawn
    // shorter would be cut, so it's the renderer that is squashed
    private const float Thickness = 0.5f;
    private const string Layer = "Non-Colliders_Air";

    // the seeds: how many a unit of beam, their size in the world, how long they drift, how fast they rise and sway
    private const float SeedsPerUnit = 1.5f;
    private const int MaxSeeds = 6;
    private const float SeedSize = 0.22f;
    private static readonly Vector2 SeedLife = new Vector2(0.7f, 1.1f);
    private static readonly Vector2 SeedRise = new Vector2(0.25f, 0.5f);
    private const float SeedSway = 0.15f;
    private const float SeedSpin = 90f;

    private static Sprite[] _frames;

    private SpriteRenderer _beam;
    private Vector3 _from, _to;
    private float _age, _frameTimer;
    private int _frame;

    private class Seed
    {
        public SpriteRenderer sr;
        public Vector3 velocity;
        public float spin, life, age;
    }

    private readonly List<Seed> _seeds = new List<Seed>();

    private static bool Load()
    {
        if (_frames == null)
        {
            _frames = Resources.LoadAll<Sprite>("DandelionLaser");
            System.Array.Sort(_frames, (a, b) => FrameIndex(a).CompareTo(FrameIndex(b)));
        }
        return _frames.Length > 0;
    }

    private static int FrameIndex(Sprite s)
    {
        int cut = s.name.LastIndexOf('_');
        return cut >= 0 && int.TryParse(s.name.Substring(cut + 1), out int i) ? i : 0;
    }

    // shot out all the way to its end (or gone)
    public bool Landed => _age >= ExtendTime || _beam == null;

    // a beam from a to b, or null if his laser's frames aren't there. look: the sprite it's drawn like (his material).
    // seed: the dandelion seed sprite, none without
    public static DandelionBeam Play(Vector3 from, Vector3 to, SpriteRenderer look, Sprite seed)
    {
        if (!Load()) return null;
        GameObject go = new GameObject("DandelionBeam");
        DandelionBeam beam = go.AddComponent<DandelionBeam>();
        beam._from = new Vector3(from.x, from.y, 0f);
        beam._to = new Vector3(to.x, to.y, 0f);
        beam._beam = beam.MakeRenderer("Beam", look, 1);
        beam._beam.drawMode = SpriteDrawMode.Tiled;
        beam._beam.tileMode = SpriteTileMode.Continuous;
        beam._beam.sprite = _frames[0];
        beam._beam.enabled = true;
        beam._beam.transform.localScale = new Vector3(1f, Thickness, 1f);
        beam.Place();
        if (seed != null) beam.ThrowSeeds(look, seed);
        return beam;
    }

    private SpriteRenderer MakeRenderer(string objName, SpriteRenderer look, int order)
    {
        GameObject go = new GameObject(objName);
        go.layer = LayerMask.NameToLayer("Ignore Raycast");
        go.transform.SetParent(transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        if (look != null)
        {
            // never his hit flash's material (he may be mid flash right now): the default sprite material then
            Material m = look.sharedMaterial;
            if (m != null && m.shader != null && m.shader.name != "Custom/SpriteHitFlash") sr.sharedMaterial = m;
        }
        sr.sortingLayerName = Layer;
        sr.sortingOrder = order;
        return sr;
    }

    private void ThrowSeeds(SpriteRenderer look, Sprite seed)
    {
        float length = Vector2.Distance(_from, _to);
        int count = Mathf.Clamp(Mathf.RoundToInt(length * SeedsPerUnit), 1, MaxSeeds);
        float scale = SeedSize / Mathf.Max(0.01f, Mathf.Max(seed.bounds.size.x, seed.bounds.size.y));
        for (int i = 0; i < count; i++)
        {
            SpriteRenderer sr = MakeRenderer("Seed", look, 2);
            sr.sprite = seed;
            sr.transform.position = Vector3.Lerp(_from, _to, Random.Range(0.1f, 1f));
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            sr.transform.localScale = Vector3.one * scale;
            sr.color = new Color(1f, 1f, 1f, 0f);
            _seeds.Add(new Seed
            {
                sr = sr,
                velocity = new Vector3(Random.Range(-SeedSway, SeedSway), Random.Range(SeedRise.x, SeedRise.y), 0f),
                spin = Random.Range(-SeedSpin, SeedSpin),
                life = Random.Range(SeedLife.x, SeedLife.y),
            });
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        _age += dt;

        // his frames once through (they fade the laser out themselves), gone after the last
        if (_beam != null)
        {
            _frameTimer += dt;
            while (_beam != null && _frameTimer >= FrameTime)
            {
                _frameTimer -= FrameTime;
                _frame++;
                if (_frame >= _frames.Length)
                {
                    Destroy(_beam.gameObject);
                    _beam = null;
                }
                else _beam.sprite = _frames[_frame];
            }
            if (_beam != null) Place();
        }

        // each seed comes in quickly, drifts up turning, then fades to nothing
        for (int i = _seeds.Count - 1; i >= 0; i--)
        {
            Seed s = _seeds[i];
            s.age += dt;
            float t = s.age / s.life;
            if (t >= 1f)
            {
                Destroy(s.sr.gameObject);
                _seeds.RemoveAt(i);
                continue;
            }
            s.sr.transform.position += s.velocity * dt;
            s.sr.transform.Rotate(0f, 0f, s.spin * dt);
            float alpha = t < 0.15f ? t / 0.15f : 1f - Mathf.InverseLerp(0.5f, 1f, t);
            s.sr.color = new Color(1f, 1f, 1f, alpha);
        }

        if (_beam == null && _seeds.Count == 0) Destroy(gameObject);
    }

    // from a, as far towards b as it has shot out (fast out, soft landing)
    private void Place()
    {
        Vector2 d = _to - _from;
        float t = Mathf.Clamp01(_age / ExtendTime);
        float eased = 1f - (1f - t) * (1f - t);
        _beam.transform.SetPositionAndRotation(_from, Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg));
        _beam.size = new Vector2(Mathf.Max(0.0001f, d.magnitude * eased), BeamHeight);
    }
}
