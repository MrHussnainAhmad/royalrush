using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class CharacterMenuSceneBuilder
{
    const string MenuScenePath = "Assets/Scenes/Menu.unity";
    const string CharactersSpritePath =
        "Assets/Images/AI/RoyalRush_Characters_Button.png";
    const string CharactersButtonName = "CharactersButton";
    const string CharactersCanvasName = "CharactersCanvas";
    const string CharactersPanelName = "CharactersPanel";

    static bool isBuilding;

    [MenuItem("Royal Rush/Rebuild Character Menu UI")]
    public static void RebuildCharacterMenuUi()
    {
        EnsureSceneObjects(true);
    }

    static void EnsureSceneObjects(bool reportResult)
    {
        if (isBuilding || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        Sprite charactersSprite =
            AssetDatabase.LoadAssetAtPath<Sprite>(CharactersSpritePath);
        if (charactersSprite == null)
        {
            if (reportResult)
            {
                Debug.LogWarning("Characters menu sprite has not been imported yet: " +
                    CharactersSpritePath);
            }

            return;
        }

        isBuilding = true;
        Scene scene = SceneManager.GetSceneByPath(MenuScenePath);
        bool openedAdditively = !scene.IsValid() || !scene.isLoaded;

        try
        {
            if (openedAdditively)
            {
                scene = EditorSceneManager.OpenScene(MenuScenePath,
                    OpenSceneMode.Additive);
            }

            MainMenu mainMenu = FindInScene<MainMenu>(scene);
            Canvas mainCanvas = FindNamedInScene<Canvas>(scene, "MainMenuCanvas");
            if (mainMenu == null || mainCanvas == null)
            {
                Debug.LogError("Could not build Characters UI because Menu.unity is " +
                    "missing MainMenu or MainMenuCanvas.");
                return;
            }

            SerializedObject serializedMenu = new SerializedObject(mainMenu);
            SerializedProperty shopProperty = serializedMenu.FindProperty("shopPanel");
            SerializedProperty optionsProperty =
                serializedMenu.FindProperty("optionsPanel");
            SerializedProperty spriteProperty =
                serializedMenu.FindProperty("charactersMenuButtonSprite");
            GameObject shopPanel = shopProperty != null
                ? shopProperty.objectReferenceValue as GameObject
                : null;
            GameObject optionsPanel = optionsProperty != null
                ? optionsProperty.objectReferenceValue as GameObject
                : null;

            if (shopPanel == null || spriteProperty == null)
            {
                Debug.LogError("Could not build Characters UI because MainMenu's " +
                    "ShopPanel or charactersMenuButtonSprite field is missing.");
                return;
            }

            bool changed = false;
            if (spriteProperty.objectReferenceValue != charactersSprite)
            {
                spriteProperty.objectReferenceValue = charactersSprite;
                serializedMenu.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mainMenu);
                changed = true;
            }

            Transform obsoleteOptionsButton = optionsPanel != null
                ? optionsPanel.transform.Find(CharactersButtonName)
                : null;
            if (obsoleteOptionsButton != null)
            {
                Object.DestroyImmediate(obsoleteOptionsButton.gameObject);
                changed = true;
            }

            changed |= EnsureCharactersButton(scene, shopPanel, charactersSprite);
            changed |= EnsureCharactersPanel(scene, mainCanvas);

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            if (reportResult)
            {
                Debug.Log(changed
                    ? "Characters button, canvas, and panel were added to Menu.unity."
                    : "Characters menu UI is already up to date.");
            }
        }
        finally
        {
            if (openedAdditively && scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            isBuilding = false;
        }
    }

    static bool EnsureCharactersButton(Scene scene, GameObject shopPanel,
        Sprite charactersSprite)
    {
        bool changed = false;
        Transform existing = shopPanel.transform.Find(CharactersButtonName);
        GameObject buttonObject;
        if (existing == null)
        {
            buttonObject = CreateUiObject(scene, CharactersButtonName,
                shopPanel.transform, typeof(CanvasRenderer), typeof(Image),
                typeof(Button));
            changed = true;
        }
        else
        {
            buttonObject = existing.gameObject;
        }

        changed |= SetLayer(buttonObject, shopPanel.layer);
        changed |= SetActive(buttonObject, true);

        RectTransform rect = buttonObject.transform as RectTransform;
        if (rect == null)
        {
            Debug.LogError("ShopPanel/CharactersButton must use a RectTransform.");
            return changed;
        }

        changed |= SetRect(rect, new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 315f), new Vector2(600f, 225f));

        Image image = GetOrAddComponent<Image>(buttonObject, ref changed);
        if (image.sprite != charactersSprite)
        {
            image.sprite = charactersSprite;
            changed = true;
        }

        if (image.color != Color.white)
        {
            image.color = Color.white;
            changed = true;
        }

        if (!image.preserveAspect)
        {
            image.preserveAspect = true;
            changed = true;
        }

        if (!image.raycastTarget)
        {
            image.raycastTarget = true;
            changed = true;
        }

        Button button = GetOrAddComponent<Button>(buttonObject, ref changed);
        if (button.targetGraphic != image)
        {
            button.targetGraphic = image;
            changed = true;
        }

        Navigation navigation = button.navigation;
        if (navigation.mode != Navigation.Mode.None)
        {
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            changed = true;
        }

        while (button.onClick.GetPersistentEventCount() > 0)
        {
            UnityEventTools.RemovePersistentListener(button.onClick,
                button.onClick.GetPersistentEventCount() - 1);
            changed = true;
        }

        Transform duplicateLabel = buttonObject.transform.Find("Label");
        if (duplicateLabel != null)
        {
            Object.DestroyImmediate(duplicateLabel.gameObject);
            changed = true;
        }

        if (changed)
        {
            EditorUtility.SetDirty(buttonObject);
            EditorUtility.SetDirty(rect);
            EditorUtility.SetDirty(image);
            EditorUtility.SetDirty(button);
        }

        return changed;
    }

    static bool EnsureCharactersPanel(Scene scene, Canvas mainCanvas)
    {
        bool changed = false;
        Transform existingCanvas =
            mainCanvas.transform.Find(CharactersCanvasName);
        GameObject canvasObject;
        if (existingCanvas == null)
        {
            canvasObject = CreateUiObject(scene, CharactersCanvasName,
                mainCanvas.transform, typeof(Canvas), typeof(GraphicRaycaster));
            changed = true;
        }
        else
        {
            canvasObject = existingCanvas.gameObject;
        }

        changed |= SetLayer(canvasObject, mainCanvas.gameObject.layer);
        RectTransform canvasRect = canvasObject.transform as RectTransform;
        if (canvasRect == null)
        {
            Debug.LogError("MainMenuCanvas/CharactersCanvas must use a RectTransform.");
            return changed;
        }

        changed |= Stretch(canvasRect);
        Canvas nestedCanvas = GetOrAddComponent<Canvas>(canvasObject, ref changed);
        GetOrAddComponent<GraphicRaycaster>(canvasObject, ref changed);
        if (nestedCanvas.renderMode != mainCanvas.renderMode)
        {
            nestedCanvas.renderMode = mainCanvas.renderMode;
            changed = true;
        }

        if (nestedCanvas.worldCamera != mainCanvas.worldCamera)
        {
            nestedCanvas.worldCamera = mainCanvas.worldCamera;
            changed = true;
        }

        if (!Mathf.Approximately(nestedCanvas.planeDistance,
                mainCanvas.planeDistance))
        {
            nestedCanvas.planeDistance = mainCanvas.planeDistance;
            changed = true;
        }

        if (!nestedCanvas.overrideSorting)
        {
            nestedCanvas.overrideSorting = true;
            changed = true;
        }

        if (nestedCanvas.sortingLayerID != mainCanvas.sortingLayerID)
        {
            nestedCanvas.sortingLayerID = mainCanvas.sortingLayerID;
            changed = true;
        }

        int expectedOrder = mainCanvas.sortingOrder + 30;
        if (nestedCanvas.sortingOrder != expectedOrder)
        {
            nestedCanvas.sortingOrder = expectedOrder;
            changed = true;
        }

        Transform existingPanel = canvasObject.transform.Find(CharactersPanelName);
        GameObject panelObject;
        if (existingPanel == null)
        {
            panelObject = CreateUiObject(scene, CharactersPanelName,
                canvasObject.transform, typeof(CanvasRenderer), typeof(Image),
                typeof(CharacterGalleryPanel));
            changed = true;
        }
        else
        {
            panelObject = existingPanel.gameObject;
        }

        changed |= SetLayer(panelObject, canvasObject.layer);
        RectTransform panelRect = panelObject.transform as RectTransform;
        if (panelRect == null)
        {
            Debug.LogError("CharactersCanvas/CharactersPanel must use a RectTransform.");
            return changed;
        }

        changed |= Stretch(panelRect);
        Image panelImage = GetOrAddComponent<Image>(panelObject, ref changed);
        GetOrAddComponent<CharacterGalleryPanel>(panelObject, ref changed);
        if (!panelImage.raycastTarget)
        {
            panelImage.raycastTarget = true;
            changed = true;
        }

        Transform backgroundArtwork = panelObject.transform.Find("Background Artwork");
        Transform backgroundTint = panelObject.transform.Find("Background Tint");
        Transform safeArea = panelObject.transform.Find("Safe Area");
        changed |= DestroyGeneratedChild(backgroundArtwork);
        changed |= DestroyGeneratedChild(backgroundTint);
        changed |= DestroyGeneratedChild(safeArea);
        changed |= SetActive(panelObject, true);
        changed |= SetActive(canvasObject, false);

        if (changed)
        {
            EditorUtility.SetDirty(canvasObject);
            EditorUtility.SetDirty(canvasRect);
            EditorUtility.SetDirty(nestedCanvas);
            EditorUtility.SetDirty(panelObject);
            EditorUtility.SetDirty(panelRect);
            EditorUtility.SetDirty(panelImage);
        }

        return changed;
    }

    static GameObject CreateUiObject(Scene scene, string objectName,
        Transform parent, params System.Type[] componentTypes)
    {
        GameObject created = new GameObject(objectName, typeof(RectTransform));
        SceneManager.MoveGameObjectToScene(created, scene);
        created.transform.SetParent(parent, false);
        foreach (System.Type componentType in componentTypes)
        {
            if (created.GetComponent(componentType) == null)
            {
                created.AddComponent(componentType);
            }
        }

        return created;
    }

    static T GetOrAddComponent<T>(GameObject target, ref bool changed)
        where T : Component
    {
        T component = target.GetComponent<T>();
        if (component == null)
        {
            component = target.AddComponent<T>();
            changed = true;
        }

        return component;
    }

    static bool SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 position, Vector2 size)
    {
        bool changed = rect.anchorMin != anchorMin || rect.anchorMax != anchorMax ||
            rect.pivot != pivot || rect.anchoredPosition != position ||
            rect.sizeDelta != size || rect.localScale != Vector3.one;
        if (!changed)
        {
            return false;
        }

        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
        return true;
    }

    static bool Stretch(RectTransform rect)
    {
        return SetRect(rect, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
    }

    static bool SetLayer(GameObject target, int layer)
    {
        if (target.layer == layer)
        {
            return false;
        }

        target.layer = layer;
        return true;
    }

    static bool SetActive(GameObject target, bool active)
    {
        if (target.activeSelf == active)
        {
            return false;
        }

        target.SetActive(active);
        return true;
    }

    static bool DestroyGeneratedChild(Transform child)
    {
        if (child == null)
        {
            return false;
        }

        Object.DestroyImmediate(child.gameObject);
        return true;
    }

    static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    static T FindNamedInScene<T>(Scene scene, string objectName)
        where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T[] candidates = root.GetComponentsInChildren<T>(true);
            foreach (T candidate in candidates)
            {
                if (candidate.gameObject.name == objectName)
                {
                    return candidate;
                }
            }
        }

        return null;
    }
}
