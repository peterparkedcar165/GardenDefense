using UnityEngine;
using UnityEngine.Rendering;

// the little sun the Sunflower gathers in front of her while she casts the Sunray, and throws up (Tommy, 2027-01-01, GD - Sunflower
// Sun Throw Prompt: "we're missing the the thing it throws. it should be a ball of fire/sun energy"). only for the eye: the cast and
// the Sunray don't wait for it. while it grows it goes by her Skill clip and not by a time of its own ("make sure that it respects
// the cast time and that it's thrown the moment the arms go up"), so another cast time, game speed or being frozen takes it along.
// once thrown it needs nothing from her. an object of its own, so it outlives her
public class SunflowerSun : MonoBehaviour
{
    private static readonly int SkillState = Animator.StringToHash("SunflowerSkill");
    private const string SkillClip = "SunflowerSkill";

    // seconds into her Skill clip: it starts to grow, its throw sound begins (it swells, so it is loud as the ball leaves), and her
    // leaves go up (sunflower_Skill_9)
    private const float Appears = 0.11f, ThrowSoundAt = 0.448f, Leaves = 0.5166f;
    private const int ChargeFrames = 48, LaunchFrames = 6, FlyFrames = 22;
    private const float LaunchRate = 60f, FlyRate = 16f;
    // his spot: 8 pixels to the side she faces, its middle 14 pixels over her feet. in tiles from her
    private static readonly Vector2 Spot = new Vector2(0.125f, -0.08125f);
    private const float Feet = -0.3f;
    // pixels up after t seconds: 300 t + 1300 t t
    private const float FlySpeed = 300f, FlyGrowth = 1300f;
    private const float FadeTime = 0.15f;
    // how far of the charge it is full size (her leaves are fully out), and the ball's own half width then, in pixels
    private const float FullAt = 0.59f, HalfWidth = 21f;
    // the glitter drawn in while it charges, as it leaves, and on its way up
    private const int DrawnIn = 26, AtThrow = 16;
    private const float DrawnInUntil = 0.877f, TrailASecond = 51f;

    private Plant owner;
    private Animator body;
    private SpriteRenderer drawnBody, ball;
    private SoundEffect summonSound, throwSound;
    private HeldSound summoning, throwing;
    private SortingGroup group;
    private SunGlitter glitter;
    private Sprite[] charge, fly;
    private Vector3 corner;     // where she stood as it began: the corner of the pixel grid its glitter is on
    private float clipLength, clipTime = -1f, waited, flying, fade = 1f, trailDue;
    private int drawnIn;
    private bool thrown, fading, gone;

    public static void Begin(Plant owner, Animator body, SpriteRenderer drawnBody, SoundEffect summonSound, SoundEffect throwSound)
    {
        if (owner == null || body == null || drawnBody == null || body.runtimeAnimatorController == null) return;
        Sprite[] charge = GlowArt.Sheet("Sunflower/SunCharge"), fly = GlowArt.Sheet("Sunflower/SunFly");
        if (charge.Length < ChargeFrames || fly.Length < FlyFrames) return;
        float length = 0f;
        foreach (AnimationClip clip in body.runtimeAnimatorController.animationClips)
            if (clip != null && clip.name == SkillClip) length = clip.length;
        if (length <= 0f) return;

        SunflowerSun sun = new GameObject("Sunflower Sun") { layer = drawnBody.gameObject.layer }.AddComponent<SunflowerSun>();
        sun.owner = owner;
        sun.body = body;
        sun.drawnBody = drawnBody;
        sun.summonSound = summonSound;
        sun.throwSound = throwSound;
        sun.charge = charge;
        sun.fly = fly;
        sun.clipLength = length;
        sun.corner = owner.transform.position + new Vector3(Spot.x, Spot.y, 0f);
        sun.group = sun.gameObject.AddComponent<SortingGroup>();
        sun.ball = GlowArt.Make("Ball", sun.transform, drawnBody.sortingLayerID, sun.gameObject.layer);
        sun.ball.enabled = false;
        sun.glitter = new SunGlitter(sun.corner, sun.transform, -1, sun.transform, 1, drawnBody.sortingLayerID, sun.gameObject.layer);
        sun.StandWithHer();
    }

    private void OnDestroy()
    {
        // its scene is gone, or it was cut off before the throw
        if (thrown) return;
        if (summoning != null) summoning.FadeOut(FadeTime);
        if (throwing != null) throwing.FadeOut(FadeTime);
    }

    // after her animator has moved on
    private void LateUpdate()
    {
        if (!thrown && !fading) Charge();
        else if (thrown) Fly();
        else
        {
            fade = Mathf.Max(0f, fade - Time.deltaTime / FadeTime);
            ball.color = new Color(1f, 1f, 1f, fade);
        }
        glitter.Tick(Time.deltaTime, fade);
        if ((gone || fade <= 0f) && glitter.Count == 0) Destroy(gameObject);
    }

    // it sorts at her feet, over her body and under her book ("make sure that the ball renders in front of the sunflower, but behind
    // the book"), which are one order below and above it. under the tree tops she is a group of her own: then it is in front of it
    private void StandWithHer()
    {
        transform.position = owner.transform.position + owner.BodyLift + new Vector3(0f, Feet, 0f);
        bool underTrees = owner.TryGetComponent(out SortingGroup hers) && hers.enabled;
        group.sortingLayerID = underTrees ? hers.sortingLayerID : drawnBody.sortingLayerID;
        group.sortingOrder = underTrees ? hers.sortingOrder : drawnBody.sortingOrder + 1;
    }

    private void Charge()
    {
        float before = clipTime;
        if (owner == null || !owner.IsAlive || body == null) { Cancel(); return; }
        clipTime = SkillClipTime();
        if (clipTime < 0f)
        {
            // her clip is over: it leaves now if that was the moment, or the cast was cut off. not begun yet: a little patience
            if (before >= ThrowSoundAt) Throw();
            else if (before >= 0f) Cancel();
            else if (!owner.IsFrozenSolid && (waited += Time.deltaTime) > 1f) Cancel();
            return;
        }
        StandWithHer();
        if (clipTime < Appears) return;

        if (summoning == null && !ball.enabled) summoning = HeldSound.Play(summonSound, null, GameSpeed, true);
        if (throwing == null && before < ThrowSoundAt && clipTime >= ThrowSoundAt) throwing = HeldSound.Play(throwSound, null, GameSpeed, true);

        // on the side she faces, its picture mirrored with her
        bool right = drawnBody.flipX;
        Vector3 at = owner.transform.position + owner.BodyLift + new Vector3(right ? Spot.x : -Spot.x, Spot.y, 0f);
        float way = Mathf.Clamp01((clipTime - Appears) / (Leaves - Appears));
        ball.enabled = true;
        ball.flipX = right;
        ball.sprite = charge[Mathf.Min(ChargeFrames - 1, (int)(way * ChargeFrames))];
        ball.transform.position = at;
        glitter.anchor = (at - corner) * GlowArt.PixelsPerTile;

        for (int due = Mathf.FloorToInt(DrawnIn * Mathf.Clamp01(way / DrawnInUntil)); drawnIn < due; drawnIn++)
        {
            // from out there 85% of the way in
            float angle = Random.value * Mathf.PI * 2f, reach = HalfWidth * Mathf.Clamp01(way / FullAt) + Random.Range(18f, 40f), life = Random.Range(0.22f, 0.38f);
            Vector2 from = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.9f) * reach;
            glitter.Add(from, from * (-0.85f / life), life, Random.value < 0.4f, Random.value < 0.5f, held: true, fades: true);
        }
        if (clipTime >= Leaves) Throw();
    }

    // how far into her Skill clip she is, in seconds, under 0 while she isn't in it
    private float SkillClipTime()
    {
        if (!body.isActiveAndEnabled) return clipTime;
        AnimatorStateInfo now = body.GetCurrentAnimatorStateInfo(0);
        if (body.IsInTransition(0))
        {
            AnimatorStateInfo next = body.GetNextAnimatorStateInfo(0);
            if (next.shortNameHash == SkillState) now = next;
        }
        return now.shortNameHash == SkillState ? now.normalizedTime * clipLength : -1f;
    }

    // her sounds are never slower than they were made, a slowed game leaves them as they are (Tommy, 2027-01-02: "make it so that the speed
    // cannot go lower than 1, it sounds really ugly when its slow")
    private static float GameSpeed => Mathf.Clamp(Time.timeScale, 1f, 4f);

    // she died or the cast was cut off: it fades and isn't thrown (a proposal of the prompt)
    private void Cancel()
    {
        fading = true;
        if (!ball.enabled) fade = 0f;
        if (summoning != null) summoning.FadeOut(FadeTime);
        if (throwing != null) throwing.FadeOut(FadeTime);
    }

    private void Throw()
    {
        thrown = true;
        ball.enabled = true;
        Vector2 at = glitter.anchor;
        for (int i = 0; i < AtThrow; i++)
        {
            float angle = Random.value * Mathf.PI * 2f, speed = Random.Range(50f, 130f);
            Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            glitter.Add(at + new Vector2(way.x * 6f, way.y * 2.5f), new Vector2(way.x * speed, way.y * speed * 0.45f + 18f), Random.Range(0.35f, 0.65f), i % 2 == 0, true);
        }
        Rise(at);
    }

    private void Fly()
    {
        if (gone) return;
        flying += Time.deltaTime;
        Vector2 at = glitter.anchor + new Vector2(0f, Rise(glitter.anchor));
        for (trailDue += Time.deltaTime * TrailASecond; trailDue >= 1f; trailDue -= 1f)
            glitter.Add(at + new Vector2(Random.Range(-10f, 10f), -Random.Range(13f, 52f)), new Vector2(0f, Random.Range(40f, 100f)), Random.Range(0.3f, 0.65f), Random.value < 0.35f, false);

        // off the top of the screen, with its tail
        Camera view = Camera.main;
        if (view == null ? flying > 2f : ball.transform.position.y - 1f > view.transform.position.y + view.orthographicSize)
        {
            gone = true;
            ball.enabled = false;
        }
    }

    // where it is on its way up, in whole pixels, and its frame: 6 as it is let go, then 16 over and over
    private float Rise(Vector2 from)
    {
        float up = Mathf.Round(FlySpeed * flying + FlyGrowth * flying * flying), launch = LaunchFrames / LaunchRate;
        ball.transform.position = corner + new Vector3(from.x, from.y + up, 0f) / GlowArt.PixelsPerTile;
        ball.sprite = fly[flying < launch ? Mathf.Min(LaunchFrames - 1, (int)(flying * LaunchRate)) : LaunchFrames + (int)((flying - launch) * FlyRate) % (FlyFrames - LaunchFrames)];
        return up;
    }
}
