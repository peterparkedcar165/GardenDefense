using System.Collections.Generic;
using UnityEngine;

// what the Snowdrop's Ice Beam looks like (Tommy's art, 2026-12-28, GD - Snowdrop Animations Prompt), told every frame by IceBeam
// where it runs. three parts at their own size, whatever the hit's width is: the origin with its ball on the ball in his hands,
// the middle repeated up to where the beam stops, cut to length there, and the splash. all three play their Start when a target
// appears, then their Loop for as long as there is one, a change of target included, and their End where the beam last was once
// there is none. at his skill's max level the beam goes on through the insects on its line, and the splash plays on each one it hits as
// well as where the beam stops (Tommy, 2026-12-28), with its own Start, Loop and End as the beam reaches and leaves it. little snow,
// snowflakes and bits come off it. drawn like his body, just over it and the insects. not under him, so nothing that looks through
// his children finds it; it goes when he does
public class IceBeamLook : MonoBehaviour
{
    // the art's cell: 32 wide, 64 high, the ball and the splash in its middle, so half a cell of beam belongs to each end
    private const float HalfCell = 16f / 64f;
    private const float CellHeight = 1f;
    // over his body's own sorting order: the middle, then the origin, the splash, and what comes off them
    private const int OrderAbove = 1;

    private enum Phase { Off, Start, Loop, End }
    private Phase _phase = Phase.Off;
    private float _clock;

    private Plant _owner;
    private SnowdropData _art;
    private SpriteRenderer _middle, _origin, _impact;
    private Vector3 _from;
    private Vector2 _direction = Vector2.left;
    private float _length;

    // the bits coming off the beam (Claude's numbers): one every MoteEvery seconds on a short beam, up to four times as many on a
    // long one, used again once gone
    private const float MoteEvery = 0.12f, MoteTiles = 3f;
    private class Mote { public SpriteRenderer look; public Sprite[] frames; public float age, life; public Vector3 speed; }
    private readonly List<Mote> _motes = new List<Mote>();
    private float _moteClock;
    private int _moteKind;
    private Sprite[] _flake, _bit;

    private float FrameTime => Mathf.Max(0.01f, _art.animationFrameTime);

    // past the first frame of its Start, which is empty: his hits wait for it (Snowdrop.AttackHeld)
    public bool Shows => _phase == Phase.Loop || (_phase == Phase.Start && _clock >= FrameTime);

    // the splashes on the insects it goes through, used again once over
    private class Splash { public SpriteRenderer look; public Insect on; public Phase phase; public float clock; public Vector3 at; public bool hit; }
    private readonly List<Splash> _splashes = new List<Splash>();

    public static IceBeamLook Create(Plant owner)
    {
        SnowdropData art = owner != null ? owner.data as SnowdropData : null;
        if (art == null || !art.beamOrigin.Ready || !art.beamMiddle.Ready || !art.beamImpact.Ready) return null;
        IceBeamLook look = new GameObject("IceBeamLook").AddComponent<IceBeamLook>();
        look._owner = owner;
        look._art = art;
        look._middle = look.MakeRenderer("Middle", OrderAbove);
        look._middle.drawMode = SpriteDrawMode.Tiled;
        look._middle.tileMode = SpriteTileMode.Continuous;
        look._origin = look.MakeRenderer("Origin", OrderAbove + 1);
        look._impact = look.MakeRenderer("Impact", OrderAbove + 2);
        if (art.beamSnowflake != null) look._flake = new[] { art.beamSnowflake };
        if (art.beamCyanBit != null) look._bit = new[] { art.beamCyanBit };
        return look;
    }

    private SpriteRenderer MakeRenderer(string part, int above)
    {
        GameObject go = new GameObject(part);
        go.transform.SetParent(transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        SpriteRenderer body = _owner.MainRenderer;
        // his own material, never his hit flash's (he may be mid flash right now)
        if (_owner.NormalSpriteMaterial != null) sr.sharedMaterial = _owner.NormalSpriteMaterial;
        if (body != null)
        {
            sr.sortingLayerID = body.sortingLayerID;
            sr.sortingOrder = body.sortingOrder + above;
        }
        sr.enabled = false;
        return sr;
    }

    // the beam runs from here, this way, this far, through these insects if it pierces. every frame while it has a target
    public void Shine(Vector3 from, Vector2 direction, float length, List<Insect> through)
    {
        _from = from;
        _direction = direction;
        _length = length;
        SplashOn(through);
        if (_phase == Phase.Start || _phase == Phase.Loop) return;
        _phase = Phase.Start;
        _clock = 0f;
    }

    // one splash an insect, on the beam where it crosses it. the ones the beam has left end where they were
    private void SplashOn(List<Insect> through)
    {
        foreach (Splash splash in _splashes) splash.hit = false;
        if (through != null)
            foreach (Insect insect in through)
            {
                Splash own = null, free = null;
                foreach (Splash splash in _splashes)
                {
                    if (splash.phase == Phase.Off) free = splash;
                    else if (splash.phase != Phase.End && splash.on == insect) { own = splash; break; }
                }
                if (own == null)
                {
                    own = free;
                    if (own == null) _splashes.Add(own = new Splash { look = MakeRenderer("Splash", OrderAbove + 2) });
                    own.on = insect;
                    own.phase = Phase.Start;
                    own.clock = 0f;
                }
                own.hit = true;
                own.at = _from + (Vector3)_direction * Vector2.Dot(insect.GetAimPoint() - _from, _direction);
            }
        foreach (Splash splash in _splashes)
            if (!splash.hit) End(ref splash.phase, ref splash.clock);
    }

    // no target any more
    public void Finish()
    {
        SplashOn(null);
        End(ref _phase, ref _clock);
        if (_phase == Phase.Off) ShowParts(false);
    }

    private void End(ref Phase phase, ref float clock)
    {
        if (phase != Phase.Start && phase != Phase.Loop) return;
        // still in its first, empty frame: there is nothing to end
        phase = phase == Phase.Start && clock < FrameTime ? Phase.Off : Phase.End;
        clock = 0f;
    }

    // its Start runs into its Loop, its End is over
    private void Step(SnowdropData.BeamPart part, ref Phase phase, ref float clock)
    {
        if (phase == Phase.Start && clock >= part.start.Length * FrameTime)
        {
            phase = Phase.Loop;
            clock -= part.start.Length * FrameTime;
        }
        else if (phase == Phase.End && clock >= part.end.Length * FrameTime) phase = Phase.Off;
    }

    // after he has moved and turned this frame
    private void LateUpdate()
    {
        if (_owner == null) { Destroy(gameObject); return; }
        MoveMotes();
        foreach (Splash splash in _splashes) Show(splash);
        if (_phase == Phase.Off) return;

        Step(_art.beamOrigin, ref _phase, ref _clock);
        if (_phase == Phase.Off)
        {
            ShowParts(false);
            return;
        }
        ShowParts(true);
        _origin.sprite = Frame(_art.beamOrigin, _phase, _clock);
        _middle.sprite = Frame(_art.beamMiddle, _phase, _clock);
        _impact.sprite = Frame(_art.beamImpact, _phase, _clock);
        Place();
        if (_phase == Phase.Loop) DropMotes();
        _clock += Time.deltaTime;
    }

    private void Show(Splash splash)
    {
        if (splash.phase != Phase.Off) Step(_art.beamImpact, ref splash.phase, ref splash.clock);
        splash.look.enabled = splash.phase != Phase.Off;
        if (splash.phase == Phase.Off) return;
        splash.look.sprite = Frame(_art.beamImpact, splash.phase, splash.clock);
        splash.look.flipY = _direction.x > 0f;
        splash.look.transform.SetPositionAndRotation(splash.at, Turned);
        splash.clock += Time.deltaTime;
    }

    private void ShowParts(bool shown)
    {
        _origin.enabled = _impact.enabled = shown;
        _middle.enabled = shown && _length > 2f * HalfCell;
    }

    private Sprite Frame(SnowdropData.BeamPart part, Phase phase, float clock)
    {
        int frame = Mathf.FloorToInt(clock / FrameTime);
        if (phase == Phase.Loop) return part.loop[frame % part.loop.Length];
        Sprite[] frames = phase == Phase.Start ? part.start : part.end;
        return frames[Mathf.Clamp(frame, 0, frames.Length - 1)];
    }

    // the parts are drawn going left, so they are turned half round from the way the beam goes, and upside down again when it goes
    // right, which keeps the light on top of the snow as on his body, mirrored the same way
    private Quaternion Turned => Quaternion.Euler(0f, 0f, Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg - 180f);

    private void Place()
    {
        Quaternion turned = Turned;
        _origin.flipY = _middle.flipY = _impact.flipY = _direction.x > 0f;
        Vector3 along = _direction;
        _origin.transform.SetPositionAndRotation(_from, turned);
        _impact.transform.SetPositionAndRotation(_from + along * _length, turned);
        float middle = _length - 2f * HalfCell;
        if (middle <= 0f) return;
        _middle.transform.SetPositionAndRotation(_from + along * (_length * 0.5f), turned);
        _middle.size = new Vector2(middle, CellHeight);
    }

    private void DropMotes()
    {
        _moteClock += Time.deltaTime * Mathf.Clamp(_length / MoteTiles, 1f, 4f);
        if (_moteClock < MoteEvery) return;
        _moteClock = 0f;
        Sprite[] frames = _moteKind == 0 ? _art.beamSnow : _moteKind == 1 ? _flake : _bit;
        int kind = _moteKind;
        _moteKind = (_moteKind + 1) % 3;
        if (frames == null || frames.Length == 0) return;

        Mote mote = null;
        foreach (Mote m in _motes)
            if (!m.look.enabled) { mote = m; break; }
        if (mote == null) _motes.Add(mote = new Mote { look = MakeRenderer("Mote", OrderAbove + 3) });
        Vector3 across = new Vector3(-_direction.y, _direction.x);
        mote.look.transform.position = _from + (Vector3)_direction * Random.Range(0f, _length) + across * Random.Range(-0.1f, 0.1f);
        mote.frames = frames;
        mote.age = 0f;
        // the snow falls in its own frames; a flake floats down and a bit flies off, each gone before long
        mote.life = kind == 0 ? frames.Length * FrameTime : kind == 1 ? 0.6f : 0.35f;
        mote.speed = kind == 0 ? Vector3.zero : kind == 1 ? new Vector3(Random.Range(-0.2f, 0.2f), -0.35f) : across * (Random.value < 0.5f ? -0.8f : 0.8f);
        mote.look.sprite = frames[0];
        mote.look.enabled = true;
    }

    private void MoveMotes()
    {
        foreach (Mote mote in _motes)
        {
            if (!mote.look.enabled) continue;
            mote.age += Time.deltaTime;
            if (mote.age >= mote.life) { mote.look.enabled = false; continue; }
            mote.look.transform.position += mote.speed * Time.deltaTime;
            mote.look.sprite = mote.frames[Mathf.Min(Mathf.FloorToInt(mote.age / FrameTime), mote.frames.Length - 1)];
        }
    }
}
