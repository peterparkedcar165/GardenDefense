using UnityEngine;

// the glow on a shot the dandelion caught (Tommy, 2027-01-01, GD - Dandelion Hold Prompt: "i would like it so that there is a glow on the
// projectile that is being intercepted"): round its shape, right under it, and a light on the shot itself. it comes up as he catches it and
// stays until the shot hits or is gone, on its way back too. gone at once if he is (DandelionLights runs it)
public class HeldShot
{
    private const float ComesUp = 0.15f;

    private readonly Dandelion by;
    private readonly SpriteRenderer shot;
    private PsychicPiece glow, lit;
    private float age;

    public HeldShot(Dandelion by, SpriteRenderer shot)
    {
        this.by = by;
        this.shot = shot;
        glow = DandelionLights.TakePsychic();
        lit = DandelionLights.TakePsychic();
    }

    // false once it is over
    public bool Step(float seconds)
    {
        if (!Entity.IsLiving(by) || shot == null)
        {
            DandelionLights.Give(ref glow);
            DandelionLights.Give(ref lit);
            return false;
        }
        if (!by.IsFrozenSolid) age += seconds;
        if (!shot.enabled || shot.sprite == null || !shot.gameObject.activeInHierarchy)
        {
            glow.Hide();
            lit.Hide();
            return true;
        }
        float up = Mathf.SmoothStep(0f, 1f, age / ComesUp);
        glow.Sort(shot.sortingLayerID, shot.sortingOrder - 1);
        lit.Sort(shot.sortingLayerID, shot.sortingOrder + 1);
        glow.Glow(shot, up, age);
        lit.Lit(shot, up, age);
        return true;
    }
}
