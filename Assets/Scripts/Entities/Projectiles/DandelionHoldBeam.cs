using UnityEngine;

// the dandelion's psychic beam from the point of his wand to a projectile he caught, all the while he holds it (Tommy, 2027-01-01, GD -
// Dandelion Hold Prompt: "his passive interception is a sort of psychic levitating beam", "please make it smooth like in game. but also it
// should be a beam", in the colours of his lightning). it follows his wand, a hair behind so it slides, and the projectile every frame,
// shoots out in ExtendTime and fades once the hold is over, as he throws it (DandelionLights.Throw). there is a star at the tip of his
// wand, and specks run along it to the projectile. gone at once if he or the projectile is. drawn behind him (Tommy, 2027-01-01: "make the
// beam appear behind him in order layer rather than in front"), and so behind every other plant it crosses, over the insects.
// DandelionLights runs it
public class DandelionHoldBeam
{
    private const float ExtendTime = 0.06f, FadeTime = 0.15f, WandLag = 0.035f;
    private const float SpecksASecond = 26f, SpecksFrom = 0.8f, SpeckOff = 5f, SpeckSpeed = 0.9f;
    private const int StarSquare = 31;

    private readonly Dandelion by;
    private readonly SpriteRenderer shot;
    private readonly float hold;
    private PsychicPiece beam, star;
    private Vector2 from;
    private float age, due;
    private bool thrown;
    private int layer, order;

    // the beam from his wand to the shot for `hold` seconds
    public DandelionHoldBeam(Dandelion by, SpriteRenderer shot, float hold)
    {
        this.by = by;
        this.shot = shot;
        this.hold = hold;
        from = Wand;
        beam = DandelionLights.TakePsychic();
        star = DandelionLights.TakePsychic();
    }

    private Vector2 Wand => (Vector2)by.WandTip * GlowArt.PixelsPerTile;

    // false once it is over
    public bool Step(float seconds)
    {
        if (!Entity.IsLiving(by) || shot == null) return End();
        // held still while he is Frozen Solid: no fade, no flicker, kept till he thaws (Tommy, 2026-12-10)
        if (by.IsFrozenSolid) seconds = 0f;
        age += seconds;
        from += (Wand - from) * (1f - Mathf.Exp(-seconds / WandLag));
        Vector2 to = (Vector2)shot.bounds.center * GlowArt.PixelsPerTile;
        if (!thrown && age >= hold)
        {
            thrown = true;
            DandelionLights.Throw(to, by);
        }
        float strong = 1f - Mathf.Clamp01((age - hold) / FadeTime);
        if (strong <= 0f) return End();
        float still = 1f - Mathf.Clamp01(age / ExtendTime);
        SortBehind();
        beam.Sort(layer, order - 1);
        star.Sort(layer, order);
        beam.Beam(from, to, 1f - still * still, strong, age);
        star.Star(from, StarSquare, 7f + 2f * Mathf.Sin(20f * age), 4f, 2f * age, 0.3f);
        if (thrown) return true;
        for (due += seconds * SpecksASecond; due >= 1f; due--)
        {
            Vector2 way = to - from, off = new Vector2(Random.Range(-SpeckOff, SpeckOff), Random.Range(-SpeckOff, SpeckOff));
            DandelionLights.Sparkle(from + way * Random.Range(0f, SpecksFrom) + off, way * SpeckSpeed, 0f, 0f, Random.Range(0.3f, 0.6f), Random.Range(0.3f, 0.9f), by, layer, order);
        }
        return true;
    }

    private bool End()
    {
        DandelionLights.Give(ref beam);
        DandelionLights.Give(ref star);
        return false;
    }

    // under his sprite and the outline behind it, or under all of him where he is sorted as one (beneath a tree's top,
    // Plant.SortUnderTrees)
    private void SortBehind()
    {
        UnityEngine.Rendering.SortingGroup group = by.GetComponent<UnityEngine.Rendering.SortingGroup>();
        SpriteRenderer him = by.MainRenderer;
        if (group != null && group.enabled)
        {
            layer = group.sortingLayerID;
            order = group.sortingOrder - 1;
        }
        else if (him != null)
        {
            layer = him.sortingLayerID;
            order = him.sortingOrder - 2;
        }
    }
}
