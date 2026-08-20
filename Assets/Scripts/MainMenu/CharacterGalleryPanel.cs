using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CharacterGalleryPanel : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler
{
    const int PreviewLayer = 30;
    const float GalleryAspect = 9f / 16f;
    const float BrowseSwipeDistance = 70f;
    const float BackSwipeEdgeFraction = 0.1f;
    static readonly Vector3 PreviewWorldOrigin =
        new Vector3(10000f, 10000f, 10000f);
    static readonly Color Gold = new Color(1f, 0.75f, 0f, 1f);
    static readonly Color PaleGold = new Color(1f, 0.85f, 0.5f, 1f);
    static readonly Color DeepPurple = new Color(0.06f, 0.06f, 0.08f, 0.98f);
    static readonly Color RoyalPurple = new Color(0.12f, 0.12f, 0.15f, 1f);
    static readonly Color SelectedGreen = new Color(0.12f, 0.42f, 0.25f, 1f);
    static readonly Color LockedRed = new Color(0.46f, 0.12f, 0.13f, 1f);

    GameObject canvasRoot;
    CharacterDefinition[] characters = Array.Empty<CharacterDefinition>();
    TMP_Text characterNameText;
    TMP_Text characterCountText;
    TMP_Text coinBalanceText;
    TMP_Text ownershipText;
    TMP_Text powerBenefitText;
    TMP_Text feedbackText;
    TMP_Text actionButtonText;
    RectTransform safeAreaRoot;
    RectTransform responsiveContentRoot;
    RawImage previewImage;
    AspectRatioFitter previewImageFitter;
    Button actionButton;
    Image actionButtonImage;
    Image ownershipBadgeImage;
    Camera previewCamera;
    GameObject previewCameraObject;
    GameObject previewWorldRoot;
    GameObject currentCharacterPivot;
    GameObject currentCharacter;
    RenderTexture previewTexture;
    RuntimeAnimatorController previewAnimatorController;
    Image coinIconImage;
    Sprite coinSprite;
    Sprite magicRuneSprite;
    Action closeRequested;
    Action walletChanged;
    Action<CharacterDefinition> selectionChanged;
    Vector2 pointerDownPosition;
    int currentIndex;
    bool initialized;
    bool previewReady;
    bool trackingPointer;
    float feedbackExpiresAt;
    Rect lastSafeArea = new Rect(-1f, -1f, -1f, -1f);

    public bool IsVisible => canvasRoot != null && canvasRoot.activeInHierarchy;
    public GameObject ScreenRoot => canvasRoot;

    public static CharacterGalleryPanel Attach(Canvas menuCanvas,
        CharacterDefinition[] definitions, TMP_Text textTemplate,
        Sprite buttonSprite, Sprite backgroundSprite,
        RuntimeAnimatorController idleAnimatorController, Action closeAction,
        Action walletChangedAction,
        Action<CharacterDefinition> selectionChangedAction)
    {
        if (menuCanvas == null)
        {
            return null;
        }

        Transform existingCanvas = menuCanvas.transform.Find("CharactersCanvas");
        GameObject canvasObject;
        if (existingCanvas != null)
        {
            canvasObject = existingCanvas.gameObject;
        }
        else
        {
            canvasObject = new GameObject("CharactersCanvas",
                typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvasObject.layer = menuCanvas.gameObject.layer;
            canvasObject.transform.SetParent(menuCanvas.transform, false);
        }

        canvasObject.layer = menuCanvas.gameObject.layer;
        RectTransform canvasRect = canvasObject.transform as RectTransform;
        if (canvasRect != null)
        {
            Stretch(canvasRect);
        }

        Canvas nestedCanvas = canvasObject.GetComponent<Canvas>();
        if (nestedCanvas == null)
        {
            nestedCanvas = canvasObject.AddComponent<Canvas>();
        }

        if (canvasObject.GetComponent<GraphicRaycaster>() == null)
        {
            canvasObject.AddComponent<GraphicRaycaster>();
        }

        nestedCanvas.overrideSorting = true;
        nestedCanvas.renderMode = menuCanvas.renderMode;
        nestedCanvas.worldCamera = menuCanvas.worldCamera;
        nestedCanvas.planeDistance = menuCanvas.planeDistance;
        nestedCanvas.sortingLayerID = menuCanvas.sortingLayerID;
        nestedCanvas.sortingOrder = menuCanvas.sortingOrder + 30;

        Transform existingPanel = canvasObject.transform.Find("CharactersPanel");
        GameObject panelObject;
        if (existingPanel != null)
        {
            panelObject = existingPanel.gameObject;
        }
        else
        {
            panelObject = new GameObject("CharactersPanel",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(CharacterGalleryPanel));
            panelObject.layer = canvasObject.layer;
            panelObject.transform.SetParent(canvasObject.transform, false);
        }

        panelObject.layer = canvasObject.layer;
        RectTransform panelRect = panelObject.transform as RectTransform;
        if (panelRect != null)
        {
            Stretch(panelRect);
        }

        if (panelObject.GetComponent<Image>() == null)
        {
            panelObject.AddComponent<Image>();
        }

        CharacterGalleryPanel panel = panelObject.GetComponent<CharacterGalleryPanel>();
        if (panel == null)
        {
            panel = panelObject.AddComponent<CharacterGalleryPanel>();
        }

        panel.canvasRoot = canvasObject;
        panel.Initialize(definitions, textTemplate, buttonSprite, backgroundSprite,
            idleAnimatorController, closeAction, walletChangedAction,
            selectionChangedAction);
        panelObject.transform.SetAsLastSibling();
        panelObject.SetActive(true);
        canvasObject.SetActive(false);
        return panel;
    }

    public void Show()
    {
        if (!initialized || canvasRoot == null)
        {
            return;
        }

        EnsurePreviewReady();
        int selectedIndex = FindSelectedIndex();
        if (previewReady && selectedIndex >= 0 && selectedIndex != currentIndex)
        {
            ShowCharacter(selectedIndex);
        }
        else
        {
            RefreshState();
        }

        canvasRoot.transform.SetAsLastSibling();
        UITransitions.ShowPanel(canvasRoot, 0.985f, 0.2f);
    }

    public void Hide()
    {
        UITransitions.HidePanel(canvasRoot, 0.16f);
    }

    public void HideImmediate()
    {
        if (canvasRoot != null)
        {
            canvasRoot.SetActive(false);
        }
    }

    void Initialize(CharacterDefinition[] definitions, TMP_Text textTemplate,
        Sprite buttonSprite, Sprite backgroundSprite,
        RuntimeAnimatorController idleAnimatorController, Action closeAction,
        Action walletChangedAction,
        Action<CharacterDefinition> selectionChangedAction)
    {
        closeRequested = closeAction;
        walletChanged = walletChangedAction;
        selectionChanged = selectionChangedAction;
        previewAnimatorController = idleAnimatorController;
        characters = RemoveInvalidCharacters(definitions);
        if (initialized)
        {
            return;
        }

        initialized = true;
        BuildInterface(textTemplate, buttonSprite, backgroundSprite);
        if (characters.Length == 0)
        {
            characterNameText.text = "NO CHARACTERS FOUND";
            characterCountText.text = "0 / 0";
            ownershipText.text = "CATALOG EMPTY";
            actionButton.interactable = false;
        }
    }

    void BuildInterface(TMP_Text textTemplate, Sprite buttonSprite,
        Sprite backgroundSprite)
    {
        Image rootImage = GetComponent<Image>();
        rootImage.color = new Color(0.012f, 0.004f, 0.024f, 1f);
        rootImage.raycastTarget = true;

        if (backgroundSprite != null)
        {
            GameObject artworkObject = CreateImageObject("Shop Background",
                transform, Color.white, backgroundSprite, false);
            RectTransform artworkRect = artworkObject.GetComponent<RectTransform>();
            artworkRect.anchorMin = new Vector2(0.5f, 0.5f);
            artworkRect.anchorMax = new Vector2(0.5f, 0.5f);
            artworkRect.pivot = new Vector2(0.5f, 0.5f);
            artworkRect.anchoredPosition = Vector2.zero;

            AspectRatioFitter fitter = artworkObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = backgroundSprite.rect.width / backgroundSprite.rect.height;
        }

        GameObject tint = CreateImageObject("Royal Vignette", transform,
            new Color(0.025f, 0.006f, 0.05f, 0.42f), null, false);
        Stretch(tint.GetComponent<RectTransform>());

        GameObject topShade = CreateImageObject("Top Shade", transform,
            new Color(0.018f, 0.004f, 0.035f, 0.58f), null, false);
        SetAnchoredRect(topShade.GetComponent<RectTransform>(),
            new Vector2(0f, 0.72f), Vector2.one, Vector2.zero, Vector2.zero);

        GameObject bottomShade = CreateImageObject("Bottom Shade", transform,
            new Color(0.012f, 0.002f, 0.025f, 0.78f), null, false);
        SetAnchoredRect(bottomShade.GetComponent<RectTransform>(), Vector2.zero,
            new Vector2(1f, 0.34f), Vector2.zero, Vector2.zero);

        safeAreaRoot = CreateRectObject("Safe Area", transform);
        Stretch(safeAreaRoot);

        responsiveContentRoot =
            CreateRectObject("Responsive Content", safeAreaRoot);
        responsiveContentRoot.anchorMin = new Vector2(0.5f, 0.5f);
        responsiveContentRoot.anchorMax = new Vector2(0.5f, 0.5f);
        responsiveContentRoot.pivot = new Vector2(0.5f, 0.5f);
        responsiveContentRoot.anchoredPosition = Vector2.zero;

        BuildHeader(responsiveContentRoot, textTemplate);
        BuildPreviewStage(responsiveContentRoot, textTemplate);
        BuildBottomDock(responsiveContentRoot, textTemplate, buttonSprite);
        ApplySafeArea(true);
    }

    void BuildHeader(Transform parent, TMP_Text textTemplate)
    {
        Transform header = CreateFramedPanel("Header", parent,
            new Vector2(0.045f, 0.9f), new Vector2(0.955f, 0.982f),
            new Color(0.95f, 0.67f, 0.18f, 1f),
            new Color(0.045f, 0.012f, 0.075f, 0.97f), 3f);

        TMP_Text title = CreateText("Title", header, "CHOOSE YOUR HERO", 37f,
            textTemplate, TextAlignmentOptions.Center);
        SetAnchoredRect(title.rectTransform, new Vector2(0.2f, 0.28f),
            new Vector2(0.77f, 0.94f), Vector2.zero, Vector2.zero);
        title.color = PaleGold;
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.overflowMode = TextOverflowModes.Truncate;
        AddTextShadow(title, new Color(0f, 0f, 0f, 0.72f),
            new Vector2(2f, -2f));

        TMP_Text subtitle = CreateText("Subtitle", header, "ROYAL RUNNERS", 15f,
            textTemplate, TextAlignmentOptions.Center);
        SetAnchoredRect(subtitle.rectTransform, new Vector2(0.33f, 0.06f),
            new Vector2(0.65f, 0.32f), Vector2.zero, Vector2.zero);
        subtitle.color = new Color(0.82f, 0.69f, 0.42f, 1f);
        subtitle.characterSpacing = 4f;

        Button backButton = CreateButton("Back Button", header, "BACK", 24f,
            textTemplate, null, new Color(0.2f, 0.045f, 0.27f, 0.98f));
        SetAnchoredRect(backButton.GetComponent<RectTransform>(),
            new Vector2(0.018f, 0.16f), new Vector2(0.19f, 0.84f),
            Vector2.zero, Vector2.zero);
        backButton.onClick.AddListener(RequestClose);

        Transform coinPill = CreateFramedPanel("Coin Balance", header,
            new Vector2(0.78f, 0.16f), new Vector2(0.982f, 0.84f),
            Gold, DeepPurple, 3f);
        
        coinSprite = Resources.Load<Sprite>("UIIcons/coin");
        magicRuneSprite = Resources.Load<Sprite>("UIIcons/magicRune");

        GameObject coinIcon = CreateImageObject("Coin", coinPill, Color.white,
            coinSprite, false);
        SetAnchoredRect(coinIcon.GetComponent<RectTransform>(),
            new Vector2(0.05f, 0.17f), new Vector2(0.3f, 0.83f),
            Vector2.zero, Vector2.zero);
        coinIconImage = coinIcon.GetComponent<Image>();
        coinIconImage.preserveAspect = true;

        coinBalanceText = CreateText("Balance", coinPill, "0", 28f,
            textTemplate, TextAlignmentOptions.Center);
        SetAnchoredRect(coinBalanceText.rectTransform, new Vector2(0.28f, 0.08f),
            new Vector2(0.95f, 0.92f), Vector2.zero, Vector2.zero);
        coinBalanceText.color = PaleGold;
        coinBalanceText.fontStyle = FontStyles.Bold;
    }

    void BuildPreviewStage(Transform parent, TMP_Text textTemplate)
    {
        Transform stage = CreateFramedPanel("Preview Stage", parent,
            new Vector2(0.025f, 0.235f), new Vector2(0.975f, 0.9f),
            new Color(0.92f, 0.61f, 0.14f, 1f),
            new Color(0.018f, 0.006f, 0.035f, 0.72f), 4f);

        GameObject namePlate = CreateImageObject("Hero Name Plate", stage,
            new Color(0.05f, 0.012f, 0.08f, 0.94f), null, false);
        SetAnchoredRect(namePlate.GetComponent<RectTransform>(),
            new Vector2(0.025f, 0.865f), new Vector2(0.975f, 0.985f),
            Vector2.zero, Vector2.zero);

        characterCountText = CreateText("Character Count", namePlate.transform,
            string.Empty, 21f, textTemplate, TextAlignmentOptions.Center);
        SetAnchoredRect(characterCountText.rectTransform,
            new Vector2(0.015f, 0.12f), new Vector2(0.19f, 0.88f),
            Vector2.zero, Vector2.zero);
        characterCountText.color = new Color(0.75f, 0.65f, 0.83f, 1f);

        characterNameText = CreateText("Character Name", namePlate.transform,
            string.Empty, 39f, textTemplate, TextAlignmentOptions.Center);
        SetAnchoredRect(characterNameText.rectTransform,
            new Vector2(0.18f, 0.08f), new Vector2(0.78f, 0.92f),
            Vector2.zero, Vector2.zero);
        characterNameText.color = PaleGold;
        characterNameText.fontStyle = FontStyles.Bold;
        characterNameText.textWrappingMode = TextWrappingModes.NoWrap;
        characterNameText.overflowMode = TextOverflowModes.Truncate;
        AddTextShadow(characterNameText, new Color(0f, 0f, 0f, 0.8f),
            new Vector2(2f, -2f));

        GameObject badgeObject = CreateImageObject("Ownership Badge",
            namePlate.transform, LockedRed, null, false);
        ownershipBadgeImage = badgeObject.GetComponent<Image>();
        SetAnchoredRect(badgeObject.GetComponent<RectTransform>(),
            new Vector2(0.78f, 0.18f), new Vector2(0.97f, 0.82f),
            Vector2.zero, Vector2.zero);
        ownershipText = CreateText("Label", badgeObject.transform, "LOCKED",
            19f, textTemplate, TextAlignmentOptions.Center);
        Stretch(ownershipText.rectTransform);
        ownershipText.fontStyle = FontStyles.Bold;

        GameObject glow = CreateImageObject("Pedestal Glow", stage,
            new Color(1f, 0.64f, 0.14f, 0.46f), null, false);
        SetAnchoredRect(glow.GetComponent<RectTransform>(),
            new Vector2(0.27f, 0.09f), new Vector2(0.73f, 0.105f),
            Vector2.zero, Vector2.zero);

        RectTransform previewViewport = CreateRectObject("Preview Viewport", stage);
        SetAnchoredRect(previewViewport, new Vector2(0.035f, 0.075f),
            new Vector2(0.965f, 0.875f), Vector2.zero, Vector2.zero);

        GameObject rawImageObject = new GameObject("Character Preview",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        rawImageObject.layer = gameObject.layer;
        rawImageObject.transform.SetParent(previewViewport, false);
        previewImage = rawImageObject.GetComponent<RawImage>();
        previewImage.color = Color.white;
        previewImage.raycastTarget = false;
        Stretch(previewImage.rectTransform);
        previewImageFitter = rawImageObject.AddComponent<AspectRatioFitter>();
        previewImageFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        previewImageFitter.aspectRatio = 1f / 1.25f;

        Button previousButton = CreateButton("Previous Button", stage, "<", 58f,
            textTemplate, null, new Color(0.15f, 0.035f, 0.22f, 0.96f));
        SetAnchoredRect(previousButton.GetComponent<RectTransform>(),
            new Vector2(0.018f, 0.38f), new Vector2(0.13f, 0.58f),
            Vector2.zero, Vector2.zero);
        previousButton.onClick.AddListener(ShowPrevious);

        Button nextButton = CreateButton("Next Button", stage, ">", 58f,
            textTemplate, null, new Color(0.15f, 0.035f, 0.22f, 0.96f));
        SetAnchoredRect(nextButton.GetComponent<RectTransform>(),
            new Vector2(0.87f, 0.38f), new Vector2(0.982f, 0.58f),
            Vector2.zero, Vector2.zero);
        nextButton.onClick.AddListener(ShowNext);

        TMP_Text hint = CreateText("Browse Hint", stage,
            "SWIPE TO BROWSE", 18f, textTemplate,
            TextAlignmentOptions.Center);
        SetAnchoredRect(hint.rectTransform, new Vector2(0.33f, 0.018f),
            new Vector2(0.67f, 0.066f), Vector2.zero, Vector2.zero);
        hint.color = new Color(0.78f, 0.67f, 0.43f, 0.95f);
        hint.characterSpacing = 3f;
    }

    void BuildBottomDock(Transform parent, TMP_Text textTemplate,
        Sprite buttonSprite)
    {
        Transform dock = CreateFramedPanel("Character Details", parent,
            new Vector2(0.04f, 0.035f), new Vector2(0.96f, 0.235f),
            new Color(0.92f, 0.61f, 0.14f, 1f),
            new Color(0.04f, 0.01f, 0.068f, 0.98f), 4f);

        feedbackText = CreateText("Status Message", dock,
            "PURCHASE ONCE. KEEP FOREVER.", 22f, textTemplate,
            TextAlignmentOptions.Center);
        SetAnchoredRect(feedbackText.rectTransform, new Vector2(0.08f, 0.6f),
            new Vector2(0.92f, 0.75f), Vector2.zero, Vector2.zero);
        feedbackText.color = new Color(0.84f, 0.75f, 0.9f, 1f);

        powerBenefitText = CreateText("Power Benefit", dock,
            string.Empty, 18f, textTemplate, TextAlignmentOptions.Center);
        SetAnchoredRect(powerBenefitText.rectTransform,
            new Vector2(0.06f, 0.76f), new Vector2(0.94f, 0.96f),
            Vector2.zero, Vector2.zero);
        powerBenefitText.fontStyle = FontStyles.Bold;
        powerBenefitText.textWrappingMode = TextWrappingModes.NoWrap;
        powerBenefitText.overflowMode = TextOverflowModes.Truncate;

        actionButton = CreateButton("Character Action", dock, string.Empty, 36f,
            textTemplate, buttonSprite, RoyalPurple);
        actionButtonImage = actionButton.targetGraphic as Image;
        SetAnchoredRect(actionButton.GetComponent<RectTransform>(),
            new Vector2(0.12f, 0.07f), new Vector2(0.88f, 0.57f),
            Vector2.zero, Vector2.zero);
        actionButtonText = actionButton.GetComponentInChildren<TMP_Text>();
        actionButtonText.color = Color.white;
        actionButtonText.fontStyle = FontStyles.Bold;
        AddTextShadow(actionButtonText, new Color(0f, 0f, 0f, 0.78f),
            new Vector2(2f, -2f));
        actionButton.onClick.AddListener(HandleActionPressed);
    }

    void CreatePreviewWorld()
    {
        // Keep the preview crisp on modern phones without rendering it at the
        // full native resolution of high-DPI devices.
        int maximumPreviewWidth = GameSettings.IsMemoryConstrainedDevice
            ? 768
            : 1024;
        int textureWidth = Mathf.Clamp(Screen.width, 640,
            maximumPreviewWidth);
        int textureHeight = Mathf.RoundToInt(textureWidth * 1.25f);
        previewTexture = new RenderTexture(textureWidth, textureHeight, 16,
            RenderTextureFormat.ARGB32)
        {
            name = "Character Vault Preview",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            // A single-sample target is deliberate. Some Android GPUs create
            // this attachment as 1x even when 2x is requested; URP then asks
            // for a 2x render pass and the preview fails to render entirely.
            antiAliasing = 1,
            bindTextureMS = false,
            useMipMap = false,
            autoGenerateMips = false
        };
        previewTexture.Create();
        previewImage.texture = previewTexture;
        previewImageFitter.aspectRatio = textureWidth / (float)textureHeight;

        previewWorldRoot = new GameObject("Character Preview World");
        previewWorldRoot.transform.position = PreviewWorldOrigin;
        SetLayerRecursively(previewWorldRoot, PreviewLayer);

        previewCameraObject = new GameObject("Character Preview Camera",
            typeof(Camera));
        previewCameraObject.transform.SetParent(previewWorldRoot.transform, false);
        previewCamera = previewCameraObject.GetComponent<Camera>();
        previewCamera.targetTexture = previewTexture;
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        previewCamera.cullingMask = 1 << PreviewLayer;
        previewCamera.fieldOfView = 30f;
        previewCamera.aspect = textureWidth / (float)textureHeight;
        previewCamera.allowHDR = false;
        previewCamera.allowMSAA = false;
        previewCamera.useOcclusionCulling = false;
        previewCamera.enabled = true;

        CreatePreviewLight("Warm Key", new Vector3(26f, -28f, 0f),
            new Color(1f, 0.78f, 0.5f, 1f), 1.25f);
        CreatePreviewLight("Cool Fill", new Vector3(340f, 28f, 0f),
            new Color(0.42f, 0.55f, 1f, 1f), 0.72f);
        CreatePreviewLight("Gold Rim", new Vector3(355f, 155f, 0f),
            new Color(1f, 0.55f, 0.18f, 1f), 0.55f);
    }

    void EnsurePreviewReady()
    {
        if (previewReady || characters.Length == 0)
        {
            return;
        }

        previewReady = true;
        CreatePreviewWorld();
        int selectedIndex = FindSelectedIndex();
        ShowCharacter(selectedIndex >= 0 ? selectedIndex : 0);
    }

    void CreatePreviewLight(string lightName, Vector3 eulerAngles, Color color,
        float intensity)
    {
        GameObject lightObject = new GameObject(lightName, typeof(Light));
        lightObject.transform.SetParent(previewWorldRoot.transform, false);
        lightObject.transform.localRotation = Quaternion.Euler(eulerAngles);
        lightObject.layer = PreviewLayer;

        Light lightComponent = lightObject.GetComponent<Light>();
        lightComponent.type = LightType.Directional;
        lightComponent.color = color;
        lightComponent.intensity = intensity;
        lightComponent.shadows = LightShadows.None;
        lightComponent.cullingMask = 1 << PreviewLayer;
    }

    void ShowCharacter(int index)
    {
        if (characters.Length == 0)
        {
            return;
        }

        currentIndex = (index % characters.Length + characters.Length) %
            characters.Length;

        if (currentCharacterPivot != null)
        {
            currentCharacterPivot.SetActive(false);
            Destroy(currentCharacterPivot);
        }

        CharacterDefinition character = characters[currentIndex];
        currentCharacterPivot = new GameObject(
            character.DisplayName + " Preview Pivot");
        currentCharacterPivot.layer = PreviewLayer;
        currentCharacterPivot.transform.SetParent(previewWorldRoot.transform, false);
        currentCharacterPivot.transform.localPosition = Vector3.zero;

        currentCharacter = Instantiate(character.Model,
            currentCharacterPivot.transform, false);
        currentCharacter.name = character.DisplayName + " Preview";
        currentCharacter.transform.localRotation *=
            Quaternion.Euler(character.RotationOffset);
        currentCharacter.transform.localScale *= character.ScaleMultiplier;
        SetLayerRecursively(currentCharacter, PreviewLayer);
        Animator previewAnimator = CharacterVisualLoader.ConfigurePreview(
            currentCharacter, character, previewAnimatorController);
        if (previewAnimator != null)
        {
            MenuCharacterIdleDriver driver =
                currentCharacter.GetComponent<MenuCharacterIdleDriver>();
            if (driver == null)
            {
                driver = currentCharacter.AddComponent<MenuCharacterIdleDriver>();
            }

            driver.Bind(previewAnimator);
        }

        FrameCurrentCharacter(character.GroundOffset);

        characterNameText.text = character.DisplayName.ToUpperInvariant();
        characterCountText.text = $"{currentIndex + 1:00}  /  {characters.Length:00}";
        feedbackExpiresAt = 0f;
        RefreshState();
    }

    void FrameCurrentCharacter(float groundOffset)
    {
        Renderer[] renderers = currentCharacter.GetComponentsInChildren<Renderer>(true);
        if (!TryCalculateBounds(renderers, out Bounds bounds))
        {
            previewCamera.transform.position =
                PreviewWorldOrigin + new Vector3(0f, 1f, 5f);
            previewCamera.transform.LookAt(PreviewWorldOrigin + Vector3.up);
            return;
        }

        Vector3 targetFeet = PreviewWorldOrigin + Vector3.up * groundOffset;
        currentCharacter.transform.position += new Vector3(
            targetFeet.x - bounds.center.x,
            targetFeet.y - bounds.min.y,
            targetFeet.z - bounds.center.z);

        if (!TryCalculateBounds(renderers, out bounds))
        {
            return;
        }

        float verticalFov = previewCamera.fieldOfView * Mathf.Deg2Rad;
        float horizontalFov = 2f * Mathf.Atan(Mathf.Tan(verticalFov * 0.5f) *
            Mathf.Max(0.5f, previewCamera.aspect));
        float verticalDistance = bounds.extents.y / Mathf.Tan(verticalFov * 0.5f);
        float horizontalDistance = bounds.extents.x / Mathf.Tan(horizontalFov * 0.5f);
        // A small safety margin keeps weapons/hands visible while letting the
        // hero fill substantially more of the card than the old 18% margin.
        float distance = Mathf.Max(verticalDistance, horizontalDistance) * 1.045f +
            bounds.extents.z;
        distance = Mathf.Max(distance, 1.15f);

        Vector3 focusPoint = bounds.center + Vector3.up * bounds.extents.y * 0.03f;
        previewCamera.transform.position = focusPoint + Vector3.forward * distance;
        previewCamera.transform.LookAt(focusPoint);
        previewCamera.nearClipPlane = Mathf.Max(0.01f,
            distance - bounds.extents.z * 2f - 1f);
        previewCamera.farClipPlane = distance + bounds.extents.z * 2f + 5f;
    }

    void RefreshState()
    {
        if (characters.Length == 0 || actionButton == null)
        {
            return;
        }

        CharacterDefinition character = characters[currentIndex];
        if (powerBenefitText != null)
        {
            bool hasPower = character.Power != CharacterPower.None;
            powerBenefitText.text = hasPower
                ? $"{CharacterPowerDetails.GetDisplayName(character.Power).ToUpperInvariant()}  •  " +
                  CharacterPowerDetails.GetExactBenefit(character.Power)
                : CharacterPowerDetails.GetExactBenefit(character.Power);
            powerBenefitText.color = hasPower
                ? new Color(0.42f, 0.86f, 1f, 1f)
                : new Color(0.62f, 0.58f, 0.68f, 1f);
        }

        if (coinBalanceText != null)
        {
            coinBalanceText.text = character.UsesMagicRunes
                ? MagicRuneInventory.Count.ToString("N0")
                : CoinWallet.Balance.ToString("N0");
        }
        
        if (coinIconImage != null)
        {
            coinIconImage.sprite = character.UsesMagicRunes && magicRuneSprite != null
                ? magicRuneSprite
                : coinSprite;
        }

        bool owned = CharacterProgress.IsOwned(character);
        bool selected = CharacterProgress.IsSelected(character);
        actionButton.interactable = true;

        if (selected)
        {
            ownershipText.text = "SELECTED";
            ownershipBadgeImage.color = SelectedGreen;
            actionButtonText.text = "UNSELECT";
            actionButtonImage.color = new Color(0.15f, 0.38f, 0.24f, 1f);
            SetDefaultFeedback("ACTIVE IN MENU AND GAME", PaleGold);
        }
        else if (owned)
        {
            ownershipText.text = "OWNED";
            ownershipBadgeImage.color = new Color(0.18f, 0.3f, 0.46f, 1f);
            actionButtonText.text = "SELECT";
            actionButtonImage.color = RoyalPurple;
            SetDefaultFeedback("READY TO SELECT", new Color(0.78f, 0.84f, 1f, 1f));
        }
        else
        {
            ownershipText.text = "LOCKED";
            ownershipBadgeImage.color = LockedRed;
            bool affordable = character.UsesMagicRunes
                ? MagicRuneInventory.CanAfford(character.Price)
                : CoinWallet.Balance >= character.Price;
            string currencyWord = character.UsesMagicRunes
                ? (character.Price == 1 ? "MAGIC RUNE" : "MAGIC RUNES")
                : (character.Price == 1 ? "COIN" : "COINS");
            actionButtonText.text = affordable
                ? $"BUY FOR {character.Price:N0} {currencyWord}"
                : $"NEED {character.Price:N0} {currencyWord}";
            actionButtonImage.color = affordable
                ? new Color(0.58f, 0.31f, 0.08f, 1f)
                : new Color(0.32f, 0.12f, 0.15f, 1f);
            SetDefaultFeedback("PURCHASE ONCE. KEEP FOREVER.",
                new Color(0.8f, 0.74f, 0.88f, 1f));
        }
    }

    void HandleActionPressed()
    {
        if (characters.Length == 0)
        {
            return;
        }

        CharacterDefinition character = characters[currentIndex];
        if (!CharacterProgress.IsOwned(character))
        {
            if (!CharacterProgress.TryPurchase(character))
            {
                ShowTemporaryFeedback(
                    character.UsesMagicRunes
                        ? "NOT ENOUGH MAGIC RUNES"
                        : "NOT ENOUGH COINS",
                    new Color(1f, 0.42f, 0.38f, 1f));
                return;
            }

            walletChanged?.Invoke();
            ShowTemporaryFeedback("CHARACTER UNLOCKED",
                new Color(0.42f, 1f, 0.58f, 1f));
            RefreshState();
            return;
        }

        if (CharacterProgress.IsSelected(character))
        {
            CharacterProgress.Unselect(character);
            selectionChanged?.Invoke(null);
            ShowTemporaryFeedback("DEFAULT KING RESTORED", PaleGold);
        }
        else if (CharacterProgress.TrySelect(character))
        {
            selectionChanged?.Invoke(character);
            if (CharacterProgress.IsSelected(character))
            {
                ShowTemporaryFeedback("CHARACTER SELECTED",
                    new Color(0.42f, 1f, 0.58f, 1f));
            }
            else
            {
                ShowTemporaryFeedback("CHARACTER COULD NOT BE APPLIED",
                    new Color(1f, 0.42f, 0.38f, 1f));
            }
        }

        RefreshState();
    }

    void ShowTemporaryFeedback(string message, Color color)
    {
        feedbackText.text = message;
        feedbackText.color = color;
        feedbackExpiresAt = Time.unscaledTime + 1.6f;
    }

    void SetDefaultFeedback(string message, Color color)
    {
        if (feedbackExpiresAt > Time.unscaledTime)
        {
            return;
        }

        feedbackText.text = message;
        feedbackText.color = color;
    }

    int FindSelectedIndex()
    {
        string selectedId = CharacterProgress.SelectedId;
        for (int i = 0; i < characters.Length; i++)
        {
            if (characters[i].Id == selectedId &&
                CharacterProgress.IsOwned(characters[i]))
            {
                return i;
            }
        }

        return -1;
    }

    void ShowPrevious()
    {
        ShowCharacter(currentIndex - 1);
    }

    void ShowNext()
    {
        ShowCharacter(currentIndex + 1);
    }

    void RequestClose()
    {
        closeRequested?.Invoke();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        trackingPointer = true;
        pointerDownPosition = eventData.position;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!trackingPointer)
        {
            return;
        }

        trackingPointer = false;
        Vector2 delta = eventData.position - pointerDownPosition;
        float scaledSwipeDistance = BrowseSwipeDistance * GetUiScaleFactor();

        // Android may expose the system back gesture as Escape, but some
        // devices deliver it to Unity as a normal touch. Support that path too
        // without stealing regular left/right character browsing gestures.
        bool startedAtBackEdge = pointerDownPosition.x <=
            Screen.width * BackSwipeEdgeFraction;
        if (startedAtBackEdge && delta.x >= scaledSwipeDistance &&
            Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
        {
            RequestClose();
            return;
        }

        if (Mathf.Abs(delta.x) < scaledSwipeDistance ||
            Mathf.Abs(delta.x) <= Mathf.Abs(delta.y))
        {
            return;
        }

        if (delta.x < 0f)
        {
            ShowNext();
        }
        else
        {
            ShowPrevious();
        }
    }

    float GetUiScaleFactor()
    {
        Canvas parentCanvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
        return rootCanvas != null ? Mathf.Max(0.5f, rootCanvas.scaleFactor) : 1f;
    }

    void Update()
    {
        ApplySafeArea(false);
        if (feedbackExpiresAt > 0f && Time.unscaledTime >= feedbackExpiresAt)
        {
            feedbackExpiresAt = 0f;
            RefreshState();
        }

    }

    void OnEnable()
    {
        if (!initialized)
        {
            return;
        }

        if (previewWorldRoot != null)
        {
            previewWorldRoot.SetActive(true);
        }

        if (previewCameraObject != null)
        {
            previewCameraObject.SetActive(true);
        }

        ApplySafeArea(true);
        RefreshState();
    }

    void OnDisable()
    {
        trackingPointer = false;
        if (previewWorldRoot != null)
        {
            previewWorldRoot.SetActive(false);
        }

        if (previewCameraObject != null)
        {
            previewCameraObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        if (previewCamera != null)
        {
            previewCamera.targetTexture = null;
        }

        if (previewTexture != null)
        {
            previewTexture.Release();
            Destroy(previewTexture);
        }

        if (previewCameraObject != null)
        {
            Destroy(previewCameraObject);
        }

        if (previewWorldRoot != null)
        {
            Destroy(previewWorldRoot);
        }
    }

    void ApplySafeArea(bool force)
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
        safeAreaRoot.anchorMin = new Vector2(
            safeArea.xMin / Screen.width, safeArea.yMin / Screen.height);
        safeAreaRoot.anchorMax = new Vector2(
            safeArea.xMax / Screen.width, safeArea.yMax / Screen.height);
        safeAreaRoot.offsetMin = Vector2.zero;
        safeAreaRoot.offsetMax = Vector2.zero;

        FitResponsiveContent(safeArea);
    }

    void FitResponsiveContent(Rect safeArea)
    {
        if (responsiveContentRoot == null)
        {
            return;
        }

        RectTransform panelRect = transform as RectTransform;
        if (panelRect == null || panelRect.rect.width <= 0f ||
            panelRect.rect.height <= 0f)
        {
            return;
        }

        float availableWidth = panelRect.rect.width *
            (safeArea.width / Screen.width);
        float availableHeight = panelRect.rect.height *
            (safeArea.height / Screen.height);
        float contentWidth = Mathf.Min(availableWidth,
            availableHeight * GalleryAspect);
        float contentHeight = contentWidth / GalleryAspect;

        responsiveContentRoot.sizeDelta =
            new Vector2(contentWidth, contentHeight);
        responsiveContentRoot.anchoredPosition = Vector2.zero;
    }

    static CharacterDefinition[] RemoveInvalidCharacters(
        CharacterDefinition[] source)
    {
        if (source == null || source.Length == 0)
        {
            return Array.Empty<CharacterDefinition>();
        }

        List<CharacterDefinition> valid =
            new List<CharacterDefinition>(source.Length);
        foreach (CharacterDefinition character in source)
        {
            if (character != null && character.IsValid &&
                CharacterVisualLoader.HasValidHumanoidAvatar(character.Model))
            {
                valid.Add(character);
            }
        }

        return valid.ToArray();
    }

    static bool TryCalculateBounds(Renderer[] renderers, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer renderer in renderers)
        {
            if (renderer is ParticleSystemRenderer ||
                renderer.bounds.size.sqrMagnitude <= 0f)
            {
                continue;
            }

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return found;
    }

    static RectTransform CreateRectObject(string objectName, Transform parent)
    {
        GameObject created = new GameObject(objectName, typeof(RectTransform));
        created.layer = parent.gameObject.layer;
        created.transform.SetParent(parent, false);
        return created.GetComponent<RectTransform>();
    }

    static Transform CreateFramedPanel(string objectName, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Color frameColor,
        Color innerColor, float border)
    {
        // Use a flat panel with a shadow for depth, ignoring the 'frameColor' which was used for outlines.
        GameObject inner = CreateImageObject(objectName, parent, innerColor,
            null, true);
        SetAnchoredRect(inner.GetComponent<RectTransform>(), anchorMin, anchorMax,
            Vector2.zero, Vector2.zero);
        AddShadow(inner, new Color(0f, 0f, 0f, 0.4f), 4f);
        return inner.transform;
    }

    static Button CreateButton(string objectName, Transform parent, string label,
        float fontSize, TMP_Text textTemplate, Sprite sprite, Color color)
    {
        GameObject buttonObject = CreateImageObject(objectName, parent, color,
            sprite, true);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = buttonObject.GetComponent<Image>();
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.94f, 0.8f, 1f);
        colors.pressedColor = new Color(0.78f, 0.68f, 0.82f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        TMP_Text labelText = CreateText("Label", buttonObject.transform, label,
            fontSize, textTemplate, TextAlignmentOptions.Center);
        Stretch(labelText.rectTransform);
        labelText.margin = new Vector4(16f, 6f, 16f, 6f);
        return button;
    }

    static GameObject CreateImageObject(string objectName, Transform parent,
        Color color, Sprite sprite, bool raycastTarget)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = parent.gameObject.layer;
        imageObject.transform.SetParent(parent, false);

        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.type = Image.Type.Simple;
        image.raycastTarget = raycastTarget;
        return imageObject;
    }

    static void AddTextShadow(TMP_Text text, Color color, Vector2 distance)
    {
        if (text == null)
        {
            return;
        }

        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = color;
        shadow.effectDistance = distance;
        shadow.useGraphicAlpha = true;
    }

    static void AddShadow(GameObject target, Color color, float distance)
    {
        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = color;
        shadow.effectDistance = new Vector2(distance, -distance);
        shadow.useGraphicAlpha = true;
    }

    static TMP_Text CreateText(string objectName, Transform parent, string value,
        float fontSize, TMP_Text template, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.layer = parent.gameObject.layer;
        textObject.transform.SetParent(parent, false);

        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = fontSize;
        text.fontSizeMin = Mathf.Max(15f, fontSize * 0.55f);
        text.fontSizeMax = fontSize;
        text.enableAutoSizing = true;
        text.color = Color.white;
        text.alignment = alignment;
        text.raycastTarget = false;
        if (template != null && template.font != null)
        {
            text.font = template.font;
        }

        return text;
    }

    static void SetLayerRecursively(GameObject root, int layer)
    {
        root.layer = layer;
        foreach (Transform child in root.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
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
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }
}
