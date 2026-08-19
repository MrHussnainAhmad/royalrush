using TMPro;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MagicRuneMenuCounterInstaller
{
    const string MenuScenePath = "Assets/Scenes/Menu.unity";
    const string RuneSpritePath = "Assets/Images/Final/Magicrune.png";
    const string CounterName = "Magic Rune Counter";

    [DidReloadScripts]
    static void OnScriptsReloaded()
    {
        EditorApplication.delayCall += InstallIfNeeded;
    }

    [MenuItem("Tools/Royal Rush/Rebuild Magic Rune Menu Counter")]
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
                Debug.LogError("Magic Rune counter installer could not find " +
                    "MainMenu in Menu.unity.");
                return;
            }

            SerializedObject menuObject = new SerializedObject(menu);
            SerializedProperty runeTextProperty =
                menuObject.FindProperty("magicRuneText");
            TMP_Text assignedText =
                runeTextProperty.objectReferenceValue as TMP_Text;
            TMP_Text coinText = menuObject.FindProperty("coinText")
                .objectReferenceValue as TMP_Text;
            if (coinText == null || coinText.transform.parent == null)
            {
                Debug.LogError("Magic Rune counter installer could not find " +
                    "the Menu scene CoinPanel.");
                return;
            }

            Transform coinPanel = coinText.transform.parent;
            Transform uiParent = coinPanel.parent;
            if (uiParent == null)
            {
                Debug.LogError("Magic Rune counter installer could not find " +
                    "the Menu scene Canvas.");
                return;
            }

            if (assignedText != null && !rebuild &&
                assignedText.transform.parent != null &&
                assignedText.transform.parent.parent == uiParent)
            {
                return;
            }

            Transform existing = uiParent.Find(CounterName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            Transform nestedCounter = coinPanel.Find(CounterName);
            if (nestedCounter != null)
            {
                Object.DestroyImmediate(nestedCounter.gameObject);
            }

            TMP_Text runeText = BuildCounter(uiParent, coinText);
            runeTextProperty.objectReferenceValue = runeText;
            menuObject.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(menu);
            EditorUtility.SetDirty(runeText);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Magic Rune menu counter saved into Menu.unity.");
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

    static TMP_Text BuildCounter(Transform uiParent, TMP_Text textTemplate)
    {
        GameObject counterObject = new GameObject(CounterName,
            typeof(RectTransform));
        counterObject.layer = uiParent.gameObject.layer;
        counterObject.transform.SetParent(uiParent, false);
        SetTopRight(counterObject.GetComponent<RectTransform>(),
            new Vector2(-250f, -220f), new Vector2(230f, 76f));

        GameObject textObject = new GameObject("Magic Rune Count",
            typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = counterObject.layer;
        textObject.transform.SetParent(counterObject.transform, false);

        TMP_Text runeText = textObject.GetComponent<TMP_Text>();
        runeText.text = "0";
        runeText.font = textTemplate.font;
        runeText.fontSharedMaterial = textTemplate.fontSharedMaterial;
        runeText.color = textTemplate.color;
        runeText.fontSize = 60f;
        runeText.enableAutoSizing = true;
        runeText.fontSizeMin = 36f;
        runeText.fontSizeMax = 60f;
        runeText.alignment = TextAlignmentOptions.Center;
        runeText.raycastTarget = false;
        SetCentered(runeText.rectTransform, new Vector2(-38f, 0f),
            new Vector2(135f, 70f));

        GameObject iconObject = new GameObject("Magic Rune Icon",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconObject.layer = counterObject.layer;
        iconObject.transform.SetParent(counterObject.transform, false);

        Image icon = iconObject.GetComponent<Image>();
        icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(RuneSpritePath);
        icon.color = Color.white;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        SetCentered(icon.rectTransform, new Vector2(76f, 0f),
            new Vector2(76f, 76f));

        return runeText;
    }

    static void SetCentered(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static void SetTopRight(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = Vector2.one;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
