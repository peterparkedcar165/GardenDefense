using System.Collections.Generic;
using UnityEngine;

// one bolt of the dandelion's lightning, as it looks (Tommy, 2027-01-01, GD - Dandelion Lightning Prompt: "a sort of lightning bolt that
// chains onto other targets", his Lightning 2): from his wand to an insect, from there to the next, and the same in his cyclone. it shoots
// out in WindLightning.JumpTime, then it has landed (a chain's next one leaves from its tip), stays WindLightning.LastTime more and
// flickers out. where it lands there are a star, small arcs over the insect and dandelion seeds (DandelionLights, which runs these). its
// start stays where it was, its end follows the insect while it lives (proposal). just for show: the hits are dealt by the dandelion
// and his cyclone. drawn in the air over the ground (Non-Colliders_Air), so trees and plants never cover it
public class DandelionBeam
{
    private static readonly Stack<DandelionBeam> spare = new Stack<DandelionBeam>();
    // from the corner of a pixel to its middle
    private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

    private Dandelion waits;
    private BodySpot on;
    private WindPiece piece;
    private Vector2 from, to;
    private float since, jump, clock;
    private int which;
    private Color tint;
    private bool landed;

    // shot out all the way to its end
    public bool Landed => since >= jump;
    // its far end, in game pixels in the world
    public Vector2 Tip => to;

    // the middle of a body, where a bolt goes, in game pixels in the world
    public static Vector2 MiddleOf(Entity body)
    {
        BodySpot spot = BodyLights.Hold(body);
        Vector2 middle = spot.Middle + Half;
        BodyLights.Release(ref spot);
        return middle;
    }

    // from: in game pixels in the world. which: 0 for the first of a chain, then counting up. waits: whose Frozen Solid holds it still.
    // jump: how long it takes to get there. tint: white, or an element's colour
    public static DandelionBeam Play(Vector2 from, Insect at, int which, Dandelion waits, Color tint, float jump = WindLightning.JumpTime)
    {
        DandelionBeam beam = spare.Count > 0 ? spare.Pop() : new DandelionBeam();
        beam.waits = waits;
        beam.on = BodyLights.Hold(at);
        beam.from = from;
        beam.to = beam.on.Middle + Half;
        beam.since = 0f;
        beam.jump = Mathf.Max(0.001f, jump);
        beam.clock = DandelionLights.Clock;
        beam.which = which;
        beam.tint = tint;
        beam.landed = false;
        beam.piece = DandelionLights.Take(DandelionLights.Air, DandelionLights.BoltOrder, tint);
        DandelionLights.Add(beam);
        return beam;
    }

    // false once it is over
    public bool Step(float seconds)
    {
        if (waits != null && waits.IsFrozenSolid) seconds = 0f;
        since += seconds;
        if (Entity.IsLiving(on.on)) to = on.Middle + Half;
        if (!landed && since >= jump)
        {
            landed = true;
            DandelionLights.Land(on, to - from, tint);
        }
        // its look takes JumpTime to get there, whatever it really takes
        float shown = since < jump ? since * WindLightning.JumpTime / jump : since - jump + WindLightning.JumpTime;
        if (shown <= WindLightning.JumpTime + WindLightning.LastTime)
        {
            piece.Bolt(from, to, shown, clock + since, which);
            return true;
        }
        BodyLights.Release(ref on);
        DandelionLights.Give(ref piece);
        waits = null;
        spare.Push(this);
        return false;
    }
}
