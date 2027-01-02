using System.Collections.Generic;
using UnityEngine;

// light and sparkles on the bodies of plants and insects (Tommy's prompts of 2027-01-01, the Poison Shroom's Confusion first): one of
// these a level. each thing to show is a BodyShow, which says every frame what there is to draw and where (BodySpot, one for each body
// with anything on it), so several on one body are drawn together, one over the other, and a body that is gone leaves the rest of them
// playing where it was. last of all in the frame: a body has its picture and its place by then. game time, and nothing moves while the
// game is paused. shows and spots are kept and used again, so none of it makes garbage
[DefaultExecutionOrder(200)]
public class BodyLights : MonoBehaviour
{
    private static BodyLights shared;

    private readonly List<BodyShow> shows = new List<BodyShow>();
    private readonly List<BodySpot> spots = new List<BodySpot>();
    private readonly Stack<BodySpot> spare = new Stack<BodySpot>();
    private readonly Dictionary<Entity, BodySpot> byBody = new Dictionary<Entity, BodySpot>();
    // the ones on no body
    private readonly List<LightSpot> open = new List<LightSpot>();
    private readonly Stack<LightSpot> spareOpen = new Stack<LightSpot>();

    private static BodyLights Shared
    {
        get
        {
            if (shared == null)
            {
                BodySpot.Forget();
                NeurotoxinLight.Forget();
                MindControlledLight.Forget();
                HealLight.Forget();
                SnowMarkLight.Forget();
                ReactionLight.Forget();
                StunLight.Forget();
                ScorchLight.Forget();
                AcidGround.Forget();
                shared = new GameObject("BodyLights") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<BodyLights>();
            }
            return shared;
        }
    }

    public static void Add(BodyShow show) => Shared.shows.Add(show);

    // where a show puts what it draws beside a body and not on it
    public static Transform Group => Shared.transform;

    // the spot on a body, from now until whoever asked for it lets go of it (Release)
    public static BodySpot Hold(Entity on)
    {
        BodyLights lights = Shared;
        if (!lights.byBody.TryGetValue(on, out BodySpot spot))
        {
            spot = lights.spare.Count > 0 ? lights.spare.Pop() : new BodySpot(lights.transform);
            spot.Begin(on);
            lights.byBody[on] = spot;
            lights.spots.Add(spot);
        }
        spot.holders++;
        return spot;
    }

    // the same spot for one more, whatever became of the body
    public static BodySpot Hold(BodySpot spot)
    {
        spot.holders++;
        return spot;
    }

    public static void Release(ref BodySpot spot)
    {
        if (spot != null) spot.holders--;
        spot = null;
    }

    // a spot of its own round something that is drawn in this layer and at this order, until it is closed
    public static LightSpot Open(int sortingLayer, int order)
    {
        BodyLights lights = Shared;
        LightSpot spot = lights.spareOpen.Count > 0 ? lights.spareOpen.Pop() : new LightSpot(lights.transform);
        spot.Open(sortingLayer, order);
        lights.open.Add(spot);
        return spot;
    }

    public static void Close(ref LightSpot spot)
    {
        BodyLights lights = Shared;
        if (spot != null && lights.open.Remove(spot))
        {
            spot.Finish();
            spot.PutAway();
            lights.spareOpen.Push(spot);
        }
        spot = null;
    }

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        for (int i = shows.Count - 1; i >= 0; i--)
        {
            if (shows[i].Step(seconds)) continue;
            shows[i].End();
            shows.RemoveAt(i);
        }
        foreach (BodySpot spot in spots) spot.Place();
        foreach (BodyShow show in shows) show.Draw();
        foreach (LightSpot spot in open) spot.Finish();
        for (int i = spots.Count - 1; i >= 0; i--)
        {
            BodySpot spot = spots[i];
            spot.Finish();
            if (spot.holders > 0) continue;
            spot.PutAway();
            byBody.Remove(spot.on);
            spare.Push(spot);
            spots[i] = spots[spots.Count - 1];
            spots.RemoveAt(spots.Count - 1);
        }
    }

    private void OnDestroy()
    {
        foreach (BodySpot spot in spots) spot.Gone();
        foreach (BodySpot spot in spare) spot.Gone();
        foreach (LightSpot spot in open) spot.Gone();
        foreach (LightSpot spot in spareOpen) spot.Gone();
    }
}
