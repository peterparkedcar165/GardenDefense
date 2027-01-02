using System.Collections.Generic;
using UnityEngine;

// what a Scorch looks like (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt): his small flames from Burn, fewer of them, smoke over the top of the
// body, and the body chars from its edges with a glowing rim (ScorchBody in ShooterInsects.hlsl, drawn by MindBody). one for each body, and a
// new Scorch on top goes on with the same one. it goes by the effects the body has right now. on an insect it looks the same
public class ScorchLight : BodyShow
{
    private const int SmokeOrder = 19;
    private const float ComesSeconds = 0.4f, FlamesASecond = 4f, SmokeASecond = 11f;

    private static readonly Dictionary<Entity, ScorchLight> byBody = new Dictionary<Entity, ScorchLight>();
    private static readonly Stack<ScorchLight> spare = new Stack<ScorchLight>();

    private BodySpot _on;
    private BurnFlames.Fire _fire;
    private float _age, _strong, _seed, _due;
    private readonly ReactionPuffs _smoke = new ReactionPuffs();

    public static void Forget() => byBody.Clear();

    public static void On(Entity body)
    {
        if (body == null) return;
        // held first: the first one of a level forgets the last level's
        BodySpot spot = BodyLights.Hold(body);
        if (byBody.TryGetValue(body, out ScorchLight burning))
        {
            BodyLights.Release(ref spot);
            // only the smoke of an old one was left
            if (burning._strong <= 0f) burning._age = 0f;
            return;
        }
        ScorchLight light = spare.Count > 0 ? spare.Pop() : new ScorchLight();
        light._on = spot;
        light._fire = new BurnFlames.Fire(body, FlamesASecond);
        light._age = light._strong = light._due = 0f;
        light._seed = Random.Range(0, 100);
        byBody[body] = light;
        BodyLights.Add(light);
    }

    public override bool Step(float seconds)
    {
        _smoke.Step(seconds);
        bool alive = Rhodiola.Alive(_on.on), burns = alive && _on.on.GetEffect<ScorchEffect>() != null;
        _strong = alive ? Mathf.MoveTowards(_strong, burns ? 1f : 0f, seconds / ComesSeconds) : 0f;
        _age += seconds;
        if (burns)
        {
            _fire.Burn(seconds);
            if (_on.Seen)
                for (_due += SmokeASecond * seconds; _due >= 1f; _due--)
                    _smoke.Add(_on.Middle + new Vector2(Random.Range(-10f, 10f), _on.Size.y * 0.5f), new Vector2(0f, Random.Range(18f, 34f)), 0.4f, 0f, 1.6f,
                        Random.Range(3.5f, 8f), Random.Range(0.8f, 1.5f), Random.Range(0.4f, 0.7f));
        }
        return burns || _strong > 0f || _smoke.Count > 0;
    }

    public override void Draw()
    {
        if (_strong > 0f) _on.Scorch(_age, _strong, _seed);
        ShooterPiece.Cloud(_on, SmokeOrder, _smoke, ShooterPiece.Smoke);
    }

    public override void End()
    {
        // not ==: the body may be gone already, which reads as null but still has its place here
        if (!ReferenceEquals(_on.on, null) && byBody.TryGetValue(_on.on, out ScorchLight light) && light == this) byBody.Remove(_on.on);
        BodyLights.Release(ref _on);
        _fire = null;
        spare.Push(this);
    }
}
