using UnityEngine;

// one sprite per element, assigned in the Inspector (the sprites themselves can live anywhere -
// only this asset itself needs to sit in a Resources folder so it can be loaded by name)
[CreateAssetMenu(fileName = "PrimerIconSet", menuName = "Scriptable Objects/Primer Icon Set")]
public class PrimerIconSet : ScriptableObject
{
    public Sprite fire, water, grass, poison, ice, wind;

    [Header("Layout")]
    // the icon's size: world units per sprite unit. 0.244140625 (Tommy, 2026-12-24): the 32 px icons (1.024 units at 31.25 PPU)
    // drawn 16 game pixels wide (0.25 units), the same art scaled to half, not redrawn (it was 0.48828125 from 2026-12-22,
    // 32 game pixels, one icon pixel to one game pixel)
    public float iconScale = 0.35f;
    // art pixels between the top of the insect's health bar and the icon's bottom (it sits right above the bar, in
    // front of it, whether the bar shows or not)
    [Min(0)] public int gapAboveBar = 1;
    // only for an insect still on the old health bar (no PlantWidgetStyle): the icon's height over its body
    public float iconHeight = 0.9f;

    public Sprite Get(ElementalType type) => type switch
    {
        ElementalType.Fire   => fire,
        ElementalType.Water  => water,
        ElementalType.Grass  => grass,
        ElementalType.Poison => poison,
        ElementalType.Ice    => ice,
        ElementalType.Wind   => wind,
        _ => null
    };
}
