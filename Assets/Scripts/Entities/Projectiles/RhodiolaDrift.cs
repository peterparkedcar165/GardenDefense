using System.Collections.Generic;
using UnityEngine;

// the small lights that drift off Rhodiola's (Tommy, 2027-01-01): the sparkles behind her life mote (GD - Rhodiola Life Mote Prompt: "i
// wish the trailing sparkles would move more smoothly"), the sparkles and petals that rise off a blossom of Rejuvenating Burgeon
// (GD - Rhodiola Regeneration Prompt: "a mix of sparklers and petals"), and the sparkles that rise and the petals that fall as she
// brings a plant back (GD - Rhodiola Revive Prompt). one that is between two pixels has its light drawn over both,
// a quarter of a pixel at a time, so it glides and still every pixel is on the 64 a tile grid. one shared place for all of them, in
// the world: what makes one only says where and how fast it starts ("make sure that the particles are independent of the actual life
// mote"), and from then on it keeps its own speed and lives out its own time, whatever becomes of the mote, the plant or her. on
// game time, but for the revive's, which go by real time as all of it does and stay bright at night
public class RhodiolaDrift : MonoBehaviour
{
    // what rises, in the order of its sheet. a petal has four pictures, it tumbles through them. the star has a sheet of its own
    public enum Rising { Big, Small, Petal, Star }
    private const int PetalTurns = 4;

    // a sheet: a column for every quarter of a pixel it can be off (4 across, 4 up), and ten rows for each kind in it, one for how
    // bright it is, the faintest on top
    private const int Across = 16, Lights = 10;
    private const string TrailSheet = "Rhodiola/RhodiolaTrailSparkle", RisingSheet = "Rhodiola/RhodiolaRegenDrift", StarSheet = "Rhodiola/RhodiolaReviveStar";
    // a cell hangs this many pixels left of and under the one it is in: they are 4 across, and the star's 6
    private const int Hangs = 1, StarHangs = 2;

    // how long one takes to light up and to go out again, as shares of its life
    private const float TrailLightsUp = 0.18f, TrailGoesOut = 0.6f, RisingLightsUp = 0.2f, RisingGoesOut = 0.5f;
    // the trail's lose this share of their speed a second, the rising ones this much of it by the end of their life
    private const float TrailDrag = 2.2f, RisingSlows = 0.35f;
    // the rising ones sway this many game pixels left and right, so many times a second
    private const float Sway = 2.5f, SwaysMin = 0.56f, SwaysMax = 1.12f;
    private const float FallSway = 4f, FallSwaysMin = 0.48f, FallSwaysMax = 1.04f;

    // at and speed in game pixels, in the world. phase: how far through its sway it is, in turns
    private class Mote
    {
        public SpriteRenderer drawn;
        public Sprite[] cells;
        public Vector2 at, speed;
        public float age, life, drag, slows, lightsUp, goesOut, sway, phase, sways, tumble;
        // where a falling petal comes to lie, and stays until it has faded
        public float ground;
        public int kind, hangs;
        public bool petal, real;
    }

    private static RhodiolaDrift shared;
    private readonly List<Mote> live = new List<Mote>(), spare = new List<Mote>();

    // its pictures, so the first one of a level doesn't wait for them
    public static void Load()
    {
        GlowArt.Sheet(TrailSheet);
        GlowArt.Sheet(RisingSheet);
        GlowArt.Sheet(StarSheet);
    }

    // one of the life mote's trail. at: game pixels, in the world. speed: game pixels a second. born: how many seconds into this frame
    // it starts, so it has only the rest of the frame behind it when it is first drawn
    public static void Trail(Vector2 at, Vector2 speed, float life, bool big, float born, int sortingLayer, int order)
    {
        Mote mote = New(TrailSheet, 2, at, speed, life, born, sortingLayer, order);
        if (mote == null) return;
        mote.kind = big ? 0 : 1;
        mote.drag = TrailDrag;
        mote.lightsUp = TrailLightsUp;
        mote.goesOut = TrailGoesOut;
    }

    // one that rises off a blossom, swaying. speed: game pixels a second, up
    public static void Rise(Rising kind, Vector2 at, float speed, float life, float born, int sortingLayer, int order)
    {
        Mote mote = New(RisingSheet, (int)Rising.Petal + PetalTurns, at, Vector2.up * speed, life, born, sortingLayer, order);
        if (mote == null) return;
        mote.kind = (int)kind;
        mote.petal = kind == Rising.Petal;
        mote.slows = RisingSlows;
        Sways(mote, Sway, SwaysMin, SwaysMax);
    }

    // one that rises as a plant is brought back, at one speed
    public static void Soar(Rising kind, Vector2 at, float speed, float life, int sortingLayer, int order)
    {
        bool star = kind == Rising.Star;
        Mote mote = New(star ? StarSheet : RisingSheet, star ? 1 : (int)kind + 1, at, Vector2.up * speed, life, 0f, sortingLayer, order, true);
        if (mote == null) return;
        mote.kind = star ? 0 : (int)kind;
        mote.hangs = star ? StarHangs : Hangs;
        Sways(mote, Sway, SwaysMin, SwaysMax);
    }

    // a petal that falls then. waits: seconds until it starts. ground: how high it comes to lie, in game pixels
    public static void Fall(Vector2 at, float speed, float life, float waits, float ground, int sortingLayer, int order)
    {
        Mote mote = New(RisingSheet, (int)Rising.Petal + PetalTurns, at, Vector2.down * speed, life, waits, sortingLayer, order, true);
        if (mote == null) return;
        mote.kind = (int)Rising.Petal;
        mote.petal = true;
        mote.ground = ground;
        Sways(mote, FallSway, FallSwaysMin, FallSwaysMax);
    }

    private static void Sways(Mote mote, float wide, float least, float most)
    {
        mote.sway = wide;
        mote.phase = Random.value;
        mote.sways = Random.Range(least, most);
        mote.tumble = Random.Range(0f, PetalTurns);
        mote.lightsUp = RisingLightsUp;
        mote.goesOut = RisingGoesOut;
    }

    // kinds: how many its sheet has to hold. born: as Trail's, or how long it waits. real: on real time, and bright at night
    private static Mote New(string sheet, int kinds, Vector2 at, Vector2 speed, float life, float born, int sortingLayer, int order, bool real = false)
    {
        Sprite[] cells = GlowArt.Sheet(sheet);
        if (cells.Length < Across * Lights * kinds || life <= 0f) return null;
        if (shared == null) shared = new GameObject("RhodiolaDrift") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<RhodiolaDrift>();
        Mote mote;
        if (shared.spare.Count > 0)
        {
            mote = shared.spare[shared.spare.Count - 1];
            shared.spare.RemoveAt(shared.spare.Count - 1);
        }
        else mote = new Mote { drawn = GlowArt.Make("Mote", shared.transform, sortingLayer, shared.gameObject.layer) };
        mote.cells = cells;
        mote.at = at;
        mote.speed = speed;
        mote.age = -born;
        mote.life = life;
        mote.drag = mote.slows = mote.sway = 0f;
        mote.petal = false;
        mote.hangs = Hangs;
        mote.ground = float.NegativeInfinity;
        mote.real = real;
        Material look = real ? GlowArt.Bright : GlowArt.Glow;
        if (look != null) mote.drawn.sharedMaterial = look;
        mote.drawn.sortingLayerID = sortingLayer;
        mote.drawn.sortingOrder = order;
        mote.drawn.enabled = false;
        shared.live.Add(mote);
        return mote;
    }

    private void LateUpdate()
    {
        float game = Time.deltaTime, real = GlowArt.RealSeconds;
        if (game <= 0f && real <= 0f) return;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Mote mote = live[i];
            float seconds = mote.real ? real : game;
            mote.age += seconds;
            float moved = Mathf.Clamp(mote.age, 0f, seconds), way = Mathf.Clamp01(mote.age / mote.life);
            mote.speed *= Mathf.Max(0f, 1f - mote.drag * moved);
            mote.at += mote.speed * ((1f - mote.slows * way) * moved);
            // on its ground it lies still, as it came down
            if (mote.at.y <= mote.ground) mote.at.y = mote.ground;
            else if (mote.sway > 0f) mote.phase += mote.sways * moved;
            if (mote.age < mote.life) { Show(mote, way); continue; }
            mote.drawn.enabled = false;
            spare.Add(mote);
            live[i] = live[live.Count - 1];
            live.RemoveAt(live.Count - 1);
        }
    }

    private static void Show(Mote mote, float way)
    {
        int light = Mathf.RoundToInt(Lights * Smooth(way / mote.lightsUp) * Smooth((1f - way) / mote.goesOut));
        mote.drawn.enabled = light > 0;
        if (light <= 0) return;
        Vector2 at = mote.at;
        if (mote.sway > 0f) at.x += mote.sway * Mathf.Sin(mote.phase * 2f * Mathf.PI) * Mathf.Min(1f, 4f * way);
        int kind = mote.petal ? mote.kind + Mathf.FloorToInt(mote.phase * PetalTurns + mote.tumble) % PetalTurns : mote.kind;
        // in quarters of a pixel. & 3 and >> 2 go the right way left of and under the middle of the map too
        int x = Mathf.FloorToInt((at.x - 0.5f) * 4f + 0.5f), y = Mathf.FloorToInt((at.y - 0.5f) * 4f + 0.5f);
        mote.drawn.sprite = mote.cells[(kind * Lights + light - 1) * Across + (x & 3) + 4 * (y & 3)];
        // its cell hangs from its bottom left corner
        mote.drawn.transform.position = new Vector3((x >> 2) - mote.hangs, (y >> 2) - mote.hangs, 0f) / GlowArt.PixelsPerTile;
    }

    private static float Smooth(float z) => Mathf.SmoothStep(0f, 1f, z);
}
