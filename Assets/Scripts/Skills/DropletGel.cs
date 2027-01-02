using UnityEngine;

// the Aloe Vera's droplet in the air (Tommy's Droplet 1, 2027-01-02, GD - Aloe Vera Gel Prompt): a bubble of gel, the drops and sparkles that come
// off it, and its shadow, which grows on the ground under it. AloeVeraProjectile moves it, and bursts it (AloeLights.Burst). places are in
// game pixels in the world
public class DropletGel
{
    private const float ASecond = 32f, Turns = 9f;
    // its shadow is where the other shadows are
    private const string ShadowLayer = "Insects";
    private const int ShadowOrder = -1;

    private AloePiece bubble, shadow;
    private float age, drops, sparkles;

    public DropletGel()
    {
        bubble = AloeLights.Take(AloeLights.Bodies, Projectile.LobbedOrder);
        shadow = AloeLights.Take(SortingLayer.NameToID(ShadowLayer), ShadowOrder);
    }

    // ground: under it. up: how high it is over that. share: how much of its flight is done. way: where it flies, over the ground, 1 long
    public void Fly(Vector2 ground, float up, float share, Vector2 way, float seconds)
    {
        if (bubble == null || seconds <= 0f) return;
        age += seconds;
        Vector2 at = ground + new Vector2(0f, up);
        bubble.Bubble(at, Turns * age);
        shadow.Shadow(ground, new Vector2(1.3f * Mathf.Lerp(3f, 19f, share), 4f), Mathf.Lerp(0.12f, 0.32f, share));
        for (drops += ASecond * seconds; drops >= 1f; drops--)
            AloeLights.Drop(at + new Vector2(Random.Range(-3f, 3f), -2f), way * Random.Range(10f, 50f) + new Vector2(0f, Random.Range(-20f, 10f)),
                Random.Range(0f, 0.7f), 0f, 240f, Random.Range(0.3f, 0.6f));
        for (sparkles += ASecond * seconds; sparkles >= 1f; sparkles--)
            AloeLights.Sparkle(at + Random.insideUnitCircle * 7f, way * Random.Range(0f, 30f) + new Vector2(0f, Random.Range(-10f, 16f)),
                Random.Range(0.4f, 1f), Random.Range(0.3f, 0.6f));
    }

    public void End()
    {
        AloeLights.Give(ref bubble);
        AloeLights.Give(ref shadow);
    }
}
