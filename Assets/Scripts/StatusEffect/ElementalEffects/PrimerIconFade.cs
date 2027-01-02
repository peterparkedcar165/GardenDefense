using UnityEngine;

// a primer's icon on an insect with the old health bar fades in and out as the one over the new bar does (PlantWidget; Tommy, 2027-01-02: "when
// elemental primers get consumed or when they appear, they should fade in and out"). game time
public class PrimerIconFade : MonoBehaviour
{
    private SpriteRenderer _icon;
    private float _shown;
    private bool _leaves;

    public static PrimerIconFade On(SpriteRenderer icon)
    {
        PrimerIconFade fade = icon.gameObject.AddComponent<PrimerIconFade>();
        fade._icon = icon;
        fade.Show();
        return fade;
    }

    // its primer is gone: it goes once it can't be seen any more, and at once with an insect that dies or if it was never seen
    public void Leave(Entity on)
    {
        _leaves = true;
        if (_shown > 0f && Rhodiola.Alive(on)) return;
        _icon.enabled = false;
        Destroy(gameObject);
    }

    // there at once
    public void Finish()
    {
        _shown = 1f;
        Show();
    }

    private void Update()
    {
        _shown = Mathf.MoveTowards(_shown, _leaves ? 0f : 1f, Time.deltaTime / PlantWidget.IconFadeSeconds);
        if (_leaves && _shown <= 0f) { Destroy(gameObject); return; }
        Show();
    }

    private void Show() => _icon.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, _shown));
}
