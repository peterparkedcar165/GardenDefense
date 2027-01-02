using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// the blossom of light flat on the ground under whoever has Rejuvenating Burgeon, with sparkles and petals rising off it (Tommy,
// 2027-01-01, GD - Rhodiola Regeneration Prompt: "a sort of blossom ring flat on the ground at the entity, and some rising particles").
// its rings open with the heals themselves, told by the effect ("the speed of the pulse should be equal to the speed of the
// regeneration in game"). one for each of them: a new Burgeon over an old one is the same blossom going on. with the Burgeon of two
// Rhodiolas on it at once it goes by the heals of one, and by the other's once that ends (Claude's pick). worked out for every game
// pixel by its shader (RhodiolaRegenLight). it follows along on the ground, and what rose off it is on its own (RhodiolaDrift)
public class BurgeonBlossom : MonoBehaviour
{
    private const float LeaveSeconds = 0.45f;
    // in game pixels: its square, with the blossom in the middle pixel, and how far over the feet that is
    private const int Width = 89, Height = 53;
    private const float OverFeet = 4f;
    // on the ground: over the tiles and the cliffs of every floor (up to 4) and the Aloe Vera's puddle (20), under every shadow,
    // insect and plant (the prompt's proposal)
    private const string GroundLayer = "Non-Colliders_Ground";
    private const int GroundOrder = 21;

    // what rises off it, from a moment after it opens: anywhere on the blossom, half of it petals, and half the sparkles the big one
    private const float DriftASecond = 12f, DriftAfter = 0.1f;
    private const float DriftWide = 25f, DriftHigh = 10.5f, DriftEdge = 0.95f, FarHalf = 0.05f;
    private const float DriftSpeedMin = 14f, DriftSpeedMax = 26f, DriftLifeMin = 1.12f, DriftLifeMax = 2.08f;

    private static readonly int BeatId = Shader.PropertyToID("_Beat");
    private static readonly Dictionary<Entity, BurgeonBlossom> open = new Dictionary<Entity, BurgeonBlossom>();
    private static Material lightLook;

    private Entity _on;
    private SortingGroup _group;
    private PixelLight _drawn;
    private readonly List<RejuvenatingBurgeonEffect> _held = new List<RejuvenatingBurgeonEffect>();
    private RejuvenatingBurgeonEffect _lead;
    private bool _leaving;
    // seconds since it opened, heals since then, seconds since the last one, seconds between two, and 1 until the end, then down to 0
    private float _time, _heals, _age, _every = 1f, _left = 1f;
    private float _driftDue;
    private Vector2 _middle;

    // the effect is on its target (RejuvenatingBurgeonEffect.OnApply)
    public static void Hold(RejuvenatingBurgeonEffect effect)
    {
        Entity on = effect.target;
        if (on == null) return;
        if (!open.TryGetValue(on, out BurgeonBlossom blossom) || blossom == null)
        {
            if (lightLook == null) lightLook = Resources.Load<Material>("RhodiolaRegenLight");
            if (lightLook == null) return;
            blossom = new GameObject("BurgeonBlossom") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<BurgeonBlossom>();
            blossom._on = on;
            blossom._group = on.GetComponent<SortingGroup>();
            blossom._drawn = new PixelLight("Blossom", blossom.transform, lightLook, SortingLayer.NameToID(GroundLayer), GroundOrder);
            open[on] = blossom;
        }
        blossom._held.Add(effect);
        // the same Rhodiola's again: it goes on by this one
        if (blossom._lead == null || (!blossom._held.Contains(blossom._lead) && effect.SameGiver(blossom._lead))) blossom._lead = effect;
    }

    public static void Release(RejuvenatingBurgeonEffect effect)
    {
        if (!ReferenceEquals(effect.target, null) && open.TryGetValue(effect.target, out BurgeonBlossom blossom) && blossom != null) blossom._held.Remove(effect);
    }

    // one of its heals just landed
    public static void Healed(RejuvenatingBurgeonEffect effect)
    {
        if (ReferenceEquals(effect.target, null) || !open.TryGetValue(effect.target, out BurgeonBlossom blossom) || blossom == null || blossom._lead != effect) return;
        blossom._heals++;
        blossom._age = 0f;
    }

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        _time += seconds;
        _age += seconds;
        bool here = Rhodiola.Alive(_on);
        if (!_leaving && (_held.Count == 0 || !here))
        {
            _leaving = true;
            open.Remove(_on);
        }
        if (_leaving)
        {
            _left -= seconds / LeaveSeconds;
            if (_left <= 0f) { Destroy(gameObject); return; }
        }
        else
        {
            if (!_held.Contains(_lead)) _lead = _held[0];
            _every = Mathf.Max(0.01f, _lead.HealEvery);
        }

        if (_on != null)
        {
            Vector2 at = _on.Feet * GlowArt.PixelsPerTile;
            _middle = new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y + OverFeet));
        }
        _drawn.look.SetVector(BeatId, new Vector4(_heals, _age, _every, 0f));
        _drawn.Draw(_middle - new Vector2(Width / 2, Height / 2), new Vector2(Width, Height), _time, _left);
        if (!_leaving) Drift(Mathf.Min(seconds, _time - DriftAfter), seconds);
    }

    // due: how much of this frame's seconds they come out in. each starts at its own moment of it
    private void Drift(float due, float seconds)
    {
        if (due <= 0f) return;
        SpriteRenderer body = _on.MainRenderer;
        int layer = 0, order = 0, behind = 1;
        // under the tree tops they stay under them, with the plant
        if (_group != null && _group.enabled) { layer = _group.sortingLayerID; order = _group.sortingOrder; behind = 0; }
        else if (body != null) { layer = body.sortingLayerID; order = body.sortingOrder; }

        float had = _driftDue;
        _driftDue += DriftASecond * due;
        for (int i = 1; i <= _driftDue; i++)
        {
            float born = seconds - due + (i - had) / DriftASecond;
            float a = Random.value * 2f * Mathf.PI, r = DriftEdge * Mathf.Sqrt(Random.value), up = r * Mathf.Sin(a);
            Vector2 at = _middle + new Vector2(0.5f + DriftWide * r * Mathf.Cos(a), 0.5f + DriftHigh * up);
            RhodiolaDrift.Rising kind = Random.value < 0.5f ? RhodiolaDrift.Rising.Petal : Random.value < 0.5f ? RhodiolaDrift.Rising.Big : RhodiolaDrift.Rising.Small;
            // the far half starts behind it, the near half in front of it
            RhodiolaDrift.Rise(kind, at, Random.Range(DriftSpeedMin, DriftSpeedMax), Random.Range(DriftLifeMin, DriftLifeMax), born, layer,
                order + (up > FarHalf ? -behind : behind));
        }
        _driftDue -= Mathf.Floor(_driftDue);
    }

    private void OnDestroy()
    {
        if (!ReferenceEquals(_on, null) && open.TryGetValue(_on, out BurgeonBlossom mine) && ReferenceEquals(mine, this)) open.Remove(_on);
        _drawn?.Gone();
    }
}
