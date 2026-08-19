using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PowerShopPanel : MonoBehaviour
{
    static readonly PowerType[] PowerTypes =
    {
        PowerType.DoubleCoins,
        PowerType.DoubleScore,
        PowerType.QuadScore,
        PowerType.Flash,
        PowerType.Magnet,
        PowerType.SuperBoot
    };

    static readonly string[] PowerNames =
    {
        "2X COINS",
        "2X SCORE",
        "4X SCORE",
        "FLASH",
        "MAGNET",
        "SUPER BOOT"
    };

    static readonly Color LockedSegmentColor = new Color(0.15f, 0.15f, 0.18f, 1f);
    static readonly Color LockedTextColor = new Color(0.5f, 0.5f, 0.55f, 1f);
    static readonly Color UnlockedSegmentColor = new Color(1f, 0.75f, 0f, 1f);
    static readonly Color RoyalGold = new Color(1f, 0.75f, 0f, 1f);
    static readonly Color SuccessColor = new Color(0.45f, 1f, 0.55f, 1f);
    static readonly Color ErrorColor = new Color(1f, 0.3f, 0.3f, 1f);
    static readonly Color AffordableButtonColor = new Color(0.12f, 0.12f, 0.15f, 1f);
    static readonly Color UnaffordableButtonColor = new Color(0.05f, 0.05f, 0.07f, 1f);

    readonly List<PowerShopRow> rows = new List<PowerShopRow>(6);

    TMP_Text textTemplate;
    TMP_FontAsset panelFont;
    TMP_Text balanceText;
    TMP_Text statusText;
    RectTransform balanceIcon;
    Action walletChanged;
    Coroutine statusAnimation;
    bool initialized;

    public static PowerShopPanel Attach(GameObject panel, Sprite[] sprites,
        TMP_Text sharedTextTemplate, TMP_FontAsset readableFont,
        Action balanceChanged)
    {
        if (panel == null)
        {
            return null;
        }

        PowerShopPanel shop = panel.GetComponent<PowerShopPanel>();
        if (shop == null)
        {
            shop = panel.AddComponent<PowerShopPanel>();
        }

        shop.Initialize(sprites, sharedTextTemplate, readableFont,
            balanceChanged);
        return shop;
    }

    public void RefreshDisplay()
    {
        if (!initialized)
        {
            return;
        }

        balanceText.text = $"COINS: {CoinWallet.Balance:N0}";
        UIEmojiIcon.Position(balanceText, balanceIcon);

        foreach (PowerShopRow row in rows)
        {
            row.Refresh();
        }
    }

    void OnDisable()
    {
        if (statusAnimation != null)
        {
            StopCoroutine(statusAnimation);
            statusAnimation = null;
        }

        if (statusText != null)
        {
            statusText.text = string.Empty;
            statusText.rectTransform.localScale = Vector3.one;
        }
    }

    void Initialize(Sprite[] sprites, TMP_Text sharedTextTemplate,
        TMP_FontAsset readableFont, Action balanceChanged)
    {
        panelFont = readableFont != null
            ? readableFont
            : sharedTextTemplate != null ? sharedTextTemplate.font : null;

        if (initialized)
        {
            walletChanged = balanceChanged;
            ApplyPanelFont();
            RefreshDisplay();
            return;
        }

        initialized = true;
        textTemplate = sharedTextTemplate;
        walletChanged = balanceChanged;

        RectTransform content = CreateRect("Power Shop Content", transform);
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.offsetMin = new Vector2(28f, 310f);
        content.offsetMax = new Vector2(-28f, -35f);

        CreateHeader(content);

        for (int i = 0; i < PowerTypes.Length; i++)
        {
            Sprite sprite = sprites != null && i < sprites.Length ? sprites[i] : null;
            CreatePowerRow(content, PowerTypes[i], PowerNames[i], sprite, i);
        }

        ApplyPanelFont();
        RefreshDisplay();
    }

    void ApplyPanelFont()
    {
        if (panelFont == null)
        {
            return;
        }

        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            labels[i].font = panelFont;
        }
    }

    void CreateHeader(RectTransform content)
    {
        GameObject headerCard = CreateImageObject("Shop Header Card", content,
            new Color(0.06f, 0.06f, 0.08f, 0.98f));
        SetTopRect(headerCard.GetComponent<RectTransform>(),
            new Vector2(0f, -18f), new Vector2(990f, 225f));
        AddShadow(headerCard, new Color(0f, 0f, 0f, 0.5f), 4f);

        TMP_Text title = CreateText("Shop Title", content, "POWER SHOP", 58f,
            TextAlignmentOptions.Center);
        title.color = RoyalGold;
        AddTextShadow(title, new Color(0f, 0f, 0f, 0.9f), 3f);
        SetTopRect(title.rectTransform, new Vector2(0f, -36f),
            new Vector2(850f, 72f));

        TMP_Text subtitle = CreateText("Shop Subtitle", content,
            "UPGRADE POWERS INDIVIDUALLY", 22f, TextAlignmentOptions.Center);
        subtitle.color = new Color(0.88f, 0.78f, 0.95f, 1f);
        SetTopRect(subtitle.rectTransform, new Vector2(0f, -101f),
            new Vector2(700f, 36f));

        GameObject balanceCard = CreateImageObject("Coin Balance Card", content,
            new Color(0.1f, 0.1f, 0.12f, 1f));
        SetTopRect(balanceCard.GetComponent<RectTransform>(),
            new Vector2(0f, -141f), new Vector2(420f, 60f));
        AddShadow(balanceCard, new Color(0f, 0f, 0f, 0.5f), 2f);

        balanceText = CreateText("Shop Balance", content, string.Empty, 36f,
            TextAlignmentOptions.Center);
        SetTopRect(balanceText.rectTransform, new Vector2(0f, -142f),
            new Vector2(350f, 58f));
        balanceIcon = UIEmojiIcon.Create(balanceText, "UIIcons/coin");

        statusText = CreateText("Purchase Status", content, string.Empty, 26f,
            TextAlignmentOptions.Center);
        statusText.color = RoyalGold;
        AddTextShadow(statusText, new Color(0f, 0f, 0f, 0.85f), 2f);
        SetTopRect(statusText.rectTransform, new Vector2(0f, -211f),
            new Vector2(930f, 44f));
    }

    void CreatePowerRow(RectTransform parent, PowerType powerType, string powerName,
        Sprite sprite, int index)
    {
        Color rowColor = index % 2 == 0
            ? new Color(0.08f, 0.08f, 0.1f, 0.98f)
            : new Color(0.1f, 0.1f, 0.12f, 0.98f);
        GameObject rowObject = CreateImageObject($"{powerName} Upgrade Row", parent,
            rowColor);
        RectTransform rowRect = rowObject.GetComponent<RectTransform>();
        SetTopRect(rowRect, new Vector2(0f, -286f - index * 202f),
            new Vector2(990f, 180f));
        AddShadow(rowObject, new Color(0f, 0f, 0f, 0.4f), 4f);

        GameObject iconFrame = CreateImageObject("Power Icon Frame", rowRect,
            new Color(0.15f, 0.15f, 0.18f, 1f));
        SetCenteredRect(iconFrame.GetComponent<RectTransform>(),
            new Vector2(-414f, 0f), new Vector2(142f, 142f));
        AddShadow(iconFrame, new Color(0f, 0f, 0f, 0.5f), 2f);

        Image icon = CreateImageObject("Power Icon", rowRect, Color.white)
            .GetComponent<Image>();
        icon.sprite = sprite;
        icon.preserveAspect = true;
        SetCenteredRect(icon.rectTransform, new Vector2(-414f, 0f),
            new Vector2(126f, 126f));

        TMP_Text nameText = CreateText("Power Name", rowRect, powerName, 29f,
            TextAlignmentOptions.Center);
        nameText.color = RoyalGold;
        SetCenteredRect(nameText.rectTransform, new Vector2(-266f, 34f),
            new Vector2(170f, 44f));

        TMP_Text levelText = CreateText("Current Level", rowRect, string.Empty,
            24f, TextAlignmentOptions.Center);
        SetCenteredRect(levelText.rectTransform, new Vector2(-266f, 0f),
            new Vector2(165f, 36f));

        TMP_Text durationText = CreateText("Power Duration", rowRect, string.Empty,
            21f, TextAlignmentOptions.Center);
        durationText.color = new Color(0.9f, 0.78f, 0.98f, 1f);
        SetCenteredRect(durationText.rectTransform, new Vector2(-266f, -37f),
            new Vector2(180f, 36f));

        TMP_Text barTitle = CreateText("Level Bar Title", rowRect,
            "UPGRADE LEVEL", 17f, TextAlignmentOptions.Center);
        barTitle.color = new Color(0.76f, 0.65f, 0.82f, 1f);
        SetCenteredRect(barTitle.rectTransform, new Vector2(66f, 65f),
            new Vector2(500f, 26f));

        RectTransform levelBar = CreateRect("Level Bar", rowRect);
        SetCenteredRect(levelBar, new Vector2(66f, 24f), new Vector2(500f, 58f));

        Image[] levelSegments = new Image[4];
        TMP_Text[] levelLabels = new TMP_Text[4];
        for (int segmentIndex = 0; segmentIndex < levelSegments.Length;
            segmentIndex++)
        {
            int targetLevel = segmentIndex + 2;
            Image segment = CreateImageObject($"Level {targetLevel}", levelBar,
                LockedSegmentColor).GetComponent<Image>();
            levelSegments[segmentIndex] = segment;
            SetCenteredRect(segment.rectTransform,
                new Vector2(-183f + segmentIndex * 122f, 0f),
                new Vector2(118f, 52f));

            TMP_Text segmentLabel = CreateText("Label", segment.rectTransform,
                $"LV {targetLevel}", 21f, TextAlignmentOptions.Center);
            levelLabels[segmentIndex] = segmentLabel;
            SetStretch(segmentLabel.rectTransform, 0f);
        }

        TMP_Text priceText = CreateText("Upgrade Price", rowRect, string.Empty, 24f,
            TextAlignmentOptions.Center);
        SetCenteredRect(priceText.rectTransform, new Vector2(66f, -53f),
            new Vector2(500f, 40f));

        Button upgradeButton = CreateButton("Upgrade Button", rowRect, "UPGRADE");
        SetCenteredRect(upgradeButton.GetComponent<RectTransform>(),
            new Vector2(400f, 0f), new Vector2(140f, 140f));
        AddShadow(upgradeButton.gameObject, new Color(0f, 0f, 0f, 0.5f), 2f);
        upgradeButton.onClick.AddListener(() => PurchaseUpgrade(powerType));

        rows.Add(new PowerShopRow(powerType, levelText, durationText, priceText,
            levelSegments, levelLabels, upgradeButton));
    }

    void PurchaseUpgrade(PowerType powerType)
    {
        int previousLevel = PowerProgress.GetLevel(powerType);
        bool purchased = PowerProgress.TryUpgrade(powerType, out int requiredCoins);

        if (purchased)
        {
            int newLevel = PowerProgress.GetLevel(powerType);
            ShowStatus($"{GetPowerName(powerType)} UPGRADED TO LEVEL {newLevel}",
                SuccessColor);
            walletChanged?.Invoke();
        }
        else if (previousLevel >= 5)
        {
            ShowStatus($"{GetPowerName(powerType)} IS ALREADY MAX LEVEL",
                RoyalGold);
        }
        else
        {
            ShowStatus($"NEED {requiredCoins:N0} COINS FOR THIS UPGRADE",
                ErrorColor);
        }

        RefreshDisplay();
    }

    void ShowStatus(string message, Color color)
    {
        statusText.text = message;
        statusText.color = color;

        if (statusAnimation != null)
        {
            StopCoroutine(statusAnimation);
        }

        statusAnimation = StartCoroutine(AnimateStatus());
    }

    IEnumerator AnimateStatus()
    {
        RectTransform statusRect = statusText.rectTransform;
        statusRect.localScale = new Vector3(0.9f, 0.9f, 1f);
        float elapsed = 0f;

        while (elapsed < 0.18f)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / 0.18f);
            float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);
            float scale = Mathf.Lerp(0.9f, 1f, easedProgress);
            statusRect.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }

        statusRect.localScale = Vector3.one;
        yield return new WaitForSecondsRealtime(2.5f);
        statusText.text = string.Empty;
        statusAnimation = null;
    }

    string GetPowerName(PowerType powerType)
    {
        int index = Array.IndexOf(PowerTypes, powerType);
        return index >= 0 ? PowerNames[index] : powerType.ToString();
    }

    TMP_Text CreateText(string objectName, Transform parent, string value,
        float fontSize, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);

        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.enableAutoSizing = true;
        text.fontSizeMin = Mathf.Max(14f, fontSize * 0.65f);
        text.fontSizeMax = fontSize;

        if (panelFont != null)
        {
            text.font = panelFont;
        }
        else if (textTemplate != null && textTemplate.font != null)
        {
            text.font = textTemplate.font;
        }

        return text;
    }

    Button CreateButton(string objectName, Transform parent, string label)
    {
        GameObject buttonObject = CreateImageObject(objectName, parent,
            AffordableButtonColor);
        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.raycastTarget = true;

        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.7f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        TMP_Text buttonLabel = CreateText("Label", buttonObject.transform, label,
            24f, TextAlignmentOptions.Center);
        SetStretch(buttonLabel.rectTransform, 0f);
        return button;
    }

    GameObject CreateImageObject(string objectName, Transform parent, Color color)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = gameObject.layer;
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return imageObject;
    }

    static void AddShadow(GameObject target, Color color, float distance)
    {
        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = color;
        shadow.effectDistance = new Vector2(distance, -distance);
        shadow.useGraphicAlpha = true;
    }

    static void AddTextShadow(TMP_Text text, Color color, float distance)
    {
        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = color;
        shadow.effectDistance = new Vector2(distance, -distance);
        shadow.useGraphicAlpha = true;
    }

    static RectTransform CreateRect(string objectName, Transform parent)
    {
        GameObject rectObject = new GameObject(objectName, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);
        return rectObject.GetComponent<RectTransform>();
    }

    static void SetTopRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static void SetCenteredRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static void SetStretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    sealed class PowerShopRow
    {
        readonly PowerType powerType;
        readonly TMP_Text levelText;
        readonly TMP_Text durationText;
        readonly TMP_Text priceText;
        readonly Image[] levelSegments;
        readonly TMP_Text[] levelLabels;
        readonly Button upgradeButton;

        public PowerShopRow(PowerType configuredPowerType, TMP_Text level,
            TMP_Text duration, TMP_Text price, Image[] segments,
            TMP_Text[] segmentLabels, Button button)
        {
            powerType = configuredPowerType;
            levelText = level;
            durationText = duration;
            priceText = price;
            levelSegments = segments;
            levelLabels = segmentLabels;
            upgradeButton = button;
        }

        public void Refresh()
        {
            int currentLevel = PowerProgress.GetLevel(powerType);
            float duration = PowerProgress.GetDuration(powerType, currentLevel);
            levelText.text = $"LEVEL {currentLevel}";
            durationText.text = duration >= 60f
                ? "DURATION: 1 MIN"
                : $"DURATION: {duration:0} SEC";

            for (int i = 0; i < levelSegments.Length; i++)
            {
                bool unlocked = currentLevel >= i + 2;
                levelSegments[i].color = unlocked ? UnlockedSegmentColor
                    : LockedSegmentColor;
                levelLabels[i].color = unlocked ? Color.white : LockedTextColor;
            }

            bool isMaximumLevel = currentLevel >= 5;
            int price = isMaximumLevel ? 0
                : PowerProgress.GetUpgradeCost(currentLevel + 1);
            bool canAfford = !isMaximumLevel && CoinWallet.Balance >= price;

            priceText.text = isMaximumLevel ? "MAX LEVEL"
                : $"UPGRADE: {price:N0} COINS";
            priceText.color = isMaximumLevel ? SuccessColor
                : canAfford ? RoyalGold : ErrorColor;
            upgradeButton.interactable = !isMaximumLevel;
            upgradeButton.targetGraphic.color = canAfford ? AffordableButtonColor
                : UnaffordableButtonColor;
        }
    }
}
