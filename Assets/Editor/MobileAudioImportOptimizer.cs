using System;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class MobileAudioImportOptimizer
{
    const string AudioRoot = "Assets/Sounds";
    const string VersionTag = "RoyalRush.MobileAudio.v1";

    static MobileAudioImportOptimizer()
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
        OptimizeMusic();
    }

    [MenuItem("Royal Rush/Optimize Music For Android")]
    public static void OptimizeMusic()
    {
        if (!AssetDatabase.IsValidFolder(AudioRoot))
        {
            return;
        }

        int changed = 0;
        string[] guids = AssetDatabase.FindAssets("t:AudioClip",
            new[] { AudioRoot });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null || HasVersionTag(importer.userData))
            {
                continue;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.6f;
            settings.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
            settings.preloadAudioData = false;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = true;
            importer.userData = AddVersionTag(importer.userData);
            importer.SaveAndReimport();
            changed++;
        }

        if (changed > 0)
        {
            Debug.Log($"Optimized {changed} looping music clips for streamed " +
                "mobile playback.");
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
