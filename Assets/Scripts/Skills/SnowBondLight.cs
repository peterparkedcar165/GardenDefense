using System.Collections.Generic;
using UnityEngine;

// the Snow Bond between his feet and those of the plant he is bound with (Tommy's Snow Bond 1, 2027-01-02, GD - Snowdrop Ice Prompt: "i want to move
// it so that it's at the feet of both plants"): two threads that twist, a string of snowflakes along them, snow that drifts to the other
// plant, and a snowflake on the ground under both. it grows from him and lasts as long as the bond. under both plants, over the
// ground. Snowdrop says when it begins and when it ends
public class SnowBondLight : IceShow
{
    private const float GrowSeconds = 0.8f, FadeSeconds = 0.3f, FlakeSeconds = 0.5f, OtherLater = 0.45f;
    private const float StringGlow = 0.25f, DriftGlow = 0.12f;
    // how far over its lowest pixel a plant's end is, and how far over that the snowflake on the ground
    private const float OverFeet = 2f, FlakeOver = 1f;
    // nothing to see between two on one tile
    private const float Shortest = 4f;
    // over the ground and everything on it, under the shadows of the plants and the insects
    private const string Layer = "Insects";
    private const int GroundOrder = -6, ThreadOrder = -5, FlakeOrder = -4;

    private static readonly List<SnowBondLight> all = new List<SnowBondLight>();

    private readonly Snowdrop _by;
    private readonly List<SpriteRenderer> _flakes = new List<SpriteRenderer>();
    private IcePiece _threads, _mine, _theirs;
    private Vector2 _a, _b;
    private float _age, _strong = 1f;
    private bool _over, _seenHere, _seenThere;
    private readonly int _layer = SortingLayer.NameToID(Layer);

    public Plant To { get; }

    public static void Forget() => all.Clear();

    public SnowBondLight(Snowdrop by, Plant to)
    {
        _by = by;
        To = to;
        // first: the first one of a level forgets the last level's
        SnowdropLights.Add(this);
        all.Add(this);
    }

    public void End() => _over = true;

    public override bool Step(float seconds)
    {
        if (!_over && (_by == null || To == null)) _over = true;
        if (_over && (_strong -= seconds / FadeSeconds) <= 0f)
        {
            SnowdropLights.Give(ref _threads);
            SnowdropLights.Give(ref _mine);
            SnowdropLights.Give(ref _theirs);
            foreach (SpriteRenderer flake in _flakes) SnowdropLights.GiveBit(flake);
            _flakes.Clear();
            all.Remove(this);
            return false;
        }
        if (!_over)
        {
            _a = FeetOf(_by);
            _b = FeetOf(To);
            _seenHere = Seen(_by);
            _seenThere = Seen(To);
        }
        DrawGround(ref _mine, _seenHere, _a, 0.35f * _age, _age);
        DrawGround(ref _theirs, _seenThere && !SharesFlake, _b, -0.35f * _age, _age - OtherLater);
        float whole = Vector2.Distance(_a, _b), grown = Mathf.SmoothStep(0f, 1f, _age / GrowSeconds);
        bool seen = _seenHere && _seenThere && whole >= Shortest;
        _threads ??= SnowdropLights.Take(_layer, ThreadOrder);
        if (seen) _threads.Threads(_a, _b, grown, _strong, _age);
        else _threads.Hide();
        DrawFlakes(seen, whole, grown * whole);
        _age += seconds;
        return true;
    }

    private void DrawGround(ref IcePiece flake, bool seen, Vector2 at, float turn, float since)
    {
        float p = Mathf.SmoothStep(0f, 1f, since / FlakeSeconds);
        flake ??= SnowdropLights.Take(_layer, GroundOrder);
        if (seen && p > 0f) flake.Flake(at + new Vector2(0f, FlakeOver), 32f, turn, 1.5f, 0.85f * _strong * p, 0.5f, p);
        else flake.Hide();
    }

    private void DrawFlakes(bool seen, float whole, float reach)
    {
        int strung = seen ? SnowBond.StringCount(whole) : 0, drifting = seen ? SnowBond.DriftCount(whole) : 0;
        Sprite[] cells = SnowdropLights.Cells;
        Material strings = SnowdropLights.Look(StringGlow), drifts = SnowdropLights.Look(DriftGlow);
        while (_flakes.Count < strung + drifting) _flakes.Add(SnowdropLights.TakeBit(_layer, FlakeOrder, drifts));
        for (int i = 0; i < _flakes.Count; i++)
        {
            SpriteRenderer flake = _flakes[i];
            if (i >= strung + drifting) { flake.enabled = false; continue; }
            bool onString = i < strung;
            Vector2 at = onString ? SnowBond.StringFlake(i, _a, _b, _age, out int kind, out float solid, out float along)
                : SnowBond.DriftFlake(i - strung, _a, _b, _age, out kind, out solid, out along);
            Material look = onString ? strings : drifts;
            if (flake.sharedMaterial != look) flake.sharedMaterial = look;
            SnowdropLights.Place(flake, cells, kind, at, along < reach ? solid * _strong : 0f);
        }
    }

    // a plant several of them are bound with has one snowflake under it (the prompt's proposal)
    private bool SharesFlake
    {
        get
        {
            foreach (SnowBondLight other in all)
            {
                if (other == this) return false;
                if (!other._over && ReferenceEquals(other.To, To)) return true;
            }
            return false;
        }
    }

    // where it stands now: the Leaf Assassin's tile, and not where he is off to (the prompt's proposal)
    private static Vector2 FeetOf(Plant plant)
    {
        Vector3 feet = plant.Feet;
        if (plant.SharesTile && plant.occupiedTile != null) feet += plant.occupiedTile.transform.position - plant.BodySpot;
        return (Vector2)feet * GlowArt.PixelsPerTile + new Vector2(0f, OverFeet + 0.5f);
    }

    private static bool Seen(Plant plant)
    {
        SpriteRenderer body = plant.MainRenderer;
        return body != null && body.enabled && body.gameObject.activeInHierarchy && !BodySpot.IsOff(body);
    }
}
