using System;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class CharacterMobileImportOptimizer
{
    const string CharactersRoot = "Assets/Characters";
    const string VersionTag = "RoyalRush.MobileCharacter.v4";

    static CharacterMobileImportOptimizer()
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

    [MenuItem("Royal Rush/Optimize Character Assets For Android")]
    public static void OptimizeExistingAssets()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating ||
            !AssetDatabase.IsValidFolder(CharactersRoot))
        {
            return;
        }

        int changedModels = OptimizeModels();
        int changedTextures = OptimizeTextures();
        if (changedModels > 0 || changedTextures > 0)
        {
            Debug.Log($"Optimized {changedModels} character models and " +
                $"{changedTextures} character textures for Android size/memory.");
        }
    }

    static int OptimizeModels()
    {
        int changedCount = 0;
        string[] guids = AssetDatabase.FindAssets("t:Model",
            new[] { CharactersRoot });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
            if (!IsCharacterAsset(path))
            {
                continue;
            }

            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null || HasVersionTag(importer.userData))
            {
                continue;
            }

            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.isReadable = false;
            importer.importAnimation = false;
            // Our shared Mixamo clips animate named bone paths. Unity's
            // Optimize Game Objects hides those transforms and leaves the
            // menu, preview, run and death poses visually frozen.
            importer.optimizeGameObjects = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.userData = AddVersionTag(importer.userData);
            importer.SaveAndReimport();
            changedCount++;
        }

        return changedCount;
    }

    static int OptimizeTextures()
    {
        int changedCount = 0;
        string[] guids = AssetDatabase.FindAssets("t:Texture2D",
            new[] { CharactersRoot });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
            if (!IsCharacterAsset(path))
            {
                continue;
            }

            TextureImporter importer =
                AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || HasVersionTag(importer.userData))
            {
                continue;
            }

            string lowerName = System.IO.Path.GetFileNameWithoutExtension(path)
                .ToLowerInvariant();
            bool primaryColor = lowerName.Contains("diffuse") ||
                lowerName.Contains("albedo") || lowerName.Contains("emissive") ||
                lowerName.Contains("texture_map");
            TextureImporterPlatformSettings android =
                importer.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = primaryColor ? 1024 : 512;
            android.format = importer.DoesSourceTextureHaveAlpha()
                ? TextureImporterFormat.ETC2_RGBA8
                : TextureImporterFormat.ETC2_RGB4;
            android.textureCompression = TextureImporterCompression.Compressed;
            android.compressionQuality = 50;
            android.crunchedCompression = false;
            importer.SetPlatformTextureSettings(android);
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.userData = AddVersionTag(importer.userData);
            importer.SaveAndReimport();
            changedCount++;
        }

        return changedCount;
    }

    static bool IsCharacterAsset(string path)
    {
        return path.IndexOf("/Maximo/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("/Mixamo/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("/Medieval_3D/", StringComparison.OrdinalIgnoreCase) >= 0;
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
