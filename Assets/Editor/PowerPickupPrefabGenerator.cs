using UnityEditor;
using UnityEngine;

public static class PowerPickupPrefabGenerator
{
    const string PrefabFolder = "Assets/Prefabs";
    const float PickupVisualSize = 1.25f;
    const float PickupHoverHeight = 2.05f;
    const float PickupBobHeight = 0.22f;
    const float PickupBobSpeed = 2.2f;
    static readonly Quaternion ModelUprightRotation =
        Quaternion.Euler(-90f, 0f, 0f);

    static readonly PowerPrefabDefinition[] Definitions =
    {
        new PowerPrefabDefinition("Assets/powers/CoinMultiplier_2x/CoinMultiplier_2x.fbx",
            "Assets/Images/Powers/2xCoins.png", "2xCoinsPowerPickup",
            PowerType.DoubleCoins),
        new PowerPrefabDefinition("Assets/powers/Star_2x/Star_2x.fbx",
            "Assets/Images/Powers/2xScore.png", "2xScorePowerPickup",
            PowerType.DoubleScore),
        new PowerPrefabDefinition("Assets/powers/Star_4x/Star_4x.fbx",
            "Assets/Images/Powers/4xScore.png", "4xScorePowerPickup",
            PowerType.QuadScore),
        new PowerPrefabDefinition("Assets/powers/Flash/Flash.fbx",
            "Assets/Images/Powers/flash.png", "FlashPowerPickup",
            PowerType.Flash),
        new PowerPrefabDefinition("Assets/powers/Magnet/Magnet.fbx",
            "Assets/Images/Powers/magnet.png", "MagnetPowerPickup",
            PowerType.Magnet),
        new PowerPrefabDefinition("Assets/powers/SuperBoot/SuperBoot.fbx",
            "Assets/Images/Powers/SuperBoot.png", "SuperBootPowerPickup",
            PowerType.SuperBoot)
    };

    [UnityEditor.Callbacks.DidReloadScripts]
    static void OnScriptsReloaded()
    {
        GenerateMissingAndUpgradeExisting();
    }

    [MenuItem("Tools/Royal Rush/Generate 3D Power Pickup Prefabs")]
    public static void GeneratePrefabs()
    {
        Generate(true);
    }

    static void GenerateMissingAndUpgradeExisting()
    {
        Generate(false);
    }

    static void Generate(bool logCompletion)
    {
        bool changedAny = false;

        foreach (PowerPrefabDefinition definition in Definitions)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(
                definition.ModelPath);
            if (model == null)
            {
                Debug.LogWarning($"Could not create {definition.PrefabName}: " +
                    $"missing model {definition.ModelPath}");
                continue;
            }

            string prefabPath = $"{PrefabFolder}/{definition.PrefabName}.prefab";
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefabAsset == null)
            {
                CreatePrefab(prefabPath, definition, model);
                changedAny = true;
                continue;
            }

            changedAny |= UpgradePrefab(prefabPath, definition, model);
        }

        if (changedAny)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        if (logCompletion)
        {
            Debug.Log("Royal Rush 3D power pickup prefabs generated in Assets/Prefabs.");
        }
    }

    static void CreatePrefab(string prefabPath, PowerPrefabDefinition definition,
        GameObject model)
    {
        GameObject root = new GameObject(definition.PrefabName);
        ConfigureRoot(root, definition, model);
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    static bool UpgradePrefab(string prefabPath,
        PowerPrefabDefinition definition, GameObject model)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            PowerPickupPresentation presentation =
                root.GetComponent<PowerPickupPresentation>();
            Transform visual = root.transform.Find("Visual");
            bool alreadyUsesModel = visual != null && visual.childCount > 0 &&
                PrefabUtility.GetCorrespondingObjectFromSource(visual.GetChild(0).gameObject)
                    == model && presentation != null &&
                root.GetComponentInChildren<Light>(true) != null &&
                Quaternion.Angle(visual.GetChild(0).localRotation,
                    ModelUprightRotation) < 0.1f;

            if (alreadyUsesModel)
            {
                presentation.SetPowerType(definition.PowerType);
                presentation.SetHudIcon(LoadHudIcon(definition));
                presentation.SetFloatingPresentation(PickupHoverHeight,
                    PickupBobHeight, PickupBobSpeed);
                ConfigurePickupLight(
                    root.GetComponentInChildren<Light>(true));
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return true;
            }

            ConfigureRoot(root, definition, model);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void ConfigureRoot(GameObject root, PowerPrefabDefinition definition,
        GameObject model)
    {
        SphereCollider pickupCollider = root.GetComponent<SphereCollider>();
        if (pickupCollider == null)
        {
            pickupCollider = root.AddComponent<SphereCollider>();
        }

        pickupCollider.isTrigger = true;
        pickupCollider.center = Vector3.zero;
        pickupCollider.radius = 0.75f;

        PowerPickupPresentation presentation =
            root.GetComponent<PowerPickupPresentation>();
        if (presentation == null)
        {
            presentation = root.AddComponent<PowerPickupPresentation>();
        }

        Transform oldVisual = root.transform.Find("Visual");
        if (oldVisual != null)
        {
            Object.DestroyImmediate(oldVisual.gameObject);
        }

        Transform oldLight = root.transform.Find("Pickup Back Light");
        if (oldLight != null)
        {
            Object.DestroyImmediate(oldLight.gameObject);
        }

        GameObject visualObject = new GameObject("Visual");
        visualObject.transform.SetParent(root.transform, false);

        GameObject modelInstance = PrefabUtility.InstantiatePrefab(model,
            visualObject.transform) as GameObject;
        if (modelInstance == null)
        {
            Object.DestroyImmediate(visualObject);
            return;
        }

        modelInstance.name = model.name;
        modelInstance.transform.SetLocalPositionAndRotation(Vector3.zero,
            ModelUprightRotation);
        modelInstance.transform.localScale = Vector3.one;

        Bounds bounds = CalculateBounds(modelInstance);
        if (bounds.size.sqrMagnitude > 0.000001f)
        {
            modelInstance.transform.position -= bounds.center;
            float largestDimension = Mathf.Max(bounds.size.x,
                Mathf.Max(bounds.size.y, bounds.size.z));
            visualObject.transform.localScale = Vector3.one *
                (PickupVisualSize / largestDimension);
        }

        AddBackLight(root.transform);

        presentation.SetVisual(visualObject.transform);
        presentation.SetPowerType(definition.PowerType);
        presentation.SetHudIcon(LoadHudIcon(definition));
        presentation.SetFloatingPresentation(PickupHoverHeight,
            PickupBobHeight, PickupBobSpeed);
    }

    static void AddBackLight(Transform visual)
    {
        GameObject lightObject = new GameObject("Pickup Back Light");
        lightObject.transform.SetParent(visual, false);
        lightObject.transform.localPosition = new Vector3(0f, 0f, 0.45f);

        Light pickupLight = lightObject.AddComponent<Light>();
        ConfigurePickupLight(pickupLight);
    }

    static void ConfigurePickupLight(Light pickupLight)
    {
        if (pickupLight == null)
        {
            return;
        }

        pickupLight.type = LightType.Point;
        pickupLight.color = new Color(1f, 0.7f, 0.22f, 1f);
        pickupLight.intensity = 2.8f;
        pickupLight.range = 3.5f;
        pickupLight.shadows = LightShadows.None;
        pickupLight.renderMode = LightRenderMode.ForcePixel;
    }

    static Bounds CalculateBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return new Bounds(root.transform.position, Vector3.zero);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    static Sprite LoadHudIcon(PowerPrefabDefinition definition)
    {
        return string.IsNullOrEmpty(definition.HudIconPath)
            ? null
            : AssetDatabase.LoadAssetAtPath<Sprite>(definition.HudIconPath);
    }

    readonly struct PowerPrefabDefinition
    {
        public readonly string ModelPath;
        public readonly string HudIconPath;
        public readonly string PrefabName;
        public readonly PowerType PowerType;

        public PowerPrefabDefinition(string modelPath, string hudIconPath,
            string prefabName, PowerType powerType)
        {
            ModelPath = modelPath;
            HudIconPath = hudIconPath;
            PrefabName = prefabName;
            PowerType = powerType;
        }
    }
}
