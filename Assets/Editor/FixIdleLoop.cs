using UnityEngine;
using UnityEditor;

public class FixIdleLoop
{
    [MenuItem("Royal Rush/Fix Idle Loop")]
    public static void FixIt()
    {
        string[] clips = new string[] 
        {
            "Assets/Mixamo/New/idle1.fbx",
            "Assets/Mixamo/New/idle2.fbx",
            "Assets/Mixamo/New/idle3.fbx"
        };
        
        foreach (string path in clips)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer != null)
            {
                ModelImporterClipAnimation[] animations = importer.defaultClipAnimations;
                if (animations == null || animations.Length == 0)
                {
                    animations = importer.clipAnimations;
                }
                
                if (animations != null && animations.Length > 0)
                {
                    bool changed = false;
                    for (int i = 0; i < animations.Length; i++)
                    {
                        if (!animations[i].loopTime)
                        {
                            animations[i].loopTime = true;
                            changed = true;
                        }
                    }
                    if (changed)
                    {
                        importer.clipAnimations = animations;
                        importer.SaveAndReimport();
                        Debug.Log($"Set Loop Time = true for {path}");
                    }
                }
            }
        }
        
        Debug.Log("Loop fix complete!");
    }
}
