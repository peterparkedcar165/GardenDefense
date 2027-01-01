using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// rings of light that fall down the sunray, hit the ground and spread to the edge of what it burns, with glitter (Tommy, 2027-01-01,
// GD - Sunray Light Prompt: "let's make the rings go down, without expanding, and once they reach the bottom aka the ground, they
// expand outwards", "they will always start at the tip of the sun ray ... they should all begin by spawning at their specific
// checkpoint, but then as the sunray ticks, they only spawn from the top"). in place of the flames at its foot and the drawn rings
// of earlier that day. an object of its own beside the sunray: what is on the ground finishes by itself once the beam is gone.
// the pictures are drawn for each Skill level, so nothing is ever scaled, and everything stands on whole pixels, 64 a tile ("make it
// so that the pixel matches the 64x64 background, so no mixels"). positions are in those pixels
public class SunrayLight : MonoBehaviour
{
    // his numbers (Save 3 of his page), as fields on the Sunray prefab. the glitter's grow with the area, but for the speed down
    [System.Serializable]
    public class Numbers
    {
        [Header("Falling rings")]
        [Tooltip("pixels from one ring to the next")]
        public float distance = 165f;
        [Tooltip("pixels a second they fall. with the distance: 6 land each second")]
        public float speed = 990f;
        [Tooltip("how often the light runs round a falling ring in a second")]
        public float turns = 1.8f;
        [Tooltip("seconds the rings in the air and their glitter take to fade once the Sunray ends, as its beam shrinks")]
        public float airFade = 0.2f;

        [Header("Landing")]
        [Tooltip("seconds a ring takes on the ground, from the impact to gone")]
        public float landing = 0.39f;

        [Header("Glitter of a falling ring")]
        public float fallingASecond = 40f;
        [Tooltip("the oval round the ring it starts on, in pixels across")]
        public Vector2 fallingOval = new Vector2(45f, 30f);
        [Tooltip("the share of big ones")]
        public float fallingBig = 0.35f;
        [Tooltip("pixels a second down")]
        public float fallingSpeed = 445f;
        [Tooltip("pixels a second outwards, from and to")]
        public Vector2 fallingOut = new Vector2(3f, 11f);
        [Tooltip("seconds it lasts, from and to. gone by the time it is at the ground")]
        public Vector2 fallingLife = new Vector2(0.3f, 0.75f);

        [Header("Glitter of a landing")]
        public int landingCount = 18;
        public float landingBig = 0.5f;
        [Tooltip("the oval it starts on, in pixels from the middle")]
        public Vector2 landingFrom = new Vector2(22f, 15f);
        [Tooltip("the edge of what the Sunray burns, in pixels from the middle")]
        public Vector2 landingEdge = new Vector2(46f, 34f);
        [Tooltip("how far of the way to the edge it goes, from and to. over 1 is past it")]
        public Vector2 landingWay = new Vector2(0.94f, 1.3f);
        public Vector2 landingLife = new Vector2(0.35f, 0.65f);
    }

    private const int Frames = 24, Levels = 7;
    // the radius of the area at Skill level 0 and how much it grows a level, in tiles: what the pictures are drawn for
    private const float BaseArea = 0.75f, AreaPerLevel = 0.05f;
    // how far behind the beam's foot the back halves sort, and how far in front of it the near ones, in tiles
    private const float Beside = 0.005f;
    private const int LandingOrder = 0, FallingOrder = 1, GlitterOrder = 2;

    private struct Landing
    {
        public float born;
        public Vector2 at;
        public bool mirrored, late;
    }

    private Numbers numbers;
    private Transform sunray;
    private Transform back, near;
    private int sortingLayer;
    private Sprite[] fallFrames, landFrames;
    private SunGlitter glitter;
    private Vector2 spot;       // where the sunray is, in whole pixels
    private float tip, grown, age, stoppedAt = float.PositiveInfinity;
    private int landed;         // how many rings have reached the ground
    private readonly List<Landing> landings = new List<Landing>();
    private readonly List<SpriteRenderer> backDrawn = new List<SpriteRenderer>(), nearDrawn = new List<SpriteRenderer>();
    private int shown;

    public static int LevelOf(float area) => Mathf.Clamp(Mathf.RoundToInt((area - BaseArea) / AreaPerLevel), 0, Levels - 1);
    public static Sprite[] BeamFrames(float area) => GlowArt.Sheet($"Sunflower/SunrayBeam_L{LevelOf(area)}");

    // the nearest point on the pixel grid
    public static Vector3 OnGrid(Vector3 at) => new Vector3(Mathf.Round(at.x * GlowArt.PixelsPerTile), Mathf.Round(at.y * GlowArt.PixelsPerTile), 0f) / GlowArt.PixelsPerTile
        + new Vector3(0f, 0f, at.z);

    // its pictures loaded ahead, as she casts, so they don't load on the frame the beam appears
    public static void Load(float area)
    {
        BeamFrames(area);
        GlowArt.Sheet($"Sunflower/SunrayFall_L{LevelOf(area)}");
        GlowArt.Sheet($"Sunflower/SunrayLand_L{LevelOf(area)}");
        GlowArt.Sheet("Sunflower/SunGlitter");
    }

    // area: the radius of what it burns, height: how far up the beam goes, in tiles
    public static SunrayLight Begin(Transform sunray, SpriteRenderer beam, Numbers numbers, float area, float height)
    {
        if (beam == null || numbers == null || numbers.distance <= 0f || numbers.speed <= 0f || numbers.landing <= 0f) return null;
        Sprite[] fall = GlowArt.Sheet($"Sunflower/SunrayFall_L{LevelOf(area)}"), land = GlowArt.Sheet($"Sunflower/SunrayLand_L{LevelOf(area)}");
        if (fall.Length < Frames * 2 || land.Length < Frames * 2) return null;

        SunrayLight light = new GameObject("Sunray Light") { layer = beam.gameObject.layer }.AddComponent<SunrayLight>();
        light.numbers = numbers;
        light.sunray = sunray;
        light.fallFrames = fall;
        light.landFrames = land;
        light.tip = height * GlowArt.PixelsPerTile;
        light.grown = area / BaseArea;
        light.sortingLayer = beam.sortingLayerID;
        light.back = light.Group("Behind the beam", Beside, beam);
        light.near = light.Group("Over the beam", -Beside, beam);
        light.glitter = new SunGlitter(Vector2.zero, light.back, GlitterOrder, light.near, GlitterOrder, light.sortingLayer, light.gameObject.layer);
        light.Follow();
        light.Show(0f);
        return light;
    }

    // the whole set sorts at the beam's foot, so a plant standing in front of the foot is in front of all of it
    private Transform Group(string name, float higher, SpriteRenderer beam)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, higher, 0f);
        SortingGroup group = go.AddComponent<SortingGroup>();
        group.sortingLayerID = beam.sortingLayerID;
        group.sortingOrder = beam.sortingOrder;
        return go.transform;
    }

    // the Sunray ended. the rings in the air fade with the beam, the ones on the ground finish (a proposal of the prompt)
    public void Stop() => stoppedAt = Mathf.Min(stoppedAt, age);

    // on game time, after the sunray has moved. the rings stay centred on a beam that homes, a landing stays where it hit
    private void LateUpdate()
    {
        age += Time.deltaTime;
        Follow();
        Show(Time.deltaTime);
        if (age >= stoppedAt + numbers.airFade && landings.Count == 0 && glitter.Count == 0) Destroy(gameObject);
    }

    private void Follow()
    {
        if (sunray == null) return;
        Vector3 at = OnGrid(sunray.position);
        transform.position = new Vector3(at.x, at.y, 0f);
        spot = new Vector2(Mathf.Round(at.x * GlowArt.PixelsPerTile), Mathf.Round(at.y * GlowArt.PixelsPerTile));
    }

    private void Show(float seconds)
    {
        int before = shown;
        shown = 0;
        float air = age <= stoppedAt ? 1f : numbers.airFade > 0f ? Mathf.Clamp01(1f - (age - stoppedAt) / numbers.airFade) : 0f;
        glitter.Tick(seconds, air);

        // ring n starts n distances over the ground and all fall at one speed, so each one's place follows from the time alone
        for (; landed * numbers.distance <= numbers.speed * age; landed++) Land(landed * numbers.distance / numbers.speed);
        for (int i = landings.Count - 1; i >= 0; i--)
        {
            Landing ring = landings[i];
            int frame = (int)(Frames * (age - ring.born) / numbers.landing);
            if (frame >= Frames || (ring.late && air <= 0f)) { landings.RemoveAt(i); continue; }
            Draw(landFrames, Mathf.Max(0, frame), ring.at, ring.mirrored, ring.late ? air : 1f, LandingOrder);
        }

        // along the whole beam from the start, and after that a new one only ever comes in at its tip. only what the camera sees
        if (air > 0f)
        {
            Camera view = Camera.main;
            float top = view != null ? (view.transform.position.y + view.orthographicSize + 1f) * GlowArt.PixelsPerTile - spot.y : tip;
            float bottom = view != null ? (view.transform.position.y - view.orthographicSize - 1f) * GlowArt.PixelsPerTile - spot.y : 0f;
            for (int ring = landed; ; ring++)
            {
                float height = ring * numbers.distance - numbers.speed * age;
                if (height > tip || height > top) break;
                if (height < bottom) continue;
                // it gets to the ground on the frame the landing starts with
                float turn = -height / numbers.speed * numbers.turns;
                int frame = Mathf.Min(Frames - 1, (int)(Frames * (turn - Mathf.Floor(turn))));
                Draw(fallFrames, frame, spot + new Vector2(0f, Mathf.Round(height)), ring % 2 == 1, air, FallingOrder);
                if (age <= stoppedAt) Shed(ring, height, seconds);
            }
        }
        for (int i = shown; i < before; i++) backDrawn[i].enabled = nearDrawn[i].enabled = false;
    }

    private void Land(float born)
    {
        bool late = born > stoppedAt;
        landings.Add(new Landing { born = born, at = spot, mirrored = landed % 2 == 1, late = late });
        if (late) return;
        for (int i = 0; i < numbers.landingCount; i++)
        {
            float angle = Random.value * Mathf.PI * 2f, life = Random.Range(numbers.landingLife.x, numbers.landingLife.y);
            Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 from = Vector2.Scale(way, numbers.landingFrom) * grown, edge = Vector2.Scale(way, numbers.landingEdge) * grown;
            Vector2 move = (edge - from) * Random.Range(numbers.landingWay.x, numbers.landingWay.y);
            glitter.Add(spot + from, move / Mathf.Max(0.01f, life), life, i < numbers.landingCount * numbers.landingBig, way.y < 0f);
        }
    }

    // the glitter a falling ring leaves behind in this time. each ring starts at another part of its next sparkle
    private void Shed(int ring, float height, float seconds)
    {
        float part = ring * 0.618f % 1f;
        int due = Mathf.FloorToInt(numbers.fallingASecond * age + part) - Mathf.FloorToInt(numbers.fallingASecond * (age - seconds) + part);
        for (; due > 0; due--)
        {
            float angle = Random.value * Mathf.PI * 2f, from = height + Random.value * seconds * numbers.speed;
            Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float life = Mathf.Min(Random.Range(numbers.fallingLife.x, numbers.fallingLife.y), from / Mathf.Max(1f, numbers.fallingSpeed));
            glitter.Add(spot + new Vector2(0f, from) + Vector2.Scale(way, numbers.fallingOval) * (0.5f * grown),
                way * (Random.Range(numbers.fallingOut.x, numbers.fallingOut.y) * grown) + Vector2.down * numbers.fallingSpeed,
                life, Random.value < numbers.fallingBig, way.y < 0f, fades: true);
        }
    }

    // both pictures of one ring: the first 24 frames of a sheet go behind the beam, the other 24 over it
    private void Draw(Sprite[] sheet, int frame, Vector2 at, bool mirrored, float strength, int order)
    {
        if (shown == backDrawn.Count)
        {
            backDrawn.Add(GlowArt.Make("Ring", back, sortingLayer, gameObject.layer));
            nearDrawn.Add(GlowArt.Make("Ring", near, sortingLayer, gameObject.layer));
        }
        Put(backDrawn[shown], back, sheet[frame], at, mirrored, strength, order);
        Put(nearDrawn[shown], near, sheet[Frames + frame], at, mirrored, strength, order);
        shown++;
    }

    private static void Put(SpriteRenderer drawn, Transform group, Sprite sprite, Vector2 at, bool mirrored, float strength, int order)
    {
        drawn.sprite = sprite;
        drawn.flipX = mirrored;
        drawn.color = new Color(1f, 1f, 1f, strength);
        drawn.sortingOrder = order;
        drawn.transform.localPosition = (Vector3)(at / GlowArt.PixelsPerTile) - group.position;
        drawn.enabled = true;
    }
}
