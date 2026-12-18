using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class PlantBar : MonoBehaviour
{
    public static PlantBar instance;

    [SerializeField] private PlantSlotButton slotPrefab;
    [SerializeField] private Transform container;
    [SerializeField] private PlantRegistry plantRegistry;

    private readonly List<PlantSlotButton> slots = new List<PlantSlotButton>();

    // each slot's Select key (1 to 8 unless rebound) picks its seed; its Cycle key (F1 to F8) goes through the
    // placed plants of that slot's kind instead (KeyBindings)
    private const int SlotKeys = 8;

    void Awake()
    {
        if (instance != null) return;
        instance = this;
    }

    void Start()
    {
        // Clear any stale slots from a previous run.
        // Build() is called by GameManager.OnLoadoutConfirmed() once the player confirms.
        foreach (Transform child in container)
            Destroy(child.gameObject);
        slots.Clear();
    }

    void Update()
    {
        if (LoadoutSelectionUI.instance != null && LoadoutSelectionUI.instance.IsOpen) return;
        if (FertilizerSelectionUI.instance != null && FertilizerSelectionUI.instance.IsOpen) return;
        if (MulchDebugMenu.instance != null && MulchDebugMenu.instance.IsOpen) return;

        // tutorial pages that ask the player to place a plant let the number keys through (same
        // action as clicking the slot the page points at); every other tutorial page blocks them
        // so the player can't skip ahead
        bool tutorialActive = TutorialManager.instance != null && TutorialManager.instance.IsAnyTutorialActive
            && !TutorialManager.instance.IsWaitingForPlantPlacement();

        for (int i = 0; i < slots.Count && i < SlotKeys && !tutorialActive; i++)
        {
            if (KeyBindings.Pressed(KeyBindings.Select(i)))
                slots[i].OnClicked();
        }

        for (int i = 0; i < slots.Count && i < SlotKeys; i++)
        {
            if (KeyBindings.Pressed(KeyBindings.Cycle(i)))
                CyclePlacedPlant(slots[i].Data);
        }
    }

    // selects the oldest-placed live instance of this plant type, or the next one placed after
    // the currently-selected plant if it's already one of this type (wrapping to the oldest
    // again after the most recently placed one)
    private void CyclePlacedPlant(PlantData slotData)
    {
        if (slotData == null || PlantUpgradeUI.instance == null) return;

        List<Plant> matching = new List<Plant>();
        foreach (Plant plant in Plant.allPlants)
            if (plant != null && plant.IsAlive && plant.data != null && plant.data.plantName == slotData.plantName)
                matching.Add(plant);

        if (matching.Count == 0) return;

        Plant current = PlantUpgradeUI.instance.GetSelectedPlant();
        int currentIndex = matching.IndexOf(current);
        Plant next = currentIndex < 0 ? matching[0] : matching[(currentIndex + 1) % matching.Count];

        PlantUpgradeUI.instance.ShowPanel(next);
        CameraFit.instance?.CenterOn(next.transform.position);
    }

    public void Clear()
    {
        foreach (Transform child in container)
            Destroy(child.gameObject);
        slots.Clear();
    }

    public void Build()
    {
        foreach (Transform child in container)
            Destroy(child.gameObject);
        slots.Clear();

        foreach (string plantName in SaveManager.instance.selectedLoadout)
        {
            PlantData data = GetPlantData(plantName);
            if (data == null) continue;
            PlantSlotButton slot = Instantiate(slotPrefab, container);
            slot.Setup(data);
            slots.Add(slot);
        }

        // the rest of the bar's squares (Tommy, 2026-11-22), all darkened with a padlock: open slots the
        // loadout left empty, then the slots not unlocked yet. they aren't in slots, so the number keys
        // and F keys only ever reach plants
        int open = SaveManager.instance.saveData.MaxLoadoutSize;
        for (int i = slots.Count; i < SaveData.MaxLoadoutSlots; i++)
        {
            PlantSlotButton empty = Instantiate(slotPrefab, container);
            empty.SetupEmpty(i >= open ? SaveData.SlotUnlockHint(i) : SaveData.EmptySlotHint);
        }
    }

    private PlantData GetPlantData(string plantName)
    {
        foreach (var data in plantRegistry.plants)
            if (data != null && data.plantName == plantName) return data;
        return null;
    }

    // the display name of the Select key for whichever slot holds this plant (so tutorials for
    // plants whose loadout position isn't known at write time can say "or press 2" / "or press 3"
    // dynamically). empty if the plant isn't in the current loadout, or isn't in one of the first
    // SlotKeys slots
    public string SlotKeyName(string plantName)
    {
        for (int i = 0; i < slots.Count && i < SlotKeys; i++)
        {
            if (slots[i] != null && slots[i].Data != null && slots[i].Data.plantName == plantName)
                return KeyBindings.Name(KeyBindings.Get(KeyBindings.Select(i)));
        }
        return "";
    }
}
