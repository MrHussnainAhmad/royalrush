using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class RespawnPopupSceneInstaller
{
    const string MainScenePath = "Assets/Scenes/Main.unity";
    const string RuneModelPath = "Assets/Powers/MagicRune/MagicRune.fbx";
    const string RuneBaseColorPath =
        "Assets/Powers/MagicRune/Textures/MagicRune_BaseColor.png";
    const string RuneNormalPath =
        "Assets/Powers/MagicRune/Textures/MagicRune_Normal.png";
    const string RuneFallbackPath =
        "Assets/Powers/MagicRune/MagicRune_Preview.png";
    const string BackgroundPath =
        "Assets/Images/Final/RespawnPopupFrame.png";
    const string FontPath =
        "Assets/Fonts/Cinzel-VariableFont_wght SDF.asset";

    static readonly Color DimColor = new Color(0.015f, 0.008f, 0.03f, 0.86f);
    static readonly Color GoldColor = new Color(1f, 0.68f, 0.16f, 1f);

    static RespawnPopupSceneInstaller()
    {
        EditorApplication.delayCall += InstallIfNeeded;
    }

    [MenuItem("Tools/Royal Rush/Rebuild Respawn Popup")]
    public static void RebuildFromMenu()
    {
        Install(true);
    }

    static void InstallIfNeeded()
    {
        Install(false);
    }

    static void Install(bool rebuild)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        EnsurePanelSpriteImported();

        Scene originalScene = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(MainScenePath);
        bool openedForInstall = !scene.IsValid() || !scene.isLoaded;
        if (openedForInstall)
        {
            scene = EditorSceneManager.OpenScene(MainScenePath,
                OpenSceneMode.Additive);
        }

        try
        {
            GameManager manager = FindManager(scene);
            if (manager == null)
            {
                return;
            }

            SerializedObject managerObject = new SerializedObject(manager);
            SerializedProperty popupProperty =
                managerObject.FindProperty("respawnPopup");
            RespawnPopup popup = popupProperty.objectReferenceValue as RespawnPopup;
            if (popup != null && !rebuild && popup.HasCurrentLayout)
            {
                return;
            }

            GameObject gameOverBackground = managerObject
                .FindProperty("gameOverBackground").objectReferenceValue as GameObject;
            if (gameOverBackground == null ||
                gameOverBackground.transform.parent == null)
            {
                Debug.LogError("Respawn popup installer could not find the " +
                    "Main scene UI parent.");
                return;
            }

            Transform uiParent = gameOverBackground.transform.parent;
            Transform existing = uiParent.Find("Respawn Popup");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            TMP_Text textTemplate = managerObject.FindProperty("countdownText")
                .objectReferenceValue as TMP_Text;
            TMP_FontAsset panelFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                FontPath);
            popup = BuildPopup(uiParent, textTemplate, panelFont);
            popupProperty.objectReferenceValue = popup;
            managerObject.FindProperty("respawnTimeBonus").floatValue = 10f;
            managerObject.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(popup);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Magic Rune respawn popup saved into Main.unity.");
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

    static GameManager FindManager(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameManager manager =
                roots[i].GetComponentInChildren<GameManager>(true);
            if (manager != null)
            {
                return manager;
            }
        }

        return null;
    }

    static RespawnPopup BuildPopup(Transform parent, TMP_Text textTemplate,
        TMP_FontAsset panelFont)
    {
        GameObject root = CreateImage("Respawn Popup", parent, DimColor);
        Stretch(root.GetComponent<RectTransform>());
        root.AddComponent<CanvasGroup>();
        root.AddComponent<PanelTransition>();
        RespawnPopup popup = root.AddComponent<RespawnPopup>();

        GameObject panel = CreateImage("Second Chance Panel",
            root.transform, Color.white);
        Image panelImage = panel.GetComponent<Image>();
        panelImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(
            BackgroundPath);
        panelImage.preserveAspect = true;
        panelImage.raycastTarget = false;
        SetCentered(panel.GetComponent<RectTransform>(), Vector2.zero,
            new Vector2(660f, 990f));

        GameObject content = new GameObject("Respawn Content",
            typeof(RectTransform));
        content.layer = parent.gameObject.layer;
        content.transform.SetParent(root.transform, false);
        SetCentered(content.GetComponent<RectTransform>(), Vector2.zero,
            new Vector2(660f, 990f));

        TMP_Text title = CreateText("Title", content.transform,
            "SECOND CHANCE", 48f, GoldColor, textTemplate, panelFont);
        SetCentered(title.rectTransform, new Vector2(0f, 406f),
            new Vector2(540f, 66f));

        TMP_Text subtitle = CreateText("Subtitle", content.transform,
            "SPEND MAGIC RUNES TO KEEP THIS RUN ALIVE", 26f,
            new Color(0.9f, 0.83f, 0.96f, 1f), textTemplate, panelFont);
        SetCentered(subtitle.rectTransform, new Vector2(0f, 350f),
            new Vector2(540f, 42f));

        MagicRuneModelPreview runePreview = CreateRunePreview(
            content.transform);
        SetCentered(runePreview.GetComponent<RectTransform>(),
            new Vector2(0f, 82f), new Vector2(440f, 390f));

        TMP_Text costText = CreateText("Respawn Cost", content.transform,
            "RESPAWN COST: 1 MAGIC RUNE", 35f, GoldColor, textTemplate,
            panelFont);
        SetCentered(costText.rectTransform, new Vector2(0f, -143f),
            new Vector2(530f, 48f));

        TMP_Text availableText = CreateText("Available Runes", content.transform,
            "AVAILABLE: 0", 28f, Color.white, textTemplate, panelFont);
        SetCentered(availableText.rectTransform, new Vector2(0f, -190f),
            new Vector2(500f, 42f));

        Button respawnButton = CreateButton("Respawn Button", content.transform,
            "RESPAWN", new Color(1f, 1f, 1f, 0.001f), textTemplate,
            panelFont);
        SetCentered(respawnButton.GetComponent<RectTransform>(),
            new Vector2(0f, -286f), new Vector2(450f, 88f));

        Button giveUpButton = CreateButton("Give Up Button", content.transform,
            "GIVE UP", new Color(1f, 1f, 1f, 0.001f), textTemplate,
            panelFont);
        SetCentered(giveUpButton.GetComponent<RectTransform>(),
            new Vector2(0f, -378f), new Vector2(390f, 66f));

        SerializedObject popupObject = new SerializedObject(popup);
        popupObject.FindProperty("popupRoot").objectReferenceValue = root;
        popupObject.FindProperty("runePreview").objectReferenceValue =
            runePreview;
        popupObject.FindProperty("requiredRuneText").objectReferenceValue = costText;
        popupObject.FindProperty("availableRuneText").objectReferenceValue =
            availableText;
        popupObject.FindProperty("respawnButton").objectReferenceValue =
            respawnButton;
        popupObject.FindProperty("giveUpButton").objectReferenceValue =
            giveUpButton;
        popupObject.FindProperty("showDuration").floatValue = 0.25f;
        popupObject.FindProperty("layoutVersion").intValue = 4;
        popupObject.ApplyModifiedPropertiesWithoutUndo();

        root.SetActive(false);
        return popup;
    }

    static MagicRuneModelPreview CreateRunePreview(Transform parent)
    {
        GameObject previewObject = new GameObject("Magic Rune Model Preview",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage),
            typeof(MagicRuneModelPreview));
        previewObject.layer = parent.gameObject.layer;
        previewObject.transform.SetParent(parent, false);
        RawImage image = previewObject.GetComponent<RawImage>();
        image.color = Color.clear;
        image.raycastTarget = false;

        MagicRuneModelPreview preview =
            previewObject.GetComponent<MagicRuneModelPreview>();
        SerializedObject previewObjectData = new SerializedObject(preview);
        previewObjectData.FindProperty("targetImage").objectReferenceValue = image;
        previewObjectData.FindProperty("runeModel").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(RuneModelPath);
        previewObjectData.FindProperty("baseColorTexture").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Texture2D>(RuneBaseColorPath);
        previewObjectData.FindProperty("normalTexture").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Texture2D>(RuneNormalPath);
        previewObjectData.FindProperty("fallbackPreviewTexture")
            .objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Texture2D>(RuneFallbackPath);
        previewObjectData.FindProperty("modelEulerAngles").vector3Value =
            new Vector3(-8f, 20f, 0f);
        previewObjectData.FindProperty("rotationSpeed").floatValue = 16f;
        previewObjectData.FindProperty("framingPadding").floatValue = 1.05f;
        previewObjectData.FindProperty("textureSize").intValue = 512;
        previewObjectData.ApplyModifiedPropertiesWithoutUndo();
        return preview;
    }

    static Button CreateButton(string name, Transform parent, string label,
        Color color, TMP_Text template, TMP_FontAsset panelFont)
    {
        GameObject buttonObject = CreateImage(name, parent, color);
        Image image = buttonObject.GetComponent<Image>();
        image.raycastTarget = true;
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;

        ColorBlock colors = button.colors;
        if (color.a < 0.01f)
        {
            colors.normalColor = color;
            colors.highlightedColor = new Color(1f, 0.82f, 0.38f, 0.08f);
            colors.pressedColor = new Color(1f, 0.72f, 0.24f, 0.16f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.25f, 0.25f, 0.25f, 0.04f);
        }
        else
        {
            colors.highlightedColor = new Color(1f, 0.88f, 0.62f, 1f);
            colors.pressedColor = new Color(0.72f, 0.62f, 0.48f, 1f);
            colors.selectedColor = colors.highlightedColor;
        }
        button.colors = colors;

        TMP_Text buttonText = CreateText("Label", buttonObject.transform,
            label, 42f, Color.white, template, panelFont);
        Stretch(buttonText.rectTransform);
        return button;
    }

    static void EnsurePanelSpriteImported()
    {
        TextureImporter importer = AssetImporter.GetAtPath(BackgroundPath) as
            TextureImporter;
        if (importer == null)
        {
            return;
        }

        bool changed = importer.textureType != TextureImporterType.Sprite ||
            !importer.alphaIsTransparency || importer.mipmapEnabled;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.isReadable = false;

        TextureImporterPlatformSettings android =
            importer.GetPlatformTextureSettings("Android");
        if (!android.overridden || android.maxTextureSize != 1024 ||
            android.format != TextureImporterFormat.ETC2_RGBA8)
        {
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ETC2_RGBA8;
            android.textureCompression = TextureImporterCompression.Compressed;
            android.compressionQuality = 75;
            android.crunchedCompression = false;
            importer.SetPlatformTextureSettings(android);
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    static GameObject CreateImage(string name, Transform parent, Color color)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = parent.gameObject.layer;
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
        return imageObject;
    }

    static TMP_Text CreateText(string name, Transform parent, string value,
        float size, Color color, TMP_Text template, TMP_FontAsset panelFont)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.layer = parent.gameObject.layer;
        textObject.transform.SetParent(parent, false);
        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = Mathf.Max(18f, size * 0.65f);
        text.fontSizeMax = size;
        text.raycastTarget = false;
        if (panelFont != null)
        {
            text.font = panelFont;
        }
        else if (template != null && template.font != null)
        {
            text.font = template.font;
        }

        return text;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static void SetCentered(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
