using UnityEngine;
using UnityEngine.Rendering.Universal;

// Firefly's attack: lights up what it bites, giving away its position. a plant, and since 2026-12-27 an insect too: from a
// Firefly under Mind Control, or from an enemy's on an insect that was turned or on the Acorn Knight's Buckler. Only grants
// its own light if the target isn't already glowing from some other source (its own kit, a weather exposure effect, etc.) -
// checked once at apply time, matching how those other lightEmissionRangeAdder sources already work (see Plant.UpdateStats)
public class GlowingSwarmEffect : StatusEffect
{
    private const float glowRadius = 0.75f;
    public static readonly Color GlowColor = new Color(0.85f, 0.73f, 0.28f);
    // on an insect, as bright as the Firefly's own light (Firefly.UpdateStats)
    private const float InsectGlowIntensity = 0.5f;

    private bool _grantedLight;
    private bool _colored;
    // a plant draws a light for its light range itself, an insect doesn't: it gets this one
    private Light2D _insectLight;
    private LightFader _insectFader;

    public GlowingSwarmEffect(Entity target, float duration, int level, Entity source)
        : base(target, duration, level, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Fire;
    }

    public override string GetName() => "<color=#D9BB48>Glowing Swarm</color>";
    public override string GetDescription() =>
        $"Emits a <color=#D9BB48><b>{glowRadius:F2}</b></color>-radius light, revealing the {(target is Insect ? "insect" : "plant")}'s position.";

    // the next bite's takes the light over from the one it replaces, so it stays on. until 2026-12-27 it found the target
    // still glowing from that one and granted none: the light went out on every second bite
    public override void OnReapply(StatusEffect previous)
    {
        if (previous is not GlowingSwarmEffect before || !before._grantedLight) return;
        _grantedLight = true;
        _colored = before._colored;
        _insectLight = before._insectLight;
        _insectFader = before._insectFader;
        before._grantedLight = false;
        before._insectLight = null;
        before._insectFader = null;
    }

    public override void OnApply()
    {
        if (_grantedLight) return;   // taken over (OnReapply)
        _grantedLight = target.lightEmissionRange <= 0f;
        if (!_grantedLight) return;
        target.lightEmissionRangeAdder += glowRadius;
        if (target is Insect) LightInsect();
    }

    private void LightInsect()
    {
        // no lights on a day level
        if (DarknessManager.instance == null) return;
        Transform visualRoot = target.transform.Find("Visual");
        if (visualRoot == null) visualRoot = target.transform;

        GameObject lightObj = new GameObject("GlowingSwarmLight");
        lightObj.transform.SetParent(visualRoot);
        lightObj.transform.localPosition = Vector3.zero;

        _insectLight = lightObj.AddComponent<Light2D>();
        _insectLight.lightType = Light2D.LightType.Point;
        _insectLight.color = GlowColor;
        _insectLight.falloffIntensity = 0.5f;
        _insectLight.pointLightOuterRadius = glowRadius;
        _insectLight.pointLightInnerRadius = glowRadius * 0.3f;
        _insectLight.enabled = DarknessManager.LightsVisible;

        _insectFader = lightObj.AddComponent<LightFader>();
        _insectFader.Setup(_insectLight, InsectGlowIntensity);
        _insectFader.FadeIn();
    }

    // the Light2D itself is only created lazily (by Plant.UpdateStats, next frame) once
    // lightEmissionRange actually becomes positive, so the color can't be set until then -
    // polled here each tick until it exists, then set once
    public override void OnTick(float deltaTime)
    {
        if (target is Insect)
        {
            // off while sunlight has the point lights switched off, as a plant's
            if (_insectLight != null) _insectLight.enabled = DarknessManager.LightsVisible;
            return;
        }
        if (_colored || !_grantedLight) return;
        var light = target.GetComponentInChildren<Light2D>();
        if (light == null) return;
        light.color = GlowColor;
        _colored = true;
    }

    public override void OnExpire()
    {
        if (_grantedLight)
            target.lightEmissionRangeAdder -= glowRadius;
        if (_insectFader != null)
            _insectFader.FadeOut(destroyOnComplete: true);
    }

    // the insect died: its light fades out where it was
    public override void OnTargetDied()
    {
        if (_insectFader == null) return;
        _insectFader.transform.SetParent(null);
        _insectFader.FadeOut(destroyOnComplete: true);
        _insectFader = null;
        _insectLight = null;
    }
}
