using UnityEngine;
using UnityEngine.UI;

public sealed class PowerPickupPresentation : MonoBehaviour, IRuntimePoolable
{
    [SerializeField] Transform visual;
    [SerializeField] PowerType powerType;
    [SerializeField] Sprite hudIcon;
    [SerializeField] float hoverHeight = 2.05f;
    [SerializeField] float bobHeight = 0.22f;
    [SerializeField] float bobSpeed = 2.2f;
    [SerializeField] float pulseAmount = 0.06f;
    [SerializeField] float pulseSpeed = 3f;
    [SerializeField] float spinSpeed = 70f;

    Vector3 hoverLocalPosition;
    Vector3 startingLocalScale;
    Quaternion startingLocalRotation;
    float timeOffset;
    bool collected;
    FenceChunk runtimeOwner;
    Collider[] pickupColliders;
    bool[] initialColliderStates;

    void Awake()
    {
        if (visual == null && transform.childCount > 0)
        {
            visual = transform.GetChild(0);
        }

        if (visual == null)
        {
            enabled = false;
            return;
        }

        hoverLocalPosition = transform.localPosition + Vector3.up * hoverHeight;
        startingLocalScale = visual.localScale;
        startingLocalRotation = visual.localRotation;
        timeOffset = transform.position.x * 0.37f + transform.position.z * 0.11f;

        if (hudIcon == null)
        {
            SpriteRenderer spriteRenderer = visual.GetComponentInChildren<SpriteRenderer>();
            hudIcon = spriteRenderer != null ? spriteRenderer.sprite : null;
        }

        pickupColliders = GetComponentsInChildren<Collider>(true);
        initialColliderStates = new bool[pickupColliders.Length];
        for (int i = 0; i < pickupColliders.Length; i++)
        {
            initialColliderStates[i] = pickupColliders[i].enabled;
        }
    }

    void LateUpdate()
    {
        float presentationTime = Time.time + timeOffset;
        transform.localPosition = hoverLocalPosition + Vector3.up *
            (Mathf.Sin(presentationTime * bobSpeed) * bobHeight);

        float pulse = 1f + Mathf.Sin(presentationTime * pulseSpeed) * pulseAmount;
        visual.localScale = startingLocalScale * pulse;
        visual.localRotation = startingLocalRotation * Quaternion.Euler(0f,
            presentationTime * spinSpeed, 0f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (collected || !other.CompareTag("Player") ||
            (GameManager.Instance != null && GameManager.Instance.GameOver) ||
            PowerUpManager.Instance == null)
        {
            return;
        }

        collected = true;
        int level = PowerProgress.GetLevel(powerType);
        PowerUpManager.Instance.Activate(powerType, level, hudIcon);
        RuntimeObjectPool.Release(gameObject);
    }

    public void SetRuntimeOwner(FenceChunk owner)
    {
        runtimeOwner = owner;
    }

    public void OnSpawnedFromPool()
    {
        collected = false;
        hoverLocalPosition = transform.localPosition + Vector3.up * hoverHeight;
        timeOffset = transform.position.x * 0.37f + transform.position.z * 0.11f;

        if (visual != null)
        {
            visual.localScale = startingLocalScale;
            visual.localRotation = startingLocalRotation;
        }

        for (int i = 0; i < pickupColliders.Length; i++)
        {
            pickupColliders[i].enabled = initialColliderStates[i];
        }
    }

    public void OnReturnedToPool()
    {
        collected = false;
        if (visual != null)
        {
            visual.localScale = startingLocalScale;
            visual.localRotation = startingLocalRotation;
        }

        if (runtimeOwner != null)
        {
            runtimeOwner.NotifyPowerReleased();
            runtimeOwner = null;
        }
    }

#if UNITY_EDITOR
    public void SetVisual(Transform visualTransform)
    {
        visual = visualTransform;
    }

    public void SetPowerType(PowerType configuredPowerType)
    {
        powerType = configuredPowerType;
    }

    public void SetHudIcon(Sprite configuredHudIcon)
    {
        hudIcon = configuredHudIcon;
    }

    public void SetFloatingPresentation(float configuredHoverHeight,
        float configuredBobHeight, float configuredBobSpeed)
    {
        hoverHeight = configuredHoverHeight;
        bobHeight = configuredBobHeight;
        bobSpeed = configuredBobSpeed;
    }
#endif
}

public enum PowerType
{
    DoubleCoins,
    DoubleScore,
    QuadScore,
    Flash,
    Magnet,
    SuperBoot
}

public static class PowerProgress
{
    const float LevelOneDuration = 9f;
    const int MaximumLevel = 5;

    public static int GetLevel(PowerType powerType)
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(GetLevelKey(powerType), 1), 1,
            MaximumLevel);
    }

    public static float GetDuration(PowerType powerType, int level)
    {
        switch (Mathf.Clamp(level, 1, MaximumLevel))
        {
            case 2: return 15f;
            case 3: return 20f;
            case 4: return 30f;
            case 5: return 60f;
            default: return LevelOneDuration;
        }
    }

    public static int GetUpgradeCost(int targetLevel)
    {
        switch (targetLevel)
        {
            case 2: return 500;
            case 3: return 1500;
            case 4: return 10000;
            case 5: return 25000;
            default: return 0;
        }
    }

    public static bool TryUpgrade(PowerType powerType, out int requiredCoins)
    {
        int currentLevel = GetLevel(powerType);
        if (currentLevel >= MaximumLevel)
        {
            requiredCoins = 0;
            return false;
        }

        int targetLevel = currentLevel + 1;
        requiredCoins = GetUpgradeCost(targetLevel);
        if (CoinWallet.Balance < requiredCoins)
        {
            return false;
        }

        // Stage both halves of the purchase before one disk flush so a power
        // upgrade cannot persist the coin deduction without its new level.
        CoinWallet.RemoveCoins(requiredCoins);
        PlayerPrefs.SetInt(GetLevelKey(powerType), targetLevel);
        PlayerPrefs.Save();
        return true;
    }

    static string GetLevelKey(PowerType powerType)
    {
        return $"PowerLevel_{powerType}";
    }
}

public sealed class PowerUpManager
{
    public static PowerUpManager Instance { get; private set; }

    const float MagnetLongitudinalRange = 12f;
    const float MagnetLaneWidth = 2.5f;
    const float MagnetLateralRange = 3.25f;
    const float MagnetVerticalRange = 4f;
    const float MagnetScanInterval = 0.05f;

    Transform player;
    LevelGenerator levelGenerator;
    PowerUpHud hud;
    float doubleCoinsExpires;
    float doubleScoreExpires;
    float quadScoreExpires;
    float flashExpires;
    float respawnFlashExpires;
    float magnetExpires;
    float superBootExpires;
    float nextMagnetScanTime;
    int appliedSpeedMultiplier = 1;
    readonly Sprite[] powerIcons = new Sprite[6];
    readonly float[] powerDurations = new float[6];

    public static int CoinMultiplier
    {
        get
        {
            int baseMultiplier = 1;
            if (GameManager.Instance != null && GameManager.Instance.ActiveCharacterPower == CharacterPower.DoubleCoins)
            {
                baseMultiplier = 2;
            }
            return IsActive(Instance?.doubleCoinsExpires ?? 0f) ? 2 * baseMultiplier : baseMultiplier;
        }
    }

    public static int ScoreMultiplier
    {
        get
        {
            int baseMultiplier = 1;
            if (GameManager.Instance != null && GameManager.Instance.ActiveCharacterPower == CharacterPower.ScoreMultiplier)
            {
                baseMultiplier = 2;
            }

            if (IsActive(Instance?.quadScoreExpires ?? 0f)) return 4 * baseMultiplier;
            if (IsActive(Instance?.doubleScoreExpires ?? 0f)) return 2 * baseMultiplier;
            return baseMultiplier;
        }
    }

    public static bool IsFlashActive =>
        IsActive(Instance?.flashExpires ?? 0f) ||
        IsActive(Instance?.respawnFlashExpires ?? 0f);
    public static bool IsSuperBootActive =>
        IsActive(Instance?.superBootExpires ?? 0f);
    public PowerUpManager(Transform playerTransform, Transform hudParent,
        LevelGenerator generator)
    {
        Instance = this;
        player = playerTransform;
        levelGenerator = generator;
        hud = new PowerUpHud(hudParent);
    }

    public void Activate(PowerType powerType, int level, Sprite icon)
    {
        AchievementSystem.ReportPowerUsed(powerType);
        float duration = PowerProgress.GetDuration(powerType, level);

        if (GameManager.Instance != null)
        {
            if (powerType == PowerType.Flash && GameManager.Instance.ActiveCharacterPower == CharacterPower.ShieldBoost)
            {
                duration *= 2f;
            }
            else if (powerType == PowerType.Magnet && GameManager.Instance.ActiveCharacterPower == CharacterPower.MagnetBoost)
            {
                duration *= 2f;
            }
        }

        float expiresAt = Time.time + duration;
        int powerIndex = (int)powerType;
        powerIcons[powerIndex] = icon;
        powerDurations[powerIndex] = duration;

        switch (powerType)
        {
            case PowerType.DoubleCoins:
                doubleCoinsExpires = expiresAt;
                break;
            case PowerType.DoubleScore:
                doubleScoreExpires = expiresAt;
                break;
            case PowerType.QuadScore:
                quadScoreExpires = expiresAt;
                break;
            case PowerType.Flash:
                flashExpires = expiresAt;
                break;
            case PowerType.Magnet:
                magnetExpires = expiresAt;
                break;
            case PowerType.SuperBoot:
                superBootExpires = expiresAt;
                break;
        }

        ApplyScoreSpeedMultiplier();
        hud.Show(icon, duration, expiresAt);
    }

    /// <summary>
    /// Grants short post-respawn collision protection without treating it as a
    /// collected power or adding it to the active-power HUD.
    /// </summary>
    public void ActivateRespawnProtection(float duration)
    {
        if (player == null || duration <= 0f)
        {
            return;
        }

        respawnFlashExpires = Mathf.Max(respawnFlashExpires,
            Time.time + duration);

        RespawnProtectionAura aura =
            player.GetComponent<RespawnProtectionAura>();
        if (aura == null)
        {
            aura = player.gameObject.AddComponent<RespawnProtectionAura>();
        }

        aura.ShowUntil(respawnFlashExpires);
    }

    public void Tick()
    {
        hud.Tick();
        if (!hud.HasActiveDisplay)
        {
            ShowLongestRemainingPower();
        }

        // Reassert the gameplay speed from the same expiry timer that drives
        // score multiplication and the HUD. This prevents any camera, checkpoint,
        // apple, or pooled-object state change from ending the boost early.
        ApplyScoreSpeedMultiplier();

        if (!IsActive(magnetExpires) || player == null ||
            (GameManager.Instance != null && GameManager.Instance.GameOver))
        {
            return;
        }

        if (Time.time < nextMagnetScanTime)
        {
            return;
        }

        nextMagnetScanTime = Time.time + MagnetScanInterval;

        float playerLane = Mathf.Clamp(Mathf.Round(player.position.x /
            MagnetLaneWidth), -1f, 1f) * MagnetLaneWidth;
        Pickup.AttractNearby(player, playerLane, MagnetLateralRange,
            MagnetLongitudinalRange, MagnetVerticalRange);
    }

    public void StopAllPowers()
    {
        doubleCoinsExpires = 0f;
        doubleScoreExpires = 0f;
        quadScoreExpires = 0f;
        flashExpires = 0f;
        respawnFlashExpires = 0f;
        magnetExpires = 0f;
        superBootExpires = 0f;
        appliedSpeedMultiplier = 1;
        levelGenerator?.SetPowerSpeedMultiplier(1);
        hud.Hide();
        HideRespawnProtectionAura();
    }

    public void SetHudVisible(bool visible)
    {
        hud.SetAllowedVisible(visible);
    }

    static bool IsActive(float expiryTime)
    {
        return expiryTime > Time.time;
    }

    public void Dispose()
    {
        levelGenerator?.SetPowerSpeedMultiplier(1);
        hud.Dispose();
        HideRespawnProtectionAura();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    void HideRespawnProtectionAura()
    {
        // Unity's destroyed-object null semantics are not respected by C#'s
        // null-conditional operator during scene teardown.
        if (player == null)
        {
            return;
        }

        RespawnProtectionAura aura =
            player.GetComponent<RespawnProtectionAura>();
        if (aura != null)
        {
            aura.Hide();
        }
    }

    void ShowLongestRemainingPower()
    {
        float latestExpiry = Time.time;
        int selectedIndex = -1;

        for (int i = 0; i < powerIcons.Length; i++)
        {
            float expiry = GetExpiry((PowerType)i);
            if (expiry <= latestExpiry)
            {
                continue;
            }

            latestExpiry = expiry;
            selectedIndex = i;
        }

        if (selectedIndex < 0)
        {
            return;
        }

        hud.Show(powerIcons[selectedIndex], powerDurations[selectedIndex],
            latestExpiry);
    }

    float GetExpiry(PowerType powerType)
    {
        switch (powerType)
        {
            case PowerType.DoubleCoins: return doubleCoinsExpires;
            case PowerType.DoubleScore: return doubleScoreExpires;
            case PowerType.QuadScore: return quadScoreExpires;
            case PowerType.Flash: return flashExpires;
            case PowerType.Magnet: return magnetExpires;
            case PowerType.SuperBoot: return superBootExpires;
            default: return 0f;
        }
    }

    void ApplyScoreSpeedMultiplier()
    {
        appliedSpeedMultiplier = ScoreMultiplier;
        levelGenerator?.SetPowerSpeedMultiplier(appliedSpeedMultiplier);
    }
}

public sealed class PowerUpHud
{
    readonly GameObject root;
    readonly Image icon;
    readonly RectTransform fillRect;

    float duration;
    float expiresAt;
    bool allowedVisible = true;

    public bool HasActiveDisplay => expiresAt > Time.time;

    public PowerUpHud(Transform parent)
    {
        if (parent == null)
        {
            return;
        }

        root = new GameObject("Active Power Bar", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(Shadow));
        root.transform.SetParent(parent, false);

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0f);
        rootRect.anchorMax = new Vector2(0.5f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.anchoredPosition = new Vector2(0f, 100f);
        rootRect.sizeDelta = new Vector2(540f, 86f);

        Image border = root.GetComponent<Image>();
        border.color = new Color(0.95f, 0.58f, 0.08f, 0.96f);
        border.raycastTarget = false;

        Shadow shadow = root.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
        shadow.effectDistance = new Vector2(0f, -5f);

        GameObject backgroundObject = CreateImage("Background", root.transform,
            new Color(0.035f, 0.025f, 0.02f, 0.94f));
        RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
        Stretch(backgroundRect, 4f);

        GameObject iconObject = CreateImage("Power Icon", root.transform, Color.white);
        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(12f, 0f);
        iconRect.sizeDelta = new Vector2(74f, 74f);
        icon = iconObject.GetComponent<Image>();
        icon.preserveAspect = true;

        GameObject trackObject = CreateImage("Duration Track", root.transform,
            new Color(0.12f, 0.09f, 0.055f, 1f));
        RectTransform trackRect = trackObject.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 0.5f);
        trackRect.anchorMax = new Vector2(1f, 0.5f);
        trackRect.pivot = new Vector2(0.5f, 0.5f);
        trackRect.offsetMin = new Vector2(102f, -18f);
        trackRect.offsetMax = new Vector2(-18f, 18f);

        GameObject fillObject = CreateImage("Duration Fill", trackObject.transform,
            new Color(1f, 0.68f, 0.08f, 1f));
        fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(3f, 3f);
        fillRect.offsetMax = new Vector2(-3f, -3f);

        root.SetActive(false);
    }

    public void Show(Sprite powerIcon, float powerDuration, float expiryTime)
    {
        if (root == null)
        {
            return;
        }

        icon.sprite = powerIcon;
        icon.enabled = powerIcon != null;
        duration = Mathf.Max(0.01f, powerDuration);
        expiresAt = expiryTime;
        UpdateFill(Mathf.Clamp01((expiresAt - Time.time) / duration));
        root.SetActive(allowedVisible);
    }

    public void Tick()
    {
        if (root == null || !root.activeSelf)
        {
            return;
        }

        float remaining = expiresAt - Time.time;
        if (remaining <= 0f)
        {
            root.SetActive(false);
            return;
        }

        UpdateFill(Mathf.Clamp01(remaining / duration));
    }

    public void Hide()
    {
        expiresAt = 0f;
        if (root != null)
        {
            root.SetActive(false);
        }
    }

    public void SetAllowedVisible(bool visible)
    {
        allowedVisible = visible;
        if (root != null)
        {
            root.SetActive(visible && expiresAt > Time.time);
        }
    }

    public void Dispose()
    {
        if (root != null)
        {
            Object.Destroy(root);
        }
    }

    void UpdateFill(float amount)
    {
        fillRect.anchorMax = new Vector2(amount, 1f);
    }

    static GameObject CreateImage(string name, Transform parent, Color color)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(parent, false);

        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return imageObject;
    }

    static void Stretch(RectTransform rectTransform, float inset)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = new Vector2(inset, inset);
        rectTransform.offsetMax = new Vector2(-inset, -inset);
    }
}

public sealed class PowerSpawner
{
    const float MinimumSpawnDistance = 24f;
    const float MaximumSpawnDistance = 84f;

    LevelGenerator levelGenerator;
    GameManager gameManager;
    GameObject[] powerPrefabs;
    Transform playerTransform;

    int currentTier = -1;
    float nextSpawnTime;

    float highSpeedWindowEnd;
    float highSpeedSpawnInterval;
    int highSpeedSpawnsRemaining;

    public PowerSpawner(LevelGenerator generator, GameManager manager,
        GameObject[] prefabs)
    {
        levelGenerator = generator;
        gameManager = manager;
        powerPrefabs = prefabs;

        PlayerContoller player = Object.FindAnyObjectByType<PlayerContoller>();
        if (player != null)
        {
            playerTransform = player.transform;
        }

        if (powerPrefabs != null)
        {
            for (int i = 0; i < powerPrefabs.Length; i++)
            {
                RuntimeObjectPool.SchedulePrewarm(powerPrefabs[i], 2);
            }
        }

        currentTier = GetSpeedTier();
        ScheduleTier(currentTier);
    }

    public void Tick()
    {
        if (levelGenerator == null || powerPrefabs == null || powerPrefabs.Length == 0 ||
            (gameManager != null && gameManager.GameOver))
        {
            return;
        }

        int speedTier = GetSpeedTier();
        if (speedTier != currentTier)
        {
            currentTier = speedTier;
            ScheduleTier(currentTier);
        }

        if (currentTier == 3 && highSpeedSpawnsRemaining == 0)
        {
            if (Time.time >= highSpeedWindowEnd)
            {
                StartHighSpeedWindow();
            }

            return;
        }

        if (Time.time < nextSpawnTime)
        {
            return;
        }

        GameObject selectedPower = powerPrefabs[Random.Range(0, powerPrefabs.Length)];
        float playerPositionZ = playerTransform != null
            ? playerTransform.position.z
            : 0f;
        if (!FenceChunk.TrySpawnPowerAhead(selectedPower, playerPositionZ,
            MinimumSpawnDistance, MaximumSpawnDistance))
        {
            nextSpawnTime = Time.time + 2f;
            return;
        }

        ScheduleAfterSpawn();
    }

    int GetSpeedTier()
    {
        float speed = levelGenerator != null ? levelGenerator.MoveSpeed : 0f;
        if (speed > 100f) return 3;
        if (speed > 70f) return 2;
        if (speed > 50f) return 1;
        return 0;
    }

    void ScheduleTier(int tier)
    {
        highSpeedSpawnsRemaining = 0;
        highSpeedWindowEnd = 0f;

        if (tier == 3)
        {
            StartHighSpeedWindow();
            return;
        }

        nextSpawnTime = Time.time + GetRegularDelay(tier);
    }

    void ScheduleAfterSpawn()
    {
        if (currentTier == 3)
        {
            highSpeedSpawnsRemaining--;
            nextSpawnTime += highSpeedSpawnInterval;
            return;
        }

        nextSpawnTime = Time.time + GetRegularDelay(currentTier);
    }

    void StartHighSpeedWindow()
    {
        int powerCount = Random.Range(1, 5);
        highSpeedSpawnsRemaining = powerCount;
        highSpeedWindowEnd = Time.time + 60f;
        highSpeedSpawnInterval = 60f / (powerCount + 1f);
        nextSpawnTime = Time.time + highSpeedSpawnInterval;
    }

    static float GetRegularDelay(int tier)
    {
        switch (tier)
        {
            case 2:
                return 10f;
            case 1:
                return Random.Range(12.5f, 17.5f);
            default:
                return Random.Range(12.5f, 20f);
        }
    }
}
