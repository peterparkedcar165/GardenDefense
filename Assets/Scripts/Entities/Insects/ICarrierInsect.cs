// implemented by insect types that can carry another insect along with them (e.g. Duskdarter).
// the carried insect itself doesn't need to know about this interface: it just tracks carriedBy
// (see Insect.cs), which alone is enough to freeze its own movement/attacking, exempt it from
// gravity, and exclude it from single-target selection while still leaving it vulnerable to
// AoE/splash damage. Insect.Kill()/Kill(Entity) already call DropCarriedInsect() on death for
// any insect implementing this, so a future carrier type only needs to implement TryCarry and
// keep the carried insect's carriedBy field in sync with pickup/drop. a friendly carrier (under the
// Poison Shroom's Mind Control) carries nothing, so TryCarry refuses then (Tommy, 2026-12-26)
public interface ICarrierInsect
{
    Insect CarriedInsect { get; }
    bool TryCarry(Insect target);
    void DropCarriedInsect();
    // no pickups for this long from now (the old Leaf Ranger's Hindering Arrows, Tommy 2026-12-08, off the kit since 2026-12-29); while it already can't
    // pick one up, this doesn't make the time longer or start it again
    void HoldPickups(float seconds);
}
