using UnityEngine;

// how the Aloe Vera's Hydrating Tsunami looks (Tommy's Hydrating Tsunami 1, 2027-01-02, GD - Aloe Vera Gel Prompt): a wave of gel that rolls out from
// her, drops off its crest, and the water it leaves, which sinks in. AloeTsunami says how far it has rolled and when it is over, and then
// it crashes down along its front and the rest plays on by itself (AloeLights). places are in game pixels in the world
public class TsunamiGel
{
    private const float RiseSeconds = 0.12f, SinkSeconds = 0.3f, SoakSeconds = 0.8f;
    // how far its front hangs back at its sides, how high its crest is, how far behind the front that is, and how far out drops leave it
    private const float Bend = 22f, CrestUp = 56f, CrestBack = 8f, CrestShare = 0.94f;
    private const float DropsASecond = 130f, AheadASecond = 40f, ForWidth = 3f * GlowArt.PixelsPerTile, CrownEvery = 21f;

    private readonly Vector2 middle, way, aside;
    private readonly float half, speed;
    private AloePiece wave, wake;
    private float rolled, age, since, drops, ahead;
    private bool over;

    // width: in game pixels. speed: in game pixels a second
    public TsunamiGel(Vector2 from, Vector2 way, float width, float speed)
    {
        middle = new Vector2(Mathf.Floor(from.x), Mathf.Floor(from.y));
        this.way = way;
        aside = new Vector2(-way.y, way.x);
        half = width * 0.5f;
        this.speed = speed;
        wave = AloeLights.Take(AloeLights.Bodies, AloeLights.WaveOrder);
        wake = AloeLights.Take(AloeLights.Ground, AloeLights.WakeOrder);
        AloeLights.Add(this);
    }

    public void Roll(float to) => rolled = to;

    // it has rolled all the way
    public void Crash()
    {
        if (over) return;
        over = true;
        int many = Mathf.Max(1, Mathf.FloorToInt(2f * half / CrownEvery));
        float first = -(many - 1) * CrownEvery * 0.5f;
        for (int i = 0; i < many; i++)
        {
            Vector2 at = Front(first + i * CrownEvery);
            float r = Random.Range(12f, 16f);
            AloeLights.Crown(at, r, 1.3f * r, 0.5f, AloeLights.CrestCrownOrder, Random.Range(0f, 0.06f));
            AloeLights.Throw(at + new Vector2(0f, 6f), 5, 120f, 120f, AloeLights.CrestOrder);
        }
    }

    // an insect it reaches
    public static void Reach(Insect insect)
    {
        if (!BodySpot.Shows(insect)) return;
        Vector2 at = FallDust.LowestOf(insect);
        AloeLights.Crown(at, 20f, 26f, 0.55f, on: insect);
        AloeLights.Throw(at + new Vector2(0f, 10f), 14, 150f, 120f);
    }

    // a plant it reaches
    public static void Reach(Plant plant) => AloeLights.Throw((Vector2)plant.Feet * GlowArt.PixelsPerTile + new Vector2(0f, 4f), 8, 90f, 90f);

    // its front on the ground, so far to the side of its middle
    private Vector2 Front(float off) => middle + way * (rolled - Bend * (off / half) * (off / half)) + aside * off;

    // false once the water has sunk in
    public bool Step(float seconds, float clock)
    {
        age += seconds;
        if (over) since += seconds;
        else Spray(seconds);
        float stands = Mathf.SmoothStep(0f, 1f, age / RiseSeconds) * (over ? 1f - Mathf.SmoothStep(0f, 1f, since / SinkSeconds) : 1f);
        Vector2 reach = new Vector2(rolled, half);
        if (stands > 0f) wave.Wave(middle, way, reach, stands, clock);
        else wave.Hide();
        wake.Wake(middle, way, reach, age, speed, clock);
        if (since < SoakSeconds) return true;
        AloeLights.Give(ref wave);
        AloeLights.Give(ref wake);
        return false;
    }

    // from its crest, more of them for a wider one
    private void Spray(float seconds)
    {
        float wide = 2f * half / ForWidth;
        for (drops += DropsASecond * wide * seconds; drops >= 1f; drops--)
            AloeLights.Drop(Crest(), way * Random.Range(120f, 330f) + aside * Random.Range(-30f, 30f) + new Vector2(0f, Random.Range(20f, 110f)),
                Random.value, 0.6f, 330f, Random.Range(0.35f, 0.75f), AloeLights.CrestOrder);
        // these fly ahead
        for (ahead += AheadASecond * wide * seconds; ahead >= 1f; ahead--)
            AloeLights.Drop(Crest() + way * 12f - new Vector2(0f, 8f), way * Random.Range(380f, 560f) + new Vector2(0f, Random.Range(20f, 70f)),
                Random.Range(0.4f, 1f), 1.2f, 300f, Random.Range(0.3f, 0.6f), AloeLights.CrestOrder);
    }

    private Vector2 Crest() => Front(Random.Range(-CrestShare, CrestShare) * half) - way * CrestBack + new Vector2(0f, CrestUp);
}
