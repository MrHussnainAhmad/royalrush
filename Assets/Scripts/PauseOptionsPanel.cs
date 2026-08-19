using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PauseOptionsPanel : MonoBehaviour
{
    AudioSource musicSource;
    Action closeRequested;
    TMP_Text textTemplate;
    Slider fpsSlider;

    public static PauseOptionsPanel Create(Transform canvas, TMP_Text textTemplate,
        AudioSource musicSource, Action closeRequested)
    {
        GameObject panelObject = new GameObject("PauseOptionsPanel", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(PauseOptionsPanel));
        panelObject.transform.SetParent(canvas, false);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = new Color(0.055f, 0.035f, 0.09f, 0.97f);

        PauseOptionsPanel panel = panelObject.GetComponent<PauseOptionsPanel>();
        panel.musicSource = musicSource;
        panel.closeRequested = closeRequested;
        panel.textTemplate = textTemplate;
        panel.Build();
        return panel;
    }

    void Build()
    {
        CreateText("OptionsTitle", "OPTIONS", 72f, new Vector2(0f, 300f),
            new Vector2(700f, 110f));
        CreateText("SoundLabel", "SOUND", 42f, new Vector2(0f, 160f),
            new Vector2(600f, 70f));

        Slider soundSlider = CreateSlider("SoundSlider", new Vector2(0f, 85f));
        soundSlider.SetValueWithoutNotify(GameSettings.SoundVolume);
        soundSlider.onValueChanged.AddListener(SetSoundVolume);

        CreateText("FpsLabel", "FPS: 30 / 60 / 120", 42f, new Vector2(0f, -30f),
            new Vector2(700f, 70f));

        fpsSlider = CreateSlider("FpsSlider", new Vector2(0f, -105f));
        fpsSlider.SetValueWithoutNotify(GameSettings.FpsPreference);
        fpsSlider.onValueChanged.AddListener(SetFpsPreference);

        Button backButton = CreateButton("BackButton", "BACK", new Vector2(0f, -290f));
        backButton.onClick.AddListener(RequestClose);
    }

    TMP_Text CreateText(string objectName, string value, float fontSize,
        Vector2 position, Vector2 size)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(transform, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        SetCenteredRect(rect, position, size);

        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        if (textTemplate != null)
        {
            text.font = textTemplate.font;
            text.fontSharedMaterial = textTemplate.fontSharedMaterial;
        }

        return text;
    }

    Slider CreateSlider(string objectName, Vector2 position)
    {
        GameObject sliderObject = new GameObject(objectName, typeof(RectTransform),
            typeof(Slider));
        sliderObject.transform.SetParent(transform, false);

        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        SetCenteredRect(sliderRect, position, new Vector2(600f, 70f));

        RectTransform background = CreateImage("Background", sliderRect,
            new Color(0.12f, 0.09f, 0.16f, 1f));
        background.anchorMin = new Vector2(0f, 0.38f);
        background.anchorMax = new Vector2(1f, 0.62f);
        background.offsetMin = Vector2.zero;
        background.offsetMax = Vector2.zero;

        RectTransform fillArea = CreateRect("Fill Area", sliderRect);
        fillArea.anchorMin = new Vector2(0f, 0.38f);
        fillArea.anchorMax = new Vector2(1f, 0.62f);
        fillArea.offsetMin = new Vector2(8f, 0f);
        fillArea.offsetMax = new Vector2(-8f, 0f);

        RectTransform fill = CreateImage("Fill", fillArea,
            new Color(0.72f, 0.42f, 1f, 1f));
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;

        RectTransform handleArea = CreateRect("Handle Slide Area", sliderRect);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);

        RectTransform handle = CreateImage("Handle", handleArea,
            new Color(0.96f, 0.78f, 0.25f, 1f));
        handle.sizeDelta = new Vector2(38f, 58f);

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        return slider;
    }

    Button CreateButton(string objectName, string label, Vector2 position)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(transform, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        SetCenteredRect(rect, position, new Vector2(330f, 105f));

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.22f, 0.12f, 0.3f, 1f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        TMP_Text text = CreateText(objectName + "Text", label, 46f, Vector2.zero,
            new Vector2(330f, 105f));
        text.transform.SetParent(buttonObject.transform, false);
        SetCenteredRect(text.rectTransform, Vector2.zero, new Vector2(330f, 105f));
        return button;
    }

    static RectTransform CreateRect(string objectName, Transform parent)
    {
        GameObject child = new GameObject(objectName, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        return child.GetComponent<RectTransform>();
    }

    static RectTransform CreateImage(string objectName, Transform parent, Color color)
    {
        GameObject child = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        child.transform.SetParent(parent, false);
        Image image = child.GetComponent<Image>();
        image.color = color;
        return child.GetComponent<RectTransform>();
    }

    static void SetCenteredRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    void SetSoundVolume(float value)
    {
        GameSettings.SetSoundVolume(value);
        if (musicSource != null)
        {
            musicSource.volume = GameSettings.SoundVolume;
        }
    }

    void SetFpsPreference(float value)
    {
        GameSettings.SetFpsPreference(value);
        if (fpsSlider != null)
        {
            fpsSlider.SetValueWithoutNotify(GameSettings.FpsPreference);
        }
    }

    void RequestClose()
    {
        closeRequested?.Invoke();
    }
}
