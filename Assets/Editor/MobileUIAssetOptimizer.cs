using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

[InitializeOnLoad]
public static class MobileUIAssetOptimizer
{
    const string MenuAtlasPath = "Assets/UI/RoyalRush_MenuControls.spriteatlas";
    const string PowerAtlasPath = "Assets/UI/RoyalRush_PowerIcons.spriteatlas";
    const string VersionTag = "RoyalRush.MobileUI.v1";

    static readonly string[] MenuControlPaths =
    {
        "Assets/Images/AI/RoyalRush_Settings_Button.png",
        "Assets/Images/AI/RoyalRush_Shop_Button.png",
        "Assets/Images/AI/RoyalRush_Credits_Button.png",
        "Assets/Images/AI/RoyalRush_Characters_Button.png",
        "Assets/Images/AI/RoyalRush_TapToPlay_Button.png",
        "Assets/Images/pauseicon.png",
        "Assets/Images/textholderblack(full).png",
        "Assets/Images/textholderpurple.png",
        "Assets/Images/cointextholder(full).png",
        "Assets/Images/cointextholder(half).png",
        "Assets/Images/gameovertextholder(full).png",
        "Assets/Images/Ready-removebgtextholder(full).png"
    };

    static readonly string[] PowerIconPaths =
    {
        "Assets/Images/Powers/2xCoins.png",
        "Assets/Images/Powers/2xScore.png",
        "Assets/Images/Powers/4xScore.png",
        "Assets/Images/Powers/flash.png",
        "Assets/Images/Powers/magnet.png",
        "Assets/Images/Powers/SuperBoot.png"
    };

    static readonly string[] MobileSkyboxPaths =
    {
        "Assets/skybox DEMO/textures/4096x2048/4.png",
        "Assets/skybox DEMO/textures/4096x2048/6.png"
    };

    static readonly string[] EffectTexturePaths =
    {
        "Assets/Imported Assets/GDTV Assets/Images/Long Triangle.png"
    };

    static MobileUIAssetOptimizer()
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
        Optimize();
    }

    [MenuItem("Royal Rush/Optimize UI For Android")]
    public static void Optimize()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            return;
        }

        EnsureFolder("Assets/UI");
        int changedTextures = 0;
        changedTextures += OptimizePaths(MenuControlPaths, 1024);
        changedTextures += OptimizePaths(PowerIconPaths, 512);
        changedTextures += OptimizeBackgrounds();
        changedTextures += OptimizeSkyboxes();
        changedTextures += OptimizePaths(EffectTexturePaths, 512);

        CreateOrUpdateAtlas(MenuAtlasPath, MenuControlPaths, 2048);
        CreateOrUpdateAtlas(PowerAtlasPath, PowerIconPaths, 2048);
        AssetDatabase.SaveAssets();

        if (changedTextures > 0)
        {
            Debug.Log($"Optimized {changedTextures} UI textures and refreshed " +
                "the mobile sprite atlases.");
        }
    }

    static int OptimizeBackgrounds()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D",
            new[] { "Assets/Images/AI" });
        int changed = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
            if (path.IndexOf("_BG.", StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            changed += OptimizeTexture(path, 2048) ? 1 : 0;
        }

        return changed;
    }

    static int OptimizePaths(string[] paths, int maximumSize)
    {
        int changed = 0;
        foreach (string path in paths)
        {
            changed += OptimizeTexture(path, maximumSize) ? 1 : 0;
        }

        return changed;
    }

    static int OptimizeSkyboxes()
    {
        int changed = 0;
        foreach (string path in MobileSkyboxPaths)
        {
            TextureImporter importer =
                AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || HasVersionTag(importer.userData))
            {
                continue;
            }

            TextureImporterPlatformSettings android =
                importer.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ETC2_RGB4;
            android.textureCompression = TextureImporterCompression.Compressed;
            android.compressionQuality = 75;
            android.crunchedCompression = false;
            importer.SetPlatformTextureSettings(android);
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.userData = AddVersionTag(importer.userData);
            importer.SaveAndReimport();
            changed++;
        }

        return changed;
    }

    static bool OptimizeTexture(string path, int maximumSize)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null || HasVersionTag(importer.userData))
        {
            return false;
        }

        bool hasAlpha = importer.DoesSourceTextureHaveAlpha();
        TextureImporterPlatformSettings android =
            importer.GetPlatformTextureSettings("Android");
        android.name = "Android";
        android.overridden = true;
        android.maxTextureSize = maximumSize;
        android.format = hasAlpha
            ? TextureImporterFormat.ETC2_RGBA8
            : TextureImporterFormat.ETC2_RGB4;
        android.textureCompression = TextureImporterCompression.Compressed;
        android.compressionQuality = 75;
        android.crunchedCompression = false;
        importer.SetPlatformTextureSettings(android);
        importer.mipmapEnabled = false;
        importer.isReadable = false;
        importer.userData = AddVersionTag(importer.userData);
        importer.SaveAndReimport();
        return true;
    }

    static void CreateOrUpdateAtlas(string atlasPath, string[] spritePaths,
        int maximumSize)
    {
        SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
        if (atlas == null)
        {
            atlas = new SpriteAtlas();
            AssetDatabase.CreateAsset(atlas, atlasPath);
        }

        SpriteAtlasPackingSettings packing = atlas.GetPackingSettings();
        packing.enableRotation = false;
        packing.enableTightPacking = false;
        packing.padding = 4;
        atlas.SetPackingSettings(packing);

        SpriteAtlasTextureSettings texture = atlas.GetTextureSettings();
        texture.generateMipMaps = false;
        texture.readable = false;
        texture.sRGB = true;
        texture.filterMode = FilterMode.Bilinear;
        atlas.SetTextureSettings(texture);

        TextureImporterPlatformSettings android = atlas.GetPlatformSettings(
            "Android");
        android.name = "Android";
        android.overridden = true;
        android.maxTextureSize = maximumSize;
        android.format = TextureImporterFormat.ETC2_RGBA8;
        android.textureCompression = TextureImporterCompression.Compressed;
        android.compressionQuality = 75;
        android.crunchedCompression = false;
        atlas.SetPlatformSettings(android);
        SpriteAtlasExtensions.SetIncludeInBuild(atlas, true);

        UnityEngine.Object[] desiredPackables = LoadSprites(spritePaths);
        UnityEngine.Object[] currentPackables = atlas.GetPackables();
        if (!SamePackables(currentPackables, desiredPackables))
        {
            if (currentPackables.Length > 0)
            {
                atlas.Remove(currentPackables);
            }

            atlas.Add(desiredPackables);
        }

        EditorUtility.SetDirty(atlas);
    }

    static UnityEngine.Object[] LoadSprites(string[] paths)
    {
        List<UnityEngine.Object> sprites = new List<UnityEngine.Object>(paths.Length);
        foreach (string path in paths)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
            {
                sprites.Add(sprite);
            }
        }

        return sprites.ToArray();
    }

    static bool SamePackables(UnityEngine.Object[] current,
        UnityEngine.Object[] desired)
    {
        if (current.Length != desired.Length)
        {
            return false;
        }

        HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (UnityEngine.Object item in current)
        {
            paths.Add(AssetDatabase.GetAssetPath(item));
        }

        foreach (UnityEngine.Object item in desired)
        {
            if (!paths.Remove(AssetDatabase.GetAssetPath(item)))
            {
                return false;
            }
        }

        return paths.Count == 0;
    }

    static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }

        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string folder = Path.GetFileName(folderPath);
        if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folder))
        {
            AssetDatabase.CreateFolder(parent, folder);
        }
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
