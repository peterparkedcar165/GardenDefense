using UnityEngine;

// the saguaro's home run (Tommy, 2026-12-03): the swing knocks the insect away to a tile picked the moment it's hit,
// one it can stand on and walk back to its path from, so it never lands on a tree or anything else blocked. it travels
// there in a straight line over flightTime, over anything in the way, its own knock up carrying it through the air,
// then walks route to the nearest waypoint of its path, further along included (Tommy, 2026-12-11), and goes on from
// there (Insect.ReturnAlong). a hard crowd control, so it
// can't walk or attack meanwhile
public class HomeRunFlightEffect : DisplacedEffect
{
    private readonly Vector3 _from, _to;
    private readonly float _flightTime;
    private readonly System.Collections.Generic.List<Vector3> _route;
    private readonly int _waypoint;
    private float _elapsed;

    public HomeRunFlightEffect(Entity target, Entity source, Vector3 from, Vector3 to, float flightTime,
        System.Collections.Generic.List<Vector3> route, int waypoint)
        : base(target, flightTime + 1f, 1, source)
    {
        _from = from;
        _to = to;
        _route = route;
        _waypoint = waypoint;
        _flightTime = Mathf.Max(0.05f, flightTime);
        // tenacity already shortened the distance; the flight itself isn't cut short
        durationIsFinal = true;
        duration = _flightTime + 1f;
    }

    public override string GetName() => "<color=#B2EBF2>Knocked Away</color>";
    public override string GetDescription() => "Batted away by a Home Run. When it lands, it walks to the nearest waypoint of its path, even one further along, and goes on from there.";

    public override void OnTick(float deltaTime)
    {
        base.OnTick(deltaTime);
        if (!(target is Insect insect) || insect == null) return;
        _elapsed += deltaTime;
        float t = Mathf.Clamp01(_elapsed / _flightTime);
        Vector3 pos = Vector3.Lerp(_from, _to, t);
        pos.z = insect.transform.position.z;
        insect.transform.position = pos;
        if (t >= 1f) duration = 0f;
    }

    public override void OnExpire()
    {
        base.OnExpire();
        if (target is Insect insect && insect != null && insect.IsAlive) insect.ReturnAlong(_route, _waypoint);
    }
}
