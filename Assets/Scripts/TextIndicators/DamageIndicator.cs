using UnityEngine;
using TMPro;

public class DamageIndicator : TextIndicator
{
    protected override float MinVerticalSpeed => 1f;
    protected override float MaxVerticalSpeed => 1.25f;

    // loaded once on first use instead of a resources lookup on every hit
    private static GameObject prefab;

    // a crit's outline: the font's black outline, thicker (Tommy, 2026-12-24: "crit damages to also have a darker outline"; 0.5,
    // was 0.3; the font's own is 0.159), on one material every crit number shares
    private const float CritOutlineWidth = 0.5f;
    private static Material normalMaterial, critMaterial;

    public static void Spawn(Vector3 position, float damage, ElementalType elementalType, bool isCrit)
    {
        if (!SettingsManager.ShowDamageIndicators) return;
        // Initialize destroys these before they are ever drawn, so skip making them at all
        if (damage <= 0.5f) return;

        if (prefab == null) prefab = Resources.Load<GameObject>("DamageIndicator");
        GameObject go = Object.Instantiate(prefab, position, Quaternion.identity);
        DamageIndicator indicator = go.GetComponent<DamageIndicator>();
        if (indicator != null) indicator.Initialize(damage, elementalType, isCrit);
    }

    public void Initialize(float damage, ElementalType elementalType, bool isCrit)
    {
        shrink = false;
        gravity = 2f;
        lifetime = 1f;

        if (damage <= 0.5f) { Destroy(gameObject); return; }

        Color color;
        switch (elementalType)
        {
            case ElementalType.Fire:    color = new Color(1f, 0.4f, 0f);    break;
            case ElementalType.Water:   color = new Color(0.2f, 0.6f, 1f);  break;
            case ElementalType.Grass:  color = new Color(0.3f, 1f, 0.2f);  break;
            case ElementalType.Ice:     color = new Color(0f, 1f, 1f);      break;
            case ElementalType.Poison:  color = new Color(0.6f, 0.1f, 0.8f); break;
            case ElementalType.Wind:    color = new Color(0.85f, 1f, 0.85f); break;
            default:                    color = Color.white; break; // physical: white, as its name in the texts (Tommy, 2026-12-26)
        }

        // size scales with damage, clamped to a 2.5-3.5 range (cap reached at 250 damage)
        tmpText.fontSize = Mathf.Clamp(2.5f + damage * 0.004f, 2.5f, 3.5f);

        if (normalMaterial == null) normalMaterial = tmpText.fontSharedMaterial;
        if (isCrit)
        {
            tmpText.fontStyle = FontStyles.Bold | FontStyles.Italic;
            tmpText.fontSize *= 1.15f;
            if (critMaterial == null && normalMaterial != null)
            {
                critMaterial = new Material(normalMaterial) { name = "Damage Number Crit" };
                critMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, CritOutlineWidth);
            }
            if (critMaterial != null) tmpText.fontSharedMaterial = critMaterial;
        }
        else
        {
            tmpText.fontStyle = FontStyles.Normal;
            if (normalMaterial != null) tmpText.fontSharedMaterial = normalMaterial;
        }

        tmpText.color = color;
        int rounded = Mathf.RoundToInt(damage);
        tmpText.text = isCrit ? rounded + "!" : rounded.ToString();
    }
}
