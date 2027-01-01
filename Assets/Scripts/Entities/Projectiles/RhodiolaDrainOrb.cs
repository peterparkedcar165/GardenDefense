using UnityEngine;

// her drain's orb (Tommy, 2026-11-27: Resources/RhodiolaDrainOrb, the glowing in and out orb, 17 frames at 130 ms):
// it leaves the insect she hit and arcs to the very point of the crystal on her staff (Tommy, 2027-01-01: "the part where it
// bursts on the staff should be at the very tip of it"; the crystal's middle before), following it wherever her
// animation takes it (a hop into her heal, the staff swung out sideways), and only lands there, never on her body.
// landing runs onArrive (her heal, her sap, her Rejuvenating Burgeon) and pops the orb into a ring of sparkles
// flying outward (Burst); the same ring bursts from the insect as the orb rises off it, and with both a ring of light opens
// (OpenRing). Spreading Regrowth's smaller
// motes (Tommy, 2026-12-03) are the same orb flying to another ally's middle instead (target: a plant, or a friendly insect
// since 2026-12-27). if the one it flies to dies or is uprooted first (her, for her own orb), it still flies to where that
// one last was and bursts there (Tommy, 2026-12-03; it used to fade out where it was); onArrive finds nothing to heal
public class RhodiolaDrainOrb : MonoBehaviour
{
    private const float FrameSeconds = 0.13f;
    private static Sprite[] _frames;

    private Rhodiola _owner;
    // the ally it flies to, or none for her staff's tip
    private Entity _target;
    private bool _hasTarget;
    private Vector3 _lastDestination;

    // whoever it flies to is still there
    private bool Here => Rhodiola.Alive(_hasTarget ? _target : _owner);

    // the followed tip or ally's middle, kept as it goes, so once that ally is gone it is the last place it was
    private Vector3 Destination
    {
        get
        {
            if (Here) _lastDestination = _hasTarget ? _target.VisualCenter : _owner.StaffTipPosition;
            return _lastDestination;
        }
    }
    private System.Action _onArrive;
    private SpriteRenderer _renderer;
    private Vector3 _start;
    private float _arcHeight;
    private float _t;
    private float _age;
    // the tip it flies to, followed smoothly: when she turns round, her staff's tip jumps to her other side, and the
    // orb's way there glides over instead of snapping (Tommy, 2026-11-29). FollowRate: how much of the gap closes a
    // second, eased (proposal). it lands once it's there and this has caught up with the tip (LandGap), or after
    // MaxLandWait seconds at the end anyway
    private Vector3 _end;
    private const float FollowRate = 14f;
    private const float LandGap = 0.08f;
    private const float MaxLandWait = 0.3f;
    private float _landWait;
    // first it rises off the insect (Tommy, 2026-11-29: the mote rises up, then quickly gains speed towards her):
    // straight up riseHeight over riseTime seconds, slowing to a float at the top. then it flies to her staff, its speed
    // units a second along the straight line, from startSpeed eased up to topSpeed over speedUpTime seconds (RhodiolaData
    // drainRiseHeight, drainRiseTime, drainMoteStartSpeed, drainMoteSpeed, drainMoteSpeedUpTime)
    private Vector3 _hit;
    private float _riseHeight, _riseTime, _riseAge;
    private bool _flying;
    private float _arcPerUnit, _minArc;
    private float _speed, _startSpeed, _topSpeed, _speedUpTime, _flightAge;
    // the shortest line it paces its way by, so a very close insect's orb still takes a moment
    private const float MinLength = 0.3f;

    // its size along the way: 75% of the orb's art (Tommy), times half at both ends and full in the middle. a mote
    // launched smaller (sizeScale) takes that share of it
    private const float SizeScale = 0.75f;
    private float _size = SizeScale;

    // the trailing glitter: the old seed's particle systems (trailSource, Rhodiola's life mote prefab, with
    // Tommy's tuned fly and trail particles), riding with the orb and left to fade where it lands
    private ParticleSystem[] _glitter;

    // from: where it rises (the insect's middle). riseHeight, riseTime: its rise straight up first. startSpeed,
    // topSpeed: then units a second along the straight line to the tip, eased from the one to the other over
    // speedUpTime seconds.
    // that flight arcs up arcPerUnit for every unit of its line, at least minArc.
    // target: the ally it flies to instead of her staff (Spreading Regrowth). sizeScale: its share of the orb's size.
    // burstAtStart: the ring of sparkles on the insect as it rises, left to her own orb when the smaller ones leave with it
    public static void Launch(Rhodiola owner, Vector3 from, float riseHeight, float riseTime, float startSpeed, float topSpeed, float speedUpTime,
        float arcPerUnit, float minArc, GameObject trailSource, System.Action onArrive,
        Entity target = null, float sizeScale = 1f, bool burstAtStart = true)
    {
        if (_frames == null)
        {
            _frames = Resources.LoadAll<Sprite>("RhodiolaDrainOrb");
            System.Array.Sort(_frames, (a, b) => FrameIndex(a).CompareTo(FrameIndex(b)));
        }
        if (owner == null || _frames.Length == 0) { onArrive?.Invoke(); return; }

        GameObject go = new GameObject("RhodiolaDrainOrb");
        go.layer = LayerMask.NameToLayer("Ignore Raycast");
        RhodiolaDrainOrb orb = go.AddComponent<RhodiolaDrainOrb>();
        orb._owner = owner;
        orb._onArrive = onArrive;
        orb._target = target;
        orb._hasTarget = target != null;
        orb._lastDestination = from;
        orb._size = SizeScale * Mathf.Max(0.01f, sizeScale);
        orb._start = from;
        go.transform.position = from;
        go.transform.localScale = Vector3.one * (0.5f * orb._size);
        orb.TakeGlitter(trailSource);
        // her hit on the insect (Tommy, 2026-11-27): the same ring of sparkles as the landing on her staff bursts out
        // where the orb rises. world space, so they stay on the insect's spot as the orb flies off
        if (burstAtStart) { orb.Burst(); orb.OpenRing(); }
        orb._end = orb.Destination;
        orb._hit = from;
        orb._riseHeight = Mathf.Max(0f, riseHeight);
        orb._riseTime = Mathf.Max(0f, riseTime);
        orb._arcPerUnit = arcPerUnit;
        orb._minArc = minArc;
        orb._topSpeed = Mathf.Max(0.01f, topSpeed);
        orb._startSpeed = Mathf.Clamp(startSpeed, 0.01f, orb._topSpeed);
        orb._speedUpTime = Mathf.Max(0f, speedUpTime);

        orb._renderer = go.AddComponent<SpriteRenderer>();
        orb._renderer.sprite = _frames[0];
        SpriteRenderer body = owner.BodyRenderer;
        if (body != null) orb._renderer.sharedMaterial = body.sharedMaterial;
        orb._renderer.sortingLayerName = SortingLayer;
        orb._renderer.sortingOrder = OrbOrder;
    }

    // in front of every plant and insect (Tommy, 2026-11-29): the orb and its glitter and sparkles on the air layer, over
    // the Plants layer (plants and insects), the glitter under the ring of light, its sparkles and the orb
    private const string SortingLayer = "Non-Colliders_Air";
    private const int OrbOrder = 62;
    private const int SparkOrder = 61;
    private const int RingOrder = 60;
    private const int GlitterOrder = 59;

    // copies the trail source and keeps only its top particle systems, moved onto the orb (their own scaling is
    // Local, so the orb's size doesn't change them); the rest of the copy goes
    private void TakeGlitter(GameObject trailSource)
    {
        if (trailSource == null) return;
        GameObject donor = Instantiate(trailSource, transform.position, Quaternion.identity);
        foreach (MonoBehaviour script in donor.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
        var taken = new System.Collections.Generic.List<ParticleSystem>();
        foreach (ParticleSystem ps in donor.GetComponentsInChildren<ParticleSystem>(true))
        {
            Transform parent = ps.transform.parent;
            if (parent != null && parent.GetComponentInParent<ParticleSystem>() != null) continue;
            ps.transform.SetParent(transform, false);
            ps.transform.localPosition = Vector3.zero;
            taken.Add(ps);
        }
        Destroy(donor);
        _glitter = taken.ToArray();
        foreach (ParticleSystem ps in _glitter)
        {
            foreach (ParticleSystemRenderer r in ps.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                r.sortingLayerName = SortingLayer;
                r.sortingOrder = GlitterOrder;
            }
            ps.Play(true);
        }
    }

    // the glitter is let go and stops making more: every sparkle already out stays in the world and lives out
    // its own life (Tommy), and unity removes the empty system after the last one (stop action Destroy)
    private void ReleaseGlitter()
    {
        if (_glitter == null) return;
        foreach (ParticleSystem ps in _glitter)
        {
            if (ps == null) continue;
            // not SetParent(null, true): keeping the world size would rewrite the system's localScale to the orb's
            // (half size at the tip), and these systems scale Local, drawing their sparkles by that localScale, so
            // every sparkle snapped smaller as the orb landed (Tommy). as Projectile.OnBeforeDestroy does
            Transform t = ps.transform;
            Vector3 worldPos = t.position;
            Quaternion worldRot = t.rotation;
            t.SetParent(null, false);
            t.position = worldPos;
            t.rotation = worldRot;
            ParticleSystem.MainModule main = ps.main;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        _glitter = null;
    }

    private static int FrameIndex(Sprite s)
    {
        int cut = s.name.LastIndexOf('_');
        return cut >= 0 && int.TryParse(s.name.Substring(cut + 1), out int i) ? i : 0;
    }

    private void Update()
    {
        _age += Time.deltaTime;
        _renderer.sprite = _frames[Mathf.FloorToInt(_age / FrameSeconds) % _frames.Length];

        // a curve from where it rose to the followed tip, bowed up in the middle: as the tip moves the curve bends
        // with it, and at the end the orb is on the tip
        float dt = Time.deltaTime;
        Vector3 tip = Destination;
        _end = Vector3.Lerp(_end, tip, 1f - Mathf.Exp(-FollowRate * dt));

        // the rise: up off the insect, fast at first and slowing to a float at the top
        if (!_flying)
        {
            _riseAge += dt;
            float k = _riseTime > 0f ? Mathf.Clamp01(_riseAge / _riseTime) : 1f;
            float eased = 1f - (1f - k) * (1f - k);
            transform.position = _hit + Vector3.up * (_riseHeight * eased);
            if (k < 1f) return;
            // the flight starts from the top of the rise, its arc measured from there
            _flying = true;
            _start = transform.position;
            _arcHeight = Mathf.Max(_minArc, Vector2.Distance(_start, _end) * _arcPerUnit);
            _speed = _startSpeed;
        }

        _flightAge += dt;
        _speed = _speedUpTime > 0f ? Mathf.Lerp(_startSpeed, _topSpeed, Mathf.SmoothStep(0f, 1f, _flightAge / _speedUpTime)) : _topSpeed;
        float length = Mathf.Max(MinLength, Vector2.Distance(_start, _end));
        _t = Mathf.Min(1f, _t + _speed * dt / length);
        Vector3 end = _end;
        Vector3 control = (_start + end) * 0.5f + Vector3.up * _arcHeight;
        float u = 1f - _t;
        transform.position = u * u * _start + 2f * u * _t * control + _t * _t * end;
        // half size as it leaves the insect, full size halfway, half size again as it reaches her (Tommy), all at 75%
        transform.localScale = Vector3.one * ((0.5f + 0.5f * Mathf.Sin(Mathf.PI * _t)) * _size);

        if (_t >= 1f) _landWait += dt;
        if (_t >= 1f && (((Vector2)(tip - _end)).sqrMagnitude <= LandGap * LandGap || _landWait >= MaxLandWait))
        {
            // its landing sound when it reaches someone alive (Tommy, 2026-12-24: healing glitter): her staff, or the ally a
            // Spreading Regrowth mote heals; a mote whose ally is gone bursts where it was, silent
            if (Here && _owner != null && _owner.data is RhodiolaData numbers) SfxPlayer.Play(numbers.moteArriveSound, transform.position);
            _onArrive?.Invoke();
            Burst();
            OpenRing();
            ReleaseGlitter();
            Destroy(gameObject);
        }
    }

    // the ring of light (Tommy, 2027-01-01, GD - Rhodiola Ring Prompt: "a small ring that appears when she deals damage with her attack,
    // and when the mote returns to her staff", "a green holy light ring, magical"): it opens once where the orb is right now and
    // stays there, with sparkles of its own flying out of its middle. only for her own orb, not Spreading Regrowth's motes (Claude's
    // proposal)
    private const float RingSeconds = 0.35f;
    private const int RingSparks = 10;
    private const float RingSparkDrag = 1f;
    private const float RingSparkBig = 0.4f;    // the share of them that are big

    private void OpenRing()
    {
        if (_hasTarget) return;
        int layer = UnityEngine.SortingLayer.NameToID(SortingLayer);
        Vector2 at = transform.position;
        RhodiolaLights.OpenRing("Rhodiola/RhodiolaRing", at, RingSeconds, layer, RingOrder);
        for (int i = 0; i < RingSparks; i++)
        {
            float a = Random.value * 2f * Mathf.PI;
            Vector2 speed = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(20f, 80f);   // game pixels a second
            RhodiolaLights.AddSpark(Random.value < RingSparkBig ? RhodiolaLights.Spark.Big : RhodiolaLights.Spark.Small, at * GlowArt.PixelsPerTile,
                speed, Random.Range(0.4f, 0.9f), RingSparkDrag, layer, SparkOrder);
        }
    }

    // landing on the tip (Tommy, 2026-11-27): the orb pops into a ring of its own sparkles flying outward, slowing
    // as they spread. they go into its world space trail system, so they stay where it landed and fade with the
    // rest of its glitter. numbers are proposals
    private const int BurstCount = 14;
    private const float BurstSpeedMin = 0.9f, BurstSpeedMax = 1.5f;   // units a second
    private const float BurstLifeMin = 0.45f, BurstLifeMax = 0.7f;    // seconds
    private const float BurstDrag = 3f;                               // how fast they slow down
    private const float BurstSizeMin = 1f, BurstSizeMax = 1.35f;      // times the glitter's own start size

    private void Burst()
    {
        if (_glitter == null) return;
        ParticleSystem ps = null;
        foreach (ParticleSystem p in _glitter)
        {
            if (p == null) continue;
            bool pWorld = p.main.simulationSpace == ParticleSystemSimulationSpace.World;
            if (ps == null || pWorld && ps.main.simulationSpace != ParticleSystemSimulationSpace.World) ps = p;
        }
        if (ps == null) return;

        ParticleSystem.MainModule main = ps.main;
        bool world = main.simulationSpace == ParticleSystemSimulationSpace.World;
        // the glitter has no drag of its own; the trail's sparkles barely move, so this only shows on the burst
        ParticleSystem.LimitVelocityOverLifetimeModule slow = ps.limitVelocityOverLifetime;
        slow.enabled = true;
        slow.limit = 1000f;
        slow.drag = BurstDrag;
        slow.multiplyDragByParticleSize = false;
        slow.multiplyDragByParticleVelocity = false;

        float size = main.startSize.constantMax;
        Vector3 at = world ? transform.position : ps.transform.InverseTransformPoint(transform.position);
        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        float turn = Random.value * 360f;
        for (int i = 0; i < BurstCount; i++)
        {
            float a = (turn + (i + Random.Range(-0.3f, 0.3f)) * 360f / BurstCount) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            if (!world) dir = ps.transform.InverseTransformDirection(dir);
            emit.position = at;
            emit.velocity = dir * Random.Range(BurstSpeedMin, BurstSpeedMax);
            emit.startLifetime = Random.Range(BurstLifeMin, BurstLifeMax);
            emit.startSize = size * Random.Range(BurstSizeMin, BurstSizeMax);
            ps.Emit(emit, 1);
        }
    }
}
