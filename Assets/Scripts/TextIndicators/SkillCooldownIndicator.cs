using UnityEngine;
using TMPro;

// shown on every plant whose Skill Cooldown just got cut by a fixed amount (Plant.ReduceSkillCooldown).
// reuses the HealIndicator prefab/sizing (same lightweight pattern ShieldIndicator uses) rather
// than needing its own prefab, then overrides the color and text
public static class SkillCooldownIndicator
{
    private static readonly Color WindColor = new Color(0.85f, 1f, 0.85f);

    public static void Spawn(Vector3 position, float amount)
    {
        GameObject go = Object.Instantiate(HealIndicator.Prefab, position, Quaternion.identity);
        HealIndicator indicator = go.GetComponent<HealIndicator>();
        if (indicator != null) indicator.Initialize(amount);
        TMP_Text tmp = go.GetComponent<TMP_Text>();
        if (tmp == null) return;
        tmp.color = WindColor;
        tmp.fontStyle = FontStyles.Bold;
        tmp.text = $"-{Mathf.RoundToInt(amount)}";
    }
}
