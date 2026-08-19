using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ScoreManager : MonoBehaviour
{
    const float DefaultMinimumCountingSpeed = 100f;
    const float DefaultCountingSpeedMultiplier = 50f;

    [SerializeField] GameManager gameManager;
    [SerializeField] TMP_Text scoreText;
    [SerializeField] TMP_Text totalScoreText;
    [Tooltip("Base score rate before the smooth 50x counting acceleration.")]
    [SerializeField, Min(0f)] float scorePerSecond = 10f;
    [Tooltip("Minimum effective score rate. Set to 0 to use scorePerSecond without a minimum.")]
    [SerializeField, Min(0f)] float minimumCountingSpeed =
        DefaultMinimumCountingSpeed;
    [Tooltip("Multiplier used below Minimum Counting Speed. Set to 1 for a direct rate.")]
    [SerializeField, Min(0f)] float countingSpeedMultiplier =
        DefaultCountingSpeedMultiplier;

    int coins = 0;
    float totalScore = 0f;
    int displayedTotalScore = -1;
    float currentScorePerSecond;
    bool runCoinsCommitted;
    RectTransform coinIcon;
    RectTransform trophyIcon;

    public int RunCoins => coins;
    public int RunScore => Mathf.FloorToInt(totalScore);
    public float EffectiveScorePerSecond =>
        GetEffectiveScoreRate(currentScorePerSecond, minimumCountingSpeed,
            countingSpeedMultiplier);

    void Awake()
    {
        currentScorePerSecond = scorePerSecond;
    }

    void Start()
    {
        coinIcon = UIEmojiIcon.Create(scoreText, "UIIcons/coin");
        trophyIcon = UIEmojiIcon.Create(totalScoreText, "UIIcons/trophy");
        UpdateCoinText();
        UpdateTotalScoreText();
    }

    void Update()
    {
        if (gameManager.GameOver)
        {
            return;
        }

        // Accumulate every rendered frame so the HUD rolls continuously. The
        // acceleration changes only the rate; it never grants score in chunks.
        totalScore += Time.deltaTime * EffectiveScorePerSecond *
            PowerUpManager.ScoreMultiplier;
        int currentTotalScore = Mathf.FloorToInt(totalScore);
        if (currentTotalScore != displayedTotalScore)
        {
            UpdateTotalScoreText();
        }
    }

    public void IncreaseScore(int amount)
    {
        if (gameManager.GameOver)
        {
            return;
        }
        
        coins += amount;
        UpdateCoinText();
    }

    public void CommitRunCoins()
    {
        if (runCoinsCommitted)
        {
            return;
        }

        runCoinsCommitted = true;
        CoinWallet.AddCoins(coins);
    }

    public void IncreaseScoreSpeed(float amount)
    {
        currentScorePerSecond += amount;
    }

    // Retains the original public API used by Editor tests and external code.
    // Live ScoreManager instances use the overload fed by Inspector values.
    public static float GetEffectiveScoreRate(float baseRate)
    {
        return GetEffectiveScoreRate(baseRate, DefaultMinimumCountingSpeed,
            DefaultCountingSpeedMultiplier);
    }

    public static float GetEffectiveScoreRate(float baseRate,
        float minimumRate, float rateMultiplier)
    {
        float safeBaseRate = Mathf.Max(0f, baseRate);
        float safeMinimumRate = Mathf.Max(0f, minimumRate);
        float safeRateMultiplier = Mathf.Max(0f, rateMultiplier);

        // Values at or above the minimum are already expressed as points per
        // second. This keeps an older scene override such as 480 working while
        // accelerating legacy small values such as 1 or 10.
        if (safeBaseRate >= safeMinimumRate)
        {
            return safeBaseRate;
        }

        return Mathf.Max(safeMinimumRate,
            safeBaseRate * safeRateMultiplier);
    }

    void UpdateCoinText()
    {
        scoreText.SetText("{0}", coins);
        UIEmojiIcon.Position(scoreText, coinIcon);
    }

    void UpdateTotalScoreText()
    {
        if (totalScoreText != null)
        {
            displayedTotalScore = Mathf.FloorToInt(totalScore);
            totalScoreText.SetText("{0}", displayedTotalScore);
            UIEmojiIcon.Position(totalScoreText, trophyIcon);
        }
    }

    void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
        {
            CoinWallet.Save();
        }
    }

    void OnApplicationQuit()
    {
        CoinWallet.Save();
    }
}

public static class UIEmojiIcon
{
    public static RectTransform Create(TMP_Text text, string texturePath)
    {
        if (text == null) return null;

        Texture2D texture = Resources.Load<Texture2D>(texturePath);
        GameObject iconObject = new GameObject("Emoji Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        iconObject.transform.SetParent(text.transform, false);

        RawImage image = iconObject.GetComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;

        RectTransform icon = iconObject.GetComponent<RectTransform>();
        icon.anchorMin = new Vector2(.5f, .5f);
        icon.anchorMax = new Vector2(.5f, .5f);
        icon.pivot = new Vector2(1f, .5f);
        float iconSize = text.fontSize * .8f;
        icon.sizeDelta = new Vector2(iconSize, iconSize);

        return icon;
    }

    public static void Position(TMP_Text text, RectTransform icon)
    {
        if (text == null || icon == null) return;

        text.ForceMeshUpdate();
        Rect textRect = text.rectTransform.rect;
        float textLeft = textRect.center.x - (text.preferredWidth / 2f);

        if (text.horizontalAlignment == HorizontalAlignmentOptions.Left)
        {
            textLeft = textRect.xMin;
        }
        else if (text.horizontalAlignment == HorizontalAlignmentOptions.Right)
        {
            textLeft = textRect.xMax - text.preferredWidth;
        }

        icon.anchoredPosition = new Vector2(textLeft - textRect.center.x - 6f, 0f);
    }
}
