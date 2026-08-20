using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class StyleSplashSlider
{
    [MenuItem("RoyalRush/Style Splash Slider")]
    public static void StyleSlider()
    {
        var slider = Object.FindAnyObjectByType<Slider>();
        if (slider == null)
        {
            Debug.LogError("No slider found in scene!");
            return;
        }

        // Style Background
        var bgImage = slider.transform.Find("Background")?.GetComponent<Image>();
        if (bgImage != null)
        {
            bgImage.sprite = null; // Remove cheap rounded sprite
            bgImage.color = new Color(0.04f, 0.02f, 0.06f, 1f); // Deep dark purple
            
            if (bgImage.gameObject.GetComponent<Outline>() == null)
            {
                var outline = bgImage.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.85f, 0.55f, 0.15f, 0.5f); // Faint gold glow
                outline.effectDistance = new Vector2(2, -2);
            }
        }

        // Style Fill Area
        if (slider.fillRect != null)
        {
            var fillImage = slider.fillRect.GetComponent<Image>();
            if (fillImage != null)
            {
                fillImage.sprite = null; // Remove cheap rounded sprite
                fillImage.color = new Color(0.95f, 0.67f, 0.18f, 1f); // Royal Gold
            }
        }

        // Remove ugly standard Unity handle circle
        var handle = slider.transform.Find("Handle Slide Area");
        if (handle != null)
        {
            Object.DestroyImmediate(handle.gameObject);
        }

        // Make it sleek and thin
        var rect = slider.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(600, 12);

        // Add sleek text above it
        if (slider.transform.Find("LoadingText") == null)
        {
            GameObject textObj = new GameObject("LoadingText");
            textObj.transform.SetParent(slider.transform, false);
            var text = textObj.AddComponent<TextMeshProUGUI>();
            text.text = "LOADING...";
            text.fontSize = 20;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 8;
            text.color = new Color(0.7f, 0.6f, 0.8f, 1f);
            text.alignment = TextAlignmentOptions.Center;
            
            var textRect = textObj.GetComponent<RectTransform>();
            textRect.anchoredPosition = new Vector2(0, 30);
            textRect.sizeDelta = new Vector2(400, 40);
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("Splash Slider Styled! Check the scene.");
    }
}
