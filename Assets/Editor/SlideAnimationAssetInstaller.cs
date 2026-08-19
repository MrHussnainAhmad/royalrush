using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

public static class SlideAnimationAssetInstaller
{
    const string SlideClipPath = "Assets/Mixamo/slide.anim";
    const string UpgradeKey = "RoyalRush.InPlaceSlideAnimationVersion";
    const int CurrentVersion = 1;

    [DidReloadScripts]
    static void OnScriptsReloaded()
    {
        if (EditorPrefs.GetInt(UpgradeKey, 0) >= CurrentVersion)
        {
            return;
        }

        EditorApplication.delayCall += InstallUpgrade;
    }

    [MenuItem("Tools/Royal Rush/Repair Slide Animation")]
    public static void RepairFromMenu()
    {
        NormalizeHorizontalRootMotion();
    }

    static void InstallUpgrade()
    {
        if (NormalizeHorizontalRootMotion())
        {
            EditorPrefs.SetInt(UpgradeKey, CurrentVersion);
        }
    }

    static bool NormalizeHorizontalRootMotion()
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            SlideClipPath);
        if (clip == null)
        {
            Debug.LogError("Slide animation repair could not load " +
                SlideClipPath + ".");
            return false;
        }

        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
        int repairedCurves = 0;
        for (int i = 0; i < bindings.Length; i++)
        {
            EditorCurveBinding binding = bindings[i];
            if (binding.propertyName != "RootT.x" &&
                binding.propertyName != "RootT.z")
            {
                continue;
            }

            AnimationCurve source = AnimationUtility.GetEditorCurve(clip,
                binding);
            if (source == null || source.length == 0)
            {
                continue;
            }

            float position = source.Evaluate(0f);
            AnimationCurve inPlace = AnimationCurve.Constant(0f,
                Mathf.Max(0.01f, clip.length), position);
            AnimationUtility.SetEditorCurve(clip, binding, inPlace);
            repairedCurves++;
        }

        if (repairedCurves != 2)
        {
            Debug.LogError("Slide animation repair expected RootT.x and " +
                "RootT.z curves, but repaired " + repairedCurves + ".");
            return false;
        }

        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssets();
        Debug.Log("Slide animation horizontal root motion was converted to " +
            "in-place movement.");
        return true;
    }
}
