using UnityEngine;

// the bubbles a Poisoned insect gives off (Resources/PoisonBubbles, a particle system). Tommy, 2026-12-25: his PixelLab icon
// of three bubbles ("i think i like the bubble one the most"), split into single ones of 5, 7, 10, 11 and 15 px, in its own
// purple, as they run in the Poison bubbles preview: they rise off the body, swaying a little, and pop standing still. the
// sheet (Sprites/Effects/PoisonBubbles) has a row for each kind, its bubble and then its pop, and a bubble keeps to one row,
// the small ones on more rows as they are more common. they are drawn at the art's own size (64 px to a tile) however small
// the insect. here they are put over what is drawn of the insect and kept on its middle, also while it is thrown or lifted.
// their amount, speeds and lifetimes are set on the prefab
public class PoisonBubbles : MonoBehaviour
{
    // the share of the drawn body they come from (the preview's)
    private const float WidthShare = 0.7f, HeightShare = 0.6f;
    // the prefab's amount is the preview's, for a Soldier Ant, this wide as it is drawn; a wider insect gives off more of
    // them, a narrower one fewer, within these (Claude's pick)
    private const float SoldierAntWidth = 0.66f, FewestShare = 0.7f, MostShare = 3f;

    private static GameObject prefab;

    private Entity on;
    private ParticleSystem particles;

    public static PoisonBubbles Attach(Entity target)
    {
        // looked up once; a missing one just means no bubbles
        if (prefab == null) prefab = Resources.Load<GameObject>("PoisonBubbles");
        if (prefab == null || target == null) return null;
        GameObject go = Instantiate(prefab, target.VisualCenter, prefab.transform.rotation);
        // at its own size, not the insect's
        go.transform.SetParent(target.transform, true);
        PoisonBubbles bubbles = go.TryGetComponent(out PoisonBubbles own) ? own : go.AddComponent<PoisonBubbles>();
        bubbles.on = target;
        bubbles.particles = go.GetComponent<ParticleSystem>();
        bubbles.Fit();
        return bubbles;
    }

    // the area they come from, as big as the insect is drawn (its frame's empty border left out), and how many
    private void Fit()
    {
        SpriteRenderer body = on is Insect insect && insect.visual != null ? insect.visual.GetComponent<SpriteRenderer>() : on.GetComponentInChildren<SpriteRenderer>();
        if (particles == null || body == null || body.sprite == null) return;
        Vector2 drawn = Vector2.Scale(PixelMask.DrawnBox(body.sprite).size, body.transform.lossyScale);
        // its own z is up (the prefab lies on its back)
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.scale = new Vector3(Mathf.Abs(drawn.x) * WidthShare, 0f, Mathf.Abs(drawn.y) * HeightShare);
        float share = Mathf.Clamp(Mathf.Abs(drawn.x) / SoldierAntWidth, FewestShare, MostShare);
        ParticleSystem.EmissionModule emission = particles.emission;
        ParticleSystem.MinMaxCurve rate = emission.rateOverTime;
        rate.constantMin *= share;
        rate.constantMax *= share;
        emission.rateOverTime = rate;
    }

    private void LateUpdate()
    {
        if (on == null) return;
        transform.position = on.VisualCenter;
        if (on is Insect insect && !insect.IsAlive) End();
    }

    // the poison is over, or the insect died: no new ones, and once the last one has popped it is gone (the particle system's
    // stop action)
    private bool ended;

    public void End()
    {
        if (this == null || ended) return;
        ended = true;
        if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        else Destroy(gameObject);
    }
}
