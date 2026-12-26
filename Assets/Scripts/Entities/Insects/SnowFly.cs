using UnityEngine;
using UnityEngine.Serialization;

public class SnowFly : FlyingInsect, ICryotolerant
{
    [FormerlySerializedAs("snowArmorBonus")] public float snowDefenseBonus = 25f;

    private SnowFlyData SFData => data as SnowFlyData;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        if (SFData != null)
            snowDefenseBonus = SFData.snowDefenseBonus;
    }

    public override void UpdateStats()
    {
        bool isSnowing = WeatherManager.instance != null && WeatherManager.instance.HasWeather(WeatherType.Snow);
        float bonus = isSnowing ? snowDefenseBonus : 0f;
        defenseAdder += bonus;
        base.UpdateStats();
        defenseAdder -= bonus;

        // slowing effects can never bring movement speed below its base value
        movementSpeed = Mathf.Max(movementSpeed, baseMovementSpeed);
        flightSpeed = 2f * movementSpeed;
    }

    // cryotolerance and flying are added by Insect.TraitLines
    public override string GetAbilityDescription() =>
        $"Increase <color=#00CED1><b>Defense</b></color> by <color=#00CED1><b>{(SFData?.snowDefenseBonus ?? snowDefenseBonus):F0}</b></color> when it snows." +
        "\n\nCannot be slowed past its base Movement Speed.";
}
