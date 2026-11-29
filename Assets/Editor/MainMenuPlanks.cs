using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Garden Defense > Bake Planks in Open Scene (Tommy, 2026-11-25): turns the open scene's buttons
// into the kit's planks the scene would otherwise make when it starts, and saves the scene, so the
// editor shows them too. MainMenu: its six buttons (MainMenu.SkinButtons). LevelSelector: every level
// button (LevelSelector.SkinButtons) and the loadout's Next (LoadoutSelectionUI.BuildConfirmPlank).
// running it again only restyles them.
// Tools > Garden Defense > Bake Everything (Tommy, 2026-11-29: "bake everything for me so that everything looks like
// our newest versions"): the same for every scene with planks to bake, one after the other, each saved, and the
// tutorial popup's vine frame look (TutorialPopupUI.ApplyLook) saved into the level canvas prefab. it first asks to save
// the scenes that are open with changes, and opens them again at the end
public static class MainMenuPlanks
{
    private static readonly string[] BakedScenes = { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/LevelSelector.unity" };
    private const string CanvasPrefab = "Assets/Prefabs/Canvas/Canvas.prefab";

    [MenuItem("Tools/Garden Defense/Bake Planks in Open Scene")]
    private static void Bake()
    {
        if (!BakeOpenScene(out string name))
        {
            EditorUtility.DisplayDialog("Bake Planks", "Open the MainMenu or the LevelSelector scene first.", "OK");
            return;
        }
        Debug.Log($"Planks baked into {name} and the scene saved.");
    }

    [MenuItem("Tools/Garden Defense/Bake Everything")]
    private static void BakeEverything()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Bake Everything", "Leave Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.assetPath == CanvasPrefab)
        {
            EditorUtility.DisplayDialog("Bake Everything", "Close the Canvas prefab first (it is open for editing).", "OK");
            return;
        }
        SceneSetup[] open = EditorSceneManager.GetSceneManagerSetup();
        List<string> baked = new List<string>();
        if (BakeTutorialPopup()) baked.Add("the tutorial popup in Canvas.prefab");
        try
        {
            foreach (string path in BakedScenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                if (BakeOpenScene(out string name)) baked.Add(name);
            }
        }
        finally
        {
            // an unsaved new scene has no path to open again
            if (open.Length > 0 && open.All(s => !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(open);
        }
        Debug.Log("Baked " + string.Join(", ", baked) + ", every one saved.");
    }

    // the tutorial popup's look saved into the level canvas prefab, so the editor shows it as the game does
    private static bool BakeTutorialPopup()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefab) == null) return false;
        GameObject root = PrefabUtility.LoadPrefabContents(CanvasPrefab);
        try
        {
            TutorialPopupUI popup = root.GetComponentInChildren<TutorialPopupUI>(true);
            if (popup == null) return false;
            popup.ApplyLook();
            PrefabUtility.SaveAsPrefabAsset(root, CanvasPrefab);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // the open scene's planks made and the scene saved; false when it has none
    private static bool BakeOpenScene(out string sceneName)
    {
        sceneName = null;
        MainMenu menu = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
        LevelSelector selector = Object.FindAnyObjectByType<LevelSelector>(FindObjectsInactive.Include);
        LoadoutSelectionUI loadout = Object.FindAnyObjectByType<LoadoutSelectionUI>(FindObjectsInactive.Include);
        if (menu == null && selector == null && loadout == null) return false;
        if (menu != null) menu.SkinButtons();
        if (selector != null) selector.SkinButtons();
        if (loadout != null) loadout.BuildConfirmPlank();

        GameObject any = menu != null ? menu.gameObject : selector != null ? selector.gameObject : loadout.gameObject;
        EditorSceneManager.MarkSceneDirty(any.scene);
        EditorSceneManager.SaveScene(any.scene);
        sceneName = any.scene.name;
        return true;
    }
}
