using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class QuitConfirmationPopup : MonoBehaviour
{
    Action confirmRequested;
    Action<bool> visibilityChanged;
    bool initialized;
    bool visibilityReported;

    public bool IsVisible => gameObject.activeSelf;

    public static QuitConfirmationPopup Attach(Transform parent,
        TMP_Text textTemplate, Action confirmAction,
        Action<bool> visibilityChangedAction)
    {
        if (parent == null)
        {
            return null;
        }

        Transform existing = parent.Find("Quit Confirmation Popup");
        GameObject popupObject;
        if (existing != null)
        {
            popupObject = existing.gameObject;
        }
        else
        {
            popupObject = new GameObject("Quit Confirmation Popup",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(QuitConfirmationPopup));
            popupObject.layer = parent.gameObject.layer;
            popupObject.transform.SetParent(parent, false);
        }

        QuitConfirmationPopup popup = popupObject.GetComponent<QuitConfirmationPopup>();
        popup.Initialize(textTemplate, confirmAction, visibilityChangedAction);
        popupObject.transform.SetAsLastSibling();
        popupObject.SetActive(false);
        return popup;
    }

    public void Show()
    {
        ReportVisibility(true);
        transform.SetAsLastSibling();
        UITransitions.ShowPanel(gameObject, 1f, 0.15f);
    }

    public void Hide()
    {
        UITransitions.HidePanel(gameObject, 0.12f);
    }

    public void HideImmediate()
    {
        gameObject.SetActive(false);
    }

    void Initialize(TMP_Text textTemplate, Action confirmAction,
        Action<bool> visibilityChangedAction)
    {
        confirmRequested = confirmAction;
        visibilityChanged = visibilityChangedAction;
        if (initialized)
        {
            return;
        }

        initialized = true;
        RectTransform rootRect = transform as RectTransform;
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Image overlay = GetComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.82f);
        overlay.raycastTarget = true;

        GameObject dialogObject = CreateImage("Dialog", transform,
            new Color(0.07f, 0.035f, 0.11f, 1f));
        RectTransform dialogRect = dialogObject.GetComponent<RectTransform>();
        SetCenteredRect(dialogRect, Vector2.zero, new Vector2(820f, 440f));

        TMP_Text title = CreateText("Title", dialogRect, "CLOSE GAME?", 58f,
            textTemplate);
        SetCenteredRect(title.rectTransform, new Vector2(0f, 120f),
            new Vector2(700f, 90f));

        TMP_Text message = CreateText("Message", dialogRect,
            "ARE YOU SURE YOU WANT TO QUIT?", 32f, textTemplate);
        message.color = new Color(1f, 0.82f, 0.45f, 1f);
        SetCenteredRect(message.rectTransform, new Vector2(0f, 25f),
            new Vector2(700f, 70f));

        Button yesButton = CreateButton("Yes Button", dialogRect, "YES",
            textTemplate, new Color(0.62f, 0.24f, 0.08f, 1f));
        SetCenteredRect(yesButton.GetComponent<RectTransform>(),
            new Vector2(-190f, -115f), new Vector2(300f, 105f));
        yesButton.onClick.AddListener(ConfirmQuit);

        Button noButton = CreateButton("No Button", dialogRect, "NO",
            textTemplate, new Color(0.24f, 0.16f, 0.32f, 1f));
        SetCenteredRect(noButton.GetComponent<RectTransform>(),
            new Vector2(190f, -115f), new Vector2(300f, 105f));
        noButton.onClick.AddListener(Hide);
    }

    void OnDisable()
    {
        ReportVisibility(false);
    }

    void ReportVisibility(bool isVisible)
    {
        if (visibilityReported == isVisible)
        {
            return;
        }

        visibilityReported = isVisible;
        visibilityChanged?.Invoke(isVisible);
    }

    void ConfirmQuit()
    {
        confirmRequested?.Invoke();
    }

    static Button CreateButton(string objectName, Transform parent, string label,
        TMP_Text template, Color color)
    {
        GameObject buttonObject = CreateImage(objectName, parent, color);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();

        TMP_Text labelText = CreateText("Label", buttonObject.transform, label, 40f,
            template);
        RectTransform labelRect = labelText.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        return button;
    }

    static TMP_Text CreateText(string objectName, Transform parent, string value,
        float fontSize, TMP_Text template)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.layer = parent.gameObject.layer;
        textObject.transform.SetParent(parent, false);

        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = fontSize;
        text.fontSizeMin = fontSize * 0.65f;
        text.fontSizeMax = fontSize;
        text.enableAutoSizing = true;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        if (template != null && template.font != null)
        {
            text.font = template.font;
        }

        return text;
    }

    static GameObject CreateImage(string objectName, Transform parent, Color color)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = parent.gameObject.layer;
        imageObject.transform.SetParent(parent, false);
        imageObject.GetComponent<Image>().color = color;
        return imageObject;
    }

    static void SetCenteredRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
