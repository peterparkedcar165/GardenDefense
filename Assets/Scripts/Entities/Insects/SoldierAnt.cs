using System.Collections;
using UnityEngine;

public class SoldierAnt : Ant
{
    protected override void Awake()
    {
        base.Awake();
        LoadData();

        // once seen, TryShow would only turn it down (and log) four seconds later on every spawn
        if (ProceduralLevel.CurrentConfig != null && ProceduralLevel.CurrentConfig.levelNumber == 1
            && !(TutorialManager.instance != null && TutorialManager.instance.HasSeen(TutorialIds.Level1SoldierAntAppears)))
            StartCoroutine(TriggerSoldierAntTutorialAfterDelay());
    }

    // first-ever Soldier Ant spawn pauses the game for a short explainer (see
    // TutorialContent.Level1SoldierAntAppears), 4 seconds after it appears rather than
    // instantly - harmless to attempt on every spawn since TryShow no-ops once seenTutorials
    // already has it. Unity stops this coroutine automatically if this ant dies/despawns first
    private IEnumerator TriggerSoldierAntTutorialAfterDelay()
    {
        yield return new WaitForSeconds(4f);

        if (TutorialManager.instance != null
            && TutorialManager.instance.TryShow(TutorialIds.Level1SoldierAntAppears, TutorialContent.Level1SoldierAntAppears,
                TutorialSpeaker.AcornKnight, () => GameManager.instance.SetPause(false)))
        {
            GameManager.instance.SetPause(true);
        }
    }

    // moved here from the Worker Ant (Tommy, 2026-11-24). nothing reads eatMultiplier yet: the game
    // has no path blockers, so this only shows in the description for now
    public override float eatMultiplier => 1.5f;

    // it took 8 less from every physical hit until 2026-12-26: 50% Physical Resistance in its data instead (Claude's proposal)
    public override string GetAbilityDescription() =>
        $"Deals <b>{eatMultiplier:F1}x</b> damage to path blockers.";
}
