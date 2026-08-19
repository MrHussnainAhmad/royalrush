using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MissionUIHierarchyInstaller
{
    const string LayoutUpgradeKey = "RoyalRush.MissionUILayoutVersion";
    const int CurrentLayoutVersion = 3;

    static readonly string[] ScenePaths =
    {
        "Assets/Scenes/Menu.unity",
        "Assets/Scenes/Main.unity"
    };

    [MenuItem("Tools/Royal Rush/Rebuild Editable Mission UI")]
    public static void RebuildFromMenu()
    {
        InstallIntoScenes();
    }

    [DidReloadScripts]
    static void OnScriptsReloaded()
    {
        if (EditorPrefs.GetInt(LayoutUpgradeKey, 0) >= CurrentLayoutVersion)
        {
            return;
        }

        EditorApplication.delayCall += InstallLayoutUpgrade;
    }

    static void InstallLayoutUpgrade()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        InstallIntoScenes();
        EditorPrefs.SetInt(LayoutUpgradeKey, CurrentLayoutVersion);
    }

    static void InstallIntoScenes()
    {
        Scene originalActiveScene = SceneManager.GetActiveScene();
        HashSet<string> originallyLoaded = new HashSet<string>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene loadedScene = SceneManager.GetSceneAt(i);
            if (loadedScene.isLoaded)
            {
                originallyLoaded.Add(loadedScene.path);
            }
        }

        AssetDatabase.ImportAsset("Assets/Resources/UIButtons/Missions.png",
            ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset("Assets/Resources/UIButtons/Retry.png",
            ImportAssetOptions.ForceUpdate);

        List<Scene> scenesOpenedForInstall = new List<Scene>();
        try
        {
            for (int i = 0; i < ScenePaths.Length; i++)
            {
                string scenePath = ScenePaths[i];
                Scene scene = SceneManager.GetSceneByPath(scenePath);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(scenePath,
                        OpenSceneMode.Additive);
                    scenesOpenedForInstall.Add(scene);
                }

                BuildSceneUi(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }
        finally
        {
            if (originalActiveScene.IsValid() && originalActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(originalActiveScene);
            }

            for (int i = scenesOpenedForInstall.Count - 1; i >= 0; i--)
            {
                Scene scene = scenesOpenedForInstall[i];
                if (scene.IsValid() && scene.isLoaded &&
                    !originallyLoaded.Contains(scene.path))
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Editable Missions buttons and panels were saved into Menu and Main scene hierarchies.");
    }

    static void BuildSceneUi(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            MainMenu[] menus = roots[i].GetComponentsInChildren<MainMenu>(true);
            for (int j = 0; j < menus.Length; j++)
            {
                menus[j].EnsureEditableMissionsUi();
                EditorUtility.SetDirty(menus[j]);
            }

            GameManager[] managers =
                roots[i].GetComponentsInChildren<GameManager>(true);
            for (int j = 0; j < managers.Length; j++)
            {
                managers[j].EnsureEditableMissionsUi();
                EditorUtility.SetDirty(managers[j]);
            }
        }
    }
}
