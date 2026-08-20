using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private GameObject creditsPanel;
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private TMP_Text magicRuneText;
    [SerializeField] private TMP_Text recordText;
    [SerializeField] private TMP_Text starLevelText;
    [SerializeField] private Material recordTextMaterial;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider fpsSlider;
    [SerializeField] private Image[] aspectFillBackgrounds;
    [SerializeField] private TMP_FontAsset menuPanelFont;
    [SerializeField] private Sprite[] powerShopSprites;
    [SerializeField] private GameObject[] characterModels;
    [SerializeField] private Sprite characterButtonSprite;
    [SerializeField] private Sprite charactersMenuButtonSprite;
    [SerializeField] private AudioClip menuMusicClip;
    [Tooltip("Optional Inspector-configured source. When assigned, its loop and playback settings are preserved.")]
    [SerializeField] private AudioSource menuMusicSource;
    [SerializeField] private GameObject menuCharacter;
    [Tooltip("MenuKingController (idle + Play flip). Required so menu/shop never fall back to the gameplay Run controller.")]
    [SerializeField] private RuntimeAnimatorController menuIdleController;
    [SerializeField] private float playAnimationLeadTime = 2.2f;
    [SerializeField] private float playFadeOutDuration = 0.15f;
    [SerializeField] private float mainFadeInDuration = 0.15f;

    private Animator menuCharacterAnimator;
    private Animator defaultMenuCharacterAnimator;
    private RuntimeAnimatorController menuCharacterController;
    private GameObject defaultMenuCharacter;
    private GameObject selectedMenuCharacterInstance;
    private QuitConfirmationPopup quitConfirmationPopup;
    private PowerShopPanel powerShopPanel;
    private CharacterGalleryPanel characterGalleryPanel;
    [SerializeField] private MissionsPanel missionsPanel;
    [SerializeField] private AchievementsPanel achievementsPanel;
    private Canvas menuCanvas;
    private CharacterDefinition[] characterDefinitions =
        System.Array.Empty<CharacterDefinition>();
    private Sprite characterGalleryBackground;
    private Button charactersButton;
    [SerializeField] private Button missionsButton;
    [SerializeField] private Button achievementsButton;
    [SerializeField] private Image missionsRewardBadge;
    [SerializeField] private Image achievementsRewardBadge;
    private bool playRequested;
    private bool menuCharacterVisible = true;
    private bool characterDataInitialized;
    private bool mainScreenVisible = true;
    private readonly List<GameObject> mainScreenObjects = new List<GameObject>();

    private void Awake()
    {
        Time.timeScale = 1f;
        InitializeAspectFillBackgrounds();
        Transform popupParent = coinText != null && coinText.canvas != null
            ? coinText.canvas.transform
            : transform;
        quitConfirmationPopup = QuitConfirmationPopup.Attach(popupParent, coinText,
            QuitGame, HandleQuitPopupVisibilityChanged);

        if (menuCharacter != null)
        {
            menuCharacterAnimator = menuCharacter.GetComponentInChildren<Animator>();
        }

        if (menuCharacterAnimator == null)
        {
            Animator[] animators = FindObjectsByType<Animator>(FindObjectsInactive.Exclude);

            foreach (Animator animator in animators)
            {
                if (IsMenuIdleController(animator.runtimeAnimatorController))
                {
                    menuCharacterAnimator = animator;
                    menuCharacter = animator.transform.root.gameObject;
                    break;
                }
            }
        }

        defaultMenuCharacter = menuCharacter;
        defaultMenuCharacterAnimator = menuCharacterAnimator;
        menuCharacterController = ResolveMenuIdleController(menuCharacterAnimator);
        if (defaultMenuCharacterAnimator != null && menuCharacterController != null)
        {
            defaultMenuCharacterAnimator.runtimeAnimatorController =
                menuCharacterController;
            defaultMenuCharacterAnimator.applyRootMotion = false;
            defaultMenuCharacterAnimator.cullingMode =
                AnimatorCullingMode.AlwaysAnimate;
            defaultMenuCharacterAnimator.enabled = true;
            defaultMenuCharacterAnimator.Rebind();
            EnsureMenuIdleDriver(defaultMenuCharacter, defaultMenuCharacterAnimator);
        }

        menuCharacterVisible = defaultMenuCharacter == null ||
            defaultMenuCharacter.activeSelf;

        menuCanvas = coinText != null ? coinText.canvas : null;
        characterGalleryBackground = GetPanelArtworkSprite(shopPanel);
        CreateCharactersButton();
        CreateMissionsButton();
        achievementsPanel?.ApplyPanelFont(menuPanelFont);
        achievementsPanel?.Initialize(CloseAchievements);
        if (achievementsButton != null)
        {
            achievementsButton.onClick.RemoveListener(OpenAchievements);
            achievementsButton.onClick.AddListener(OpenAchievements);
        }
        EnsureRecordText();
        CaptureMainScreenObjects();

        if (menuMusicClip == null)
        {
            return;
        }

        bool createdMusicSource = menuMusicSource == null;
        if (createdMusicSource)
        {
            menuMusicSource = gameObject.AddComponent<AudioSource>();
        }

        menuMusicSource.clip = menuMusicClip;
        if (createdMusicSource)
        {
            // Defaults only for the generated fallback. An Inspector-assigned
            // AudioSource remains fully controlled by its Inspector settings.
            menuMusicSource.loop = true;
            menuMusicSource.playOnAwake = false;
        }
        menuMusicSource.volume = GameSettings.SoundVolume;
        menuMusicSource.Play();
    }

    private void Start()
    {
        MissionSystem.EnsureToday();
        RefreshCoinDisplay();
        RefreshMagicRuneDisplay();
        RefreshRecordDisplay();
        RefreshStarLevelDisplay();
        MissionSystem.Changed -= HandleMissionProgressChanged;
        MissionSystem.Changed += HandleMissionProgressChanged;
        AchievementSystem.Changed -= HandleAchievementProgressChanged;
        AchievementSystem.Changed += HandleAchievementProgressChanged;
        RefreshRewardBadges();
        InitializeOptions();
        StartCoroutine(InitializeCharacterDataAsync());
    }

    private void Update()
    {
        if (Keyboard.current == null ||
            !Keyboard.current.escapeKey.wasPressedThisFrame || playRequested)
        {
            return;
        }

        if (quitConfirmationPopup != null && quitConfirmationPopup.IsVisible)
        {
            quitConfirmationPopup.Hide();
        }
        else if (missionsPanel != null && missionsPanel.IsVisible)
        {
            CloseMissions();
        }
        else if (achievementsPanel != null && achievementsPanel.IsVisible)
        {
            CloseAchievements();
        }
        else if (characterGalleryPanel != null && characterGalleryPanel.IsVisible)
        {
            CloseCharacters();
        }
        else if (optionsPanel != null && optionsPanel.activeSelf)
        {
            CloseOptions();
        }
        else if (creditsPanel != null && creditsPanel.activeSelf)
        {
            CloseCredits();
        }
        else if (shopPanel != null && shopPanel.activeSelf)
        {
            CloseShop();
        }
        else
        {
            quitConfirmationPopup?.Show();
        }
    }

    private void OnDestroy()
    {
        if (musicSlider != null)
        {
            musicSlider.onValueChanged.RemoveListener(SetSoundVolume);
        }

        if (fpsSlider != null)
        {
            fpsSlider.onValueChanged.RemoveListener(SetFpsPreference);
        }

        if (charactersButton != null)
        {
            charactersButton.onClick.RemoveListener(OpenCharacters);
        }

        if (missionsButton != null)
        {
            missionsButton.onClick.RemoveListener(OpenMissions);
        }

        if (achievementsButton != null)
        {
            achievementsButton.onClick.RemoveListener(OpenAchievements);
        }

        MissionSystem.Save(false);
        AchievementSystem.Save();
        MissionSystem.Changed -= HandleMissionProgressChanged;
        AchievementSystem.Changed -= HandleAchievementProgressChanged;
    }

    public void RefreshCoinDisplay()
    {
        if (coinText != null)
        {
            coinText.text = CoinWallet.Balance.ToString();
        }
    }

    public void RefreshWalletDisplays()
    {
        RefreshCoinDisplay();
        RefreshMagicRuneDisplay();
    }

    public void RefreshMagicRuneDisplay()
    {
        if (magicRuneText != null)
        {
            magicRuneText.SetText("{0}", MagicRuneInventory.Count);
        }
    }

    public void RefreshRecordDisplay()
    {
        if (recordText != null)
        {
            bool hasRecord = ScoreRecord.HasRecord;
            recordText.gameObject.SetActive(hasRecord);
            if (hasRecord)
            {
                recordText.text = ScoreRecord.DisplayText;
            }
        }
    }

    public void RefreshStarLevelDisplay()
    {
        if (starLevelText != null)
        {
            starLevelText.SetText("+{0}",
                DailySpeedStars.GetDisplayedCount(1));
        }
    }

    public void PlayGame()
    {
        if (playRequested)
        {
            return;
        }

        playRequested = true;
        if (menuMusicSource != null)
        {
            menuMusicSource.Stop();
        }

        StartCoroutine(PlayGameSequence());
    }

    private IEnumerator PlayGameSequence()
    {
        if (menuCharacterAnimator != null)
        {
            menuCharacterAnimator.enabled = true;

            MenuCharacterIdleDriver idleDriver =
                menuCharacter != null
                    ? menuCharacter.GetComponent<MenuCharacterIdleDriver>()
                    : null;
            idleDriver?.NotifyPlayRequested();

            // MenuKingController's Play state uses the dedicated
            // "flip and run" clip. Never swap to the gameplay controller in
            // Menu; its plain Run state belongs exclusively to Main.
            menuCharacterAnimator.applyRootMotion = false;
            menuCharacterAnimator.ResetTrigger("Play");
            menuCharacterAnimator.SetTrigger("Play");
            menuCharacterAnimator.Update(0f);

            yield return new WaitForSecondsRealtime(playAnimationLeadTime);
        }

        GameSettings.Save();
        SceneTransition.LoadScene("Main", playFadeOutDuration, mainFadeInDuration);
    }

    public void OpenOptions()
    {
        if (playRequested)
        {
            return;
        }

        PrepareSecondaryScreen(optionsPanel);
        UITransitions.ShowPanelFadeOnly(optionsPanel);
    }

    public void CloseOptions()
    {
        GameSettings.Save();
        optionsPanel.SetActive(false);
        ShowMainScreen();
    }

    public void OpenCredits()
    {
        if (playRequested)
        {
            return;
        }

        PrepareSecondaryScreen(creditsPanel);
        UITransitions.ShowPanelFadeOnly(creditsPanel);
    }

    public void CloseCredits()
    {
        creditsPanel.SetActive(false);
        ShowMainScreen();
    }

    public void OpenShop()
    {
        if (playRequested)
        {
            return;
        }

        PowerShopPanel shop = EnsurePowerShopPanel();
        shop?.RefreshDisplay();
        PrepareSecondaryScreen(shopPanel);
        UITransitions.ShowPanelFadeOnly(shopPanel);
    }

    public void CloseShop()
    {
        shopPanel.SetActive(false);
        ShowMainScreen();
    }

    public void OpenMissions()
    {
        if (playRequested)
        {
            return;
        }

        MissionsPanel panel = EnsureMissionsPanel();
        if (panel == null)
        {
            return;
        }

        PrepareSecondaryScreen(panel.gameObject);
        panel.Show();
    }

    public void CloseMissions()
    {
        if (missionsPanel == null)
        {
            return;
        }

        missionsPanel.HideImmediate();
        if (!playRequested)
        {
            RefreshMissionRewardDisplays();
            ShowMainScreen();
        }
    }

    public void OpenAchievements()
    {
        if (playRequested || achievementsPanel == null)
        {
            return;
        }

        PrepareSecondaryScreen(achievementsPanel.gameObject);
        achievementsPanel.Show();
    }

    public void CloseAchievements()
    {
        if (achievementsPanel == null)
        {
            return;
        }

        achievementsPanel.HideImmediate();
        if (!playRequested)
        {
            RefreshCoinDisplay();
            RefreshMagicRuneDisplay();
            ShowMainScreen();
        }
    }

    public void OpenCharacters()
    {
        if (playRequested)
        {
            return;
        }

        CharacterGalleryPanel gallery = EnsureCharacterGalleryPanel();
        if (gallery == null)
        {
            return;
        }

        PrepareSecondaryScreen(gallery.ScreenRoot);
        gallery.Show();
    }

    public void CloseCharacters()
    {
        if (characterGalleryPanel == null)
        {
            return;
        }

        characterGalleryPanel.HideImmediate();
        if (!playRequested)
        {
            PowerShopPanel shop = EnsurePowerShopPanel();
            shop?.RefreshDisplay();
            PrepareSecondaryScreen(shopPanel);
            UITransitions.ShowPanelFadeOnly(shopPanel);
        }
    }

    private PowerShopPanel EnsurePowerShopPanel()
    {
        if (powerShopPanel == null && shopPanel != null)
        {
            powerShopPanel = PowerShopPanel.Attach(shopPanel, powerShopSprites,
                coinText, menuPanelFont, RefreshCoinDisplay);
        }

        return powerShopPanel;
    }

    private MissionsPanel EnsureMissionsPanel()
    {
        if (menuCanvas != null)
        {
            missionsPanel = MissionsPanel.Create(menuCanvas.transform,
                GetOptionsTextTemplate(), menuPanelFont, CloseMissions,
                RefreshMissionRewardDisplays);
        }

        return missionsPanel;
    }

    private void RefreshMissionRewardDisplays()
    {
        RefreshCoinDisplay();
        RefreshMagicRuneDisplay();
        RefreshRewardBadges();
    }

    private void HandleMissionProgressChanged()
    {
        RefreshStarLevelDisplay();
        RefreshRewardBadges();
    }

    private void HandleAchievementProgressChanged()
    {
        RefreshCoinDisplay();
        RefreshMagicRuneDisplay();
        RefreshRewardBadges();
    }

    private void RefreshRewardBadges()
    {
        if (missionsRewardBadge != null)
        {
            missionsRewardBadge.gameObject.SetActive(
                MissionSystem.HasClaimableReward);
        }

        if (achievementsRewardBadge != null)
        {
            achievementsRewardBadge.gameObject.SetActive(
                AchievementSystem.HasClaimableReward);
        }
    }

    public void EnsureEditableMissionsUi()
    {
        menuCanvas = coinText != null
            ? coinText.canvas
            : GetComponentInParent<Canvas>();
        CreateMissionsButton();
        EnsureRecordText();
        MissionsPanel panel = EnsureMissionsPanel();
        if (panel != null)
        {
            panel.gameObject.SetActive(false);
        }
    }

    private CharacterGalleryPanel EnsureCharacterGalleryPanel()
    {
        EnsureCharacterData();
        if (characterGalleryPanel == null)
        {
            characterGalleryPanel = CharacterGalleryPanel.Attach(menuCanvas,
                characterDefinitions, GetOptionsTextTemplate(),
                characterButtonSprite, characterGalleryBackground,
                menuCharacterController, CloseCharacters, RefreshWalletDisplays,
                HandleCharacterSelectionChanged);
        }

        return characterGalleryPanel;
    }

    private IEnumerator InitializeCharacterDataAsync()
    {
        // Allow the menu to present a frame before loading the catalog and its
        // referenced character models on slower storage.
        yield return null;
        if (characterDataInitialized)
        {
            yield break;
        }

        ResourceRequest catalogRequest =
            Resources.LoadAsync<CharacterCatalog>("CharacterCatalog");
        yield return catalogRequest;
        InitializeCharacterData(catalogRequest.asset as CharacterCatalog);
    }

    private void EnsureCharacterData()
    {
        if (!characterDataInitialized)
        {
            InitializeCharacterData(
                Resources.Load<CharacterCatalog>("CharacterCatalog"));
        }
    }

    private void InitializeCharacterData(CharacterCatalog characterCatalog)
    {
        if (characterDataInitialized)
        {
            return;
        }
        
        CharacterProgress.ProcessDeprecatedCharacters(characterCatalog);

        characterDataInitialized = true;
        if (characterCatalog != null)
        {
            characterButtonSprite = characterButtonSprite != null
                ? characterButtonSprite
                : characterCatalog.ButtonSprite;
            characterGalleryBackground = characterGalleryBackground != null
                ? characterGalleryBackground
                : characterCatalog.BackgroundSprite;
        }

        characterDefinitions = ResolveCharacterDefinitions(characterCatalog);
        CharacterDefinition savedCharacter =
            CharacterProgress.GetSelected(characterDefinitions);
        if (savedCharacter != null && !ApplyMenuCharacter(savedCharacter))
        {
            CharacterProgress.Unselect(savedCharacter);
        }
        else if (savedCharacter == null)
        {
            EnsureMenuIdleDriver(menuCharacter, menuCharacterAnimator);
        }
    }

    public void QuitGame()
    {
        GameSettings.Save();
        MissionSystem.Save();
        Application.Quit();
    }

    public void SetSoundVolume(float volume)
    {
        GameSettings.SetSoundVolume(volume);

        if (menuMusicSource != null)
        {
            menuMusicSource.volume = GameSettings.SoundVolume;
        }
    }

    public void SetFpsPreference(float preference)
    {
        GameSettings.SetFpsPreference(preference);
        if (fpsSlider != null)
        {
            fpsSlider.SetValueWithoutNotify(GameSettings.FpsPreference);
        }
    }

    private void InitializeOptions()
    {
        GameSettings.SetSoundVolume(GameSettings.SoundVolume);

        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(GameSettings.SoundVolume);
            musicSlider.onValueChanged.AddListener(SetSoundVolume);
        }

        if (fpsSlider != null)
        {
            fpsSlider.SetValueWithoutNotify(GameSettings.FpsPreference);
            fpsSlider.onValueChanged.AddListener(SetFpsPreference);
        }
    }

    private void InitializeAspectFillBackgrounds()
    {
        if (aspectFillBackgrounds == null)
        {
            return;
        }

        foreach (Image sourceImage in aspectFillBackgrounds)
        {
            CreateAspectFillArtwork(sourceImage);
        }
    }

    private static void CreateAspectFillArtwork(Image sourceImage)
    {
        if (sourceImage == null || sourceImage.sprite == null ||
            sourceImage.transform.Find("Aspect Fill Artwork") != null)
        {
            return;
        }

        Sprite sourceSprite = sourceImage.sprite;
        Color sourceColor = sourceImage.color;

        GameObject artworkObject = new GameObject("Aspect Fill Artwork",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(AspectRatioFitter));
        artworkObject.layer = sourceImage.gameObject.layer;
        artworkObject.transform.SetParent(sourceImage.transform, false);
        artworkObject.transform.SetAsFirstSibling();

        RectTransform artworkRect = artworkObject.GetComponent<RectTransform>();
        artworkRect.anchorMin = new Vector2(0.5f, 0.5f);
        artworkRect.anchorMax = new Vector2(0.5f, 0.5f);
        artworkRect.pivot = new Vector2(0.5f, 0.5f);
        artworkRect.anchoredPosition = Vector2.zero;

        Image artworkImage = artworkObject.GetComponent<Image>();
        artworkImage.sprite = sourceSprite;
        artworkImage.color = sourceColor;
        artworkImage.material = sourceImage.material;
        artworkImage.type = Image.Type.Simple;
        artworkImage.raycastTarget = false;

        AspectRatioFitter fitter = artworkObject.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = sourceSprite.rect.width / sourceSprite.rect.height;

        sourceImage.sprite = null;
        sourceImage.color = Color.clear;
    }

    private void SetMenuCharacterVisible(bool isVisible)
    {
        menuCharacterVisible = isVisible;
        if (menuCharacter != null)
        {
            menuCharacter.SetActive(isVisible);
        }

        if (defaultMenuCharacter != null && defaultMenuCharacter != menuCharacter)
        {
            defaultMenuCharacter.SetActive(false);
        }
    }

    private void HandleCharacterSelectionChanged(CharacterDefinition character)
    {
        if (!ApplyMenuCharacter(character) && character != null)
        {
            CharacterProgress.Unselect(character);
        }

        RefreshCoinDisplay();
    }

    private bool ApplyMenuCharacter(CharacterDefinition character)
    {
        if (defaultMenuCharacter == null)
        {
            return false;
        }

        if (selectedMenuCharacterInstance != null)
        {
            selectedMenuCharacterInstance.SetActive(false);
            Destroy(selectedMenuCharacterInstance);
            selectedMenuCharacterInstance = null;
        }

        // Keep a permanent, free fallback in the scene. Purchasing never
        // destroys it, and UNSELECT returns to it without a reload.
        defaultMenuCharacter.SetActive(true);
        menuCharacter = defaultMenuCharacter;
        menuCharacterAnimator = defaultMenuCharacterAnimator;

        if (character != null && CharacterVisualLoader.TryCreateReplacement(
                defaultMenuCharacter, character, menuCharacterController,
                out GameObject replacement, out Animator replacementAnimator))
        {
            selectedMenuCharacterInstance = replacement;
            menuCharacter = replacement;
            menuCharacterAnimator = replacementAnimator;
            EnsureMenuIdleDriver(menuCharacter, menuCharacterAnimator);
            SetMenuCharacterVisible(menuCharacterVisible);
            return true;
        }

        EnsureMenuIdleDriver(menuCharacter, menuCharacterAnimator);
        SetMenuCharacterVisible(menuCharacterVisible);
        return character == null;
    }

    private static void EnsureMenuIdleDriver(GameObject characterRoot,
        Animator animator)
    {
        if (characterRoot == null)
        {
            return;
        }

        MenuCharacterIdleDriver driver =
            characterRoot.GetComponent<MenuCharacterIdleDriver>();
        if (driver == null)
        {
            driver = characterRoot.AddComponent<MenuCharacterIdleDriver>();
        }

        driver.Bind(animator);
    }

    private RuntimeAnimatorController ResolveMenuIdleController(
        Animator sourceAnimator)
    {
        if (IsMenuIdleController(menuIdleController))
        {
            return GetBaseAnimatorController(menuIdleController);
        }

        if (IsMenuIdleController(sourceAnimator != null
                ? sourceAnimator.runtimeAnimatorController
                : null))
        {
            return GetBaseAnimatorController(
                sourceAnimator.runtimeAnimatorController);
        }

        Animator[] animators =
            FindObjectsByType<Animator>(FindObjectsInactive.Exclude);
        foreach (Animator animator in animators)
        {
            if (IsMenuIdleController(animator.runtimeAnimatorController))
            {
                return GetBaseAnimatorController(
                    animator.runtimeAnimatorController);
            }
        }

        Debug.LogWarning("Menu idle controller was not found. " +
            "Assign MenuKingController on MainMenu.menuIdleController.");
        return sourceAnimator != null
            ? sourceAnimator.runtimeAnimatorController
            : null;
    }

    private static bool IsMenuIdleController(RuntimeAnimatorController controller)
    {
        RuntimeAnimatorController root = GetBaseAnimatorController(controller);
        return root != null && root.name == "MenuKingController";
    }

    private static RuntimeAnimatorController GetBaseAnimatorController(
        RuntimeAnimatorController controller)
    {
        while (controller is AnimatorOverrideController overrideController)
        {
            controller = overrideController.runtimeAnimatorController;
        }

        return controller;
    }

    private void CreateCharactersButton()
    {
        if (shopPanel == null)
        {
            return;
        }

        Transform existing = shopPanel.transform.Find("CharactersButton");
        if (existing != null)
        {
            charactersButton = existing.GetComponent<Button>();
        }
        else
        {
            GameObject buttonObject = new GameObject("CharactersButton",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(Button));
            buttonObject.layer = shopPanel.layer;
            buttonObject.transform.SetParent(shopPanel.transform, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0f);
            buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 0f);
            buttonRect.anchoredPosition = new Vector2(0f, 315f);
            buttonRect.sizeDelta = new Vector2(600f, 225f);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.sprite = charactersMenuButtonSprite;
            buttonImage.color = charactersMenuButtonSprite != null
                ? Color.white
                : new Color(0.16f, 0.07f, 0.24f, 1f);
            buttonImage.preserveAspect = true;
            buttonImage.raycastTarget = true;

            charactersButton = buttonObject.GetComponent<Button>();
            charactersButton.targetGraphic = buttonImage;
        }

        if (charactersButton != null)
        {
            charactersButton.onClick.RemoveListener(OpenCharacters);
            charactersButton.onClick.AddListener(OpenCharacters);
        }
    }

    private void CreateMissionsButton()
    {
        if (menuCanvas == null)
        {
            return;
        }

        Sprite buttonSprite = Resources.Load<Sprite>("UIButtons/Missions");
        if (missionsButton == null)
        {
            Transform existing = menuCanvas.transform.Find("MissionsButton");
            if (existing != null)
            {
                missionsButton = existing.GetComponent<Button>();
            }
            else
            {
            GameObject buttonObject = new GameObject("MissionsButton",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(Outline), typeof(Button));
            buttonObject.layer = menuCanvas.gameObject.layer;
            buttonObject.transform.SetParent(menuCanvas.transform, false);

            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(30f,
                buttonSprite != null ? -430f : -385f);
            rect.sizeDelta = buttonSprite != null
                ? new Vector2(500f, 188f)
                : new Vector2(500f, 105f);

            Image image = buttonObject.GetComponent<Image>();
            image.sprite = buttonSprite;
            image.color = buttonSprite != null
                ? Color.white
                : new Color(0.18f, 0.075f, 0.27f, 0.98f);
            image.preserveAspect = buttonSprite != null;
            image.raycastTarget = true;

            Outline outline = buttonObject.GetComponent<Outline>();
            outline.effectColor = new Color(1f, 0.72f, 0.18f, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);
            outline.enabled = buttonSprite == null;

            missionsButton = buttonObject.GetComponent<Button>();
            missionsButton.targetGraphic = image;
            missionsButton.navigation = new Navigation { mode = Navigation.Mode.None };

            if (buttonSprite == null)
            {
                GameObject textObject = new GameObject("MissionsButtonText",
                    typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(TextMeshProUGUI));
                textObject.layer = buttonObject.layer;
                textObject.transform.SetParent(buttonObject.transform, false);
                RectTransform textRect = textObject.GetComponent<RectTransform>();
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = new Vector2(10f, 4f);
                textRect.offsetMax = new Vector2(-10f, -4f);

                TMP_Text label = textObject.GetComponent<TMP_Text>();
                label.text = "MISSIONS";
                label.fontSize = 52f;
                label.enableAutoSizing = true;
                label.fontSizeMin = 24f;
                label.fontSizeMax = 52f;
                label.alignment = TextAlignmentOptions.Center;
                label.color = Color.white;
                label.raycastTarget = false;

                TMP_Text template = GetOptionsTextTemplate();
                if (template != null)
                {
                    label.font = template.font;
                    label.fontSharedMaterial = template.fontSharedMaterial;
                }
            }
            }
        }

        if (missionsButton != null)
        {
            missionsButton.onClick.RemoveListener(OpenMissions);
            missionsButton.onClick.AddListener(OpenMissions);
        }
    }

    private void EnsureRecordText()
    {
        if (menuCanvas == null)
        {
            return;
        }

        if (recordText == null)
        {
            Transform existing = menuCanvas.transform.Find("RecordText");
            if (existing != null)
            {
                recordText = existing.GetComponent<TMP_Text>();
            }
        }

        if (recordText == null)
        {
            GameObject textObject = new GameObject("RecordText",
                typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            textObject.layer = menuCanvas.gameObject.layer;
            textObject.transform.SetParent(menuCanvas.transform, false);

            recordText = textObject.GetComponent<TMP_Text>();
            
            // Only apply default layout if we had to create it from scratch
            RectTransform rect = recordText.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -45f);
            rect.sizeDelta = new Vector2(620f, 90f);

            recordText.fontSize = 42f;
            recordText.enableAutoSizing = true;
            recordText.fontSizeMin = 22f;
            recordText.fontSizeMax = 42f;
            recordText.alignment = TextAlignmentOptions.Center;
            recordText.color = new Color(1f, 0.82f, 0.25f, 1f);
            recordText.raycastTarget = false;

            TMP_Text template = GetOptionsTextTemplate();
            if (template != null)
            {
                recordText.font = template.font;
                recordText.fontSharedMaterial = recordTextMaterial != null
                    ? recordTextMaterial
                    : template.fontSharedMaterial;
            }
        }

        RefreshRecordDisplay();
    }

    private TMP_Text GetOptionsTextTemplate()
    {
        return optionsPanel != null
            ? optionsPanel.GetComponentInChildren<TMP_Text>(true)
            : coinText;
    }

    private CharacterDefinition[] ResolveCharacterDefinitions(CharacterCatalog catalog)
    {
        if (catalog != null && catalog.Characters != null &&
            catalog.Characters.Length > 0)
        {
            return catalog.Characters;
        }

        if (characterModels != null && characterModels.Length > 0)
        {
            CharacterDefinition[] fallback =
                new CharacterDefinition[characterModels.Length];
            for (int i = 0; i < characterModels.Length; i++)
            {
                GameObject model = characterModels[i];
                if (model == null)
                {
                    continue;
                }

                string id = model.name.Trim().ToLowerInvariant()
                    .Replace(' ', '_');
                fallback[i] = new CharacterDefinition(id, model.name, model, 1);
            }

            return fallback;
        }

        return System.Array.Empty<CharacterDefinition>();
    }

    private static Sprite GetPanelArtworkSprite(GameObject panel)
    {
        if (panel == null)
        {
            return null;
        }

        Transform artwork = panel.transform.Find("Aspect Fill Artwork");
        Image artworkImage = artwork != null ? artwork.GetComponent<Image>() : null;
        if (artworkImage != null && artworkImage.sprite != null)
        {
            return artworkImage.sprite;
        }

        Image panelImage = panel.GetComponent<Image>();
        return panelImage != null ? panelImage.sprite : null;
    }

    private void HandleQuitPopupVisibilityChanged(bool isVisible)
    {
        if (isVisible)
        {
            PrepareSecondaryScreen(quitConfirmationPopup.gameObject);
            return;
        }

        bool anotherPanelIsOpen =
            (optionsPanel != null && optionsPanel.activeSelf) ||
            (creditsPanel != null && creditsPanel.activeSelf) ||
            (shopPanel != null && shopPanel.activeSelf) ||
            (missionsPanel != null && missionsPanel.IsVisible) ||
            (achievementsPanel != null && achievementsPanel.IsVisible) ||
            (characterGalleryPanel != null && characterGalleryPanel.IsVisible);
        if (!anotherPanelIsOpen)
        {
            ShowMainScreen();
        }
    }

    private void CaptureMainScreenObjects()
    {
        mainScreenObjects.Clear();
        if (menuCanvas == null)
        {
            return;
        }

        Transform canvasTransform = menuCanvas.transform;
        for (int i = 0; i < canvasTransform.childCount; i++)
        {
            GameObject child = canvasTransform.GetChild(i).gameObject;
            if (!child.activeSelf || IsSecondaryScreenRoot(child))
            {
                continue;
            }

            mainScreenObjects.Add(child);
        }
    }

    private bool IsSecondaryScreenRoot(GameObject candidate)
    {
        return candidate == optionsPanel || candidate == creditsPanel ||
            candidate == shopPanel ||
            (missionsPanel != null && candidate == missionsPanel.gameObject) ||
            (achievementsPanel != null &&
                candidate == achievementsPanel.gameObject) ||
            (characterGalleryPanel != null &&
                candidate == characterGalleryPanel.ScreenRoot) ||
            (quitConfirmationPopup != null &&
                candidate == quitConfirmationPopup.gameObject);
    }

    private void SetMainScreenVisible(bool visible)
    {
        mainScreenVisible = visible;
        for (int i = 0; i < mainScreenObjects.Count; i++)
        {
            if (mainScreenObjects[i] != null)
            {
                mainScreenObjects[i].SetActive(visible);
            }
        }

        // RecordText starts inactive in the scene and therefore is not part of
        // the initially-active main-screen list. Still isolate it from every
        // sub-screen, and reveal it only after a genuine scored run.
        if (recordText != null)
        {
            recordText.gameObject.SetActive(visible && ScoreRecord.HasRecord);
        }
    }

    private void PrepareSecondaryScreen(GameObject screenToKeep)
    {
        SetMainScreenVisible(false);
        SetMenuCharacterVisible(false);

        SetScreenInactiveUnlessKept(optionsPanel, screenToKeep);
        SetScreenInactiveUnlessKept(creditsPanel, screenToKeep);
        SetScreenInactiveUnlessKept(shopPanel, screenToKeep);

        if (missionsPanel != null && missionsPanel.gameObject != screenToKeep)
        {
            missionsPanel.HideImmediate();
        }

        if (achievementsPanel != null &&
            achievementsPanel.gameObject != screenToKeep)
        {
            achievementsPanel.HideImmediate();
        }

        if (characterGalleryPanel != null &&
            characterGalleryPanel.ScreenRoot != screenToKeep)
        {
            characterGalleryPanel.HideImmediate();
        }

        if (quitConfirmationPopup != null &&
            quitConfirmationPopup.gameObject != screenToKeep &&
            quitConfirmationPopup.IsVisible)
        {
            quitConfirmationPopup.HideImmediate();
        }
    }

    private void ShowMainScreen()
    {
        SetScreenInactiveUnlessKept(optionsPanel, null);
        SetScreenInactiveUnlessKept(creditsPanel, null);
        SetScreenInactiveUnlessKept(shopPanel, null);
        missionsPanel?.HideImmediate();
        achievementsPanel?.HideImmediate();
        characterGalleryPanel?.HideImmediate();
        SetMainScreenVisible(true);
        SetMenuCharacterVisible(true);
    }

    private static void SetScreenInactiveUnlessKept(GameObject screen,
        GameObject screenToKeep)
    {
        if (screen != null && screen != screenToKeep)
        {
            screen.SetActive(false);
        }
    }

    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
        {
            GameSettings.Save();
            MissionSystem.Save();
            AchievementSystem.Save();
        }
    }
}
