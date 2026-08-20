using UnityEngine;
using UnityEditor;

public class AssignPowers
{
    [MenuItem("Tools/Assign Character Powers")]
    public static void Assign()
    {
        CharacterCatalog catalog = Resources.Load<CharacterCatalog>("CharacterCatalog");
        if (catalog == null)
        {
            Debug.LogError("Could not find CharacterCatalog in Resources.");
            return;
        }

        SerializedObject so = new SerializedObject(catalog);
        SerializedProperty characters = so.FindProperty("characters");

        for (int i = 0; i < characters.arraySize; i++)
        {
            SerializedProperty character = characters.GetArrayElementAtIndex(i);
            string id = character.FindPropertyRelative("id").stringValue;
            SerializedProperty powerProp = character.FindPropertyRelative("power");

            if (id == "cc_male") powerProp.enumValueIndex = (int)CharacterPower.FreeRespawn;
            else if (id == "runner_prince") powerProp.enumValueIndex = (int)CharacterPower.DoubleCoins;
            else if (id == "runner_ninja") powerProp.enumValueIndex = (int)CharacterPower.ScoreMultiplier;
            else if (id == "runner_michelle") powerProp.enumValueIndex = (int)CharacterPower.ShieldBoost;
            else if (id == "runner_abe") powerProp.enumValueIndex = (int)CharacterPower.MagnetBoost;
            else powerProp.enumValueIndex = (int)CharacterPower.None;
        }

        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("Assigned character powers successfully!");
    }
}
