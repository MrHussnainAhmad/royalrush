using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MissionsPanel : MonoBehaviour
{
    const int CurrentLayoutVersion = 2;

    [Serializable]
    sealed class MissionCard
    {
        public string MissionId;
        public GameObject Root;
        public TMP_Text Title;
        public TMP_Text Details;
        public RectTransform ProgressFill;
        public Button ClaimButton;
        public Image ClaimImage;
        public TMP_Text ClaimText;
    }

    static readonly Color PanelColor = new Color(0.04f, 0.04f, 0.06f, 0.98f);
    static readonly Color CardColor = new Color(0.12f, 0.12f, 0.14f, 1f);
    static readonly Color GoldColor = new Color(1f, 0.75f, 0f, 1f);
    static readonly Color PurpleColor = new Color(0.15f, 0.15f, 0.18f, 1f);
    static readonly Color DisabledColor = new Color(0.1f, 0.1f, 0.12f, 1f);

    [SerializeField] MissionCard[] cards =
        new MissionCard[MissionSystem.DailyMissionCount];
    [SerializeField] TMP_FontAsset panelFont;
    Action closeRequested;
    Action walletChanged;
    TMP_Text textTemplate;
    [SerializeField] RectTransform safeAreaRoot;
    [SerializeField] TMP_Text refreshText;
    [SerializeField] TMP_Text balanceText;
    [SerializeField] TMP_Text dailyGoalText;
    [SerializeField] Button backButton;
    [SerializeField] int layoutVersion;
    Rect lastSafeArea = new Rect(-1f, -1f, -1f, -1f);
    float nextClockUpdate;
    bool buttonsBound;

    public bool IsVisible => gameObject.activeSelf;

    public static MissionsPanel Create(Transform parent, TMP_Text textTemplate,
        TMP_FontAsset readableFont, Action closeRequested, Action walletChanged)
    {
        if (parent == null)
        {
            return null;
        }

        Transform existing = parent.Find("MissionsCanvas");
        GameObject panelObject;
        MissionsPanel panel;
        bool created = false;
        if (existing != null)
        {
            panelObject = existing.gameObject;
            panel = panelObject.GetComponent<MissionsPanel>();
            if (panel == null)
            {
                panel = panelObject.AddComponent<MissionsPanel>();
            }
        }
        else
        {
            panelObject = new GameObject("MissionsCanvas",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(MissionsPanel));
            panelObject.layer = parent.gameObject.layer;
            panelObject.transform.SetParent(parent, false);
            panel = panelObject.GetComponent<MissionsPanel>();
            created = true;
        }

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        if (created)
        {
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
        }

        Image background = panelObject.GetComponent<Image>();
        if (background == null)
        {
            background = panelObject.AddComponent<Image>();
            created = true;
        }

        if (created)
        {
            background.color = PanelColor;
            background.raycastTarget = true;
        }

        panel.textTemplate = textTemplate;
        panel.panelFont = readableFont != null
            ? readableFont
            : textTemplate != null ? textTemplate.font : null;
        panel.closeRequested = closeRequested;
        panel.walletChanged = walletChanged;
        if (!panel.HasCompleteLayout())
        {
            panel.Build();
        }

        panel.ApplyPanelFont();
        panel.BindButtons();
        panelObject.SetActive(false);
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

    public void Show()
    {
        MissionSystem.EnsureToday();
        transform.SetAsLastSibling();
        UpdateSafeArea(true);
        Refresh();
        UITransitions.ShowPanel(gameObject, 0.96f, 0.18f);
    }

    public void Hide()
    {
        UITransitions.HidePanel(gameObject, 0.12f);
    }

    public void HideImmediate()
    {
        gameObject.SetActive(false);
    }

    void OnEnable()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        MissionSystem.Changed -= Refresh;
        MissionSystem.Changed += Refresh;
        nextClockUpdate = 0f;
    }

    void OnDisable()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        MissionSystem.Changed -= Refresh;
        MissionSystem.Save(false);
    }

    void Update()
    {
        UpdateSafeArea(false);
        if (Time.unscaledTime < nextClockUpdate)
        {
            return;
        }

        nextClockUpdate = Time.unscaledTime + 1f;
        string previousFirstMission = cards[0] != null ? cards[0].MissionId : null;
        MissionSystem.EnsureToday();
        IReadOnlyList<DailyMission> missions = MissionSystem.DailyMissions;
        string currentFirstMission = missions.Count > 0 ? missions[0].Id : null;
        if (!string.Equals(previousFirstMission, currentFirstMission,
                StringComparison.Ordinal))
        {
            Refresh();
        }
        else
        {
            RefreshClock();
        }
    }

    void Build()
    {
        Transform previousLayout = safeAreaRoot != null
            ? safeAreaRoot
            : transform.Find("SafeArea");
        if (previousLayout != null)
        {
            previousLayout.gameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(previousLayout.gameObject);
            }
            else
            {
                DestroyImmediate(previousLayout.gameObject);
            }
        }

        buttonsBound = false;
        cards = new MissionCard[MissionSystem.DailyMissionCount];
        safeAreaRoot = CreateRect("SafeArea", transform);
        safeAreaRoot.anchorMin = Vector2.zero;
        safeAreaRoot.anchorMax = Vector2.one;
        safeAreaRoot.offsetMin = Vector2.zero;
        safeAreaRoot.offsetMax = Vector2.zero;

        TMP_Text title = CreateText("Title", safeAreaRoot, "DAILY MISSIONS", 52f,
            new Vector2(0.04f, 0.91f), new Vector2(0.96f, 0.98f),
            TextAlignmentOptions.Center);
        title.color = GoldColor;

        refreshText = CreateText("RefreshTime", safeAreaRoot, string.Empty, 23f,
            new Vector2(0.04f, 0.85f), new Vector2(0.48f, 0.905f),
            TextAlignmentOptions.Left);
        balanceText = CreateText("CoinBalance", safeAreaRoot, string.Empty, 23f,
            new Vector2(0.48f, 0.85f), new Vector2(0.96f, 0.905f),
            TextAlignmentOptions.Right);
        dailyGoalText = CreateText("DailyGoal", safeAreaRoot,
            "COMPLETE ALL 5 MISSIONS FOR +1 SPEED STAR", 22f,
            new Vector2(0.04f, 0.80f), new Vector2(0.96f, 0.847f),
            TextAlignmentOptions.Center);
        dailyGoalText.color = GoldColor;

        for (int i = 0; i < cards.Length; i++)
        {
            float top = 0.785f - i * 0.118f;
            cards[i] = CreateCard(i, top - 0.104f, top);
        }

        backButton = CreateButton("BackButton", safeAreaRoot, "BACK",
            new Vector2(0.29f, 0.035f), new Vector2(0.71f, 0.12f), 34f);
        layoutVersion = CurrentLayoutVersion;
        UpdateSafeArea(true);
    }

    MissionCard CreateCard(int index, float bottom, float top)
    {
        GameObject cardObject = CreateImageObject("MissionCard" + (index + 1),
            safeAreaRoot, CardColor);
        RectTransform cardRect = cardObject.GetComponent<RectTransform>();
        SetAnchoredRect(cardRect, new Vector2(0.035f, bottom),
            new Vector2(0.965f, top), new Vector2(10f, 4f),
            new Vector2(-10f, -4f));

        AddShadow(cardObject, new Color(0f, 0f, 0f, 0.4f), 4f);

        MissionCard card = new MissionCard { Root = cardObject };
        card.Title = CreateText("MissionTitle", cardRect, string.Empty, 29f,
            new Vector2(0.035f, 0.54f), new Vector2(0.70f, 0.94f),
            TextAlignmentOptions.Left);
        card.Title.textWrappingMode = TextWrappingModes.Normal;
        card.Title.fontSizeMin = 19f;
        card.Details = CreateText("MissionDetails", cardRect, string.Empty, 20f,
            new Vector2(0.035f, 0.20f), new Vector2(0.70f, 0.55f),
            TextAlignmentOptions.Left);
        card.Details.textWrappingMode = TextWrappingModes.Normal;
        card.Details.fontSizeMin = 16f;

        RectTransform progressBackground = CreateImage("ProgressBackground", cardRect,
            new Color(0.05f, 0.05f, 0.07f, 1f));
        SetAnchoredRect(progressBackground, new Vector2(0f, 0f),
            new Vector2(0.72f, 0.04f), Vector2.zero, Vector2.zero);
        card.ProgressFill = CreateImage("ProgressFill", progressBackground, GoldColor);
        card.ProgressFill.anchorMin = Vector2.zero;
        card.ProgressFill.anchorMax = Vector2.one;
        card.ProgressFill.pivot = new Vector2(0f, 0.5f);
        card.ProgressFill.offsetMin = Vector2.zero;
        card.ProgressFill.offsetMax = Vector2.zero;

        card.ClaimButton = CreateButton("ClaimButton", cardRect, "IN PROGRESS",
            new Vector2(0.72f, 0f), new Vector2(1f, 1f), 23f);
        card.ClaimImage = card.ClaimButton.targetGraphic as Image;
        card.ClaimText = card.ClaimButton.GetComponentInChildren<TMP_Text>(true);
        return card;
    }

    bool HasCompleteLayout()
    {
        if (layoutVersion != CurrentLayoutVersion || safeAreaRoot == null ||
            refreshText == null || balanceText == null || dailyGoalText == null ||
            backButton == null || cards == null ||
            cards.Length != MissionSystem.DailyMissionCount)
        {
            return false;
        }

        for (int i = 0; i < cards.Length; i++)
        {
            MissionCard card = cards[i];
            if (card == null || card.Root == null || card.Title == null ||
                card.Details == null || card.ProgressFill == null ||
                card.ClaimButton == null || card.ClaimImage == null ||
                card.ClaimText == null)
            {
                return false;
            }
        }

        return true;
    }

    void BindButtons()
    {
        if (!Application.isPlaying || buttonsBound || !HasCompleteLayout())
        {
            return;
        }

        buttonsBound = true;
        backButton.onClick.AddListener(RequestClose);
        for (int i = 0; i < cards.Length; i++)
        {
            MissionCard card = cards[i];
            card.ClaimButton.onClick.AddListener(() => Claim(card));
        }
    }

    void Refresh()
    {
        if (cards[0] == null)
        {
            return;
        }

        IReadOnlyList<DailyMission> missions = MissionSystem.DailyMissions;
        for (int i = 0; i < cards.Length; i++)
        {
            MissionCard card = cards[i];
            bool hasMission = i < missions.Count;
            card.Root.SetActive(hasMission);
            if (!hasMission)
            {
                card.MissionId = null;
                continue;
            }

            DailyMission mission = missions[i];
            card.MissionId = mission.Id;
            card.Title.text = mission.Title;
            string rewardLabel = mission.RewardType ==
                MissionRewardType.MagicRune
                ? string.Format("{0:N0} MAGIC RUNE", mission.Reward)
                : string.Format("{0:N0} COINS", mission.Reward);
            card.Details.text = string.Format(
                "{0:N0} / {1:N0}  |  LEVEL {2}\nREWARD {3}",
                mission.Progress, mission.Target, mission.Difficulty,
                rewardLabel);
            float progress = Mathf.Clamp01((float)mission.Progress / mission.Target);
            card.ProgressFill.anchorMax = new Vector2(progress, 1f);

            bool canClaim = mission.IsComplete && !mission.Claimed;
            card.ClaimButton.interactable = canClaim;
            card.ClaimText.text = mission.Claimed
                ? "CLAIMED"
                : canClaim
                    ? mission.RewardType == MissionRewardType.MagicRune
                        ? "CLAIM\nRUNE"
                        : "CLAIM\nCOINS"
                    : "IN\nPROGRESS";
            card.ClaimImage.color = canClaim ? GoldColor : DisabledColor;
            card.ClaimText.color = canClaim
                ? new Color(0.12f, 0.12f, 0.14f, 1f)
                : new Color(0.5f, 0.5f, 0.55f, 1f);
        }

        if (balanceText != null)
        {
            balanceText.text = string.Format(
                "STARS {0}/{1}  |  SPEED +{2}  |  COINS {3:N0}",
                DailySpeedStars.Count, DailySpeedStars.MaximumStars,
                DailySpeedStars.SpeedBonus, CoinWallet.Balance);
        }

        RefreshClock();
    }

    void RefreshClock()
    {
        if (refreshText == null)
        {
            return;
        }

        TimeSpan remaining = MissionSystem.TimeUntilRefresh;
        int totalHours = Mathf.Max(0, (int)remaining.TotalHours);
        refreshText.text = string.Format("RESET IN {0:00}:{1:00}:{2:00}",
            totalHours, remaining.Minutes, remaining.Seconds);
    }

    void Claim(MissionCard card)
    {
        if (card == null || string.IsNullOrEmpty(card.MissionId) ||
            !MissionSystem.Claim(card.MissionId))
        {
            return;
        }

        walletChanged?.Invoke();
        Refresh();
    }

    void RequestClose()
    {
        closeRequested?.Invoke();
    }

    void UpdateSafeArea(bool force)
    {
        if (safeAreaRoot == null || Screen.width <= 0 || Screen.height <= 0)
        {
            return;
        }

        Rect safeArea = Screen.safeArea;
        if (!force && safeArea == lastSafeArea)
        {
            return;
        }

        lastSafeArea = safeArea;
        safeAreaRoot.anchorMin = new Vector2(safeArea.xMin / Screen.width,
            safeArea.yMin / Screen.height);
        safeAreaRoot.anchorMax = new Vector2(safeArea.xMax / Screen.width,
            safeArea.yMax / Screen.height);
        safeAreaRoot.offsetMin = Vector2.zero;
        safeAreaRoot.offsetMax = Vector2.zero;
    }

    TMP_Text CreateText(string objectName, Transform parent, string value,
        float maximumFontSize, Vector2 anchorMin, Vector2 anchorMax,
        TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(parent, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        SetAnchoredRect(rect, anchorMin, anchorMax, Vector2.zero, Vector2.zero);

        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = maximumFontSize;
        text.enableAutoSizing = true;
        text.fontSizeMin = 14f;
        text.fontSizeMax = maximumFontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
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

    Button CreateButton(string objectName, Transform parent, string label,
        Vector2 anchorMin, Vector2 anchorMax, float fontSize)
    {
        GameObject buttonObject = CreateImageObject(objectName, parent, PurpleColor);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        SetAnchoredRect(rect, anchorMin, anchorMax, Vector2.zero, Vector2.zero);

        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        TMP_Text text = CreateText(objectName + "Text", rect, label, fontSize,
            Vector2.zero, Vector2.one, TextAlignmentOptions.Center);
        text.rectTransform.offsetMin = new Vector2(5f, 4f);
        text.rectTransform.offsetMax = new Vector2(-5f, -4f);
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
        image.raycastTarget = true;
        return imageObject;
    }

    RectTransform CreateImage(string objectName, Transform parent, Color color)
    {
        return CreateImageObject(objectName, parent, color)
            .GetComponent<RectTransform>();
    }

    static RectTransform CreateRect(string objectName, Transform parent)
    {
        GameObject child = new GameObject(objectName, typeof(RectTransform));
        child.layer = parent.gameObject.layer;
        child.transform.SetParent(parent, false);
        return child.GetComponent<RectTransform>();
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
