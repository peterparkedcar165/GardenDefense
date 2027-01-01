using UnityEngine;

// the dandelion's old laser (Resources/DandelionWindBeam: the rhodiola's heal beam in wind colour, his first placeholder)
// from the point of his wand to a projectile he caught, all the while he holds it (Tommy, 2026-12-04). it follows his wand
// and the projectile every frame, its frames looping, shoots out in ExtendTime and fades once the hold is over. gone at
// once if he or the projectile is. drawn behind him (Tommy, 2027-01-01: "make the beam appear behind him in order layer rather
// than in front"; over everything in Non-Colliders_Air before), and so behind every other plant it crosses, over the insects
public class DandelionHoldBeam : MonoBehaviour
{
    private const float FrameTime = 0.04f;
    private const float ExtendTime = 0.06f;
    private const float FadeTime = 0.15f;
    // the frames are 24 px tall at 64 px a unit
    private const float BeamHeight = 24f / 64f;
    // drawn at half its thickness across, its length as before (Tommy, 2026-12-05, like his attack beam); a tiled sprite
    // drawn shorter would be cut, so it's the renderer that is squashed
    private const float Thickness = 0.5f;

    private static Sprite[] _frames;

    private Dandelion _by;
    private MonoBehaviour _shotBody;
    private IInterceptable _shot;
    private SpriteRenderer _beam, _look;
    private float _hold, _age, _frameTimer;
    private int _frame;

    private static bool Load()
    {
        if (_frames == null)
        {
            _frames = Resources.LoadAll<Sprite>("DandelionWindBeam");
            System.Array.Sort(_frames, (a, b) => FrameIndex(a).CompareTo(FrameIndex(b)));
        }
        return _frames.Length > 0;
    }

    private static int FrameIndex(Sprite s)
    {
        int cut = s.name.LastIndexOf('_');
        return cut >= 0 && int.TryParse(s.name.Substring(cut + 1), out int i) ? i : 0;
    }

    // the beam from his wand to the shot for `hold` seconds. look: his sprite, whose material it is drawn with
    public static void Play(Dandelion by, IInterceptable shot, float hold, SpriteRenderer look)
    {
        MonoBehaviour body = shot as MonoBehaviour;
        if (by == null || body == null || !Load()) return;
        GameObject go = new GameObject("DandelionHoldBeam");
        DandelionHoldBeam beam = go.AddComponent<DandelionHoldBeam>();
        beam._by = by;
        beam._shot = shot;
        beam._shotBody = body;
        beam._hold = hold;

        GameObject drawn = new GameObject("Beam");
        drawn.layer = LayerMask.NameToLayer("Ignore Raycast");
        drawn.transform.SetParent(go.transform, false);
        drawn.transform.localScale = new Vector3(1f, Thickness, 1f);
        SpriteRenderer sr = drawn.AddComponent<SpriteRenderer>();
        if (look != null)
        {
            // never his hit flash's material (he may be mid flash right now): the default sprite material then
            Material m = look.sharedMaterial;
            if (m != null && m.shader != null && m.shader.name != "Custom/SpriteHitFlash") sr.sharedMaterial = m;
        }
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        sr.sprite = _frames[0];
        beam._beam = sr;
        beam._look = look;
        beam.SortBehind();
        beam.Place();
    }

    private void LateUpdate()
    {
        if (_by == null || !_by.IsAlive || _shotBody == null)
        {
            Destroy(gameObject);
            return;
        }
        // held still while he is Frozen Solid: no fade, no flicker, kept till he thaws (Tommy, 2026-12-10)
        float dt = _by.IsFrozenSolid ? 0f : Time.deltaTime;
        _age += dt;
        _frameTimer += dt;
        while (_frameTimer >= FrameTime)
        {
            _frameTimer -= FrameTime;
            _frame = (_frame + 1) % _frames.Length;
            _beam.sprite = _frames[_frame];
        }
        float fade = Mathf.Clamp01((_age - _hold) / FadeTime);
        _beam.color = new Color(1f, 1f, 1f, 1f - fade);
        SortBehind();
        Place();
        if (fade >= 1f) Destroy(gameObject);
    }

    // under his sprite and the outline behind it, or under all of him where he is sorted as one (beneath a tree's top,
    // Plant.SortUnderTrees)
    private void SortBehind()
    {
        UnityEngine.Rendering.SortingGroup group = _by.GetComponent<UnityEngine.Rendering.SortingGroup>();
        if (group != null && group.enabled)
        {
            _beam.sortingLayerID = group.sortingLayerID;
            _beam.sortingOrder = group.sortingOrder - 1;
        }
        else if (_look != null)
        {
            _beam.sortingLayerID = _look.sortingLayerID;
            _beam.sortingOrder = _look.sortingOrder - 2;
        }
    }

    // from the point of his wand, as far towards the shot as it has shot out (fast out, soft landing)
    private void Place()
    {
        Vector3 from = _by.WandTip, to = _shot.DrawnPosition;
        from.z = 0f;
        to.z = 0f;
        Vector2 d = to - from;
        float t = Mathf.Clamp01(_age / ExtendTime);
        float eased = 1f - (1f - t) * (1f - t);
        _beam.transform.SetPositionAndRotation(from, Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg));
        _beam.size = new Vector2(Mathf.Max(0.0001f, d.magnitude * eased), BeamHeight);
    }
}
