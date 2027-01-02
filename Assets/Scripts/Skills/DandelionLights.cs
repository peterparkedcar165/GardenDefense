using System.Collections.Generic;
using UnityEngine;

// the dandelion's lightning in the world (Tommy, 2027-01-01, GD - Dandelion Lightning Prompt): it runs his bolts (DandelionBeam) and the light
// that gathers at his wand (WandGather), shows what is left where a bolt lands (a star, small arcs over the insect, dandelion seeds), and
// moves the seeds and the sparkles, which are on their own once they are out. the same for the psychic hold of his Intercept (GD - Dandelion
// Hold Prompt): the beam (DandelionHoldBeam), the glow on the shot (HeldShot), and the ring and the star as he throws it. it lends out the
// pieces all of it is drawn with. places and speeds are in game pixels. one a level, game time, everything kept and used again. after BodyLights, so every body is where it is drawn
[DefaultExecutionOrder(210)]
public class DandelionLights : MonoBehaviour
{
    private const string SeedSheet = "Dandelion/DandelionSeeds", SparkleSheet = "Dandelion/WindSparkles", PsychicSheet = "Dandelion/PsychicSparkles";
    // ten rows for each of the three shapes of a seed, one for how bright it is
    private const int SeedLights = 10, SeedShapes = 3, SeedHangs = 6, SparkleHangs = 3;

    // where a bolt lands
    private const float StarRadius = 21f, StarPoints = 5f, StarTurn = 0.4f, StarSeconds = 0.22f;
    private const int StarSquare = 55, SeedsALanding = 3;

    // as he throws a shot back, and where one ends or is caught
    private const float ThrowRadius = 18f, ThrowPoints = 6f, ThrowStarSeconds = 0.2f, RingSeconds = 0.3f;
    private const int ThrowSquare = 49, ThrowSparkles = 10, BurstSparkles = 12;

    // in the air, over every insect and plant: a projectile he holds is there too, on 3
    public const int BoltOrder = 5, StarOrder = 7;
    private const int RingOrder = 4, ArcOrder = 6, BitOrder = 8;
    private static int air;
    public static int Air => air != 0 ? air : air = SortingLayer.NameToID("Non-Colliders_Air");

    // a seed or a sparkle
    private struct Bit
    {
        public SpriteRenderer drawn;
        public Sprite[] cells;
        public bool seed;
        public int shape;
        public Vector2 at, speed;
        public float drag, falls, sways, start, strong, age, life;
        // one that is drawn in to his wand: how far from it it starts and where, and how far it turns on its way
        public WandGather into;
        public float angle, far, turns;
        // whose Frozen Solid holds it still, if anyone's
        public Dandelion waits;
    }

    private struct Landing
    {
        public BodySpot on;
        public WindPiece star, arcs;
        public float since, clock;
        public int which;
    }

    private struct Thrown
    {
        public PsychicPiece ring, star;
        public Vector2 at;
        public float since;
        public Dandelion by;
    }

    private static DandelionLights shared;
    private readonly List<DandelionBeam> bolts = new List<DandelionBeam>();
    private readonly List<WandGather> gathers = new List<WandGather>();
    private readonly List<Landing> landings = new List<Landing>();
    private readonly List<Bit> bits = new List<Bit>();
    private readonly Stack<SpriteRenderer> spareBits = new Stack<SpriteRenderer>();
    private readonly Stack<WindPiece> sparePieces = new Stack<WindPiece>();
    private readonly List<DandelionHoldBeam> beams = new List<DandelionHoldBeam>();
    private readonly List<HeldShot> shots = new List<HeldShot>();
    private readonly List<Thrown> throws = new List<Thrown>();
    private readonly Stack<PsychicPiece> sparePsychic = new Stack<PsychicPiece>();
    private float clock;
    private int landed;

    private static DandelionLights Shared =>
        shared != null ? shared : shared = new GameObject("DandelionLights") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<DandelionLights>();

    // seconds, running on
    public static float Clock => shared != null ? shared.clock : 0f;

    public static void Load()
    {
        WindPiece.Load();
        GlowArt.Sheet(SeedSheet);
        GlowArt.Sheet(SparkleSheet);
        PsychicPiece.Load();
        GlowArt.Sheet(PsychicSheet);
    }

    public static void Add(DandelionBeam bolt) => Shared.bolts.Add(bolt);
    public static void Add(WandGather gather) => Shared.gathers.Add(gather);

    // ---------- pieces to draw with ----------

    public static WindPiece Take(int sortingLayer, int order, Color tint)
    {
        DandelionLights all = Shared;
        WindPiece piece = all.sparePieces.Count > 0 ? all.sparePieces.Pop() : new WindPiece(all.transform);
        piece.Begin(sortingLayer, order, tint);
        return piece;
    }

    public static void Give(ref WindPiece piece)
    {
        if (piece != null && shared != null)
        {
            piece.Hide();
            shared.sparePieces.Push(piece);
        }
        piece = null;
    }

    public static PsychicPiece TakePsychic()
    {
        DandelionLights all = Shared;
        return all.sparePsychic.Count > 0 ? all.sparePsychic.Pop() : new PsychicPiece(all.transform);
    }

    public static void Give(ref PsychicPiece piece)
    {
        if (piece != null && shared != null)
        {
            piece.PutAway();
            shared.sparePsychic.Push(piece);
        }
        piece = null;
    }

    // ---------- his hold ----------

    // he caught this shot, and holds it for so many seconds
    public static void Hold(Dandelion by, SpriteRenderer shot, float seconds)
    {
        if (by == null || shot == null) return;
        Shared.beams.Add(new DandelionHoldBeam(by, shot, seconds));
        Shared.shots.Add(new HeldShot(by, shot));
        Burst((Vector2)shot.bounds.center * GlowArt.PixelsPerTile, by);
    }

    // he throws it back from here
    public static void Throw(Vector2 at, Dandelion by)
    {
        PsychicPiece ring = TakePsychic(), star = TakePsychic();
        ring.Sort(Air, RingOrder);
        star.Sort(Air, RingOrder);
        Shared.throws.Add(new Thrown { ring = ring, star = star, at = at, by = by });
        for (int i = 0; i < ThrowSparkles; i++)
            Sparkle(at, EveryWay(30f, 130f), 3f, 0f, Random.Range(0.25f, 0.5f), Random.Range(0.4f, 1f), by, Air, BitOrder);
    }

    // sparkles where he catches one, and where it ends once he threw it back
    public static void Burst(Vector2 at, Dandelion by)
    {
        for (int i = 0; i < BurstSparkles; i++)
            Sparkle(at, EveryWay(40f, 150f) + new Vector2(0f, 20f), 3f, 120f, Random.Range(0.25f, 0.55f), Random.Range(0.4f, 1f), by, Air, BitOrder);
    }

    private static Vector2 EveryWay(float slowest, float fastest)
    {
        float a = Random.Range(0f, Mathf.PI * 2f);
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(slowest, fastest);
    }

    // ---------- where a bolt lands ----------

    // way: where it went. each has another number for its arcs
    public static void Land(BodySpot on, Vector2 way, Color tint)
    {
        DandelionLights all = Shared;
        all.landings.Add(new Landing
        {
            on = BodyLights.Hold(on), star = Take(Air, StarOrder, tint), arcs = Take(Air, ArcOrder, tint), clock = all.clock, which = all.landed++ % 1000
        });
        float angle = Mathf.Atan2(way.y, way.x);
        for (int i = 0; i < SeedsALanding; i++)
        {
            float a = angle + Random.Range(-80f, 80f) * Mathf.Deg2Rad, fast = Random.Range(20f, 90f);
            all.Add(new Bit
            {
                seed = true, cells = GlowArt.Sheet(SeedSheet), shape = Random.Range(0, SeedShapes), at = on.Middle,
                speed = new Vector2(Mathf.Cos(a) * fast, Mathf.Sin(a) * fast + 26f), drag = 1.6f, falls = 16f, sways = 9f,
                start = Random.Range(0f, Mathf.PI * 2f), life = Random.Range(0.8f, 1.6f)
            }, Air, BitOrder);
        }
    }

    // ---------- seeds and sparkles ----------

    private void Add(Bit one, int sortingLayer, int order)
    {
        one.drawn = spareBits.Count > 0 ? spareBits.Pop() : GlowArt.Make("Bit", transform, sortingLayer, gameObject.layer);
        one.drawn.sortingLayerID = sortingLayer;
        one.drawn.sortingOrder = order;
        one.drawn.enabled = false;
        bits.Add(one);
    }

    // a sparkle that is drawn in to his wand. angle, turns: in radians. strong: how big it can be, 0 to 1
    public static void DrawIn(WandGather into, float angle, float far, float turns, float life, float strong) =>
        Shared.Add(new Bit { cells = GlowArt.Sheet(SparkleSheet), into = into, angle = angle, far = far, turns = turns, life = life, strong = strong, waits = into.By }, Air, BitOrder);

    // one of his hold. drag: the share of its speed that it loses a second. falls: how much faster it falls each second
    public static void Sparkle(Vector2 at, Vector2 speed, float drag, float falls, float life, float strong, Dandelion by, int sortingLayer, int order) =>
        Shared.Add(new Bit { cells = GlowArt.Sheet(PsychicSheet), at = at, speed = speed, drag = drag, falls = falls, life = life, strong = strong, waits = by }, sortingLayer, order);

    // ---------- every frame ----------

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        clock += seconds;
        for (int i = beams.Count - 1; i >= 0; i--)
            if (!beams[i].Step(seconds)) beams.RemoveAt(i);
        for (int i = shots.Count - 1; i >= 0; i--)
            if (!shots[i].Step(seconds)) shots.RemoveAt(i);
        for (int i = throws.Count - 1; i >= 0; i--)
        {
            Thrown one = throws[i];
            if (Show(ref one, seconds)) { throws[i] = one; continue; }
            Give(ref one.ring);
            Give(ref one.star);
            throws.RemoveAt(i);
        }
        for (int i = gathers.Count - 1; i >= 0; i--)
            if (!gathers[i].Step(seconds)) gathers.RemoveAt(i);
        for (int i = bolts.Count - 1; i >= 0; i--)
        {
            if (bolts[i].Step(seconds)) continue;
            bolts[i] = bolts[bolts.Count - 1];
            bolts.RemoveAt(bolts.Count - 1);
        }
        for (int i = landings.Count - 1; i >= 0; i--)
        {
            Landing one = landings[i];
            if (Show(ref one)) { one.since += seconds; landings[i] = one; continue; }
            BodyLights.Release(ref one.on);
            Give(ref one.star);
            Give(ref one.arcs);
            landings[i] = landings[landings.Count - 1];
            landings.RemoveAt(landings.Count - 1);
        }
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit one = bits[i];
            if (Move(ref one, one.waits != null && one.waits.IsFrozenSolid ? 0f : seconds)) { bits[i] = one; continue; }
            one.drawn.enabled = false;
            spareBits.Push(one.drawn);
            bits[i] = bits[bits.Count - 1];
            bits.RemoveAt(bits.Count - 1);
        }
    }

    // over the insect, moving along with it. false once it is over
    private static bool Show(ref Landing one)
    {
        if (one.since >= WindLightning.ArcTime) return false;
        if (one.since < StarSeconds) one.star.Star(one.on.Middle, StarSquare, StarRadius, StarPoints, StarTurn, one.since / StarSeconds);
        else if (one.star != null) Give(ref one.star);
        one.arcs.Arcs(one.on.Middle + new Vector2(0.5f, 0.5f), one.since, one.clock + one.since, one.which);
        return true;
    }

    // where he threw it from: it stays there
    private static bool Show(ref Thrown one, float seconds)
    {
        if (one.since >= RingSeconds) return false;
        one.ring.Ring(one.at, one.since);
        if (one.since < ThrowStarSeconds) one.star.Star(one.at, ThrowSquare, ThrowRadius, ThrowPoints, 0.4f, one.since / ThrowStarSeconds);
        else one.star.Hide();
        if (one.by == null || !one.by.IsFrozenSolid) one.since += seconds;
        return true;
    }

    private bool Move(ref Bit one, float seconds)
    {
        one.age += seconds;
        if (one.age >= one.life) return false;
        float v = one.age / one.life;
        Vector2 at;
        if (one.into != null)
        {
            float a = one.angle + one.turns * v;
            at = one.into.Tip + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (one.far * (1f - v * v));
        }
        else
        {
            one.speed.y -= one.falls * seconds;
            one.speed *= Mathf.Max(0f, 1f - one.drag * seconds);
            one.at += one.speed * seconds;
            if (one.sways > 0f) one.at.x += Mathf.Cos(5f * clock + one.start) * one.sways * seconds;
            at = one.at;
        }
        int row, hangs;
        if (one.seed)
        {
            // they fade, light by light
            int light = Mathf.RoundToInt(SeedLights * Mathf.Min(1f, (1f - v) / 0.25f));
            one.drawn.enabled = light > 0;
            if (light <= 0) return true;
            row = one.shape * SeedLights + light - 1;
            hangs = SeedHangs;
        }
        else
        {
            // sparkles don't fade, they shrink
            float z = Mathf.Sin(Mathf.PI * v) * one.strong;
            row = z > 0.75f ? 0 : z > 0.4f ? 1 : 2;
            hangs = SparkleHangs;
            one.drawn.enabled = true;
        }
        GlowArt.Glide(one.drawn, one.cells, row, at, hangs);
        return true;
    }
}
