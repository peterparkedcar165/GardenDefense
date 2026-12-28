using UnityEngine;

// the Calendula's backfire bolt (Tommy, 2026-12-01): shot by one of her golden wisps at an insect that hit her (or the plant
// her sent wisp guards) with direct Magic damage, it flies after that insect and deals Fire Magic counter damage when it
// reaches it. it fizzles if the insect dies on the way, and goes with the Calendula. a wisp's normal attack (Petals' max
// level) is the same bolt with the attack tags. it looks like the Tansy's fireball (Tommy, 2026-12-25: "the same sprite as the
// tansy's fireball projectile"): her Calendula.WispBoltFrames looping on the fireball clip's own timing, turned to face where
// it flies (the art faces left); with no frames, the old golden wisp sprite. half of what it was, which was about 75% of a
// wisp's size (Tommy, 2026-12-28: "reduce the size of the calendula wisp's projectile to half"): 0.15 scale draws its 16 by 10
// art about 10 by 6 game pixels, a wisp being about 23 by 18 (the Tansy's own fireball is at 0.6). it breaks on an obstacle or a
// cliff in its way unless it has climbed higher than they are, like every shot (Tommy, 2026-12-28)
public class CalendulaBolt : MonoBehaviour
{
    private const float BoltScale = 0.045f;
    private const float FireballScale = 0.15f;
    private const float FireballFacing = 180f;
    // when each frame of the Tansy fireball's clip (CalendulaProjectilesClip) ends, the last the clip's own loop point
    private static readonly float[] FrameEnds = { 0.11666667f, 0.23333333f, 0.38333333f, 0.5f, 0.51666665f };
    private const float HitDistance = 0.12f;
    // made once and shared by every bolt: nothing writes into them
    private static readonly DamageTag[] Tags = { DamageTag.Counter, DamageTag.PassiveDamage, DamageTag.Projectile, DamageTag.SingleTarget };
    // a wisp's normal attack: an attack, and coordinated damage (Tommy, 2026-12-02)
    public static readonly DamageTag[] AttackTags = { DamageTag.Attack, DamageTag.Coordinated, DamageTag.Projectile, DamageTag.SingleTarget };

    private Calendula owner;
    private Insect target;
    private float damage;
    private float speed;
    private DamageTag[] tags = Tags;
    private SpriteRenderer sr;
    private Sprite[] frames;
    private float clock;
    // the ground under it, from the middle of the plant its wisp circles to its insect's feet, and how high over it it is
    private Vector2 ground, firedFrom;
    private bool fromHigh;
    private float height = BodyHeight;
    private const float BodyHeight = 0.4f;

    public static void Create(Calendula owner, Sprite look, Vector3 at, Plant circled, Insect target, float damage, float speed,
        int sortingLayer, int sortingOrder, DamageTag[] tags = null)
    {
        GameObject go = new GameObject("Backfire Bolt");
        go.transform.position = at;
        Sprite[] frames = owner != null ? owner.WispBoltFrames : null;
        bool fireball = frames != null && frames.Length > 0 && frames[0] != null;
        go.transform.localScale = Vector3.one * (fireball ? FireballScale : BoltScale);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = fireball ? frames[0] : look;
        sr.sortingLayerID = sortingLayer;
        sr.sortingOrder = sortingOrder + 1;
        CalendulaBolt bolt = go.AddComponent<CalendulaBolt>();
        bolt.owner = owner;
        bolt.target = target;
        bolt.damage = damage;
        bolt.speed = speed;
        bolt.tags = tags ?? Tags;
        bolt.sr = sr;
        bolt.frames = fireball ? frames : null;
        bolt.ground = bolt.firedFrom = circled != null ? circled.transform.position : at;
        bolt.fromHigh = circled != null ? circled.OnHighground : LineOfSight.HighAt(at);
        if (fireball) bolt.Face(target != null ? target.GetAimPoint() - at : Vector3.left);
    }

    // the fireball's frame for this point of its loop
    private void Animate()
    {
        if (frames == null) return;
        clock = (clock + Time.deltaTime) % FrameEnds[FrameEnds.Length - 1];
        int i = 0;
        while (i < FrameEnds.Length - 1 && clock >= FrameEnds[i]) i++;
        Sprite frame = frames[Mathf.Min(i, frames.Length - 1)];
        if (frame != null) sr.sprite = frame;
    }

    private void Face(Vector3 heading)
    {
        if (heading.sqrMagnitude < 0.000001f) return;
        float angle = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle - FireballFacing);
    }

    private void Update()
    {
        if (owner == null || !owner.IsAlive || target == null || !target.IsAlive)
        {
            Destroy(gameObject);
            return;
        }
        Vector3 goal = target.GetAimPoint();
        goal.z = transform.position.z;
        if (frames != null)
        {
            Animate();
            Face(goal - transform.position);
        }
        float left = Vector3.Distance(transform.position, goal);
        float share = left > 0.0001f ? Mathf.Clamp01(speed * Time.deltaTime / left) : 1f;
        transform.position = Vector3.Lerp(transform.position, goal, share);
        if (Stopped(share)) return;
        if (Vector3.Distance(transform.position, goal) > HitDistance) return;
        target.Damage(damage, DamageType.Magic, ElementalType.Fire, owner, true, tags);
        Destroy(gameObject);
    }

    // its step over the ground, the same share of the way as the drawn one. a normal attack breaks with the sound of her hit
    private bool Stopped(float share)
    {
        Vector2 from = ground, feet = target.transform.position;
        float heightFrom = height;
        ground = Vector2.Lerp(ground, feet, share);
        height = Mathf.Lerp(height, target.GetAimPoint().y - feet.y, share);
        if (heightFrom > Projectile.FliesOverHeight || !LineOfSight.Blocked(from, ground, fromHigh, firedFrom, out _)) return false;
        if (tags == AttackTags && owner.data != null) SfxPlayer.Play(owner.data.hitSound, transform.position);
        Destroy(gameObject);
        return true;
    }
}
