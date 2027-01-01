using UnityEngine;

// Rhodiola's heal ray (Tommy, 2027-01-01, GD - Rhodiola Healing Beam Prompt: "a sort of circle that appears on the tip of her wand, and
// then the healing laser beam that wiggles and moves towards her target, and another impact circle for the healing"; a spiral and a
// beam of pictures before). while she channels into an ally a circle opens at the point of the crystal on her staff, then two
// threads of light shoot from there to the middle of the ally's body, a circle opens on it, and rings open there as long as she
// heals. when the heal ends the last light runs over to the ally and both circles shut. all on game time.
// the beam and the circles are worked out for every game pixel by their shader (RhodiolaHealLight), each on a flat quad that is never
// turned; the rings and the sparkles are in the world and on their own once they are out (RhodiolaLights). it follows the crystal
// every frame, wherever her animation has it, over her and the plants on her sorting layer. not parented to her, so nothing that
// looks through her children finds it; it goes when she does
public class RhodiolaHealRay : MonoBehaviour
{
    // the circle on her staff opens, then the beam shoots out. LeadSeconds: how long after Begin it reaches the ally
    private const float StaffOpens = 1.24f, ShootSeconds = 0.05f;
    public const float LeadSeconds = StaffOpens + ShootSeconds;
    private const float AllyOpens = 0.25f;
    // the end: the last light runs to the ally, and the circles wait a little and shut
    private const float TailSeconds = 0.28f, ShutSeconds = 0.35f, StaffWaits = 0.1f, AllyWaits = 0.25f;

    private const float RingsASecond = 1.5f, RingSeconds = 0.55f;
    private const float BeamSparksASecond = 16f, RisingSparksASecond = 4f;

    // over her own sprite's order
    private const int AllyCircleAbove = 4, BeamAbove = 5, RingsAbove = 6, StaffCircleAbove = 7, SparksAbove = 8;

    // in game pixels: room round the beam for its wave and its glow, and a circle's quad with the circle in its middle pixel
    private const int BeamRoom = 14, CircleSize = 33;

    private static readonly int QuadId = Shader.PropertyToID("_Quad"), EndsId = Shader.PropertyToID("_Ends"), LitId = Shader.PropertyToID("_Lit");
    private static Material lightLook;
    private static Sprite flat;

    // one piece of its light: a flat square stretched over whole game pixels, with its own copy of the material for its numbers
    private class Quad
    {
        public readonly SpriteRenderer drawn;
        private readonly Material look;

        public Quad(string name, Transform group, int sortingLayer, int order)
        {
            drawn = new GameObject(name) { layer = group.gameObject.layer }.AddComponent<SpriteRenderer>();
            drawn.transform.SetParent(group, false);
            look = new Material(lightLook) { name = name };
            drawn.sprite = flat;
            drawn.sharedMaterial = look;
            drawn.sortingLayerID = sortingLayer;
            drawn.sortingOrder = order;
            drawn.enabled = false;
        }

        // corner: its bottom left, in game pixels in the world. ends is counted from there
        public void Draw(Vector2 corner, Vector2 size, float side, float seconds, Vector4 ends, Vector4 lit)
        {
            drawn.transform.position = corner / GlowArt.PixelsPerTile;
            drawn.transform.localScale = new Vector3(size.x / GlowArt.PixelsPerTile, size.y / GlowArt.PixelsPerTile, 1f);
            look.SetVector(QuadId, new Vector4(size.x, size.y, side, seconds));
            look.SetVector(EndsId, ends);
            look.SetVector(LitId, lit);
            drawn.enabled = true;
        }

        public void Gone() => Destroy(look);
    }

    // a circle that stays: it opens from as wide as it is, waits, and shuts from as wide as it got
    private class Circle
    {
        private readonly Quad quad;
        private readonly float side, opens;
        private readonly bool eased;
        private float from, age;
        private bool open;
        public float wide;

        // side: 1 on her staff, -1 on the ally (they turn opposite ways). eased: it opens fast at first
        public Circle(Quad quad, float side, float opens, bool eased)
        {
            this.quad = quad;
            this.side = side;
            this.opens = opens;
            this.eased = eased;
        }

        public void Open() { open = true; from = wide; age = 0f; }
        public void Shut(float waits) { open = false; from = wide; age = -waits; }
        public void Gone() { open = false; from = wide = 0f; quad.drawn.enabled = false; }

        public void Tick(float seconds)
        {
            age += seconds;
            float z = Mathf.Clamp01(age / (open ? opens : ShutSeconds));
            if (open && eased) z = 1f - (1f - z) * (1f - z);
            wide = Mathf.Lerp(from, open ? 1f : 0f, z);
        }

        // place: game pixels, in the world. its middle is the middle of the pixel that is in
        public void Draw(Vector2 place, float seconds)
        {
            if (wide <= 0f) { quad.drawn.enabled = false; return; }
            Vector2 corner = new Vector2(Mathf.Floor(place.x), Mathf.Floor(place.y)) - Vector2.one * (CircleSize / 2);
            float middle = CircleSize * 0.5f;
            quad.Draw(corner, Vector2.one * CircleSize, side, seconds, new Vector4(middle, middle), new Vector4(wide, 0f));
        }
    }

    private Component _owner;
    private System.Func<Vector3> _origin;
    private int _layer, _order;
    // none where a beam starts from a plant (Widespread Bloom's, from the one she heals on to the next): that one shoots at Begin
    private Circle _staffCircle;
    private Circle _allyCircle;
    private Quad _beam;

    // seconds since this heal's light began, what all of it moves by
    private float _clock;
    private Entity _target;
    // from Begin to Stop. _healAge: seconds since Begin
    private bool _healing, _shot;
    private float _healAge;
    // the beam, from when it leaves until its last light is over. _tailAge: seconds since Stop
    private bool _beamOn, _ending, _arrived;
    private float _beamAge, _tailAge;
    // the ally the beam and its circle are on, and where that is, or was once it's gone
    private Entity _lit;
    private Vector3 _litPoint;
    private float _ringsDue, _beamSparksDue, _risingDue;

    // told as its beam shoots out and as it begins to end: her heal sound is the beam's (Rhodiola.HealRay)
    public System.Action BeamOut, BeamFades;

    private static bool Load()
    {
        if (lightLook == null) lightLook = Resources.Load<Material>("RhodiolaHealLight");
        if (flat == null)
        {
            Texture2D white = Texture2D.whiteTexture;
            flat = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), Vector2.zero, white.width, 0, SpriteMeshType.FullRect);
            flat.name = "RhodiolaHealLight";
        }
        return lightLook != null;
    }

    // owner: who it belongs to (it goes when they do). look: the sprite it's drawn over. origin: where the ray leaves her, asked every
    // frame. circle: false for the beam alone, with no circle where it starts. null when its light isn't there
    public static RhodiolaHealRay Create(Component owner, SpriteRenderer look, System.Func<Vector3> origin, bool circle = true)
    {
        if (!Load()) return null;
        GameObject go = new GameObject("RhodiolaHealRay") { layer = LayerMask.NameToLayer("Ignore Raycast") };
        RhodiolaHealRay ray = go.AddComponent<RhodiolaHealRay>();
        ray._owner = owner;
        ray._origin = origin;
        ray._layer = look != null ? look.sortingLayerID : 0;
        ray._order = look != null ? look.sortingOrder : 0;
        if (circle) ray._staffCircle = new Circle(ray.NewQuad("StaffCircle", StaffCircleAbove), 1f, StaffOpens, true);
        ray._allyCircle = new Circle(ray.NewQuad("AllyCircle", AllyCircleAbove), -1f, AllyOpens, false);
        ray._beam = ray.NewQuad("HealBeam", BeamAbove);
        return ray;
    }

    private readonly System.Collections.Generic.List<Quad> _quads = new System.Collections.Generic.List<Quad>();

    private Quad NewQuad(string name, int above)
    {
        Quad quad = new Quad(name, transform, _layer, _order + above);
        _quads.Add(quad);
        return quad;
    }

    private void OnDestroy()
    {
        foreach (Quad quad in _quads) quad.Gone();
    }

    private bool Showing => _healing || _beamOn || _allyCircle.wide > 0f || (_staffCircle != null && _staffCircle.wide > 0f);

    // she starts healing this ally. again while the ray is going it only moves the beam to the new one
    public void Begin(Entity ally)
    {
        _target = ally;
        if (_healing)
        {
            if (_beamOn) _lit = ally;
            return;
        }
        // its time starts over, unless some of the last heal's light is still there (it would jump)
        if (!Showing) _clock = 0f;
        _healing = true;
        _shot = false;
        _healAge = 0f;
        if (_staffCircle != null) _staffCircle.Open();
        else Shoot();
    }

    // the heal ends: the last light runs to the ally, and the circles shut. stopped before the beam left there is none, and the
    // circle on her staff shuts from as wide as it is (Claude's proposal)
    public void Stop()
    {
        if (!_healing) return;
        _healing = false;
        if (_staffCircle != null) _staffCircle.Shut(StaffWaits);
        _allyCircle.Shut(AllyWaits);
        if (!_beamOn || _ending) return;
        _ending = true;
        _tailAge = 0f;
        BeamFades?.Invoke();
    }

    // gone at once, nothing left to finish (she was switched off). the rings and sparkles that are out live on
    public void Hide()
    {
        _healing = _shot = _beamOn = _ending = false;
        _target = _lit = null;
        if (_staffCircle != null) _staffCircle.Gone();
        _allyCircle.Gone();
        _beam.drawn.enabled = false;
    }

    private void Shoot()
    {
        _shot = true;
        // the last heal's circle doesn't jump over to another ally
        if (!ReferenceEquals(_lit, _target)) _allyCircle.Gone();
        _lit = _target;
        if (_lit != null) _litPoint = _lit.BodyCenter;
        _beamOn = true;
        _ending = _arrived = false;
        _beamAge = 0f;
        _beamSparksDue = 0f;
        BeamOut?.Invoke();
    }

    // after her animation has picked this frame's sprite, so the ray sits on the crystal of the frame she shows
    private void LateUpdate()
    {
        if (_owner == null) { Destroy(gameObject); return; }
        if (!Showing) return;

        float seconds = Time.deltaTime;
        // the one it heals is gone and nobody stopped it
        if (_healing && _target == null) Stop();
        _clock += seconds;
        _healAge += seconds;
        if (_staffCircle != null) _staffCircle.Tick(seconds);
        _allyCircle.Tick(seconds);
        if (_beamOn)
        {
            _beamAge += seconds;
            if (_ending)
            {
                _tailAge += seconds;
                if (_tailAge >= TailSeconds) _beamOn = false;
            }
            else if (!_arrived && _beamAge >= ShootSeconds)
            {
                _arrived = true;
                _allyCircle.Open();
                // the first ring at once
                _ringsDue = 1f;
                _risingDue = 0f;
            }
        }
        else if (_healing && !_shot && _healAge >= StaffOpens) Shoot();

        if (_lit != null) _litPoint = _lit.BodyCenter;
        Vector2 from = (_origin != null ? _origin() : transform.position) * GlowArt.PixelsPerTile, to = _litPoint * GlowArt.PixelsPerTile;
        if (_staffCircle != null) _staffCircle.Draw(from, _clock);
        _allyCircle.Draw(to, _clock);
        DrawBeam(from, to, seconds);
        if (_healing && _beamOn && _arrived) Heals(to, seconds);
    }

    // from, to: game pixels, in the world, exactly: only the quad's corner is on the grid
    private void DrawBeam(Vector2 from, Vector2 to, float seconds)
    {
        if (!_beamOn) { _beam.drawn.enabled = false; return; }
        float shot = 1f - Mathf.Clamp01(_beamAge / ShootSeconds), run = _ending ? _tailAge / TailSeconds : 0f;
        float head = 1f - Mathf.Pow(shot, 1.6f), tail = run * run;
        Vector2 low = Vector2.Min(from, to), high = Vector2.Max(from, to);
        Vector2 corner = new Vector2(Mathf.Floor(low.x) - BeamRoom, Mathf.Floor(low.y) - BeamRoom);
        Vector2 size = new Vector2(Mathf.Ceil(high.x) + BeamRoom, Mathf.Ceil(high.y) + BeamRoom) - corner;
        Vector2 a = from - corner, b = to - corner;
        _beam.Draw(corner, size, 0f, _clock, new Vector4(a.x, a.y, b.x, b.y), new Vector4(tail, head));

        // sparkles off the lit part of it, drifting its way and up
        if (head <= tail) return;
        Vector2 way = to - from, across = new Vector2(-way.y, way.x).normalized;
        for (_beamSparksDue += BeamSparksASecond * seconds; _beamSparksDue >= 1f; _beamSparksDue -= 1f)
        {
            Vector2 at = from + way * Random.Range(tail, head) + across * Random.Range(-4f, 4f);
            Vector2 speed = way * 0.12f + new Vector2(Random.Range(-5f, 5f), Random.Range(8f, 18f));
            RhodiolaLights.AddSpark(Random.value < 0.4f ? RhodiolaLights.Spark.Small : RhodiolaLights.Spark.Dot, at, speed, Random.Range(0.5f, 1f),
                0f, _layer, _order + SparksAbove);
        }
    }

    // while she heals: the rings that open on the ally, and sparkles rising from it, 7 to 37 pixels over its feet
    private void Heals(Vector2 to, float seconds)
    {
        for (; _ringsDue >= 1f; _ringsDue -= 1f)
            RhodiolaLights.OpenRing("Rhodiola/RhodiolaHealRing", to / GlowArt.PixelsPerTile, RingSeconds, _layer, _order + RingsAbove);
        _ringsDue += RingsASecond * seconds;
        for (_risingDue += RisingSparksASecond * seconds; _risingDue >= 1f; _risingDue -= 1f)
        {
            Vector2 at = to + new Vector2(Random.Range(-22f, 22f), Random.Range(7f, 37f) - Entity.BodyMiddlePixels);
            RhodiolaLights.AddSpark(Random.value < 0.35f ? RhodiolaLights.Spark.Big : RhodiolaLights.Spark.Small, at,
                new Vector2(Random.Range(-3f, 3f), Random.Range(16f, 38f)), Random.Range(0.7f, 1.3f), 0f, _layer, _order + SparksAbove);
        }
    }
}
