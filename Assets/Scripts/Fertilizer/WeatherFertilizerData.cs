using UnityEngine;

// one data type for every "set the level's weather" fertilizer (sunny, rainy and snowy day): one
// asset per weather
[CreateAssetMenu(fileName = "WeatherFertilizer", menuName = "Scriptable Objects/Fertilizer/Set Weather")]
public class WeatherFertilizerData : FertilizerData
{
    // its paper bag icon's symbol, the mulches' categories (proposal, Tommy, 2026-11-24: the weather boosts an element's damage)
    protected override MulchSymbol DefaultSymbol => MulchSymbol.Attack;

    public WeatherType weather = WeatherType.Sunny;
    public int intensity = 1;

    public override FertilizerEffect CreateEffect() => new WeatherFertilizerEffect(this);

    // the weather's name in its element's colour (Tommy, 2026-12-07)
    public override string GetDescription() =>
        $"Change the weather to <color={PlantData.ElementalColor(WeatherElement(weather, elementalType))}>{weather}</color>.";

    // the element a weather favours: sunny fire, rain water, snow ice, windy wind; any other its fertilizer's own element
    public static ElementalType WeatherElement(WeatherType w, ElementalType otherwise) => w switch
    {
        WeatherType.Sunny => ElementalType.Fire,
        WeatherType.Rain  => ElementalType.Water,
        WeatherType.Snow  => ElementalType.Ice,
        WeatherType.Windy => ElementalType.Wind,
        _                 => otherwise
    };
}
