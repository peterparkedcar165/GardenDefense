using UnityEngine;

// a cloud of soft snow in the world (Tommy, 2027-01-02, GD - Snowdrop Ice Prompt): its puffs (IcePuffs) and the square they are drawn on.
// whoever makes it adds puffs for as long as it likes and then lets it go: what is out drifts on and thins out by itself (SnowdropLights)
public class IceCloud
{
    public readonly IcePuffs puffs = new IcePuffs();
    // what its square lies along, one long
    public Vector2 way;
    private IcePiece _drawn;
    private float _solid;
    private bool _letGo;

    public void Begin(int sortingLayer, int order, float solid)
    {
        _drawn = SnowdropLights.Take(sortingLayer, order);
        _solid = solid;
        _letGo = false;
        way = Vector2.right;
    }

    public void LetGo() => _letGo = true;

    // false once it is let go and its last puff is gone
    public bool Step(float seconds, float clock)
    {
        puffs.Step(seconds);
        if (puffs.Count == 0 && _letGo)
        {
            SnowdropLights.Give(ref _drawn);
            return false;
        }
        _drawn.Fog(puffs, clock, _solid, way);
        return true;
    }
}
