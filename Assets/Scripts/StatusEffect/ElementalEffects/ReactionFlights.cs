using System.Collections.Generic;
using UnityEngine;

// one pair of primers that met on an insect, from the moment the second one lands. ReactionFlights runs it, ReactionLight shows it
public class ReactionFlight
{
    public enum State { Flying, Touched, Dropped }

    public State state;
    public Insect insect;
    // the two elements in the order the light has them (GD - Elemental Reactions Prompt), not the order they landed in
    public ElementalType first, second;
    // seconds since they met
    public float age;
    // what begins as the balls touch. none for a Windshear, which has no effect of its own: its source and the damage of each hit
    public StatusEffect reaction;
    public Entity source;
    public float windshear;
}

// when an elemental reaction begins (Tommy, 2027-01-02: "when two primers meet, the consume the primers, then the animation goes, and only when the
// balls have touched the entity will the elemental reaction begin"). the primers are used up as the second one lands, the two balls fly in
// for ReactionMeeting.Seconds of game time, and only then is the reaction put on, with its damage, Sun and Discoveries find. its name
// comes as the primers go (Tommy, 2027-01-02). all eleven reactions of primers go through here. it is made as they meet, so the plant that set it off may be gone by the time it begins, and an
// insect that dies before that has none. what no primers made (a Wood Ant's spray, what a mulch doubles or spreads) starts at once
// without it
public class ReactionFlights : MonoBehaviour
{
    private static ReactionFlights shared;
    private static readonly Stack<ReactionFlight> spare = new Stack<ReactionFlight>();

    private readonly List<ReactionFlight> flights = new List<ReactionFlight>();

    // a reaction was set off and is on its way: an Echo Seed counts it with the hit that did it
    public static event System.Action<StatusEffect> OnSetOff;
    // the one that is being put on right now
    public static StatusEffect Landing { get; private set; }

    private static ReactionFlights Shared => shared != null ? shared : shared = new GameObject("ReactionFlights").AddComponent<ReactionFlights>();

    public static void Begin(Insect insect, ElementalType first, ElementalType second, StatusEffect reaction)
    {
        Begin(insect, first, second).reaction = reaction;
        reaction.ShowName();
        OnSetOff?.Invoke(reaction);
    }

    // used: the element of the primer the Wind used up
    public static void BeginWindshear(Insect insect, ElementalType used, Entity source, float damage)
    {
        ReactionFlight flight = Begin(insect, ElementalType.Wind, used);
        flight.source = source;
        flight.windshear = damage;
        WindPrimer.ShowWindshear(insect);
    }

    private static ReactionFlight Begin(Insect insect, ElementalType first, ElementalType second)
    {
        ReactionFlight flight = spare.Count > 0 ? spare.Pop() : new ReactionFlight();
        flight.state = ReactionFlight.State.Flying;
        flight.insect = insect;
        flight.first = first;
        flight.second = second;
        flight.age = 0f;
        Shared.flights.Add(flight);
        ReactionLight.Fly(flight);
        return flight;
    }

    // ReactionLight has shown all of it
    public static void Free(ReactionFlight flight)
    {
        flight.insect = null;
        flight.reaction = null;
        flight.source = null;
        spare.Push(flight);
    }

    // a reaction of this kind is on its way to this insect: a second pair of the same primers stays on it then (Freeze and Germinate, which
    // have to wait between two)
    public static bool Coming<T>(Insect insect) where T : StatusEffect
    {
        if (shared == null) return false;
        foreach (ReactionFlight flight in shared.flights)
            if (flight != null && flight.reaction is T && ReferenceEquals(flight.insect, insect)) return true;
        return false;
    }

    // this very one is still on its way
    public static bool Coming(StatusEffect reaction)
    {
        if (shared == null) return false;
        foreach (ReactionFlight flight in shared.flights)
            if (flight != null && ReferenceEquals(flight.reaction, reaction)) return true;
        return false;
    }

    private void Update()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f || flights.Count == 0) return;
        // those that are set off by what begins here wait for the next frame
        int count = flights.Count;
        for (int i = 0; i < count; i++)
        {
            ReactionFlight flight = flights[i];
            if (flight == null) continue;
            if (flight.insect == null || !flight.insect.IsAlive)
            {
                flight.state = ReactionFlight.State.Dropped;
                flights[i] = null;
                continue;
            }
            flight.age += seconds;
            if (flight.age < ReactionMeeting.Seconds) continue;
            flight.state = ReactionFlight.State.Touched;
            flights[i] = null;
            Touch(flight);
        }
        flights.RemoveAll(flight => flight == null);
    }

    private static void Touch(ReactionFlight flight)
    {
        Insect insect = flight.insect;
        if (flight.reaction == null)
        {
            WindPrimer.Windshear(insect, flight.source, flight.second, flight.windshear);
            return;
        }
        // the wait until the next one counts from here (Tommy, for Freeze; the prompt's proposal for Germinate)
        if (flight.reaction is FreezeEffect) insect.freezeInternalCooldown = FreezeEffect.WaitForNext;
        else if (flight.reaction is GerminateEffect) insect.germinateInternalCooldown = GerminateEffect.WaitForNext;
        Landing = flight.reaction;
        try { insect.ApplyEffect(flight.reaction); }
        finally { Landing = null; }
    }
}
