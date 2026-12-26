using UnityEngine;
using UnityEngine.SceneManagement;

public class ScoutAnt : Ant
{
    [SerializeField] private float buffRadius = 3f;
    [SerializeField] private float speedBonus = 0.4f;
    // Mind Controlled it helps the garden's insects instead, and the plants with Attack Speed (Tommy, 2026-12-26,
    // Insect.OwnSide). how much is Claude's number (proposal)
    [SerializeField] private float plantAttackSpeedBonus = 0.2f;

    private float scanTimer = 0f;
    private const float scanInterval = 0.5f;
    // a little longer than the scan, so it doesn't go out for a frame between two scans
    private const float buffDuration = 0.6f;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
    }

    protected override void Update()
    {
        base.Update();
        scanTimer += Time.deltaTime;
        if (scanTimer >= scanInterval)
        {
            scanTimer = 0f;
            EncourageAllies();
        }
    }

    public override string GetName() => "<color=#8B4513>Scout Ant</color>";

    public override string GetAbilityDescription() => team == Team.Friendly
        ? $"Grants <color=green><b>Scout's Encouragement</b></color> to allied insects and plants within a <color=green><b>{buffRadius:F0}</b></color>-radius, " +
          $"increasing the insects' Movement Speed by <color=green><b>+{speedBonus:F1}</b></color> and the plants' Attack Speed by <color=green><b>{plantAttackSpeedBonus * 100f:0.#}%</b></color>."
        : $"Grants <color=green><b>Scout's Encouragement</b></color> to other insects within a <color=green><b>{buffRadius:F0}</b></color>-radius, " +
          $"increasing Movement Speed by <color=green><b>+{speedBonus:F1}</b></color>.";

    private void EncourageAllies()
    {
        foreach (Insect insect in OwnSide)
        {
            if (insect == null || !insect.IsAlive || insect is ScoutAnt) continue;
            Encourage(insect, speedBonus);
        }
        if (team != Team.Friendly) return;
        foreach (Plant plant in Plant.allPlants)
            if (plant != null && plant.IsAlive) Encourage(plant, plantAttackSpeedBonus);
    }

    private void Encourage(Entity ally, float bonus)
    {
        if (Vector3.Distance(transform.position, ally.transform.position) > buffRadius) return;

        ScoutsEncouragementEffect existing = ally.GetEffect<ScoutsEncouragementEffect>();
        if (existing != null)
            existing.duration = buffDuration;
        else
            ally.ApplyEffect(new ScoutsEncouragementEffect(ally, buffDuration, 1, this, bonus));
    }
}
