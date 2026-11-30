using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class PlantSelector : MonoBehaviour
{
    public bool uprootMode;
    public bool flowerPotMode;
    public bool waterPotMode;
    public bool transplantMode;
    // the pickaxe picked (PickaxeTool, Tommy 2026-11-30): the next click on a rock breaks it
    public bool pickaxeMode;
    public Plant transplantingPlant;
    public static PlantSelector instance;

    public GameObject flowerPotPrefab;
    public GameObject waterPotPrefab;

    public GameObject SelectedPlant { get; private set; }

    private void Awake()
    {
        if (instance != null) return;
        instance = this;
    }

    public void SetUprootMode(bool newMode)
    {
        if (newMode) SkillTargetingManager.instance?.CancelAll();
        ClearSelection();
        flowerPotMode = false;
        waterPotMode  = false;
        transplantMode = false;
        transplantingPlant = null;
        pickaxeMode = false;
        uprootMode = newMode;
        CursorManager.instance?.SetMode(newMode ? CursorState.Uproot : CursorState.Default);
    }

    public void SetFlowerPotMode(bool newMode)
    {
        if (newMode) SkillTargetingManager.instance?.CancelAll();
        ClearSelection();
        uprootMode   = false;
        waterPotMode = false;
        transplantMode = false;
        transplantingPlant = null;
        pickaxeMode = false;
        flowerPotMode = newMode;
    }

    public void SetWaterPotMode(bool newMode)
    {
        if (newMode) SkillTargetingManager.instance?.CancelAll();
        ClearSelection();
        uprootMode    = false;
        flowerPotMode = false;
        transplantMode = false;
        transplantingPlant = null;
        pickaxeMode = false;
        waterPotMode  = newMode;
    }

    // the pickaxe (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt): picked from its tool box, the next click on a rock
    // breaks it (PickaxeTool); like the pots' modes, every other mode goes off
    public void SetPickaxeMode(bool newMode)
    {
        if (newMode) SkillTargetingManager.instance?.CancelAll();
        ClearSelection();
        uprootMode    = false;
        flowerPotMode = false;
        waterPotMode  = false;
        transplantMode = false;
        transplantingPlant = null;
        pickaxeMode = newMode;
        CursorManager.instance?.SetMode(CursorState.Default);
    }

    // Transplant fertilizer: click the button on the selected plant's info panel, then click a valid
    // destination tile - same shape as flower/water pot modes, but the "placement" step reads
    // transplantingPlant.allowedTiles instead of a prefab (see Tile.OnMouseDown)
    public void SetTransplantMode(Plant plant)
    {
        if (plant == null || !plant.TransplantReady) return;
        SkillTargetingManager.instance?.CancelAll();
        ClearSelection();
        uprootMode    = false;
        flowerPotMode = false;
        waterPotMode  = false;
        pickaxeMode = false;
        transplantMode = true;
        transplantingPlant = plant;
        CursorManager.instance?.SetMode(CursorState.Uproot);
    }

    public void CancelTransplantMode()
    {
        transplantMode = false;
        transplantingPlant = null;
        CursorManager.instance?.SetMode(CursorState.Default);
    }

    public void SelectPlant(GameObject plant)
    {
        Plant plantComponent = plant.GetComponent<Plant>();
        if (plantComponent != null && Plant.AtPlacementLimit(plantComponent.data)) return; // no room left - selection rejected

        SkillTargetingManager.instance?.CancelAll();
        uprootMode    = false;
        flowerPotMode = false;
        waterPotMode  = false;
        transplantMode = false;
        transplantingPlant = null;
        pickaxeMode = false;
        SelectedPlant = plant;
        CursorIcon.instance?.OnSelectionChanged();
        GameManager.instance?.PlaySound(GameManager.instance.plantSelect);
    }

    public void ClearSelection()
    {
        SelectedPlant = null;
        CursorIcon.instance?.OnSelectionChanged();
    }

    public void ClearAll()
    {
        SelectedPlant = null;
        uprootMode    = false;
        flowerPotMode = false;
        waterPotMode  = false;
        transplantMode = false;
        transplantingPlant = null;
        pickaxeMode = false;
        CursorIcon.instance?.OnSelectionChanged();
    }

    private void Update()
    {
        bool uiOpen = (LoadoutSelectionUI.instance != null && LoadoutSelectionUI.instance.IsOpen)
                   || (FertilizerSelectionUI.instance != null && FertilizerSelectionUI.instance.IsOpen)
                   || (MulchDebugMenu.instance != null && MulchDebugMenu.instance.IsOpen);
        if (uiOpen) return;

        // a right click landing on a UI element (e.g. right-clicking the Speed button to step it
        // down, see SpeedButtonRightClick) should only do that button's own thing, not also close
        // whatever plant info panel happens to be open underneath it
        bool rightClickOnUI = Mouse.current.rightButton.wasPressedThisFrame
            && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if ((Mouse.current.rightButton.wasPressedThisFrame && !rightClickOnUI)
            || (Keyboard.current.escapeKey.wasPressedThisFrame && !TutorialManager.BlocksEscape))
        {
            ClearSelection();
            uprootMode    = false;
            flowerPotMode = false;
            waterPotMode  = false;
            transplantMode = false;
            transplantingPlant = null;
            pickaxeMode = false;
            CursorManager.instance?.SetMode(CursorState.Default);
        }

        if (KeyBindings.Pressed(KeyAction.FlowerPot) && SaveManager.instance?.saveData.flowerPotLevel > 0
            && SaveManager.instance.saveData.highestLevelUnlocked >= SaveData.FlowerPotRequiredHighestLevelUnlocked)
            SetFlowerPotMode(!flowerPotMode);

        if (KeyBindings.Pressed(KeyAction.WaterPot) && SaveManager.instance?.saveData.waterPotLevel > 0)
            SetWaterPotMode(!waterPotMode);
    }
}
