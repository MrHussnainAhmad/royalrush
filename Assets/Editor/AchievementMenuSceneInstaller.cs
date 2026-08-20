using TMPro;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class AchievementMenuSceneInstaller
{
    const string MenuScenePath = "Assets/Scenes/Menu.unity";
    const string ButtonSpritePath =
        "Assets/Images/Final/achievementsbutton.png";
    const string PanelFontPath =
        "Assets/Fonts/Cinzel-VariableFont_wght SDF.asset";
    const string UpgradeKey = "RoyalRush.AchievementsMenuVersion";
    const int CurrentVersion = 6;

    [DidReloadScripts]
    static void OnScriptsReloaded()
    {
        if (EditorPrefs.GetInt(UpgradeKey, 0) >= CurrentVersion)
        {
            return;
        }

        EditorApplication.delayCall += InstallUpgrade;
    }

    [MenuItem("Tools/Royal Rush/Rebuild Achievements Menu")]
    public static void RebuildFromMenu()
    {
        Install(true);
    }

    static void InstallUpgrade()
    {
        if (Install(false))
        {
            EditorPrefs.SetInt(UpgradeKey, CurrentVersion);
        }
    }

    static bool Install(bool rebuild)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return false;
        }

        PrepareButtonSprite();
        Scene originalScene = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(MenuScenePath);
        bool openedForInstall = !scene.IsValid() || !scene.isLoaded;
        if (openedForInstall)
        {
            scene = EditorSceneManager.OpenScene(MenuScenePath,
                OpenSceneMode.Additive);
        }

        try
        {
            MainMenu menu = FindMenu(scene);
            if (menu == null)
            {
                Debug.LogError("Achievements installer could not find MainMenu " +
                    "in Menu.unity.");
                return false;
            }

            SerializedObject menuObject = new SerializedObject(menu);
            TMP_Text textTemplate = menuObject.FindProperty("coinText")
                .objectReferenceValue as TMP_Text;
            if (textTemplate == null || textTemplate.canvas == null)
            {
                Debug.LogError("Achievements installer could not find the " +
                    "Menu canvas or text template.");
                return false;
            }

            Transform canvas = textTemplate.canvas.transform;
            SerializedProperty panelProperty =
                menuObject.FindProperty("achievementsPanel");
            SerializedProperty buttonProperty =
                menuObject.FindProperty("achievementsButton");
            TMP_FontAsset panelFont = menuObject.FindProperty("menuPanelFont")
                .objectReferenceValue as TMP_FontAsset;
            if (panelFont == null)
            {
                panelFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    PanelFontPath);
            }
            AchievementsPanel existingPanel =
                panelProperty.objectReferenceValue as AchievementsPanel;
            if (!rebuild && existingPanel != null &&
                existingPanel.HasCurrentLayout &&
                buttonProperty.objectReferenceValue != null)
            {
                existingPanel.ApplyPanelFont(panelFont);
                EditorUtility.SetDirty(existingPanel);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return true;
            }

            DestroyExisting(canvas, "AchievementsCanvas");
            DestroyExisting(canvas, "AchievementsButton");

            Sprite backgroundSprite = GetShopBackground(menuObject);
            AchievementsPanel panel = AchievementsPanel.Create(canvas,
                textTemplate, panelFont, backgroundSprite);
            Button button = BuildButton(canvas, textTemplate);

            Image missionsBadge = BuildNotificationBadge(
                canvas.Find("MissionsButton"), "MissionRewardBadge");
            Image achievementsBadge = BuildNotificationBadge(button.transform,
                "AchievementRewardBadge");

            ResizeBottomButton(canvas.Find("MissionsButton"), -340f);
            ResizeBottomButton(canvas.Find("ShopButton"), 340f);

            panelProperty.objectReferenceValue = panel;
            buttonProperty.objectReferenceValue = button;
            menuObject.FindProperty("missionsRewardBadge")
                .objectReferenceValue = missionsBadge;
            menuObject.FindProperty("achievementsRewardBadge")
                .objectReferenceValue = achievementsBadge;
            menuObject.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(menu);
            EditorUtility.SetDirty(panel);
            EditorUtility.SetDirty(button);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("AchievementsCanvas and AchievementsButton saved into " +
                "Menu.unity.");
            return true;
        }
        finally
        {
            if (originalScene.IsValid() && originalScene.isLoaded)
            {
                SceneManager.SetActiveScene(originalScene);
            }

            if (openedForInstall && scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    static void PrepareButtonSprite()
    {
        AssetDatabase.ImportAsset(ButtonSpritePath,
            ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer =
            AssetImporter.GetAtPath(ButtonSpritePath) as TextureImporter;
        if (importer == null)
        {
            return;
        }

        bool requiresImport = importer.textureType != TextureImporterType.Sprite ||
            importer.spriteImportMode != SpriteImportMode.Single ||
            !importer.alphaIsTransparency || importer.mipmapEnabled;
        if (!requiresImport)
        {
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }

    static MainMenu FindMenu(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            MainMenu menu = roots[i].GetComponentInChildren<MainMenu>(true);
            if (menu != null)
            {
                return menu;
            }
        }

        return null;
    }

    static Sprite GetShopBackground(SerializedObject menuObject)
    {
        GameObject shopPanel = menuObject.FindProperty("shopPanel")
            .objectReferenceValue as GameObject;
        Image shopBackground = shopPanel != null
            ? shopPanel.GetComponent<Image>()
            : null;
        return shopBackground != null ? shopBackground.sprite : null;
    }

    static Button BuildButton(Transform canvas, TMP_Text textTemplate)
    {
        GameObject buttonObject = new GameObject("AchievementsButton",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(Outline), typeof(Button));
        buttonObject.layer = canvas.gameObject.layer;
        buttonObject.transform.SetParent(canvas, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(330f, 330f);

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ButtonSpritePath);
        Image image = buttonObject.GetComponent<Image>();
        image.sprite = sprite;
        image.color = sprite != null
            ? Color.white
            : new Color(0.18f, 0.075f, 0.27f, 0.98f);
        image.preserveAspect = sprite != null;
        image.raycastTarget = true;

        Outline outline = buttonObject.GetComponent<Outline>();
        outline.effectColor = new Color(1f, 0.72f, 0.18f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);
        outline.enabled = sprite == null;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        if (sprite == null)
        {
            GameObject labelObject = new GameObject("AchievementsButtonText",
                typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            labelObject.layer = buttonObject.layer;
            labelObject.transform.SetParent(buttonObject.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 4f);
            labelRect.offsetMax = new Vector2(-8f, -4f);

            TMP_Text label = labelObject.GetComponent<TMP_Text>();
            label.text = "ACHIEVEMENTS";
            label.font = textTemplate.font;
            label.fontSharedMaterial = textTemplate.fontSharedMaterial;
            label.fontSize = 40f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 20f;
            label.fontSizeMax = 40f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
        }

        return button;
    }

    static void ResizeBottomButton(Transform buttonTransform, float xPosition)
    {
        if (buttonTransform == null)
        {
            return;
        }

        RectTransform rect = buttonTransform as RectTransform;
        if (rect == null)
        {
            return;
        }

        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(xPosition, 0f);
        rect.sizeDelta = new Vector2(330f, 330f);
        EditorUtility.SetDirty(rect);
    }

    static Image BuildNotificationBadge(Transform buttonTransform,
        string badgeName)
    {
        if (buttonTransform == null)
        {
            return null;
        }

        Transform existing = buttonTransform.Find(badgeName);
        GameObject badgeObject = existing != null
            ? existing.gameObject
            : new GameObject(badgeName, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Outline));
        badgeObject.layer = buttonTransform.gameObject.layer;
        badgeObject.transform.SetParent(buttonTransform, false);

        RectTransform rect = badgeObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.79f, 0.79f);
        rect.anchorMax = new Vector2(0.79f, 0.79f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(42f, 42f);

        Image image = badgeObject.GetComponent<Image>();
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(
            "UI/Skin/Knob.psd");
        image.color = new Color(0.9f, 0.035f, 0.045f, 1f);
        image.raycastTarget = false;

        Outline outline = badgeObject.GetComponent<Outline>();
        outline.effectColor = new Color(1f, 0.72f, 0.18f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);
        badgeObject.SetActive(false);
        return image;
    }

    static void DestroyExisting(Transform parent, string objectName)
    {
        Transform existing = parent.Find(objectName);
        if (existing != null)
        {
            Object.DestroyImmediate(existing.gameObject);
        }
    }
}
