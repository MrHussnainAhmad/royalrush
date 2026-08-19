using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// GDTV King.fbx needs a Rigify → Humanoid bone map for Mixamo idle clips.
/// Repairs both the human mapping and the source skeleton used to build the
/// Avatar. A human map without a skeleton imports an invalid, frozen Avatar.
/// </summary>
[InitializeOnLoad]
public static class GdtvKingHumanoidFixer
{
    const string KingModelPath =
        "Assets/Imported Assets/GDTV Assets/Models/King.fbx";

    static GdtvKingHumanoidFixer()
    {
        EditorApplication.delayCall += EnsureKingHumanoidMapping;
    }

    [MenuItem("Royal Rush/Fix King Humanoid Avatar")]
    public static void EnsureKingHumanoidMapping()
    {
        ModelImporter importer =
            AssetImporter.GetAtPath(KingModelPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"King model not found at {KingModelPath}");
            return;
        }

        HumanDescription description = importer.humanDescription;
        if (description.human != null && description.human.Length >= 50 &&
            description.skeleton != null && description.skeleton.Length > 0)
        {
            Debug.Log("GDTV King Humanoid avatar mapping is already present.");
            return;
        }

        GameObject model =
            AssetDatabase.LoadAssetAtPath<GameObject>(KingModelPath);
        if (model == null)
        {
            Debug.LogWarning($"King model could not be loaded at {KingModelPath}");
            return;
        }

        description.human = BuildRigifyHumanBones();
        description.skeleton = BuildSkeleton(model);
        description.hasTranslationDoF = false;

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.humanDescription = description;
        importer.SaveAndReimport();
        Debug.Log("GDTV King Humanoid avatar mapping applied. Menu idle should animate.");
    }

    static SkeletonBone[] BuildSkeleton(GameObject model)
    {
        Transform[] transforms = model.GetComponentsInChildren<Transform>(true);
        SkeletonBone[] skeleton = new SkeletonBone[transforms.Length];
        for (int i = 0; i < transforms.Length; i++)
        {
            Transform transform = transforms[i];
            skeleton[i] = new SkeletonBone
            {
                name = transform.name,
                position = transform.localPosition,
                rotation = transform.localRotation,
                scale = transform.localScale
            };
        }

        return skeleton;
    }

    static HumanBone[] BuildRigifyHumanBones()
    {
        List<HumanBone> bones = new List<HumanBone>(40);
        void Map(string boneName, string humanName)
        {
            bones.Add(new HumanBone
            {
                boneName = boneName,
                humanName = humanName,
                limit = new HumanLimit { useDefaultValues = true }
            });
        }

        Map("root.x", "Hips");
        Map("thigh_stretch.l", "LeftUpperLeg");
        Map("thigh_stretch.r", "RightUpperLeg");
        Map("leg_stretch.l", "LeftLowerLeg");
        Map("leg_stretch.r", "RightLowerLeg");
        Map("foot.l", "LeftFoot");
        Map("foot.r", "RightFoot");
        Map("toes_01.l", "LeftToes");
        Map("toes_01.r", "RightToes");
        Map("spine_01.x", "Spine");
        Map("spine_02.x", "Chest");
        Map("spine_03.x", "UpperChest");
        Map("neck.x", "Neck");
        Map("head.x", "Head");
        Map("shoulder.l", "LeftShoulder");
        Map("shoulder.r", "RightShoulder");
        Map("arm_stretch.l", "LeftUpperArm");
        Map("arm_stretch.r", "RightUpperArm");
        Map("forearm_stretch.l", "LeftLowerArm");
        Map("forearm_stretch.r", "RightLowerArm");
        Map("hand.l", "LeftHand");
        Map("hand.r", "RightHand");
        Map("c_thumb1.l", "Left Thumb Proximal");
        Map("c_thumb2.l", "Left Thumb Intermediate");
        Map("c_thumb3.l", "Left Thumb Distal");
        Map("c_index1.l", "Left Index Proximal");
        Map("c_index2.l", "Left Index Intermediate");
        Map("c_index3.l", "Left Index Distal");
        Map("c_middle1.l", "Left Middle Proximal");
        Map("c_middle2.l", "Left Middle Intermediate");
        Map("c_middle3.l", "Left Middle Distal");
        Map("c_ring1.l", "Left Ring Proximal");
        Map("c_ring2.l", "Left Ring Intermediate");
        Map("c_ring3.l", "Left Ring Distal");
        Map("c_pinky1.l", "Left Little Proximal");
        Map("c_pinky2.l", "Left Little Intermediate");
        Map("c_pinky3.l", "Left Little Distal");
        Map("c_thumb1.r", "Right Thumb Proximal");
        Map("c_thumb2.r", "Right Thumb Intermediate");
        Map("c_thumb3.r", "Right Thumb Distal");
        Map("c_index1.r", "Right Index Proximal");
        Map("c_index2.r", "Right Index Intermediate");
        Map("c_index3.r", "Right Index Distal");
        Map("c_middle1.r", "Right Middle Proximal");
        Map("c_middle2.r", "Right Middle Intermediate");
        Map("c_middle3.r", "Right Middle Distal");
        Map("c_ring1.r", "Right Ring Proximal");
        Map("c_ring2.r", "Right Ring Intermediate");
        Map("c_ring3.r", "Right Ring Distal");
        Map("c_pinky1.r", "Right Little Proximal");
        Map("c_pinky2.r", "Right Little Intermediate");
        Map("c_pinky3.r", "Right Little Distal");
        return bones.ToArray();
    }
}
