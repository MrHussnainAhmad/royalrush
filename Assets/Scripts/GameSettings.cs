using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class GameSettings
{
    const string SoundVolumeKey = "SoundVolume";
    const string FpsPreferenceKey = "FpsPreference";
    const float DefaultSoundVolume = 0.22f;
    const float DefaultFpsPreference = 0.5f;

    public static float SoundVolume =>
        Mathf.Clamp01(PlayerPrefs.GetFloat(SoundVolumeKey, DefaultSoundVolume));

    public static float FpsPreference => NormalizeFpsPreference(
        PlayerPrefs.GetFloat(FpsPreferenceKey, DefaultFpsPreference));

    public static int TargetFrameRate => GetTargetFrameRate(FpsPreference);
    public static bool IsMemoryConstrainedDevice
    {
        get
        {
            int systemMemory = SystemInfo.systemMemorySize;
            int graphicsMemory = SystemInfo.graphicsMemorySize;
            return (systemMemory > 0 && systemMemory <= 4096) ||
                   (graphicsMemory > 0 && graphicsMemory <= 1024);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySavedSettings()
    {
        AudioListener.volume = 1f;
        // A 50 ms cap made the entire moving world run at half speed on a device
        // rendering at 10 FPS. 125 ms preserves real gameplay speed on a stressed
        // phone while still preventing a large resume/loading hitch from jumping
        // farther than one normal track chunk.
        Time.maximumDeltaTime = 0.125f;
        QualitySettings.maxQueuedFrames = 1;
        Application.backgroundLoadingPriority = ThreadPriority.Low;
        ApplyTargetFrameRate(FpsPreference);
        CreateAdaptiveMobileQualityController();
    }

    public static void SetSoundVolume(float volume)
    {
        float clampedVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(SoundVolumeKey, clampedVolume);
    }

    public static void SetFpsPreference(float preference)
    {
        float normalizedPreference = NormalizeFpsPreference(preference);
        PlayerPrefs.SetFloat(FpsPreferenceKey, normalizedPreference);
        ApplyTargetFrameRate(normalizedPreference);
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    public static int GetTargetFrameRate(float preference)
    {
        float normalizedPreference = NormalizeFpsPreference(preference);
        if (normalizedPreference <= 0f)
        {
            return 30;
        }

        return normalizedPreference < 1f ? 60 : 120;
    }

    static float NormalizeFpsPreference(float preference)
    {
        float clampedPreference = Mathf.Clamp01(preference);
        if (clampedPreference < 0.25f)
        {
            return 0f;
        }

        return clampedPreference < 0.75f ? 0.5f : 1f;
    }

    static void ApplyTargetFrameRate(float preference)
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = GetTargetFrameRate(preference);
    }

    static void CreateAdaptiveMobileQualityController()
    {
        if (!Application.isMobilePlatform ||
            Object.FindAnyObjectByType<AdaptiveMobileQuality>() != null)
        {
            return;
        }

        GameObject controllerObject = new GameObject("Adaptive Mobile Quality");
        Object.DontDestroyOnLoad(controllerObject);
        controllerObject.AddComponent<AdaptiveMobileQuality>();
    }
}

sealed class AdaptiveMobileQuality : MonoBehaviour
{
    const float MinimumRenderScale = 0.68f;
    const float StartingRenderScale = 0.82f;
    const float LowMemoryStartingRenderScale = 0.74f;
    const float MaximumRenderScale = 0.92f;
    const float ScaleDownStep = 0.05f;
    const float SevereScaleDownStep = 0.08f;
    const float ScaleUpStep = 0.025f;
    const float EvaluationInterval = 1f;
    const float MinimumShadowDistance = 18f;
    const float MaximumShadowDistance = 28f;
    const float ScaleChangeCooldown = 2.5f;
    const int SlowEvaluationsRequired = 2;
    const int FastEvaluationsRequired = 4;
    const int FallbackEvaluationsRequired = 4;
    const int RecoveryEvaluationsRequired = 15;

    UniversalRenderPipelineAsset pipelineAsset;
    float smoothedFrameTime = 1f / 60f;
    float evaluationTimer;
    float scaleChangeCooldown;
    int slowEvaluationCount;
    int fastEvaluationCount;
    int fallbackEvaluationCount;
    int recoveryEvaluationCount;
    bool usingFrameRateFallback;

    void Start()
    {
        pipelineAsset = GraphicsSettings.currentRenderPipeline as
            UniversalRenderPipelineAsset;

        if (pipelineAsset == null)
        {
            enabled = false;
            return;
        }

        ApplyRenderScale(GameSettings.IsMemoryConstrainedDevice
            ? LowMemoryStartingRenderScale
            : StartingRenderScale);
    }

    void Update()
    {
        if (Time.timeScale <= 0f || pipelineAsset == null)
        {
            return;
        }

        float frameTime = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        smoothedFrameTime = Mathf.Lerp(smoothedFrameTime, frameTime, 0.08f);
        evaluationTimer += frameTime;
        scaleChangeCooldown = Mathf.Max(0f, scaleChangeCooldown - frameTime);

        if (evaluationTimer < EvaluationInterval)
        {
            return;
        }

        evaluationTimer = 0f;

        if (usingFrameRateFallback)
        {
            bool stableAtThirty = smoothedFrameTime <= 1f / 28f;
            recoveryEvaluationCount = stableAtThirty
                ? recoveryEvaluationCount + 1
                : 0;
            if (recoveryEvaluationCount >= RecoveryEvaluationsRequired)
            {
                usingFrameRateFallback = false;
                recoveryEvaluationCount = 0;
                fallbackEvaluationCount = 0;
                Application.targetFrameRate = GameSettings.TargetFrameRate;
            }
            return;
        }

        float nextRenderScale = pipelineAsset.renderScale;
        float targetFrameRate = Mathf.Max(30f, GameSettings.TargetFrameRate);
        float slowFrameThreshold = 1f / (targetFrameRate * 0.87f);
        float severeFrameThreshold = 1f / (targetFrameRate * 0.75f);
        float fastFrameThreshold = 1f / (targetFrameRate * 0.97f);

        if (smoothedFrameTime > severeFrameThreshold)
        {
            slowEvaluationCount = 0;
            fastEvaluationCount = 0;

            if (scaleChangeCooldown <= 0f)
            {
                nextRenderScale -= SevereScaleDownStep;
            }
        }
        else if (smoothedFrameTime > slowFrameThreshold)
        {
            slowEvaluationCount++;
            fastEvaluationCount = 0;

            if (scaleChangeCooldown <= 0f &&
                slowEvaluationCount >= SlowEvaluationsRequired)
            {
                nextRenderScale -= ScaleDownStep;
                slowEvaluationCount = 0;
            }
        }
        else if (smoothedFrameTime < fastFrameThreshold)
        {
            fastEvaluationCount++;
            slowEvaluationCount = 0;

            if (scaleChangeCooldown <= 0f &&
                fastEvaluationCount >= FastEvaluationsRequired)
            {
                nextRenderScale += ScaleUpStep;
                fastEvaluationCount = 0;
            }
        }
        else
        {
            slowEvaluationCount = 0;
            fastEvaluationCount = 0;
        }

        nextRenderScale = Mathf.Clamp(nextRenderScale, MinimumRenderScale,
            MaximumRenderScale);

        if (!Mathf.Approximately(nextRenderScale, pipelineAsset.renderScale))
        {
            scaleChangeCooldown = ScaleChangeCooldown;
            ApplyRenderScale(nextRenderScale);
        }

        bool minimumQualityReached = pipelineAsset.renderScale <=
            MinimumRenderScale + 0.001f;
        bool stillSeverelySlow = smoothedFrameTime > severeFrameThreshold;
        fallbackEvaluationCount = minimumQualityReached && stillSeverelySlow
            ? fallbackEvaluationCount + 1
            : 0;

        if (fallbackEvaluationCount >= FallbackEvaluationsRequired &&
            GameSettings.TargetFrameRate > 30)
        {
            usingFrameRateFallback = true;
            fallbackEvaluationCount = 0;
            recoveryEvaluationCount = 0;
            Application.targetFrameRate = 30;
        }
    }

    void ApplyRenderScale(float renderScale)
    {
        float clampedScale = Mathf.Clamp(renderScale, MinimumRenderScale,
            MaximumRenderScale);
        pipelineAsset.renderScale = clampedScale;

        float qualityProgress = Mathf.InverseLerp(MinimumRenderScale,
            MaximumRenderScale, clampedScale);
        pipelineAsset.shadowDistance = Mathf.Lerp(MinimumShadowDistance,
            MaximumShadowDistance, qualityProgress);
    }

}
