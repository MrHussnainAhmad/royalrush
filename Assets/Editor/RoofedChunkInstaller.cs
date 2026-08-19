using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class RoofedChunkInstaller
{
    const string RoofedChunkPath = "Assets/Prefabs/Chunk Roofed.prefab";
    const float DefaultExtent = 4.75f;
    const float SeamOverlap = 0.08f;
    const int CurrentConfigurationVersion = 3;
    const float RoofedChunkSelectionWeight = 0.15f;

    static RoofedChunkInstaller()
    {
        EditorApplication.delayCall += InstallIfNeeded;
    }

    [MenuItem("Tools/Royal Rush/Optimize Roofed Chunk")]
    public static void InstallFromMenu()
    {
        Install(true);
    }

    static void InstallIfNeeded()
    {
        Install(false);
    }

    static void Install(bool logEvenWhenUnchanged)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            RoofedChunkPath);
        if (prefab == null)
        {
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(RoofedChunkPath);
        try
        {
            bool changed = false;
            ChunkDimensions dimensions = root.GetComponent<ChunkDimensions>();
            if (dimensions == null)
            {
                dimensions = root.AddComponent<ChunkDimensions>();
            }

            if (dimensions.ConfigurationVersion < CurrentConfigurationVersion)
            {
                CalculateExtents(root, out float backExtent,
                    out float frontExtent);

                SerializedObject dimensionsObject =
                    new SerializedObject(dimensions);
                dimensionsObject.FindProperty("backExtent").floatValue =
                    backExtent;
                dimensionsObject.FindProperty("frontExtent").floatValue =
                    frontExtent;
                dimensionsObject.FindProperty("randomSelectionWeight").floatValue =
                    RoofedChunkSelectionWeight;
                dimensionsObject.FindProperty("configurationVersion").intValue =
                    CurrentConfigurationVersion;
                dimensionsObject.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }

            Light[] lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light.shadows != LightShadows.None)
                {
                    light.shadows = LightShadows.None;
                    changed = true;
                }

                if (light.renderMode != LightRenderMode.ForceVertex)
                {
                    light.renderMode = LightRenderMode.ForceVertex;
                    changed = true;
                }

                if (changed && PrefabUtility.IsPartOfPrefabInstance(light))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(
                        light);
                }
            }

            if (changed)
            {
                PrefabUtility.SaveAsPrefabAsset(root, RoofedChunkPath);
                AssetDatabase.SaveAssets();
            }

            if (changed || logEvenWhenUnchanged)
            {
                Debug.Log($"Chunk Roofed ready: {lights.Length} lights kept, " +
                    $"extents {dimensions.BackExtent:0.0} back / " +
                    $"{dimensions.FrontExtent:0.0} front.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void CalculateExtents(GameObject root, out float backExtent,
        out float frontExtent)
    {
        bool foundBounds = false;
        float minimumZ = 0f;
        float maximumZ = 0f;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer is ParticleSystemRenderer ||
                renderer.name.IndexOf("Path_Cobblestone",
                    System.StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            IncludeBounds(root.transform, renderer.bounds,
                ref foundBounds, ref minimumZ, ref maximumZ);
        }

        if (!foundBounds)
        {
            backExtent = DefaultExtent;
            frontExtent = DefaultExtent;
            return;
        }

        // Measure the actual cobblestone road rather than roofs, walls or lamps.
        // A tiny overlap hides floating-point seams between adjacent chunks.
        backExtent = RoundDown(Mathf.Max(DefaultExtent,
            -minimumZ - SeamOverlap));
        frontExtent = RoundDown(Mathf.Max(DefaultExtent,
            maximumZ - SeamOverlap));
    }

    static void IncludeBounds(Transform root, Bounds bounds,
        ref bool foundBounds, ref float minimumZ, ref float maximumZ)
    {
        Vector3 center = bounds.center;
        Vector3 extents = bounds.extents;

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = center + Vector3.Scale(extents,
                        new Vector3(x, y, z));
                    float localZ = root.InverseTransformPoint(corner).z;
                    if (!foundBounds)
                    {
                        minimumZ = localZ;
                        maximumZ = localZ;
                        foundBounds = true;
                    }
                    else
                    {
                        minimumZ = Mathf.Min(minimumZ, localZ);
                        maximumZ = Mathf.Max(maximumZ, localZ);
                    }
                }
            }
        }
    }

    static float RoundDown(float value)
    {
        return Mathf.Floor(value * 100f) * 0.01f;
    }
}
