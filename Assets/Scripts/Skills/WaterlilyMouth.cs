using UnityEngine;

// the bubble the Waterlily blows at her mouth before it flies (Tommy, 2027-01-01, GD - Waterlily Water Prompt), with little bubbles round it and
// two ripples in her pond. it grows in the time her attack clip takes to its bubble frame, faster with her attack speed, and is the very
// bubble that flies then (WaterlilyProjectile). it waits while she is Frozen Solid. she runs it (Waterlily.Shoot)
public class WaterlilyMouth
{
    // from the start of the clip at its own speed
    private const float Starts = 0.08f, FirstRipple = 0.15f;
    private const float FirstRippleSize = 42f, SecondRippleSize = 44f;
    public const float Radius = 11f, Solid = 0.55f, Wobble = 0.01f;
    private const float MoreWobble = 0.1f, Turns = 12f, Before = 7.7f, BubblesASecond = 18f;
    private const int Drops = 8;
    // an attack that never got to let go of it (Claude's number)
    private const float GivesUp = 0.5f;

    private readonly Waterlily her;
    private WaterPiece piece;
    private bool blows, rippled;
    private float time, speed, leaves, debt, over;
    private int layer, order;

    public WaterlilyMouth(Waterlily her) => this.her = her;

    // how far its light has turned as it leaves, for the bubble that flies to go on from
    public float Turned => Turns * time;
    // the middle of the whole bubble, in game pixels in the world
    public Vector2 Middle => Mouth + Vector2.right * (Way * Before);
    private Vector2 Mouth => (Vector2)her.MouthPoint * GlowArt.PixelsPerTile;
    private float Way => her.MainRenderer != null && her.MainRenderer.flipX ? 1f : -1f;

    // leaves: when it does, in seconds of the clip at its own speed. speed: how much faster the clip plays
    public void Begin(float leaves, float speed)
    {
        // the one that is there still has to fly
        if (blows) return;
        blows = true;
        rippled = false;
        time = debt = over = 0f;
        this.leaves = Mathf.Max(Starts + 0.01f, leaves);
        this.speed = speed;
        SpriteRenderer body = her.MainRenderer;
        layer = body != null ? body.sortingLayerID : 0;
        order = (body != null ? body.sortingOrder : 0) + 1;
        if (piece == null) piece = WaterDrops.Take(layer, order);
        piece.Sort(layer, order);
    }

    public void Step(float seconds)
    {
        if (!blows) return;
        if (!her.IsAlive) { Stop(); return; }
        if (her.IsFrozenSolid || seconds <= 0f) return;
        if (time >= leaves) over += seconds;
        if (over > GivesUp) { Stop(); return; }
        time = Mathf.Min(time + seconds * speed, leaves);
        if (!rippled && time >= FirstRipple)
        {
            rippled = true;
            her.Ripple(FirstRippleSize);
        }
        float grown = Mathf.SmoothStep(0f, 1f, (time - Starts) / (leaves - Starts));
        Vector2 mouth = Mouth;
        float way = Way;
        piece.Bubble(mouth + Vector2.right * (way * Before * grown), Radius * grown, Wobble + MoreWobble * (1f - grown), Turned, Solid);
        if (time < Starts) return;
        for (debt += BubblesASecond * seconds; debt >= 1f; debt -= 1f)
            WaterDrops.Bubble(mouth + new Vector2(Random.Range(-2f, 2f), Random.Range(-2f, 2f)), new Vector2(way * Random.Range(20f, 80f), Random.Range(6f, 34f)), 2.4f,
                Random.Range(0.5f, 1.1f), 0.8f, 0f, layer, order);
    }

    // it flies now
    public void Leave()
    {
        if (!blows) return;
        time = leaves;
        Stop();
        her.Ripple(SecondRippleSize);
        Vector2 mouth = Mouth;
        for (int i = 0; i < Drops; i++)
            WaterDrops.Throw(mouth, new Vector2(Way * Random.Range(20f, 120f), Random.Range(-10f, 70f)), 0f, 300f, Random.Range(0.3f, 0.6f), layer, order);
    }

    public void Stop()
    {
        blows = false;
        WaterDrops.Give(ref piece);
    }
}
