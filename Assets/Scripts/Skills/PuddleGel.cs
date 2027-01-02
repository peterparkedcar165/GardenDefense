using UnityEngine;

// how one of the Aloe Vera's puddles looks (Tommy's Puddles 1, 2027-01-02, GD - Aloe Vera Gel Prompt): worked out anew at every size, never scaled, on the
// ground and again over the pots. ripples run over it, bubbles and crosses rise from it, and a hit that makes it or grows it throws up
// a crown of gel. it is drawn 0.8 as high as it is wide, as he saved it, and still works in the full circle. AloePuddle has it
public class PuddleGel
{
    private const float Flat = 0.8f, Within = 0.8f;
    private const float RadiusForABubble = 24f, CrossesASecond = 4f, RippleEvery = 10f;

    private AloePiece ground, overPots;
    private readonly Vector4[] ripples = new Vector4[AloePiece.Ripples];
    private readonly float[] lives = new float[AloePiece.Ripples];
    private readonly Vector2 middle;
    private readonly float seed;
    private int count;
    private float bubbles, crosses;

    public PuddleGel(Vector3 at)
    {
        middle = (Vector2)at * GlowArt.PixelsPerTile;
        seed = Random.Range(1f, 20f);
        ground = AloeLights.Take(SortingLayer.NameToID(AloePuddle.Layer), AloePuddle.Order);
        overPots = AloeLights.Take(SortingLayer.NameToID(AloePuddle.OverPotsLayer), AloePuddle.OverPotsOrder, true);
    }

    // a hit made it, or landed in it and grew it
    public void Hit(bool made)
    {
        AloeLights.Crown(middle, made ? 15f : 24f, made ? 13.5f : 21.6f, 0.5f);
        AloeLights.Throw(middle + new Vector2(0f, 4f), made ? 12 : 20, made ? 90f : 140f, 110f);
        for (int i = 0; i < 6; i++)
            AloeLights.Cross(middle + new Vector2(Random.Range(-20f, 20f), Random.Range(-4f, 38f)), Random.Range(12f, 34f), Random.Range(0.6f, 1.2f), Random.Range(0f, 0.35f));
        Ripple(Vector2.zero, 0.9f);
    }

    // radius: in game pixels. solid: 0 to 1. lies: it isn't drying up
    public void Step(float seconds, float radius, float solid, bool lies)
    {
        if (ground == null) return;
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            Vector4 one = ripples[i];
            one.z += seconds / lives[i];
            if (one.z >= 1f) continue;
            lives[kept] = lives[i];
            ripples[kept++] = one;
        }
        count = kept;
        if (lies && seconds > 0f)
        {
            for (bubbles += radius / RadiusForABubble * seconds; bubbles >= 1f; bubbles--) AloeLights.Bubble(Somewhere(radius));
            for (crosses += CrossesASecond * seconds; crosses >= 1f; crosses--)
                AloeLights.Cross(Somewhere(radius) + new Vector2(0f, 4f), Random.Range(16f, 38f), Random.Range(0.8f, 1.5f));
            if (Random.value < seconds / RippleEvery) Ripple(Random.insideUnitCircle * (radius * 0.5f), Random.Range(0.8f, 1.4f));
        }
        ground.Puddle(middle, radius, seed, solid, ripples, count);
        overPots.Puddle(middle, radius, seed, solid, ripples, count);
    }

    private Vector2 Somewhere(float radius)
    {
        Vector2 at = Random.insideUnitCircle * (radius * Within);
        return middle + new Vector2(at.x, at.y * Flat);
    }

    // with no room left there is none
    private void Ripple(Vector2 from, float life)
    {
        if (count >= ripples.Length) return;
        lives[count] = life;
        ripples[count++] = new Vector4(from.x, from.y, 0f, 1f);
    }

    public void End()
    {
        AloeLights.Give(ref ground);
        AloeLights.Give(ref overPots);
    }
}
