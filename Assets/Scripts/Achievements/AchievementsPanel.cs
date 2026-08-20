using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AchievementsPanel : MonoBehaviour
{
    const int CurrentLayoutVersion = 5;

    [Serializable]
    sealed class AchievementCard
    {
        public string AchievementId;
        public GameObject Root;
        public TMP_Text Title;
        public TMP_Text Description;
        public TMP_Text Progress;
        public RectTransform ProgressFill;
        public TMP_Text Tier;
        public TMP_Text Reward;
        public TMP_Text Status;
        public Button ClaimButton;
        public Image ClaimImage;
    }

    static readonly Color FallbackBackground = new Color(0.04f, 0.04f, 0.06f, 0.98f);
    static readonly Color CardColor = new Color(0.12f, 0.12f, 0.14f, 1f);
    static readonly Color GoldColor = new Color(1f, 0.75f, 0f, 1f);
    static readonly Color PurpleColor = new Color(0.15f, 0.15f, 0.18f, 1f);
    static readonly Color HardColor = new Color(1f, 0.3f, 0.3f, 1f);

    [SerializeField] RectTransform safeAreaRoot;
    [SerializeField] TMP_FontAsset panelFont;
    [SerializeField] TMP_Text summaryText;
    [SerializeField] ScrollRect scrollRect;
    [SerializeField] AchievementCard[] cards = Array.Empty<AchievementCard>();
    [SerializeField] GameObject completedSectionHeader;
    [SerializeField] GameObject[] tierSectionHeaders = Array.Empty<GameObject>();
    [SerializeField] Button backButton;
    [SerializeField] int layoutVersion;

    Action closeRequested;
    TMP_Text textTemplate;
    Rect lastSafeArea = new Rect(-1f, -1f, -1f, -1f);
    bool buttonBound;

    public bool IsVisible => gameObject.activeSelf;
    public bool HasCurrentLayout => IsLayoutComplete();

    public static AchievementsPanel Create(Transform parent,
        TMP_Text textTemplate, TMP_FontAsset readableFont,
        Sprite backgroundSprite)
    {
        if (parent == null) return null;

        Transform existing = parent.Find("AchievementsCanvas");
        GameObject root;
        AchievementsPanel panel;
        if (existing != null)
        {
            root = existing.gameObject;
            panel = root.GetComponent<AchievementsPanel>();
            if (panel == null) panel = root.AddComponent<AchievementsPanel>();
        }
        else
        {
            root = new GameObject("AchievementsCanvas", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image),
                typeof(AchievementsPanel));
            root.layer = parent.gameObject.layer;
            root.transform.SetParent(parent, false);
            Stretch(root.GetComponent<RectTransform>());
            panel = root.GetComponent<AchievementsPanel>();
        }

        Image background = root.GetComponent<Image>();
        if (background == null) background = root.AddComponent<Image>();
        background.sprite = backgroundSprite;
        background.color = backgroundSprite != null ? Color.white :
            FallbackBackground;
        background.preserveAspect = false;
        background.raycastTarget = true;

        panel.textTemplate = textTemplate;
        panel.panelFont = readableFont != null
            ? readableFont
            : textTemplate != null ? textTemplate.font : null;
        if (!panel.IsLayoutComplete()) panel.Build();
        panel.ApplyPanelFont();
        root.SetActive(false);
        return panel;
    }

    public void ApplyPanelFont(TMP_FontAsset readableFont)
    {
        if (readableFont != null)
        {
            panelFont = readableFont;
        }

        ApplyPanelFont();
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

    public void Initialize(Action closeAction)
    {
        closeRequested = closeAction;
        BindButton();
    }

    public void Show()
    {
        transform.SetAsLastSibling();
        UpdateSafeArea(true);
        Refresh();
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
        UITransitions.ShowPanel(gameObject, 0.96f, 0.18f);
    }

    public void HideImmediate() => gameObject.SetActive(false);

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        AchievementSystem.Changed -= Refresh;
        AchievementSystem.Changed += Refresh;
    }

    void OnDisable()
    {
        if (Application.isPlaying) AchievementSystem.Changed -= Refresh;
    }

    void Update() => UpdateSafeArea(false);

    void Build()
    {
        Transform oldLayout = safeAreaRoot != null ? safeAreaRoot :
            transform.Find("SafeArea");
        if (oldLayout != null)
        {
            oldLayout.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(oldLayout.gameObject);
            else DestroyImmediate(oldLayout.gameObject);
        }

        buttonBound = false;
        safeAreaRoot = CreateRect("SafeArea", transform);
        Stretch(safeAreaRoot);

        TMP_Text title = CreateText("Title", safeAreaRoot, "ACHIEVEMENTS", 52f,
            new Vector2(0.04f, 0.91f), new Vector2(0.96f, 0.98f),
            TextAlignmentOptions.Center);
        title.color = GoldColor;
        summaryText = CreateText("Summary", safeAreaRoot, string.Empty, 22f,
            new Vector2(0.05f, 0.845f), new Vector2(0.95f, 0.91f),
            TextAlignmentOptions.Center);

        RectTransform content = CreateScrollArea();
        var definitions = AchievementSystem.Definitions;
        cards = new AchievementCard[definitions.Count];
        completedSectionHeader = CreateSectionHeader(content,
            "COMPLETED ACHIEVEMENTS", GoldColor);
        completedSectionHeader.SetActive(false);
        tierSectionHeaders = new GameObject[3];
        AchievementTier? previousTier = null;
        for (int i = 0; i < definitions.Count; i++)
        {
            AchievementDefinition definition = definitions[i];
            if (previousTier != definition.Tier)
            {
                tierSectionHeaders[(int)definition.Tier] =
                    CreateSectionHeader(content, definition.Tier);
                previousTier = definition.Tier;
            }
            cards[i] = CreateCard(content, i);
        }

        backButton = CreateButton("BackButton", safeAreaRoot, "BACK",
            new Vector2(0.29f, 0.035f), new Vector2(0.71f, 0.115f), 34f);
        layoutVersion = CurrentLayoutVersion;
        UpdateSafeArea(true);
    }

    RectTransform CreateScrollArea()
    {
        GameObject root = CreateImageObject("AchievementsScroll", safeAreaRoot,
            new Color(0.02f, 0.02f, 0.03f, 0.6f));
        RectTransform rootRect = root.GetComponent<RectTransform>();
        SetAnchoredRect(rootRect, new Vector2(0.035f, 0.145f),
            new Vector2(0.965f, 0.835f), Vector2.zero, Vector2.zero);
        scrollRect = root.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Elastic;
        scrollRect.scrollSensitivity = 45f;

        GameObject viewportObject = new GameObject("Viewport",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(RectMask2D));
        viewportObject.layer = gameObject.layer;
        viewportObject.transform.SetParent(root.transform, false);
        RectTransform viewport = viewportObject.GetComponent<RectTransform>();
        Stretch(viewport);
        Image viewportImage = viewportObject.GetComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.001f);
        viewportImage.raycastTarget = true;

        RectTransform content = CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        VerticalLayoutGroup layout = content.gameObject
            .AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.gameObject
            .AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.viewport = viewport;
        scrollRect.content = content;
        return content;
    }

    GameObject CreateSectionHeader(Transform parent, AchievementTier tier)
    {
        bool hard = tier == AchievementTier.Hard;
        return CreateSectionHeader(parent, tier + "Section",
            hard ? "HARD  •  LONG-TERM MAGIC RUNE MISSIONS" :
                tier.ToString().ToUpperInvariant() + " MISSIONS",
            hard ? HardColor : GoldColor,
            hard ? new Color(0.25f, 0.05f, 0.05f, 0.95f) :
                new Color(0.08f, 0.08f, 0.1f, 0.95f));
    }

    GameObject CreateSectionHeader(Transform parent, string labelText,
        Color labelColor)
    {
        return CreateSectionHeader(parent, "CompletedSection", labelText,
            labelColor, new Color(0.04f, 0.18f, 0.18f, 0.95f));
    }

    GameObject CreateSectionHeader(Transform parent, string objectName,
        string labelText, Color labelColor, Color backgroundColor)
    {
        GameObject header = CreateImageObject(objectName, parent,
            backgroundColor);
        LayoutElement element = header.AddComponent<LayoutElement>();
        element.preferredHeight = 72f;
        element.minHeight = 72f;
        TMP_Text label = CreateText(objectName + "Label", header.transform,
            labelText,
            27f, Vector2.zero, Vector2.one, TextAlignmentOptions.Center);
        label.color = labelColor;
        return header;
    }

    AchievementCard CreateCard(Transform parent, int index)
    {
        GameObject root = CreateImageObject("AchievementCard" + (index + 1),
            parent, CardColor);
        LayoutElement element = root.AddComponent<LayoutElement>();
        element.preferredHeight = 225f;
        element.minHeight = 225f;
        AddShadow(root, new Color(0f, 0f, 0f, 0.4f), 4f);
        RectTransform rect = root.GetComponent<RectTransform>();

        AchievementCard card = new AchievementCard { Root = root };
        card.Title = CreateText("AchievementTitle", rect, string.Empty, 29f,
            new Vector2(0.03f, 0.62f), new Vector2(0.72f, 0.94f),
            TextAlignmentOptions.Left);
        card.Description = CreateText("AchievementDescription", rect,
            string.Empty, 20f, new Vector2(0.03f, 0.38f),
            new Vector2(0.72f, 0.64f), TextAlignmentOptions.Left);
        card.Progress = CreateText("AchievementProgress", rect, string.Empty,
            18f, new Vector2(0.03f, 0.14f), new Vector2(0.72f, 0.38f),
            TextAlignmentOptions.Left);

        RectTransform progressBackground = CreateImage("ProgressBackground",
            rect, new Color(0.05f, 0.05f, 0.07f, 1f));
        SetAnchoredRect(progressBackground, new Vector2(0f, 0f),
            new Vector2(0.72f, 0.04f), Vector2.zero, Vector2.zero);
        card.ProgressFill = CreateImage("ProgressFill", progressBackground,
            GoldColor);
        Stretch(card.ProgressFill);
        card.ProgressFill.pivot = new Vector2(0f, 0.5f);

        card.Tier = CreateText("AchievementTier", rect, string.Empty, 23f,
            new Vector2(0.74f, 0.70f), new Vector2(0.97f, 0.92f),
            TextAlignmentOptions.Center);
        card.Reward = CreateText("AchievementReward", rect, string.Empty, 21f,
            new Vector2(0.73f, 0.34f), new Vector2(0.98f, 0.69f),
            TextAlignmentOptions.Center);
        card.ClaimButton = CreateButton("AchievementClaim", rect,
            "IN PROGRESS",
            new Vector2(0.72f, 0f), new Vector2(1f, 0.34f),
            20f);
        card.ClaimImage = card.ClaimButton.targetGraphic as Image;
        card.Status = card.ClaimButton.GetComponentInChildren<TMP_Text>(true);
        return card;
    }

    bool IsLayoutComplete()
    {
        if (layoutVersion != CurrentLayoutVersion || safeAreaRoot == null ||
            summaryText == null || scrollRect == null || backButton == null ||
            completedSectionHeader == null || tierSectionHeaders == null ||
            tierSectionHeaders.Length != 3 || cards == null ||
            cards.Length != AchievementSystem.Definitions.Count)
        {
            return false;
        }
        for (int i = 0; i < tierSectionHeaders.Length; i++)
        {
            if (tierSectionHeaders[i] == null) return false;
        }
        for (int i = 0; i < cards.Length; i++)
        {
            AchievementCard card = cards[i];
            if (card == null || card.Root == null || card.Title == null ||
                card.Description == null || card.Progress == null ||
                card.ProgressFill == null || card.Tier == null ||
                card.Reward == null || card.Status == null ||
                card.ClaimButton == null || card.ClaimImage == null) return false;
        }
        return true;
    }

    void BindButton()
    {
        if (!Application.isPlaying || buttonBound || backButton == null) return;
        buttonBound = true;
        backButton.onClick.AddListener(RequestClose);
        for (int i = 0; i < cards.Length; i++)
        {
            AchievementCard card = cards[i];
            card.ClaimButton.onClick.AddListener(() => Claim(card));
        }
    }

    void Refresh()
    {
        var definitions = AchievementSystem.Definitions;
        summaryText.text = AchievementSystem.CompletedCount + " / " +
            definitions.Count + " COMPLETED   |   TOTAL RUNE REWARDS " +
            AchievementSystem.TotalHardRuneRewards.ToString("N0");
        for (int i = 0; i < cards.Length; i++)
        {
            AchievementCard card = cards[i];
            AchievementDefinition definition = definitions[i];
            card.AchievementId = definition.Id;
            int target = Mathf.Max(1, definition.Target);
            int progress = AchievementSystem.GetProgress(definition);
            bool complete = AchievementSystem.IsComplete(definition);
            bool rewarded = AchievementSystem.IsRewarded(definition);
            bool canClaim = complete && !rewarded;
            Color tierColor = definition.Tier == AchievementTier.Hard
                ? HardColor : GoldColor;

            card.Title.text = definition.Title;
            card.Description.text = definition.Description;
            card.Progress.SetText("{0:N0} / {1:N0}", progress, target);
            card.ProgressFill.anchorMax = new Vector2(
                Mathf.Clamp01((float)progress / target), 1f);
            card.ProgressFill.GetComponent<Image>().color = tierColor;
            card.Tier.text = definition.Tier.ToString().ToUpperInvariant();
            card.Tier.color = tierColor;
            string rewardName = definition.RewardType ==
                AchievementRewardType.MagicRune ? "RUNES" : "COINS";
            card.Reward.text = "REWARD\n" +
                definition.RewardAmount.ToString("N0") + " " + rewardName;
            card.ClaimButton.interactable = canClaim;
            card.Status.text = rewarded ? "CLAIMED" :
                canClaim ? "CLAIM" : "IN PROGRESS";
            card.ClaimImage.color = canClaim ? tierColor : PurpleColor;
            card.Status.color = canClaim
                ? new Color(0.12f, 0.06f, 0.16f, 1f)
                : rewarded ? tierColor : Color.white;
        }

        ReorderCards(definitions);
    }

    void ReorderCards(System.Collections.Generic.IReadOnlyList<
        AchievementDefinition> definitions)
    {
        int completedCount = 0;
        for (int i = 0; i < definitions.Count; i++)
        {
            if (AchievementSystem.IsComplete(definitions[i])) completedCount++;
        }

        int siblingIndex = 0;
        completedSectionHeader.SetActive(completedCount > 0);
        if (completedCount > 0)
        {
            completedSectionHeader.transform.SetSiblingIndex(siblingIndex++);
            for (int i = 0; i < definitions.Count; i++)
            {
                if (AchievementSystem.IsComplete(definitions[i]))
                {
                    cards[i].Root.transform.SetSiblingIndex(siblingIndex++);
                }
            }
        }

        for (int tierIndex = 0; tierIndex < tierSectionHeaders.Length;
            tierIndex++)
        {
            bool hasIncomplete = false;
            for (int i = 0; i < definitions.Count; i++)
            {
                if ((int)definitions[i].Tier == tierIndex &&
                    !AchievementSystem.IsComplete(definitions[i]))
                {
                    hasIncomplete = true;
                    break;
                }
            }

            GameObject header = tierSectionHeaders[tierIndex];
            header.SetActive(hasIncomplete);
            if (!hasIncomplete) continue;

            header.transform.SetSiblingIndex(siblingIndex++);
            for (int i = 0; i < definitions.Count; i++)
            {
                if ((int)definitions[i].Tier == tierIndex &&
                    !AchievementSystem.IsComplete(definitions[i]))
                {
                    cards[i].Root.transform.SetSiblingIndex(siblingIndex++);
                }
            }
        }
    }

    void Claim(AchievementCard card)
    {
        if (card == null ||
            !AchievementSystem.Claim(card.AchievementId))
        {
            return;
        }

        Refresh();
    }

    void RequestClose() => closeRequested?.Invoke();

    void UpdateSafeArea(bool force)
    {
        if (safeAreaRoot == null || Screen.width <= 0 || Screen.height <= 0)
            return;
        Rect safeArea = Screen.safeArea;
        if (!force && safeArea == lastSafeArea) return;
        lastSafeArea = safeArea;
        safeAreaRoot.anchorMin = new Vector2(safeArea.xMin / Screen.width,
            safeArea.yMin / Screen.height);
        safeAreaRoot.anchorMax = new Vector2(safeArea.xMax / Screen.width,
            safeArea.yMax / Screen.height);
        safeAreaRoot.offsetMin = Vector2.zero;
        safeAreaRoot.offsetMax = Vector2.zero;
    }

    TMP_Text CreateText(string name, Transform parent, string value,
        float maxSize, Vector2 anchorMin, Vector2 anchorMax,
        TextAlignmentOptions alignment)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        obj.layer = gameObject.layer;
        obj.transform.SetParent(parent, false);
        SetAnchoredRect(obj.GetComponent<RectTransform>(), anchorMin, anchorMax,
            Vector2.zero, Vector2.zero);
        TMP_Text text = obj.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = maxSize;
        text.enableAutoSizing = true;
        text.fontSizeMin = 14f;
        text.fontSizeMax = maxSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Ellipsis;
        if (panelFont != null)
        {
            text.font = panelFont;
        }
        else if (textTemplate != null)
        {
            text.font = textTemplate.font;
        }
        return text;
    }

    Button CreateButton(string name, Transform parent, string label,
        Vector2 anchorMin, Vector2 anchorMax, float fontSize)
    {
        GameObject obj = CreateImageObject(name, parent, PurpleColor);
        SetAnchoredRect(obj.GetComponent<RectTransform>(), anchorMin, anchorMax,
            Vector2.zero, Vector2.zero);
        Outline outline = obj.AddComponent<Outline>();
        outline.effectColor = GoldColor;
        outline.effectDistance = new Vector2(2f, -2f);
        Button button = obj.AddComponent<Button>();
        button.targetGraphic = obj.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        CreateText(name + "Text", obj.transform, label, fontSize, Vector2.zero,
            Vector2.one, TextAlignmentOptions.Center);
        return button;
    }

    GameObject CreateImageObject(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        obj.layer = gameObject.layer;
        obj.transform.SetParent(parent, false);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
        return obj;
    }

    RectTransform CreateImage(string name, Transform parent, Color color) =>
        CreateImageObject(name, parent, color).GetComponent<RectTransform>();

    static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        obj.transform.SetParent(parent, false);
        return obj.GetComponent<RectTransform>();
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static void SetAnchoredRect(RectTransform rect, Vector2 anchorMin,
        Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    static void AddShadow(GameObject target, Color color, float distance)
    {
        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = color;
        shadow.effectDistance = new Vector2(distance, -distance);
        shadow.useGraphicAlpha = true;
    }
}
