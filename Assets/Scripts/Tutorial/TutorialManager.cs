using UnityEngine;

// central entry point for one-time tutorial popups. call TryShow(id, pages) from wherever a
// tutorial should trigger (level start, a specific UI's first open, etc) - it no-ops if that id
// has already been seen (SaveData.seenTutorials), otherwise shows the pages through
// TutorialPopupUI and marks it seen once the player clicks through the last page.
// per-scene singleton, same convention as SkillTargetingManager/PlantUpgradeUI - lives on the
// same Canvas as its popup, no DontDestroyOnLoad needed since each gameplay scene has its own
public class TutorialManager : MonoBehaviour
{
    public static TutorialManager instance;

    [SerializeField] private TutorialPopupUI popup;

    // one PlantData reference per TutorialSpeaker - portrait/name shown on the popup come
    // straight from the matching plant's own icon/displayName (see ResolveSpeaker), so there's
    // no separate portrait art to maintain
    [Header("Speakers")]
    [SerializeField] private PlantData acornKnightSpeaker;
    [SerializeField] private PlantData sunflowerSpeaker;
    [SerializeField] private PlantData waterlilySpeaker;

    private PlantData ResolveSpeaker(TutorialSpeaker speaker) => speaker switch
    {
        TutorialSpeaker.AcornKnight => acornKnightSpeaker,
        TutorialSpeaker.Sunflower => sunflowerSpeaker,
        TutorialSpeaker.Waterlily => waterlilySpeaker,
        _ => null,
    };

    // id of whichever tutorial the popup is currently running, so gameplay code can gate
    // actions on a specific tutorial being active (see IsTutorialActive/IsWaitingForEvent)
    private string currentId;
    // the plant speaking in it, for the pages that wait for that plant to be placed (NotifyPlantPlaced)
    private PlantData currentSpeaker;

    // latches true (for the rest of this session) the first time Level1PlantInfo's Attack
    // upgrade page is reached, or immediately if that tutorial was already completed in an
    // earlier session - see Level1UpgradesLocked
    private bool level1UpgradeGateReached;

    private void Awake()
    {
        // the whole Canvas this lives on persists across scene loads (see PersistentCanvas),
        // and every level scene also carries its own throwaway copy that gets destroyed the
        // instant it notices the real one already exists. that copy's Awake still runs once
        // before it dies though - without this guard it would steal the static instance
        // reference out from under the real, surviving TutorialManager
        if (instance != null) return;
        instance = this;
        Debug.Log("[Tutorial] TutorialManager.Awake - instance set, popup=" + (popup != null ? popup.name : "NULL"));
    }

    // returns true only if this call actually started showing the popup (lets callers that
    // need a side effect tied to the tutorial genuinely appearing, e.g. pausing the game, avoid
    // doing that when it's already been seen). onComplete, if given, runs right after the
    // tutorial is marked seen - e.g. to resume play once its last page closes
    public bool TryShow(string id, TutorialPage[] pages, TutorialSpeaker speaker, System.Action onComplete = null) =>
        TryShow(id, pages, ResolveSpeaker(speaker), onComplete);

    // the same with the speaker's own data, for a plant's introduction (PlantTutorials)
    public bool TryShow(string id, TutorialPage[] pages, PlantData data, System.Action onComplete = null)
    {
        if (string.IsNullOrEmpty(id) || pages == null || pages.Length == 0)
        {
            Debug.Log($"[Tutorial] TryShow('{id}') aborted - id or pages missing (pages count={pages?.Length ?? -1})");
            return false;
        }
        if (SaveManager.instance == null)
        {
            Debug.Log($"[Tutorial] TryShow('{id}') aborted - SaveManager.instance is NULL");
            return false;
        }
        if (popup == null)
        {
            Debug.Log($"[Tutorial] TryShow('{id}') aborted - popup reference is NULL (not wired in the Inspector?)");
            return false;
        }
        // already up: a second trigger (two primers landing close together) mustn't restart it
        if (popup.IsShowing && currentId == id) return false;
        // no log here: this is hit on every trigger of a tutorial already seen (every primer in
        // level 2, for one)
        if (SaveManager.instance.saveData.seenTutorials.Contains(id))
            return false;

        if (data == null)
            Debug.LogWarning($"[Tutorial] TryShow('{id}') - no PlantData for its speaker (portrait/name will be blank)");

        // the popup takes the plant's icon, idle, name and element colour from its data (the frames are no longer tinted)
        Debug.Log($"[Tutorial] TryShow('{id}') showing {pages.Length} page(s)");
        currentId = id;
        currentSpeaker = data;
        popup.Show(pages, data, () => { MarkSeen(id); onComplete?.Invoke(); });
        return true;
    }

    // forwards a named in-game action to the active popup, which only reacts if it's currently
    // on a page waiting for this exact id - harmless to call any time, tutorial active or not
    public void NotifyEvent(string eventId)
    {
        // no log here: this runs on every placement, click, hover and mulch pickup
        if (popup == null) return;
        popup.NotifyEvent(eventId);
    }

    // a plant was placed: moves on the page of its own introduction that waits for it, whatever the tile
    public void NotifyPlantPlaced(PlantData placed)
    {
        if (placed != null && currentSpeaker != null && placed.plantName == currentSpeaker.plantName)
            NotifyEvent(TutorialEvents.PlaceThisPlant);
    }

    // true while this exact tutorial id is the one currently showing - lets gameplay code
    // block unrelated actions (e.g. pausing) for the duration of a specific tutorial
    public bool IsTutorialActive(string id) => popup != null && popup.IsShowing && currentId == id;

    // true while any tutorial popup is up, regardless of which one - used to block actions
    // (e.g. hotkey plant selection) that would let the player skip past what it's teaching
    public bool IsAnyTutorialActive => popup != null && popup.IsShowing;

    // true while Escape should be swallowed instead of reaching Settings/Level Selector/Skill
    // Tree/etc - every one of those systems' own Escape check ANDs this in, so a tutorial can
    // never be backed out of or covered up before its last page is actually reached
    // (2026-12-30: and while a tooltip is kept open with Left Alt, whose Escape lets it go and nothing else)
    public static bool BlocksEscape => (instance != null && instance.IsAnyTutorialActive) || TooltipPin.BlocksEscape;

    // true while the active popup is sitting on a page waiting for this exact event id - lets
    // gameplay code temporarily restrict an action to only the one the tutorial is teaching
    // (e.g. only allow placing on Dirt while that page is up)
    public bool IsWaitingForEvent(string eventId) => popup != null && popup.IsShowing && popup.CurrentWaitEventId == eventId;

    // true if placing the Acorn Knight on this tile type would skip ahead of what
    // Level1StartLevel's current page is specifically teaching (see Tile.cs/CursorIcon.cs)
    public bool BlocksAcornKnightPlacement(TileType tileType)
    {
        if (tileType == TileType.Grass && IsWaitingForEvent(TutorialEvents.PlaceAcornKnightOnDirt)) return true;
        if (tileType == TileType.Dirt && IsWaitingForEvent(TutorialEvents.PlaceAcornKnightOnGrass)) return true;
        return false;
    }

    // true while the current page is waiting on the player placing a plant (any of the "Place X
    // on Y" tutorial events, or a plant's own introduction). lets PlantBar let the number keys through on these pages instead of
    // blocking them like every other tutorial page - the player is already being asked to select
    // the plant, so pressing its slot key is the same action as clicking the slot
    public bool IsWaitingForPlantPlacement()
    {
        return IsWaitingForEvent(TutorialEvents.PlaceAcornKnightOnDirt)
            || IsWaitingForEvent(TutorialEvents.PlaceAcornKnightOnGrass)
            || IsWaitingForEvent(TutorialEvents.PlaceSunflowerOnDirt)
            || IsWaitingForEvent(TutorialEvents.PlaceWaterlilyOnWater)
            || IsWaitingForEvent(TutorialEvents.PlaceThisPlant);
    }

    // true while plant path upgrades (Attack/Passive/Skill, any plant) should be completely
    // blocked because Level1PlantInfo hasn't yet taught the system - see PlantUpgradeUI's
    // OnPathXUpgradeClicked. only ever applies during level 1, and latches permanently false
    // the moment the tutorial's Attack-upgrade page is reached, so it never re-locks afterward
    public bool Level1UpgradesLocked()
    {
        if (level1UpgradeGateReached) return false;
        if (SaveManager.instance != null && SaveManager.instance.saveData.seenTutorials.Contains(TutorialIds.Level1PlantInfo))
        {
            level1UpgradeGateReached = true;
            return false;
        }
        if (ProceduralLevel.CurrentConfig == null || ProceduralLevel.CurrentConfig.levelNumber != 1)
            return false;
        if (IsWaitingForEvent(TutorialEvents.UpgradeAcornAttackPath))
        {
            level1UpgradeGateReached = true;
            return false;
        }
        return true;
    }

    // true while level 1 should keep every plant's skill locked: until Level1UseSkillForTheFirstTime
    // reaches its unlock page (Tommy: the player shouldn't unlock a skill before it). never locks
    // once that tutorial has been seen, or outside level 1
    public bool Level1SkillLocked()
    {
        if (SaveManager.instance != null && SaveManager.instance.saveData.seenTutorials.Contains(TutorialIds.Level1UseSkillForTheFirstTime))
            return false;
        if (ProceduralLevel.CurrentConfig == null || ProceduralLevel.CurrentConfig.levelNumber != 1)
            return false;
        return !IsWaitingForEvent(TutorialEvents.UnlockAcornSkill);
    }

    public bool HasSeen(string id) => SaveManager.instance != null && SaveManager.instance.saveData.seenTutorials.Contains(id);

    // announces an event after some game time, then pauses the game: for a page that needs the game
    // running until something finishes (the Acorn Knight's shield landing), runs here so it survives
    // whatever started it
    public void NotifyEventAfter(string eventId, float seconds, bool pauseAfter)
    {
        StartCoroutine(NotifyLater(eventId, seconds, pauseAfter));
    }

    private System.Collections.IEnumerator NotifyLater(string eventId, float seconds, bool pauseAfter)
    {
        if (seconds > 0f) yield return new WaitForSeconds(seconds);
        if (!IsWaitingForEvent(eventId)) yield break;
        NotifyEvent(eventId);
        if (pauseAfter && IsAnyTutorialActive) GameManager.instance?.SetPause(true);
    }

    private void MarkSeen(string id)
    {
        Debug.Log($"[Tutorial] MarkSeen('{id}') - tutorial complete, saving");
        currentId = null;
        currentSpeaker = null;
        SaveManager.instance.saveData.seenTutorials.Add(id);
        SaveManager.instance.Save();
    }
}
