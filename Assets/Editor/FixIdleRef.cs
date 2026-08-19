using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

public class FixIdleRef
{
    [MenuItem("Royal Rush/Fix Idle References")]
    public static void FixIt()
    {
        AnimationClip newIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Mixamo/New/idle1.fbx");
        var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>("Assets/Resources/CharacterCatalog.asset");
        if (catalog != null)
        {
            SerializedObject so = new SerializedObject(catalog);
            SerializedProperty characters = so.FindProperty("characters");
            int count = 0;
            for (int i = 0; i < characters.arraySize; i++)
            {
                SerializedProperty charProp = characters.GetArrayElementAtIndex(i);
                SerializedProperty idleProp = charProp.FindPropertyRelative("idleAnimation");
                
                // Force all characters to use the new one unconditionally for testing
                idleProp.objectReferenceValue = newIdle;
                count++;
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
            Debug.Log($"Forced {count} characters to use idle1.fbx.");
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Forced fix complete. Please play the game.");
    }
}
