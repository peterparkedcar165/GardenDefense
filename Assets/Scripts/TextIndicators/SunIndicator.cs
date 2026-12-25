using UnityEngine;
using TMPro;

public class SunIndicator : TextIndicator
{
    // from the end of the text to the middle of the icon: half the icon (0.5 units since Tommy's 32 px sun, 2026-12-25; it was
    // 0.375, with 0.2 here) and the same sliver between them as before; tune to taste
    private const float IconGap = 0.2625f;

    // same launch speed as DamageIndicator
    protected override float MinVerticalSpeed => 1f;
    protected override float MaxVerticalSpeed => 1.25f;

    // loaded once on first use instead of a resources lookup on every sun gain
    private static GameObject prefab;

    public static void Spawn(Vector3 position, int amount)
    {
        if (prefab == null) prefab = Resources.Load<GameObject>("SunIndicator");
        GameObject go = Object.Instantiate(prefab, position, Quaternion.identity);
        SunIndicator indicator = go.GetComponent<SunIndicator>();
        if (indicator != null) indicator.Initialize(amount);
    }

    // bonus sun gain (e.g. from Aeonium bloom, Sun Mark) now looks identical to regular sun gain
    public static void SpawnBonus(Vector3 position, int amount) => Spawn(position, amount);

    public void Initialize(int amount)
    {
        shrink = false;
        tmpText.fontStyle = FontStyles.Bold;
        tmpText.color = new Color(1f, 0.95f, 0f);
        tmpText.text  = $"+{amount}";
        PositionIconAfterText(IconGap);
    }
}
