using UnityEditor;
using UnityEngine;

/// <summary>
/// Mixamo/New idle clips were saved without runtime ClipBindings, so Humanoid
/// Animators stay frozen. Re-applying editor curves forces Unity to rebuild
/// those bindings.
/// </summary>
public static class IdleAnimationBindingRepairer
{
    static readonly string[] BrokenIdleClipPaths =
    {
        "Assets/Mixamo/idle.anim",
        "Assets/Mixamo/New/idle1.anim",
        "Assets/Mixamo/New/idle2.anim",
        "Assets/Mixamo/New/idle3.anim",
        "Assets/Mixamo/New/girl1.anim",
        "Assets/Mixamo/New/ninjaidle.anim",
        "Assets/Mixamo/New/kneelingidle.anim",
        "Assets/Mixamo/New/standardrun.anim",
        "Assets/Mixamo/New/stumblebackwards.anim"
    };

    [MenuItem("Royal Rush/Repair Idle Animation Bindings")]
    public static void RepairBrokenIdleClips()
    {
        int repaired = 0;
        foreach (string path in BrokenIdleClipPaths)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                Debug.LogWarning($"Missing animation clip: {path}");
                continue;
            }

            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            if (bindings == null || bindings.Length == 0)
            {
                Debug.LogWarning($"No editor curves found on {path}");
                continue;
            }

            foreach (EditorCurveBinding binding in bindings)
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }

            EditorUtility.SetDirty(clip);
            repaired++;
            Debug.Log($"Rebuilt runtime bindings for {path} ({bindings.Length} curves).");
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"Idle animation binding repair finished. Clips updated: {repaired}.");
    }
}
