using System.Collections.Generic;
using UnityEngine;

// the small lights that drift off Rhodiola's (Tommy, 2027-01-01): the sparkles behind her life mote (GD - Rhodiola Life Mote Prompt: "i
// wish the trailing sparkles would move more smoothly") and the sparkles and petals that rise off a blossom of Rejuvenating Burgeon
// (GD - Rhodiola Regeneration Prompt: "a mix of sparklers and petals"). one that is between two pixels has its light drawn over both,
// a quarter of a pixel at a time, so it glides and still every pixel is on the 64 a tile grid. one shared place for all of them, in
// the world: what makes one only says where and how fast it starts ("make sure that the particles are independent of the actual life
// mote"), and from then on it keeps its own speed and lives out its own time, whatever becomes of the mote, the plant or her. on
// game time
public class RhodiolaDrift : MonoBehaviour
{
    // what rises off a blossom, in the order of its sheet. a petal has four pictures, it tumbles through them
    public enum Rising { Big, Small, Petal }
    private const int PetalTurns = 4;

    // a sheet: a column for every quarter of a pixel it can be off (4 across, 4 up), and ten rows for each kind in it, one for how
    // bright it is, the faintest on top
    private const int Across = 16, Lights = 10;
    private const string TrailSheet = "Rhodiola/RhodiolaTrailSparkle", RisingSheet = "Rhodiola/RhodiolaRegenDrift";

    // how long one takes to light up and to go out again, as shares of its life
    private const float TrailLightsUp = 0.18f, TrailGoesOut = 0.6f, RisingLightsUp = 0.2f, RisingGoesOut = 0.5f;
    // the trail's lose this share of their speed a second, the rising ones this much of it by the end of their life
    private const float TrailDrag = 2.2f, RisingSlows = 0.35f;
    // the rising ones sway this many game pixels left and right, so many times a second
    private const float Sway = 2.5f, SwaysMin = 0.56f, SwaysMax = 1.12f;

    // at and speed in game pixels, in the world. phase: how far through its sway it is, in turns
    private class Mote
    {
        public SpriteRenderer drawn;
        public Sprite[] cells;
        public Vector2 at, speed;
        public float age, life, drag, slows, lightsUp, goesOut, sway, phase, sways, tumble;
        public int kind;
        public bool petal;
    }

    private static RhodiolaDrift shared;
    private readonly List<Mote> live = new List<Mote>(), spare = new List<Mote>();

    // its pictures, so the first one of a level doesn't wait for them
    public static void Load()
    {
        GlowArt.Sheet(TrailSheet);
        GlowArt.Sheet(RisingSheet);
    }

    // one of the life mote's trail. at: game pixels, in the world. speed: game pixels a second. born: how many seconds into this frame
    // it starts, so it has only the rest of the frame behind it when it is first drawn
    public static void Trail(Vector2 at, Vector2 speed, float life, bool big, float born, int sortingLayer, int order)
    {
        Mote mote = New(TrailSheet, 2, at, speed, life, born, sortingLayer, order);
        if (mote == null) return;
        mote.kind = big ? 0 : 1;
        mote.petal = false;
        mote.drag = TrailDrag;
        mote.slows = mote.sway = 0f;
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
        mote.drag = 0f;
        mote.slows = RisingSlows;
        mote.sway = Sway;
        mote.phase = Random.value;
        mote.sways = Random.Range(SwaysMin, SwaysMax);
        mote.tumble = Random.Range(0f, PetalTurns);
        mote.lightsUp = RisingLightsUp;
        mote.goesOut = RisingGoesOut;
    }

    private static Mote New(string sheet, int kinds, Vector2 at, Vector2 speed, float life, float born, int sortingLayer, int order)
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
        mote.drawn.sortingLayerID = sortingLayer;
        mote.drawn.sortingOrder = order;
        mote.drawn.enabled = false;
        shared.live.Add(mote);
        return mote;
    }

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Mote mote = live[i];
            mote.age += seconds;
            float moved = Mathf.Clamp(mote.age, 0f, seconds), way = Mathf.Clamp01(mote.age / mote.life);
            mote.speed *= Mathf.Max(0f, 1f - mote.drag * moved);
            mote.at += mote.speed * ((1f - mote.slows * way) * moved);
            if (mote.sway > 0f) mote.phase += mote.sways * moved;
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
        mote.drawn.transform.position = new Vector3((x >> 2) - 1, (y >> 2) - 1, 0f) / GlowArt.PixelsPerTile;
    }

    private static float Smooth(float z) => Mathf.SmoothStep(0f, 1f, z);
}
