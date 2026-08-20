using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    public enum GameOverReason
    {
        TimeUp,
        Rock,
        Fence
    }

    public static GameManager Instance { get; private set; }
    public CharacterPower ActiveCharacterPower { get; private set; }

    [SerializeField] PlayerContoller playerContoller;
    [SerializeField] ScoreManager scoreManager;
    [SerializeField] TMP_Text timeText;
    [SerializeField] TMP_Text countdownText;
    [SerializeField] TMP_Text gamoverText;
    [SerializeField] TMP_Text gameOverScoreText;
    [SerializeField] TMP_Text gameOverCoinText;
    [SerializeField] TMP_Text gameOverReasonText;
    [SerializeField] TMP_Text powerActivatedText;
    [SerializeField, Min(0f)] float powerTextDisplayDuration = 15f;
    [SerializeField] Button gameOverMenuButton;
    [SerializeField] GameObject readyBackground;
    [SerializeField] GameObject gameOverBackground;
    [SerializeField] AudioSource musicSource;
    [SerializeField] LevelGenerator levelGenerator;
    [Header("Pause Menu")]
    [SerializeField] GameObject pausePanel;
    [SerializeField] Button pauseButton;
    [SerializeField] Button resumeButton;
    [SerializeField] Button pauseOptionsButton;
    [SerializeField] Button pauseMenuButton;
    [SerializeField] Button pauseRestartButton;
    [SerializeField] TMP_Text pauseCoinText;
    [SerializeField] TMP_Text starLevelText;
    [SerializeField] TMP_FontAsset missionPanelFont;

    [SerializeField] float startTime = 25f;

    [Header("Rock Game Over")]
    [SerializeField, Min(0)] int rockGameOverRevealFrame = 70;
    [SerializeField, Min(1f)] float rockAnimationFrameRate = 30f;
    [SerializeField, Min(0.05f)] float rockGameOverFadeDuration = 0.55f;

    [Header("Fence Game Over")]
    [SerializeField, Min(0.05f)] float fenceFallFlatRevealDelay = 2.55f;
    [SerializeField, Min(0.05f)] float fenceGameOverFadeDuration = 0.55f;

    [Header("Magic Rune Respawn")]
    [SerializeField] RespawnPopup respawnPopup;
    [SerializeField, Min(0.1f)] float respawnTimeBonus = 10f;
    [SerializeField, Min(0f)] float respawnFlashDuration = 5f;

    float timeLeft;
    bool gameover = false;
    int revivesUsed = 0;
    bool gameStarted = false;
    
    public int RevivesUsed => revivesUsed;
    public bool GameStarted => gameStarted;
    bool isPaused = false;
    bool resumeCountdownRunning = false;
    int displayedTimeTenths = -1;
    RectTransform timeIcon;
    PauseOptionsPanel pauseOptionsPanel;
    [SerializeField] MissionsPanel missionsPanel;
    [SerializeField] Button pauseMissionsButton;
    [SerializeField] Button gameOverRetryButton;
    PowerUpManager powerUpManager;
    Coroutine rockGameOverRoutine;
    float activeRunSeconds;
    string activeCharacterName;
    float missionProgressUpdateTimer;
    int reportedRunSeconds;
    bool missionRunCommitted;
    int displayedStarLevel = -1;
    int successfulRespawns;
    bool awaitingRespawnChoice;
    GameOverReason pendingGameOverReason;
    readonly List<GameObject> gameplayScreenObjects = new List<GameObject>();

    void Awake()
    {
        Instance = this;
        timeLeft = startTime;
        timeIcon = UIEmojiIcon.Create(timeText, "UIIcons/hourglass");

        if (powerActivatedText != null)
        {
            powerActivatedText.gameObject.SetActive(false);
        }

        if (scoreManager == null)
        {
            scoreManager = FindAnyObjectByType<ScoreManager>();
        }

        if (levelGenerator == null)
        {
            levelGenerator = FindAnyObjectByType<LevelGenerator>();
        }

        // Load the tiny catalog during scene setup so the first pickup never
        // pays the JSON/resource-loading cost during active play.
        MissionSystem.EnsureToday();

        Transform powerHudParent = pausePanel != null
            ? pausePanel.transform.parent
            : transform;
        powerUpManager = new PowerUpManager(playerContoller.transform,
            powerHudParent, levelGenerator);

        FindGameOverUI();
        EnsureGameOverMenuButtonReady();

        if (pauseButton != null)
        {
            pauseButton.onClick.AddListener(PauseGame);
        }

        if (resumeButton != null)
        {
            resumeButton.onClick.AddListener(ResumeGame);
        }

        if (pauseOptionsButton != null)
        {
            pauseOptionsButton.onClick.AddListener(OpenPauseOptions);
        }

        if (pauseMenuButton != null)
        {
            pauseMenuButton.onClick.AddListener(AbandonRunToMenu);
        }

        if (pauseRestartButton != null)
        {
            pauseRestartButton.onClick.AddListener(RestartRun);
        }

        Sprite retryButtonSprite = Resources.Load<Sprite>("UIButtons/Retry");
        CreateGameOverRetryButton(retryButtonSprite);
        CreatePauseMissionsButton();
        respawnPopup?.Initialize(RespawnAfterDeath, GiveUpAfterDeath);
        CaptureGameplayScreenObjects();
    }

    void OnDestroy()
    {
        if (gameOverMenuButton != null)
        {
            gameOverMenuButton.onClick.RemoveListener(ReturnToMenu);
        }

        if (pauseButton != null)
        {
            pauseButton.onClick.RemoveListener(PauseGame);
        }

        if (resumeButton != null)
        {
            resumeButton.onClick.RemoveListener(ResumeGame);
        }

        if (pauseOptionsButton != null)
        {
            pauseOptionsButton.onClick.RemoveListener(OpenPauseOptions);
        }

        if (pauseMenuButton != null)
        {
            pauseMenuButton.onClick.RemoveListener(AbandonRunToMenu);
        }

        if (pauseRestartButton != null)
        {
            pauseRestartButton.onClick.RemoveListener(RestartRun);
        }

        if (pauseMissionsButton != null)
        {
            pauseMissionsButton.onClick.RemoveListener(OpenPauseMissions);
        }

        if (gameOverRetryButton != null)
        {
            gameOverRetryButton.onClick.RemoveListener(RetryAfterGameOver);
        }

        respawnPopup?.Dispose();

        MissionSystem.Save(false);

        AudioListener.pause = false;
        Time.timeScale = 1f;

        if (Instance == this)
        {
            Instance = null;
        }

        powerUpManager?.Dispose();
    }

    void Start()
    {
        Instance = this;

        CharacterCatalog catalog = Resources.Load<CharacterCatalog>("CharacterCatalog");
        if (catalog != null)
        {
            CharacterProgress.ProcessDeprecatedCharacters(catalog);
            CharacterDefinition saved = CharacterProgress.GetSelected(catalog.Characters);
            if (saved != null)
            {
                ActiveCharacterPower = saved.Power;
                if (ActiveCharacterPower != CharacterPower.None)
                {
                    activeCharacterName = saved.DisplayName;
                }
            }
        }

        Time.timeScale = 0f;
        playerContoller.enabled = false;
        playerContoller.PrepareRunningPresentation();
        musicSource.volume = GameSettings.SoundVolume;
        musicSource.Play();
        SetGameOverVisible(false);
        respawnPopup?.HideImmediate();
        SetPauseVisible(false);
        SetPauseButtonVisible(false);
        UpdateTimeDisplay(true);

        SetCountdownVisible(false);
        StartCoroutine(StartGameAfterTransition());
    }

    System.Collections.IEnumerator StartGameAfterTransition()
    {
        while (SceneTransition.IsTransitioning)
        {
            yield return null;
        }
        StartGame();
    }

    public void StartTime(float time)
    {
        if (gameover)
        {
            return;
        }

        timeLeft += time;
    }
    public int GetReviveCost()
    {
        if (ActiveCharacterPower == CharacterPower.FreeRespawn && revivesUsed == 0)
        {
            return 0;
        }
        return Mathf.Max(1, revivesUsed);
    }
    public float TimeLeft
    {
        get { return timeLeft; }
    }
    public bool GameOver
    {
        get { return gameover; }
        set { gameover = value; }
    }
    void Update()
    {
        RefreshStarLevelDisplay();

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            HandleBackRequest();
        }

        if (gameover || !gameStarted)
        {
            return;
        }

        powerUpManager.Tick();

        activeRunSeconds += Time.deltaTime;
        missionProgressUpdateTimer += Time.deltaTime;
        if (missionProgressUpdateTimer >= 1f)
        {
            missionProgressUpdateTimer = 0f;
            ReportCurrentRunMissionProgress();
        }

        timeLeft = Mathf.Max(timeLeft - Time.deltaTime, 0f);
        UpdateTimeDisplay();

        if (timeLeft <= 0f)
        {
            PlayerGameOver(GameOverReason.TimeUp);
        }
    }

    void UpdateTimeDisplay(bool force = false)
    {
        if (timeText == null)
        {
            return;
        }

        int timeTenths = Mathf.RoundToInt(timeLeft * 10f);
        if (!force && timeTenths == displayedTimeTenths)
        {
            return;
        }

        displayedTimeTenths = timeTenths;
        timeText.SetText("{0:0.0}", timeTenths * 0.1f);
        UIEmojiIcon.Position(timeText, timeIcon);
    }

    void HandleBackRequest()
    {
        if (resumeCountdownRunning)
        {
            return;
        }

        if (gameover)
        {
            if (awaitingRespawnChoice)
            {
                GiveUpAfterDeath();
            }
            else
            {
                ReturnToMenu();
            }
            return;
        }

        if (missionsPanel != null && missionsPanel.IsVisible)
        {
            ClosePauseMissions();
            return;
        }

        if (pauseOptionsPanel != null && pauseOptionsPanel.gameObject.activeSelf)
        {
            ClosePauseOptions();
            return;
        }

        if (!isPaused && gameStarted)
        {
            PauseGame();
            return;
        }

        if (isPaused)
        {
            ResumeGame();
        }
    }

    public void PlayerGameOver()
    {
        PlayerGameOver(GameOverReason.TimeUp);
    }

    public void PlayerGameOver(GameOverReason reason)
    {
        if (gameover)
        {
            return;
        }

        gameover = true;
        playerContoller.GetComponent<PlayerCollisionHandler>()?
            .ResetFenceHitSequence();
        gameStarted = false;
        isPaused = false;
        resumeCountdownRunning = false;
        AudioListener.pause = false;
        playerContoller.enabled = false;
        SetGameplayScreenVisible(false);
        SetPauseButtonVisible(false);
        SetPauseVisible(false);
        SetPauseOptionsVisible(false);
        SetPauseMissionsVisible(false);
        pendingGameOverReason = reason;
        awaitingRespawnChoice = false;
        respawnPopup?.HideImmediate();

        bool playDeathReaction = false;
        float revealDelay = 0f;
        float outcomeFade = 0.4f;
        if (reason == GameOverReason.Rock &&
            playerContoller.PlayRockStumble())
        {
            playDeathReaction = true;
            revealDelay = rockGameOverRevealFrame /
                Mathf.Max(1f, rockAnimationFrameRate);
            outcomeFade = rockGameOverFadeDuration;
        }
        else if (reason == GameOverReason.Fence &&
            playerContoller.PlayRockStumble())
        {
            playDeathReaction = true;
            revealDelay = fenceFallFlatRevealDelay;
            outcomeFade = fenceGameOverFadeDuration;
        }

        Time.timeScale = 0f;

        if (playDeathReaction)
        {
            rockGameOverRoutine = StartCoroutine(
                ShowDeathOutcomeAfterReaction(reason, revealDelay, outcomeFade));
        }
        else
        {
            PresentDeathOutcome(reason);
        }
    }

    IEnumerator ShowDeathOutcomeAfterReaction(GameOverReason reason,
        float revealDelay, float gameOverFadeDuration)
    {
        if (revealDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(revealDelay);
        }

        rockGameOverRoutine = null;
        PresentDeathOutcome(reason, gameOverFadeDuration);
    }

    Coroutine respawnTimeoutRoutine;

    void PresentDeathOutcome(GameOverReason reason,
        float gameOverFadeDuration = 0.4f)
    {
        int requiredRunes = GetReviveCost();
        if (respawnPopup != null &&
            MagicRuneInventory.CanAfford(requiredRunes))
        {
            awaitingRespawnChoice = true;
            playerContoller?.PlayDeathIdle();
            respawnPopup.Show(requiredRunes, MagicRuneInventory.Count);
            
            if (respawnTimeoutRoutine != null) StopCoroutine(respawnTimeoutRoutine);
            respawnTimeoutRoutine = StartCoroutine(RespawnTimeoutTimer());
            return;
        }

        FinalizeGameOver(reason, gameOverFadeDuration);
    }

    System.Collections.IEnumerator RespawnTimeoutTimer()
    {
        yield return new WaitForSecondsRealtime(10f);
        if (awaitingRespawnChoice)
        {
            GiveUpAfterDeath();
        }
    }

    void RespawnAfterDeath()
    {
        if (!gameover || !awaitingRespawnChoice)
        {
            return;
        }

        int requiredRunes = GetReviveCost();
        if (!MagicRuneInventory.TrySpend(requiredRunes))
        {
            FinalizeGameOver(pendingGameOverReason);
            return;
        }

        revivesUsed++;
        successfulRespawns++;
        awaitingRespawnChoice = false;
        respawnPopup.HideImmediate();
        timeLeft += respawnTimeBonus;
        UpdateTimeDisplay(true);
        gameover = false;
        gameStarted = true;
        isPaused = false;

        AudioClip runeSound = Resources.Load<AudioClip>("magicrune");
        if (runeSound != null)
        {
            PickupSoundPlayer.Play(runeSound, 1f);
        }

        playerContoller.ResetAfterRespawn();
        playerContoller.enabled = true;
        powerUpManager.ActivateRespawnProtection(respawnFlashDuration);
        SetGameplayScreenVisible(true);
        powerUpManager.SetHudVisible(true);
        SetPauseButtonVisible(true);
        Time.timeScale = 1f;
    }

    void GiveUpAfterDeath()
    {
        if (!gameover || !awaitingRespawnChoice)
        {
            return;
        }

        FinalizeGameOver(pendingGameOverReason);
    }

    void FinalizeGameOver(GameOverReason reason, float fadeDuration = 0.4f)
    {
        awaitingRespawnChoice = false;
        if (rockGameOverRoutine != null)
        {
            StopCoroutine(rockGameOverRoutine);
            rockGameOverRoutine = null;
        }

        respawnPopup?.HideImmediate();
        UpdateGameOverReason(reason);
        scoreManager?.CommitRunCoins();
        SubmitRunScoreRecord();
        CommitRunMissionProgress();
        CoinWallet.Save();
        musicSource.Stop();
        powerUpManager.StopAllPowers();
        RevealGameOver(fadeDuration);
    }

    void RevealGameOver(float fadeDuration = 0.4f)
    {
        respawnPopup?.HideImmediate();
        if (gameOverBackground != null)
        {
            gameOverBackground.transform.SetAsLastSibling();
        }

        EnsureGameOverMenuButtonReady();
        UpdateGameOverResults();
        SetGameOverVisible(true, fadeDuration);
    }

    void EnsureGameOverMenuButtonReady()
    {
        if (gameOverMenuButton == null)
        {
            return;
        }

        gameOverMenuButton.enabled = true;
        gameOverMenuButton.interactable = true;
        if (gameOverMenuButton.targetGraphic != null)
        {
            gameOverMenuButton.targetGraphic.enabled = true;
            gameOverMenuButton.targetGraphic.raycastTarget = true;
        }

        // Always re-bind at runtime so a disabled/misconfigured scene Button
        // cannot leave Menu dead on Game Over.
        gameOverMenuButton.onClick.RemoveListener(ReturnToMenu);
        gameOverMenuButton.onClick.AddListener(ReturnToMenu);
    }

    void UpdateGameOverReason(GameOverReason reason)
    {
        if (gameOverReasonText == null)
        {
            return;
        }

        gameOverReasonText.text = reason switch
        {
            GameOverReason.Rock => "Crashed by Rock",
            GameOverReason.Fence => "Hit the Fence Three Times",
            _ => "You were little Late"
        };
    }

    public void ReturnToMenu()
    {
        AudioListener.pause = false;
        CommitRunMissionProgress();
        SubmitRunScoreRecord();
        CoinWallet.Save();
        SceneTransition.LoadScene("Menu");
    }

    public void PauseGame()
    {
        if (gameover || !gameStarted || isPaused || resumeCountdownRunning)
        {
            return;
        }

        isPaused = true;
        ReportCurrentRunMissionProgress();
        gameStarted = false;
        playerContoller.enabled = false;
        powerUpManager.SetHudVisible(false);
        SetGameplayScreenVisible(false);
        SetPauseButtonVisible(false);
        UpdatePauseCoinText();
        SetPauseVisible(true);
        AudioListener.pause = true;
        Time.timeScale = 0f;
    }

    public void ResumeGame()
    {
        if (gameover || !isPaused || resumeCountdownRunning)
        {
            return;
        }

        SetPauseVisible(false);
        SetPauseOptionsVisible(false);
        SetPauseMissionsVisible(false);
        resumeCountdownRunning = true;
        StartCoroutine(ResumeCountdown());
    }

    public void OpenPauseOptions()
    {
        if (!isPaused || gameover)
        {
            return;
        }

        if (pauseOptionsPanel == null)
        {
            pauseOptionsPanel = PauseOptionsPanel.Create(
                pausePanel.transform.parent, countdownText, musicSource, ClosePauseOptions);
        }

        SetPauseVisible(false);
        SetPauseOptionsVisible(true);
    }

    public void ClosePauseOptions()
    {
        if (!isPaused || gameover)
        {
            return;
        }

        SetPauseOptionsVisible(false);
        UpdatePauseCoinText();
        SetPauseVisible(true);
        GameSettings.Save();
    }

    public void OpenPauseMissions()
    {
        if (!isPaused || gameover)
        {
            return;
        }

        Transform panelParent = pausePanel != null
            ? pausePanel.transform.parent
            : transform;
        missionsPanel = MissionsPanel.Create(panelParent, countdownText,
            missionPanelFont, ClosePauseMissions, UpdatePauseCoinText);

        if (missionsPanel == null)
        {
            return;
        }

        ReportCurrentRunMissionProgress();
        SetPauseVisible(false);
        SetPauseOptionsVisible(false);
        missionsPanel.Show();
    }

    public void ClosePauseMissions()
    {
        if (!isPaused || gameover)
        {
            return;
        }

        SetPauseMissionsVisible(false);
        UpdatePauseCoinText();
        SetPauseVisible(true);
    }

    public void AbandonRunToMenu()
    {
        if (gameover || !isPaused)
        {
            return;
        }

        CommitRunMissionProgress();
        SubmitRunScoreRecord();
        CoinWallet.Save();
        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneTransition.LoadScene("Menu");
    }

    public void RestartRun()
    {
        if (gameover || !isPaused)
        {
            return;
        }

        CommitRunMissionProgress();
        SubmitRunScoreRecord();
        CoinWallet.Save();
        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneTransition.LoadScene("Main");
    }

    public void RetryAfterGameOver()
    {
        if (!gameover)
        {
            return;
        }

        AudioListener.pause = false;
        CoinWallet.Save();
        Time.timeScale = 1f;
        SceneTransition.LoadScene("Main");
    }

    IEnumerator ResumeCountdown()
    {
        SetCountdownVisible(true);
        countdownText.text = "3";
        yield return new WaitForSecondsRealtime(1f);
        countdownText.text = "2";
        yield return new WaitForSecondsRealtime(1f);
        countdownText.text = "1";
        yield return new WaitForSecondsRealtime(1f);
        countdownText.text = "GO!";
        yield return new WaitForSecondsRealtime(.5f);

        SetCountdownVisible(false);
        AudioListener.pause = false;
        StartGame();
    }

    void StartGame()
    {
        gameStarted = true;
        isPaused = false;
        resumeCountdownRunning = false;
        playerContoller.BeginGameplayControl();
        playerContoller.enabled = true;
        SetGameplayScreenVisible(true);
        powerUpManager.SetHudVisible(true);
        SetPauseButtonVisible(true);
        Time.timeScale = 1f;

        if (ActiveCharacterPower != CharacterPower.None && !string.IsNullOrEmpty(activeCharacterName))
        {
            Debug.Log($"[PowerText] Triggering power text for {activeCharacterName} with power {ActiveCharacterPower}");
            StartCoroutine(ShowPowerActivatedText(activeCharacterName, ActiveCharacterPower));
            activeCharacterName = null; // Only show once
        }
        else
        {
            Debug.Log($"[PowerText] Not triggering text. Power: {ActiveCharacterPower}, Name: {activeCharacterName}");
        }
    }

    void SetCountdownVisible(bool visible)
    {
        countdownText.gameObject.SetActive(visible);
        readyBackground.SetActive(visible);
    }

    void SetGameOverVisible(bool visible, float showDuration = 0.4f)
    {
        if (gamoverText != null)
        {
            gamoverText.gameObject.SetActive(visible);
        }

        if (visible)
        {
            // Preserve all scene-authored RectTransforms. Runtime code changes
            // only visibility and opacity, never layout values.
            UITransitions.ShowPanelFadeOnly(gameOverBackground, showDuration);
        }
        else
        {
            gameOverBackground.SetActive(false);
        }
    }

    void SetPauseVisible(bool visible)
    {
        if (pausePanel == null)
        {
            return;
        }

        if (visible)
        {
            // PausePanel is authored in the scene. Only fade it so Inspector
            // anchors, position, size and scale always remain authoritative.
            UITransitions.ShowPanelFadeOnly(pausePanel, 0.2f);
        }
        else
        {
            pausePanel.SetActive(false);
        }
    }

    void SetPauseOptionsVisible(bool visible)
    {
        if (pauseOptionsPanel != null)
        {
            pauseOptionsPanel.gameObject.SetActive(visible);
        }
    }

    void SetPauseMissionsVisible(bool visible)
    {
        if (missionsPanel == null)
        {
            return;
        }

        if (visible)
        {
            missionsPanel.Show();
        }
        else if (missionsPanel.IsVisible)
        {
            missionsPanel.HideImmediate();
        }
    }

    void SetPauseButtonVisible(bool visible)
    {
        if (pauseButton != null)
        {
            pauseButton.gameObject.SetActive(visible);
        }
    }

    void UpdatePauseCoinText()
    {
        if (pauseCoinText != null && scoreManager != null)
        {
            pauseCoinText.text = scoreManager.RunCoins.ToString();
        }
    }

    void RefreshStarLevelDisplay()
    {
        int starLevel = DailySpeedStars.GetDisplayedCount(
            PowerUpManager.ScoreMultiplier);
        if (starLevelText == null || starLevel == displayedStarLevel)
        {
            return;
        }

        displayedStarLevel = starLevel;
        starLevelText.SetText("+{0}", starLevel);
    }

    void CaptureGameplayScreenObjects()
    {
        gameplayScreenObjects.Clear();
        Canvas canvas = pausePanel != null
            ? pausePanel.GetComponentInParent<Canvas>()
            : null;
        if (canvas == null)
        {
            return;
        }

        Transform canvasTransform = canvas.transform;
        for (int i = 0; i < canvasTransform.childCount; i++)
        {
            GameObject child = canvasTransform.GetChild(i).gameObject;
            if (!child.activeSelf || child == pausePanel ||
                child == gameOverBackground || child == readyBackground ||
                (countdownText != null && child == countdownText.gameObject) ||
                (powerActivatedText != null &&
                 child == powerActivatedText.gameObject) ||
                (missionsPanel != null && child == missionsPanel.gameObject))
            {
                continue;
            }

            gameplayScreenObjects.Add(child);
        }
    }

    void SetGameplayScreenVisible(bool visible)
    {
        for (int i = 0; i < gameplayScreenObjects.Count; i++)
        {
            if (gameplayScreenObjects[i] != null)
            {
                gameplayScreenObjects[i].SetActive(visible);
            }
        }
    }

    void UpdateGameOverResults()
    {
        if (scoreManager == null)
        {
            return;
        }

        StartCoroutine(AnimateGameOverResults(scoreManager.RunScore, scoreManager.RunCoins));
    }

    void ReportCurrentRunMissionProgress()
    {
        if (missionRunCommitted)
        {
            return;
        }

        int wholeSeconds = Mathf.FloorToInt(activeRunSeconds);
        if (wholeSeconds > reportedRunSeconds)
        {
            MissionSystem.Report(MissionMetric.SurviveSeconds,
                wholeSeconds - reportedRunSeconds);
            reportedRunSeconds = wholeSeconds;
        }

        int currentScore = scoreManager != null ? scoreManager.RunScore : 0;
        MissionSystem.ReportSingleRunScore(currentScore);
    }

    void CommitRunMissionProgress()
    {
        if (missionRunCommitted)
        {
            return;
        }

        ReportCurrentRunMissionProgress();
        missionRunCommitted = true;
        MissionSystem.Save(false);
    }

    void SubmitRunScoreRecord()
    {
        if (scoreManager != null)
        {
            ScoreRecord.Submit(scoreManager.RunScore, false);
        }
    }

    void CreatePauseMissionsButton()
    {
        if (pausePanel == null)
        {
            return;
        }

        Sprite buttonSprite = Resources.Load<Sprite>("UIButtons/Missions");
        if (pauseMissionsButton == null)
        {
            Transform existing = pausePanel.transform.Find("MissionsButton");
            if (existing != null)
            {
                pauseMissionsButton = existing.GetComponent<Button>();
            }
            else
            {
                GameObject buttonObject = new GameObject("MissionsButton",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                    typeof(Outline), typeof(Button));
                buttonObject.layer = pausePanel.layer;
                buttonObject.transform.SetParent(pausePanel.transform, false);

                RectTransform rect = buttonObject.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(0f, -125f);
                rect.sizeDelta = buttonSprite != null
                    ? new Vector2(220f, 83f)
                    : new Vector2(350f, 70f);

                Image image = buttonObject.GetComponent<Image>();
                image.sprite = buttonSprite;
                image.color = buttonSprite != null
                    ? Color.white
                    : new Color(0.18f, 0.075f, 0.27f, 0.98f);
                image.preserveAspect = buttonSprite != null;
                image.raycastTarget = true;

                Outline outline = buttonObject.GetComponent<Outline>();
                outline.effectColor = new Color(1f, 0.72f, 0.18f, 0.9f);
                outline.effectDistance = new Vector2(2f, -2f);
                outline.enabled = buttonSprite == null;

                pauseMissionsButton = buttonObject.GetComponent<Button>();
                pauseMissionsButton.targetGraphic = image;
                pauseMissionsButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.None
                };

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
                    textRect.offsetMin = new Vector2(8f, 3f);
                    textRect.offsetMax = new Vector2(-8f, -3f);

                    TMP_Text label = textObject.GetComponent<TMP_Text>();
                    label.text = "MISSIONS";
                    label.fontSize = 36f;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 20f;
                    label.fontSizeMax = 36f;
                    label.alignment = TextAlignmentOptions.Center;
                    label.color = Color.white;
                    label.raycastTarget = false;
                    if (countdownText != null)
                    {
                        label.font = countdownText.font;
                        label.fontSharedMaterial = countdownText.fontSharedMaterial;
                    }
                }
            }
        }

        if (pauseMissionsButton != null)
        {
            pauseMissionsButton.onClick.RemoveListener(OpenPauseMissions);
            pauseMissionsButton.onClick.AddListener(OpenPauseMissions);
        }
    }

    void CreateGameOverRetryButton(Sprite retrySprite)
    {
        if (gameOverBackground == null || retrySprite == null)
        {
            return;
        }

        // Respect an Inspector-assigned button even when it uses a custom name.
        if (gameOverRetryButton == null)
        {
            Transform existing = gameOverBackground.transform.Find("RetryButton");
            if (existing != null)
            {
                gameOverRetryButton = existing.GetComponent<Button>();
            }
            else
            {
                GameObject buttonObject = new GameObject("RetryButton",
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                    typeof(Button));
                buttonObject.layer = gameOverBackground.layer;
                buttonObject.transform.SetParent(gameOverBackground.transform, false);

                RectTransform rect = buttonObject.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0f);
                rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(0f, 220f);
                rect.sizeDelta = new Vector2(560f, 210f);

                Image image = buttonObject.GetComponent<Image>();
                image.sprite = retrySprite;
                image.color = Color.white;
                image.preserveAspect = true;
                image.raycastTarget = true;

                gameOverRetryButton = buttonObject.GetComponent<Button>();
                gameOverRetryButton.targetGraphic = image;
                gameOverRetryButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.None
                };
            }
        }

        if (gameOverRetryButton != null)
        {
            gameOverRetryButton.onClick.RemoveListener(RetryAfterGameOver);
            gameOverRetryButton.onClick.AddListener(RetryAfterGameOver);
        }
    }

    static void ApplyGeneratedButtonSprite(Button button, Sprite sprite,
        Vector2 size, Vector2 position)
    {
        if (button == null || sprite == null)
        {
            return;
        }

        Image image = button.targetGraphic as Image;
        if (image == null)
        {
            image = button.GetComponent<Image>();
        }

        bool applyDefaultLayout = image == null || image.sprite != sprite;

        if (image != null)
        {
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = true;
            button.targetGraphic = image;
        }

        RectTransform rect = button.transform as RectTransform;
        if (rect != null && applyDefaultLayout)
        {
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        TMP_Text[] labels = button.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            labels[i].gameObject.SetActive(false);
        }
    }

    public void EnsureEditableMissionsUi()
    {
        FindGameOverUI();
        Sprite retryButtonSprite = Resources.Load<Sprite>("UIButtons/Retry");
        ApplyGeneratedButtonSprite(pauseRestartButton, retryButtonSprite,
            new Vector2(320f, 120f), new Vector2(0f, -230f));
        CreateGameOverRetryButton(retryButtonSprite);
        CreatePauseMissionsButton();

        Transform panelParent = pausePanel != null
            ? pausePanel.transform.parent
            : transform;
        missionsPanel = MissionsPanel.Create(panelParent, countdownText,
            missionPanelFont, ClosePauseMissions, UpdatePauseCoinText);
        if (missionsPanel != null)
        {
            missionsPanel.gameObject.SetActive(false);
        }
    }

    void OnApplicationPause(bool paused)
    {
        if (!paused)
        {
            return;
        }

        ReportCurrentRunMissionProgress();
        SubmitRunScoreRecord();
        MissionSystem.Save();
        AchievementSystem.Save();
        CoinWallet.Save();
    }

    void OnApplicationQuit()
    {
        ReportCurrentRunMissionProgress();
        SubmitRunScoreRecord();
        MissionSystem.Save();
        AchievementSystem.Save();
        CoinWallet.Save();
    }

    IEnumerator AnimateGameOverResults(int finalScore, int finalCoins)
    {
        const float countDuration = 0.45f;
        float elapsed = 0f;

        while (elapsed < countDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / countDuration);
            float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);

            if (gameOverScoreText != null)
            {
                gameOverScoreText.text = $"Score: {Mathf.RoundToInt(finalScore * easedProgress)}";
            }

            if (gameOverCoinText != null)
            {
                gameOverCoinText.text = $"Coins: {Mathf.RoundToInt(finalCoins * easedProgress)}";
            }

            yield return null;
        }

        if (gameOverScoreText != null)
        {
            gameOverScoreText.text = $"Score: {finalScore}";
        }

        if (gameOverCoinText != null)
        {
            gameOverCoinText.text = $"Coins: {finalCoins}";
        }
    }

    void FindGameOverUI()
    {
        if (gameOverBackground == null)
        {
            return;
        }

        if (gameOverMenuButton == null)
        {
            gameOverMenuButton = gameOverBackground.GetComponentInChildren<Button>(true);
        }

        TMP_Text[] resultTexts = gameOverBackground.GetComponentsInChildren<TMP_Text>(true);
        TMP_Text firstResultText = null;
        TMP_Text secondResultText = null;

        foreach (TMP_Text resultText in resultTexts)
        {
            if (resultText.GetComponentInParent<Button>() != null)
            {
                continue;
            }

            if (firstResultText == null)
            {
                firstResultText = resultText;
            }
            else if (secondResultText == null)
            {
                secondResultText = resultText;
            }

            if (gameOverScoreText == null &&
                resultText.name.IndexOf("score", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                gameOverScoreText = resultText;
            }

            if (gameOverCoinText == null &&
                resultText.name.IndexOf("coin", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                gameOverCoinText = resultText;
            }

            if (gameOverReasonText == null &&
                resultText.name.IndexOf("reason", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                gameOverReasonText = resultText;
            }
        }

        if (gameOverScoreText == null)
        {
            gameOverScoreText = firstResultText;
        }

        if (gameOverCoinText == null)
        {
            gameOverCoinText = secondResultText;
        }
    }

    string GetPowerDisplayName(CharacterPower power)
    {
        switch (power)
        {
            case CharacterPower.FreeRespawn: return "Rebirth";
            case CharacterPower.DoubleCoins: return "Harvestor";
            case CharacterPower.ScoreMultiplier: return "Super Speed";
            case CharacterPower.ShieldBoost: return "Super Shield";
            case CharacterPower.MagnetBoost: return "Collector";
            default: return power.ToString();
        }
    }

    IEnumerator ShowPowerActivatedText(string characterName, CharacterPower power)
    {
        if (powerActivatedText == null || power == CharacterPower.None)
        {
            if (powerActivatedText != null)
            {
                powerActivatedText.gameObject.SetActive(false);
            }
            yield break;
        }

        Color baseColor = powerActivatedText.color;
        powerActivatedText.color = new Color(baseColor.r, baseColor.g,
            baseColor.b, 1f);
        powerActivatedText.text =
            $"{characterName}'s {GetPowerDisplayName(power)} Activated!";
        powerActivatedText.gameObject.SetActive(true);

        yield return new WaitForSecondsRealtime(powerTextDisplayDuration);

        powerActivatedText.gameObject.SetActive(false);
        powerActivatedText.color = baseColor;
    }
}
