using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SceneTransition : MonoBehaviour
{
    const float FadeDuration = 0.4f;
    static SceneTransition instance;

    CanvasGroup fadeCanvasGroup;
    bool isTransitioning;
    Coroutine openingFadeRoutine;

    // Optional condition evaluated before the fade-in starts.
    // Return true when the external system is ready for the screen to become visible.
    public static System.Func<bool> WaitCondition;

    public static bool IsTransitioning => instance != null && instance.isTransitioning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void CreateTransitionOverlay()
    {
        if (instance != null)
        {
            return;
        }

        GameObject transitionObject = new GameObject("Scene Transition",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        instance = transitionObject.AddComponent<SceneTransition>();
        DontDestroyOnLoad(transitionObject);
        instance.BuildOverlay();
    }

    void Start()
    {
        if (!isTransitioning)
        {
            openingFadeRoutine = StartCoroutine(FadeTo(0f, FadeDuration));
        }
    }

    void BuildOverlay()
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        fadeCanvasGroup = GetComponent<CanvasGroup>();
        fadeCanvasGroup.alpha = 1f;
        fadeCanvasGroup.interactable = true;
        fadeCanvasGroup.blocksRaycasts = true;

        GameObject imageObject = new GameObject("Fade", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(transform, false);

        RectTransform imageRect = imageObject.GetComponent<RectTransform>();
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;

        Image fadeImage = imageObject.GetComponent<Image>();
        fadeImage.color = Color.black;
        fadeImage.raycastTarget = true;
    }

    public static void LoadScene(string sceneName)
    {
        LoadScene(sceneName, FadeDuration, FadeDuration);
    }

    public static void LoadScene(string sceneName, float fadeOutDuration,
        float fadeInDuration)
    {
        if (instance == null)
        {
            CreateTransitionOverlay();
        }

        if (!instance.isTransitioning)
        {
            if (instance.openingFadeRoutine != null)
            {
                instance.StopCoroutine(instance.openingFadeRoutine);
                instance.openingFadeRoutine = null;
            }

            instance.StartCoroutine(instance.LoadSceneRoutine(sceneName,
                fadeOutDuration, fadeInDuration));
        }
    }

    IEnumerator LoadSceneRoutine(string sceneName, float fadeOutDuration,
        float fadeInDuration)
    {
        isTransitioning = true;
        yield return FadeTo(1f, fadeOutDuration);

        Time.timeScale = 1f;
        AsyncOperation loadOperation = SceneManager.LoadSceneAsync(sceneName);
        while (!loadOperation.isDone)
        {
            yield return null;
        }

        if (WaitCondition != null)
        {
            while (!WaitCondition())
            {
                yield return null;
            }
            // Clear the condition so it doesn't affect future scene loads.
            WaitCondition = null;
        }

        yield return FadeTo(0f, fadeInDuration);
        isTransitioning = false;
    }

    IEnumerator FadeTo(float targetAlpha, float duration)
    {
        float startAlpha = fadeCanvasGroup.alpha;
        fadeCanvasGroup.blocksRaycasts = true;
        fadeCanvasGroup.interactable = true;

        float elapsed = 0f;
        duration = Mathf.Max(0.01f, duration);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            fadeCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha,
                Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        fadeCanvasGroup.alpha = targetAlpha;
        bool isVisible = targetAlpha > 0f;
        fadeCanvasGroup.blocksRaycasts = isVisible;
        fadeCanvasGroup.interactable = isVisible;
        openingFadeRoutine = null;
    }
}
