using UnityEngine;
using TMPro;

public class StatusIndicator : TextIndicator
{
    // same launch speed as DamageIndicator
    protected override float MinVerticalSpeed => 1f;
    protected override float MaxVerticalSpeed => 1.25f;

    // loaded once on first use instead of a resources lookup on every status text
    private static GameObject prefab;

    // an elemental reaction's name stays a second, and on the real clock (Tommy, 2026-12-31: "make it 1 second, and no time scale"),
    // fully visible for the first half of it. it was 0.6 s of game time, fading from the start, as every other status text still is. it
    // rises as far as those do, only slower (Claude's picks)
    private const float ReactionSeconds = 1f, ReactionHold = 0.5f;

    public static void Spawn(Vector3 position, string text, Color color, bool reaction = false)
    {
        if (!SettingsManager.ShowStatusEffectIndicators) return;

        if (prefab == null) prefab = Resources.Load<GameObject>("StatusIndicator");
        GameObject go = Object.Instantiate(prefab, position, Quaternion.identity);
        StatusIndicator indicator = go.GetComponent<StatusIndicator>();
        if (indicator == null) return;
        indicator.Initialize(text, color);
        if (reaction) indicator.StayAsReaction();
    }

    private void StayAsReaction()
    {
        float slower = lifetime / ReactionSeconds;
        verticalSpeed *= slower;
        horizontalDrift *= slower;
        lifetime = ReactionSeconds;
        hold = ReactionHold;
        realTime = true;
    }

    public void Initialize(string text, Color color)
    {
        shrink = false;
        tmpText.color     = color;
        tmpText.fontStyle = FontStyles.Bold | FontStyles.Italic;
        tmpText.fontSize += 1f;
        tmpText.fontSize *= 0.5f;
        tmpText.text      = text;
    }
}
