using System.Collections.Generic;
using UnityEngine;

// what Rhodiola's skill looks like on a plant it brings back (Tommy, 2027-01-01, GD - Rhodiola Revive Prompt, in place of a beam drawn
// at 2.5 times its size and the glitter off its sides): light comes down from the sky, a blossom of light opens on the ground with
// flowers round it, the plant forms out of light, and sparkles rise and petals fall. only for the eye: the plant is alive at once.
// all of it goes by one clock, on real time, so game speed doesn't hurry it, and stands still while the game is paused (Tommy's rule
// for the old beam). it stays bright at night. the light is worked out for every game pixel by its shaders (PixelLight), and all of it
// is placed from one game pixel, 4 over the plant's feet. one object for each plant, kept and used again (Verdant Resurgence brings
// back up to nine at once)
public class RhodiolaRevive : MonoBehaviour
{
    private const float OverFeet = 4f;

    // in seconds since the cast. the light from the sky and the blossom, the ring as the plant is back, and the copy of the plant, which
    // stays as long as the light behind it does, so that never covers the plant
    private const float LightEnds = 1.17f, RingFrom = 0.31f, RingEnds = 0.7f;
    private const float PetalsAt = 0.075f, SparklesFrom = 0.04f, SparklesEnd = 0.94f, FlowerFades = 0.45f;

    // in game pixels: the square of each light, and the pixel of it that lies on the middle one
    private static readonly Vector2 BlossomSize = new Vector2(111f, 63f), BlossomFrom = new Vector2(55f, 31f);
    private static readonly Vector2 RingSize = new Vector2(153f, 79f), RingMiddle = new Vector2(76f, 39f);
    private const float SkyWide = 67f, SkyMiddle = 33f, SkyUnder = 20f, SkyPastTop = 64f;
    private const float SkyBehind = 1f, SkyOver = 0.35f;
    // the copy reaches this far out of the plant's picture on every side
    private const int FormRoom = 2;

    private const int Petals = 34;
    private const float SparklesASecond = 44f, OvalWide = 35f, OvalFlat = 0.42f, FarHalf = 0.05f;

    // on the ground over the regeneration's blossom (BurgeonBlossom, 21), and the rest in the air over plants, insects and tree tops
    // and under the weather, as the old beam was (the prompt's proposal)
    private const string GroundLayer = "Non-Colliders_Ground", AirLayer = "Non-Colliders_Air";
    private const int BlossomOrder = 22, RingOrder = 23, FlowersBehind = 24;
    private const int SkyBehindOrder = 100, SparklesBehind = 101, PlantOrder = 102, HeldOrder = 103, SkyOverOrder = 104, FlowersFront = 105, DriftFront = 106;

    // the flowers round it, always the same. x: game pixels from the plant's middle. up: from its feet, where 1 is the first pixel over
    // them. opens, fades: seconds since the cast
    private readonly struct Flower
    {
        public readonly int x, up;
        public readonly float opens, fades;
        public readonly bool big, behind;

        public Flower(int x, int up, float opens, float fades, bool big, bool behind)
        {
            this.x = x;
            this.up = up;
            this.opens = opens;
            this.fades = fades;
            this.big = big;
            this.behind = behind;
        }
    }

    private static readonly Flower[] Flowers =
    {
        new Flower(24, -3, 0.41f, 2.09f, true, false),
        new Flower(-26, 0, 0.20f, 1.92f, false, false),
        new Flower(17, 13, 0.43f, 2.10f, false, true),
        new Flower(5, -11, 0.45f, 2.12f, true, false),
        new Flower(-31, 13, 0.52f, 2.18f, false, true),
        new Flower(26, 4, 0.30f, 2.00f, true, true),
        new Flower(-22, -7, 0.25f, 1.96f, true, false),
        new Flower(1, 20, 0.41f, 2.09f, true, true),
        new Flower(25, -9, 0.52f, 2.18f, true, false),
        new Flower(-37, 5, 0.23f, 1.94f, true, true),
        new Flower(32, 13, 0.33f, 2.03f, true, true),
        new Flower(-8, -14, 0.29f, 1.99f, false, false),
        new Flower(-19, 16, 0.41f, 2.09f, true, true),
        new Flower(30, -1, 0.47f, 2.14f, false, false),
        new Flower(-28, -3, 0.26f, 1.97f, true, false),
    };
    // a flower opens through these pictures of its sheet: a dot, a sprout, a bud, then itself
    private const string FlowerSheet = "Rhodiola/RhodiolaReviveFlowers";
    private const int Dot = 0, Sprout = 1, Bud = 2, BigFlower = 3, SmallFlower = 4;
    private const float SproutAt = 0.05f, BudAt = 0.1f, FlowerAt = 0.18f;

    private static readonly int FromId = Shader.PropertyToID("_From"), CellId = Shader.PropertyToID("_Cell"), SheetId = Shader.PropertyToID("_Sheet");
    private static Material lightLook, formLook;
    private static readonly List<RhodiolaRevive> spare = new List<RhodiolaRevive>();

    private PixelLight _blossom, _ring, _skyBehind, _skyOver, _plantForm, _heldForm;
    private readonly SpriteRenderer[] _flowers = new SpriteRenderer[Flowers.Length];
    private Sprite[] _flowerPictures;
    private int _ground, _air;

    private float _time, _sparklesDue;
    private bool _petalsOut;
    private Vector2 _middle;
    // the plant, as long as it is forming, and what draws it: its body, and what it holds (the Sunflower's book)
    private Plant _plant;
    private SpriteRenderer _body, _held;

    // its pictures, so the first one of a level doesn't wait for them
    public static void Load()
    {
        if (lightLook == null) lightLook = Resources.Load<Material>("RhodiolaReviveLight");
        if (formLook == null) formLook = Resources.Load<Material>("RhodiolaReviveForm");
        GlowArt.Sheet(FlowerSheet);
    }

    // revived: the plant that was just brought back, standing on its tile
    public static void Play(Plant revived)
    {
        if (revived == null) return;
        Load();
        if (lightLook == null || formLook == null) return;
        RhodiolaRevive revive = null;
        // the ones of a level that is gone went with it
        while (spare.Count > 0 && revive == null)
        {
            revive = spare[spare.Count - 1];
            spare.RemoveAt(spare.Count - 1);
        }
        if (revive == null)
        {
            revive = new GameObject("RhodiolaRevive") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<RhodiolaRevive>();
            revive.Build();
        }
        revive.Begin(revived);
    }

    private void Build()
    {
        _ground = SortingLayer.NameToID(GroundLayer);
        _air = SortingLayer.NameToID(AirLayer);
        _blossom = new PixelLight("Blossom", transform, lightLook, _ground, BlossomOrder);
        _ring = new PixelLight("Ring", transform, lightLook, _ground, RingOrder);
        _skyBehind = new PixelLight("SkyBehind", transform, lightLook, _air, SkyBehindOrder);
        _skyOver = new PixelLight("SkyOver", transform, lightLook, _air, SkyOverOrder);
        _plantForm = new PixelLight("Plant", transform, formLook, _air, PlantOrder);
        _heldForm = new PixelLight("Held", transform, formLook, _air, HeldOrder);
        _flowerPictures = GlowArt.Sheet(FlowerSheet);
        for (int i = 0; i < _flowers.Length; i++)
        {
            bool behind = Flowers[i].behind;
            _flowers[i] = GlowArt.Make("Flower", transform, behind ? _ground : _air, gameObject.layer, GlowArt.Bright);
            _flowers[i].sortingOrder = behind ? FlowersBehind : FlowersFront;
            _flowers[i].enabled = false;
        }
    }

    private void Begin(Plant revived)
    {
        enabled = true;
        _time = 0f;
        _sparklesDue = 0f;
        _petalsOut = false;
        Vector2 feet = revived.Feet * GlowArt.PixelsPerTile;
        _middle = new Vector2(Mathf.Floor(feet.x), Mathf.Floor(feet.y + OverFeet));
        _plant = revived;
        _body = revived.MainRenderer;
        _held = revived.HeldRenderer;
        // it isn't drawn itself until its copy is done. nothing else of it changes: its clicks, its bar and its attacks are as ever
        if (_body != null) _body.forceRenderingOff = true;
        if (_held != null) _held.forceRenderingOff = true;
    }

    // after the plant's animation has picked this frame's picture
    private void LateUpdate()
    {
        float before = _time;
        _time += GlowArt.RealSeconds;

        Light(_blossom, _time < LightEnds, BlossomSize, BlossomFrom, 0f, 0f, 1f);
        Light(_ring, _time >= RingFrom && _time < RingEnds, RingSize, RingMiddle, 1f, 0f, 1f);
        float top = Top();
        Vector2 sky = new Vector2(SkyWide, Mathf.Max(SkyUnder * 2f, SkyUnder + top + SkyPastTop)), from = new Vector2(SkyMiddle, SkyUnder);
        Light(_skyBehind, _time < LightEnds, sky, from, 2f, top, SkyBehind);
        Light(_skyOver, _time < LightEnds, sky, from, 2f, top, SkyOver);

        if (_plant == null || !_plant.IsAlive || _time >= LightEnds) PlantIsBack();
        else Form();
        Drift(before);
        bool flowers = ShowFlowers();
        if (_time < LightEnds || flowers) return;
        enabled = false;
        spare.Add(this);
    }

    private void Light(PixelLight light, bool on, Vector2 size, Vector2 from, float kind, float top, float share)
    {
        if (!on) { light.drawn.enabled = false; return; }
        light.look.SetVector(FromId, new Vector4(from.x, from.y, top, share));
        light.Draw(_middle - from, size, kind, _time);
    }

    // how many game pixels the top of the camera is over the middle one
    private float Top()
    {
        Camera cam = Camera.main;
        return cam == null ? 1280f : Mathf.Ceil((cam.transform.position.y + cam.orthographicSize) * GlowArt.PixelsPerTile - _middle.y);
    }

    // ---------- the plant out of light ----------

    private void Form()
    {
        Vector3 corner = Copy(_plantForm, _body, default, 0f);
        Copy(_heldForm, _held, corner, _body != null && _body.sprite != null ? _body.sprite.rect.height : 0f);
    }

    // the picture this shows right now, on a square a little wider than it, as big and as far to either side as it is drawn. bodyCorner,
    // bodyHigh: the plant's own, which what it holds grows along with. gives back where the picture's bottom left corner is
    private Vector3 Copy(PixelLight form, SpriteRenderer drawn, Vector3 bodyCorner, float bodyHigh)
    {
        Sprite sprite = drawn != null && drawn.enabled && drawn.gameObject.activeInHierarchy ? drawn.sprite : null;
        if (sprite == null) { form.drawn.enabled = false; return bodyCorner; }
        Rect cell = sprite.rect;
        Vector2 size = drawn.transform.lossyScale;
        bool mirrored = drawn.flipX != size.x < 0f;
        // how far one pixel of it goes in the world
        Vector2 pixel = new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y)) / sprite.pixelsPerUnit;
        float left = mirrored ? cell.width - sprite.pivot.x : sprite.pivot.x;
        Vector3 corner = drawn.transform.position - new Vector3(left * pixel.x, sprite.pivot.y * pixel.y, 0f);
        Vector2 off = Vector2.zero;
        float high = cell.height;
        if (bodyHigh > 0f)
        {
            off = new Vector2(Mathf.Round((corner.x - bodyCorner.x) / pixel.x), Mathf.Round((corner.y - bodyCorner.y) / pixel.y));
            high = bodyHigh;
        }

        form.look.SetTexture(SheetId, sprite.texture);
        form.look.SetVector(CellId, new Vector4(cell.x, cell.y, cell.width, cell.height));
        form.look.SetVector(FromId, new Vector4(off.x, off.y, high, 0f));
        form.drawn.color = drawn.color;
        Vector2 across = new Vector2(cell.width + FormRoom * 2, cell.height + FormRoom * 2);
        form.Place(corner - new Vector3(FormRoom * pixel.x, FormRoom * pixel.y, 0f), across * pixel, across, mirrored ? 1f : 0f, _time);
        return corner;
    }

    // its copy goes and it is drawn itself again: its light is gone, or it died or was uprooted meanwhile
    private void PlantIsBack()
    {
        _plantForm.drawn.enabled = _heldForm.drawn.enabled = false;
        if (_body != null) _body.forceRenderingOff = false;
        if (_held != null) _held.forceRenderingOff = false;
        _plant = null;
        _body = _held = null;
    }

    // ---------- petals, sparkles and flowers ----------

    private void Drift(float before)
    {
        Vector2 middle = _middle + new Vector2(0.5f, 0.5f);
        if (!_petalsOut && _time >= PetalsAt)
        {
            _petalsOut = true;
            for (int i = 0; i < Petals; i++)
                RhodiolaDrift.Fall(middle + new Vector2(Random.Range(-33f, 33f), Random.Range(42f, 142f)), Random.Range(26f, 52f), Random.Range(1.1f, 2.4f),
                    Random.Range(0f, 0.5f), middle.y + Random.Range(-8f, 8f), _air, DriftFront);
        }

        _sparklesDue += SparklesASecond * Mathf.Max(0f, Mathf.Min(_time, SparklesEnd) - Mathf.Max(before, SparklesFrom));
        for (; _sparklesDue >= 1f; _sparklesDue -= 1f)
        {
            float a = Random.value * 2f * Mathf.PI, r = Mathf.Sqrt(Random.value), up = r * Mathf.Sin(a), pick = Random.value;
            RhodiolaDrift.Rising kind = pick < 0.25f ? RhodiolaDrift.Rising.Star : pick < 0.65f ? RhodiolaDrift.Rising.Big : RhodiolaDrift.Rising.Small;
            RhodiolaDrift.Soar(kind, middle + new Vector2(OvalWide * r * Mathf.Cos(a), OvalWide * OvalFlat * up), Random.Range(26f, 72f), Random.Range(0.6f, 1.4f),
                _air, up > FarHalf ? SparklesBehind : DriftFront);
        }
    }

    // gives back whether any is still to come or to fade
    private bool ShowFlowers()
    {
        bool any = false;
        for (int i = 0; i < _flowers.Length; i++)
        {
            Flower flower = Flowers[i];
            SpriteRenderer drawn = _flowers[i];
            float since = _time - flower.opens, left = 1f - Mathf.Clamp01((_time - flower.fades) / FlowerFades);
            any |= left > 0f;
            drawn.enabled = since >= 0f && left > 0f && _flowerPictures.Length > SmallFlower;
            if (!drawn.enabled) continue;
            drawn.sprite = _flowerPictures[since < SproutAt ? Dot : since < BudAt ? Sprout : since < FlowerAt ? Bud : flower.big ? BigFlower : SmallFlower];
            drawn.color = new Color(1f, 1f, 1f, left);
            // the middle pixel is the fifth over the feet
            drawn.transform.position = GlowArt.PixelMiddle(_middle + new Vector2(flower.x, flower.up - OverFeet - 1f));
        }
        return any;
    }

    private void OnDestroy()
    {
        foreach (PixelLight light in new[] { _blossom, _ring, _skyBehind, _skyOver, _plantForm, _heldForm }) light?.Gone();
    }
}
