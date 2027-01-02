using UnityEngine;

// light that gathers at the dandelion's wand as he flicks it, until his bolt leaves (Tommy, 2027-01-01, GD - Dandelion Lightning Prompt): a
// star on its tip that grows, and sparkles drawn in to it. one for each of them, used again for every flick (DandelionLights runs it)
public class WandGather
{
    // in seconds of his flick, which goes faster with his attack speed
    private const float Starts = 0.05f, Ends = 0.45f;
    private const float SparklesASecond = 40f, LongestSparkle = 0.3f;
    private const int Square = 33;

    private readonly Dandelion by;
    private WindPiece star;
    private float age, speed, due, clock;
    private bool running;

    // in game pixels in the world
    public Vector2 Tip { get; private set; }
    public Dandelion By => by;

    public WandGather(Dandelion by) => this.by = by;

    public void Begin(float speed)
    {
        this.speed = speed;
        age = due = 0f;
        if (running) return;
        running = true;
        DandelionLights.Add(this);
    }

    // false once the last sparkle is over too: they go on following his wand
    public bool Step(float seconds)
    {
        bool there = by != null && by.IsAlive;
        if (there)
        {
            if (by.IsFrozenSolid) seconds = 0f;
            Tip = (Vector2)by.WandTip * GlowArt.PixelsPerTile;
        }
        age += seconds * speed;
        clock += seconds;
        if (there && by.Gathers && age >= Starts && age < Ends) Draw(seconds);
        else DandelionLights.Give(ref star);
        running = there && age < Ends + LongestSparkle * speed;
        if (!running) DandelionLights.Give(ref star);
        return running;
    }

    private void Draw(float seconds)
    {
        if (star == null) star = DandelionLights.Take(DandelionLights.Air, DandelionLights.StarOrder, Color.white);
        float grown = Mathf.SmoothStep(0f, 1f, (age - Starts) / (Ends - Starts));
        star.Star(Tip, Square, 3f + 7f * grown, 4f, 3f * clock, 0.25f + 0.1f * Mathf.Sin(40f * clock));
        for (due += seconds * SparklesASecond; due >= 1f; due--)
            DandelionLights.DrawIn(this, Random.Range(0f, Mathf.PI * 2f), Random.Range(8f, 20f), -Random.Range(0.5f, 1.6f), Random.Range(0.15f, LongestSparkle), Random.Range(0.3f, 0.8f));
    }
}
