using System.Collections.Generic;
using UnityEngine;

// what the Calendula's and the Sunflower's fire leaves in the world (Tommy, 2027-01-01): embers, and the flash, the ring and the burst of a
// shot. each is on its own once it is out, whatever becomes of what made it. it lends out the fires that fly and burn too (FireLight). one
// a level, game time, everything kept and used again
[DefaultExecutionOrder(200)]
public class FireLights : MonoBehaviour
{
    public enum Puff { CalendulaFlash, CalendulaBurst, SunflowerFlash, SunflowerRing, SunflowerBurst }

    // ten rows for each of the three colours of an ember, one for how bright it is, and how far its cell hangs left of it and under it
    public const int Lights = 10, EmberHangs = 2;
    private const int RingSquare = 41;
    private static readonly Vector2 Leaves = new Vector2(0f, 46f), Bursts = new Vector2(0f, 24f);

    private struct Ember
    {
        public SpriteRenderer drawn;
        public Sprite[] cells;
        public Vector2 at, speed;
        public float age, life, heat, drag, up;
    }

    private struct Blaze
    {
        public Puff kind;
        public FireLight fire;
        // the ring is a picture of its own, in the Sunflower's shader
        public PixelLight ring;
        public Vector2 at, way;
        public float since, turn;
    }

    private static readonly int FlowId = Shader.PropertyToID("_Flow");
    private static FireLights shared;
    private readonly List<Ember> embers = new List<Ember>();
    private readonly Stack<SpriteRenderer> spareEmbers = new Stack<SpriteRenderer>();
    private readonly List<Blaze> blazes = new List<Blaze>();
    private readonly List<FireLight> fires = new List<FireLight>();
    private readonly Stack<FireLight> calendulas = new Stack<FireLight>(), sunflowers = new Stack<FireLight>();
    private readonly List<PixelLight> rings = new List<PixelLight>();
    private readonly Stack<PixelLight> spareRings = new Stack<PixelLight>();

    private static FireLights Shared =>
        shared != null ? shared : shared = new GameObject("FireLights") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<FireLights>();

    private Stack<FireLight> Spare(FireKind kind) => kind == FireKind.Calendula ? calendulas : sunflowers;

    // a fire to draw with, until it is given back
    public static FireLight Take(FireKind kind, Vector2 at, int sortingLayer, int order)
    {
        FireLights all = Shared;
        Stack<FireLight> spare = all.Spare(kind);
        FireLight fire;
        if (spare.Count > 0) fire = spare.Pop();
        else all.fires.Add(fire = new FireLight(kind, all.transform));
        fire.Begin(at, sortingLayer, order);
        return fire;
    }

    public static void Give(ref FireLight fire)
    {
        if (fire != null && shared != null)
        {
            fire.Hide();
            shared.Spare(fire.kind).Push(fire);
        }
        fire = null;
    }

    // at: game pixels in the world. speed: game pixels a second. drag: the share of it that it loses a second. up: how much faster it rises
    // each second, or falls when it is under 0. coldest: its heat is random from there to 1, and goes down over its life
    public static void Throw(FireKind kind, Vector2 at, Vector2 speed, float drag, float up, float life, float coldest, int sortingLayer, int order)
    {
        FireLights all = Shared;
        SpriteRenderer drawn = all.spareEmbers.Count > 0 ? all.spareEmbers.Pop() : GlowArt.Make("Ember", all.transform, sortingLayer, all.gameObject.layer);
        drawn.sortingLayerID = sortingLayer;
        drawn.sortingOrder = order;
        drawn.enabled = false;
        all.embers.Add(new Ember { drawn = drawn, cells = kind.Embers, at = at, speed = speed, drag = drag, up = up, life = life, heat = Random.Range(coldest, 1f) });
    }

    // embers every way from one place
    public static void Scatter(FireKind kind, int count, Vector2 at, float slowest, float fastest, float rises, float drag, float falls, float shortest, float longest, float coldest, int sortingLayer, int order)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Throw(kind, at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(slowest, fastest) + Vector2.up * rises, drag, -falls, Random.Range(shortest, longest), coldest, sortingLayer, order);
        }
    }

    // the row of an ember: its colour by its heat, and how bright it is, 1 to 10. v: 0 to 1 over its life
    public static int EmberRow(float heat, float v, int light)
    {
        heat *= 1f - 0.6f * v;
        return (heat > 0.66f ? 0 : heat > 0.33f ? 1 : 2) * Lights + light - 1;
    }

    // way: one long, for the flash of a bolt. turn: for the burst of a fireball
    public static void Play(Puff kind, Vector2 at, Vector2 way, float turn, int sortingLayer, int order)
    {
        FireLights all = Shared;
        Blaze blaze = new Blaze { kind = kind, at = at, way = way, turn = turn };
        if (kind == Puff.SunflowerRing)
        {
            if (all.spareRings.Count > 0) blaze.ring = all.spareRings.Pop();
            else all.rings.Add(blaze.ring = new PixelLight("SunflowerRing", all.transform, FireKind.Sunflower.Look, 0, 0));
            blaze.ring.drawn.sortingLayerID = sortingLayer;
            blaze.ring.drawn.sortingOrder = order;
        }
        else blaze.fire = Take(kind <= Puff.CalendulaBurst ? FireKind.Calendula : FireKind.Sunflower, at, sortingLayer, order);
        all.blazes.Add(blaze);
    }

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        for (int i = blazes.Count - 1; i >= 0; i--)
        {
            Blaze blaze = blazes[i];
            blaze.since += seconds;
            if (Show(blaze)) { blazes[i] = blaze; continue; }
            if (blaze.ring != null)
            {
                blaze.ring.drawn.enabled = false;
                spareRings.Push(blaze.ring);
            }
            else Give(ref blaze.fire);
            blazes[i] = blazes[blazes.Count - 1];
            blazes.RemoveAt(blazes.Count - 1);
        }
        for (int i = embers.Count - 1; i >= 0; i--)
        {
            Ember one = embers[i];
            one.age += seconds;
            if (one.age >= one.life)
            {
                one.drawn.enabled = false;
                spareEmbers.Push(one.drawn);
                embers[i] = embers[embers.Count - 1];
                embers.RemoveAt(embers.Count - 1);
                continue;
            }
            one.speed.y += one.up * seconds;
            one.speed *= Mathf.Max(0f, 1f - one.drag * seconds);
            one.at += one.speed * seconds;
            embers[i] = one;
            float v = one.age / one.life;
            int light = Mathf.RoundToInt(Lights * Mathf.SmoothStep(0f, 1f, (1f - v) / 0.5f));
            one.drawn.enabled = light > 0;
            if (light > 0) GlowArt.Glide(one.drawn, one.cells, EmberRow(one.heat, v, light), one.at, EmberHangs);
        }
    }

    // false once it is over
    private static bool Show(Blaze blaze)
    {
        if (blaze.ring != null)
        {
            if (blaze.since >= SunflowerFire.RingTime) return false;
            Vector2 corner = new Vector2(Mathf.Floor(blaze.at.x), Mathf.Floor(blaze.at.y)) - Vector2.one * (RingSquare / 2);
            blaze.ring.Draw(corner, Vector2.one * RingSquare, 0f, blaze.since);
            // tells the shader it is the ring
            blaze.ring.look.SetVector(FlowId, new Vector4(0f, 0f, 0f, 1f));
            return true;
        }
        Vector4[] list = blaze.fire.kind.list;
        Vector2 at = blaze.at - blaze.fire.From;
        int count;
        switch (blaze.kind)
        {
            case Puff.CalendulaFlash:
                count = CalendulaFire.Flash(list, 0, at, blaze.way, blaze.since);
                break;
            case Puff.CalendulaBurst:
                count = CalendulaFire.Burst(list, 0, at, blaze.since);
                break;
            case Puff.SunflowerFlash:
                count = SunflowerFire.Flash(list, 0, at, blaze.since);
                break;
            default:
                count = SunflowerFire.Burst(list, 0, at, blaze.since, blaze.turn);
                break;
        }
        if (count == 0) return false;
        bool burst = blaze.kind == Puff.CalendulaBurst || blaze.kind == Puff.SunflowerBurst;
        blaze.fire.Draw(count, burst ? Bursts : Leaves, burst ? 1.35f : 1f, blaze.since);
        return true;
    }

    private void OnDestroy()
    {
        foreach (FireLight fire in fires) fire.Gone();
        foreach (PixelLight ring in rings) ring.Gone();
    }
}
