using UnityEngine;

// the saguaro's home run (Tommy, 2026-12-03): the swing knocks the insect away to a tile picked the moment it's hit,
// one it can stand on with a clear way back, so it never lands on a tree or anything else blocked. it travels there
// in a straight line over flightTime, its own knock up carrying it through the air, then walks back to where it was hit
// (Insect.ReturnTo), the way a gust's displacement ends. a hard crowd control, so it can't walk or attack meanwhile
public class HomeRunFlightEffect : DisplacedEffect
{
    private readonly Vector3 _from, _to;
    private readonly float _flightTime;
    private float _elapsed;

    public HomeRunFlightEffect(Entity target, Entity source, Vector3 from, Vector3 to, float flightTime)
        : base(target, flightTime + 1f, 1, source)
    {
        _from = from;
        _to = to;
        _flightTime = Mathf.Max(0.05f, flightTime);
        // tenacity already shortened the distance; the flight itself isn't cut short
        durationIsFinal = true;
        duration = _flightTime + 1f;
    }

    public override string GetName() => "<color=#B2EBF2>Knocked Away</color>";
    public override string GetDescription() => "Batted away by a Home Run. When it lands, the insect walks back to where it was hit.";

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
        if (target is Insect insect && insect != null && insect.IsAlive) insect.ReturnTo(_from);
    }
}
