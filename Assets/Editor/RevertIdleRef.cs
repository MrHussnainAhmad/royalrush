using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

public class RevertIdleRef
{
    [MenuItem("Royal Rush/Revert Idle References")]
    public static void FixIt()
    {
        AnimationClip oldIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Mixamo/idle.anim");
        
        var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>("Assets/Resources/CharacterCatalog.asset");
        if (catalog != null)
        {
            SerializedObject so = new SerializedObject(catalog);
            SerializedProperty characters = so.FindProperty("characters");
            for (int i = 0; i < characters.arraySize; i++)
            {
                SerializedProperty charProp = characters.GetArrayElementAtIndex(i);
                SerializedProperty idleProp = charProp.FindPropertyRelative("idleAnimation");
                idleProp.objectReferenceValue = oldIdle;
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
        }

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/MainMenuAnimation/MenuKingController.controller");
        if (controller != null)
        {
            foreach (var layer in controller.layers)
            {
                foreach (var state in layer.stateMachine.states)
                {
                    if (state.state.name == "idle")
                    {
                        state.state.motion = oldIdle;
                        EditorUtility.SetDirty(controller);
                    }
                }
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Reverted references back to idle.anim. Play the game now!");
    }
}
