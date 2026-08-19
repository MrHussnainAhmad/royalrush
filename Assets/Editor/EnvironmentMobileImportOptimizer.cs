using System;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class EnvironmentMobileImportOptimizer
{
    const string EnvironmentModelsRoot =
        "Assets/Imported Assets/GDTV Assets/Models";
    const string RockModelPath =
        "Assets/Prefabs/G817EF5ZDI1M1QJZHGSRUQZDX.fbx";
    const string VersionTag = "RoyalRush.MobileEnvironment.v1";

    static EnvironmentMobileImportOptimizer()
    {
        EditorApplication.update += OptimizeWhenEditorIsReady;
    }

    static void OptimizeWhenEditorIsReady()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            return;
        }

        EditorApplication.update -= OptimizeWhenEditorIsReady;
        OptimizeExistingAssets();
    }

    [MenuItem("Royal Rush/Optimize Environment Models For Android")]
    public static void OptimizeExistingAssets()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            return;
        }

        int changed = 0;
        if (AssetDatabase.IsValidFolder(EnvironmentModelsRoot))
        {
            string[] modelGuids = AssetDatabase.FindAssets("t:Model",
                new[] { EnvironmentModelsRoot });
            foreach (string guid in modelGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid)
                    .Replace('\\', '/');
                if (path.EndsWith("/King.fbx",
                        StringComparison.OrdinalIgnoreCase))
                {
                    // This is the fallback animated player visual, not scenery.
                    continue;
                }

                changed += OptimizeStaticModel(path) ? 1 : 0;
            }
        }

        changed += OptimizeStaticModel(RockModelPath) ? 1 : 0;
        if (changed > 0)
        {
            Debug.Log($"Optimized {changed} static environment models for " +
                "smaller Android builds and faster loading.");
        }
    }

    static bool OptimizeStaticModel(string path)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null || HasVersionTag(importer.userData))
        {
            return false;
        }

        // Low compression is visually conservative for architecture while still
        // reducing serialized mesh data. Runtime scripts never access mesh data.
        importer.meshCompression = ModelImporterMeshCompression.Low;
        importer.isReadable = false;
        importer.importAnimation = false;
        importer.importBlendShapes = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importVisibility = false;
        importer.userData = AddVersionTag(importer.userData);
        importer.SaveAndReimport();
        return true;
    }

    static bool HasVersionTag(string userData)
    {
        return !string.IsNullOrEmpty(userData) &&
            userData.IndexOf(VersionTag, StringComparison.Ordinal) >= 0;
    }

    static string AddVersionTag(string userData)
    {
        return string.IsNullOrWhiteSpace(userData)
            ? VersionTag
            : userData.TrimEnd() + ";" + VersionTag;
    }
}
