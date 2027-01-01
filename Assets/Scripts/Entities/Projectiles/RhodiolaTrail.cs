using System.Collections.Generic;
using UnityEngine;

// the sparkles behind Rhodiola's life mote (Tommy, 2027-01-01, GD - Rhodiola Life Mote Prompt: "i wish the trailing sparkles would
// move more smoothly"). one that is between two pixels has its light drawn over both, a quarter of a pixel at a time, so it glides
// and still every pixel is on the 64 a tile grid. one shared place for all of them, in the world: the mote only says where and how
// fast a new one starts ("make sure that the particles are independent of the actual life mote"), and from then on it keeps its own
// speed and lives out its own time, whatever becomes of the mote or of her. on game time
public class RhodiolaTrail : MonoBehaviour
{
    // its sheet: a column for every quarter of a pixel it can be off (4 across, 4 up), a row for how bright it is, the 10 big ones
    // over the 10 small ones, the faintest on top
    private const int Across = 16, Lights = 10;
    private const float Drag = 2.2f;
    // the share of its life it takes to light up, and to go out at the end of it
    private const float LightsUp = 0.18f, GoesOut = 0.6f;

    // at and speed in game pixels, in the world
    private class Sparkle
    {
        public SpriteRenderer drawn;
        public Vector2 at, speed;
        public float age, life;
        public bool big;
    }

    private static RhodiolaTrail shared;
    private Sprite[] cells;
    private readonly List<Sparkle> live = new List<Sparkle>(), spare = new List<Sparkle>();

    // at: game pixels, in the world. speed: game pixels a second. born: how many seconds into this frame it starts, so it has only
    // the rest of the frame behind it when it is first drawn
    public static void Add(Vector2 at, Vector2 speed, float life, bool big, float born, int sortingLayer, int order)
    {
        if (shared == null)
        {
            shared = new GameObject("RhodiolaTrail") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<RhodiolaTrail>();
            shared.cells = GlowArt.Sheet("Rhodiola/RhodiolaTrailSparkle");
        }
        if (shared.cells.Length < Across * Lights * 2 || life <= 0f) return;
        Sparkle sparkle;
        if (shared.spare.Count > 0)
        {
            sparkle = shared.spare[shared.spare.Count - 1];
            shared.spare.RemoveAt(shared.spare.Count - 1);
        }
        else sparkle = new Sparkle { drawn = GlowArt.Make("Sparkle", shared.transform, sortingLayer, shared.gameObject.layer) };
        sparkle.at = at;
        sparkle.speed = speed;
        sparkle.age = -born;
        sparkle.life = life;
        sparkle.big = big;
        sparkle.drawn.sortingLayerID = sortingLayer;
        sparkle.drawn.sortingOrder = order;
        sparkle.drawn.enabled = false;
        shared.live.Add(sparkle);
    }

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Sparkle sparkle = live[i];
            sparkle.age += seconds;
            float moved = Mathf.Clamp(sparkle.age, 0f, seconds);
            sparkle.speed *= Mathf.Max(0f, 1f - Drag * moved);
            sparkle.at += sparkle.speed * moved;
            if (sparkle.age < sparkle.life) { Show(sparkle); continue; }
            sparkle.drawn.enabled = false;
            spare.Add(sparkle);
            live[i] = live[live.Count - 1];
            live.RemoveAt(live.Count - 1);
        }
    }

    private void Show(Sparkle sparkle)
    {
        float way = Mathf.Clamp01(sparkle.age / sparkle.life);
        int light = Mathf.RoundToInt(Lights * Smooth(way / LightsUp) * Smooth((1f - way) / GoesOut));
        sparkle.drawn.enabled = light > 0;
        if (light <= 0) return;
        // in quarters of a pixel. & 3 and >> 2 go the right way left of and under the middle of the map too
        int x = Mathf.FloorToInt((sparkle.at.x - 0.5f) * 4f + 0.5f), y = Mathf.FloorToInt((sparkle.at.y - 0.5f) * 4f + 0.5f);
        int row = sparkle.big ? light - 1 : light - 1 + Lights;
        sparkle.drawn.sprite = cells[row * Across + (x & 3) + 4 * (y & 3)];
        // its cell hangs from its bottom left corner
        sparkle.drawn.transform.position = new Vector3((x >> 2) - 1, (y >> 2) - 1, 0f) / GlowArt.PixelsPerTile;
    }

    private static float Smooth(float z) => Mathf.SmoothStep(0f, 1f, z);
}
