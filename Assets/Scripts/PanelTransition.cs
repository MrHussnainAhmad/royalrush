using System.Collections;
using UnityEngine;

public sealed class PanelTransition : MonoBehaviour
{
    CanvasGroup canvasGroup;
    RectTransform rectTransform;
    Coroutine animationRoutine;

    void Awake()
    {
        EnsureInitialized();
    }

    void EnsureInitialized()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        rectTransform = transform as RectTransform;
    }

    public void Show(float startScale, float duration)
    {
        gameObject.SetActive(true);
        EnsureInitialized();
        StartAnimation(true, startScale, duration);
    }

    public void Hide(float duration)
    {
        EnsureInitialized();
        StartAnimation(false, 0.95f, duration);
    }

    public void HideFadeOnly(float duration)
    {
        EnsureInitialized();

        if (animationRoutine != null)
        {
            StopCoroutine(animationRoutine);
        }

        animationRoutine = StartCoroutine(FadeOut(duration));
    }

    public void ShowFadeOnly(float duration)
    {
        gameObject.SetActive(true);
        EnsureInitialized();

        if (animationRoutine != null)
        {
            StopCoroutine(animationRoutine);
        }

        animationRoutine = StartCoroutine(FadeIn(duration));
    }

    public void HideImmediate()
    {
        EnsureInitialized();
        if (animationRoutine != null)
        {
            StopCoroutine(animationRoutine);
            animationRoutine = null;
        }

        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        gameObject.SetActive(false);
    }

    IEnumerator FadeIn(float duration)
    {
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;

        float elapsed = 0f;
        duration = Mathf.Max(0.01f, duration);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            canvasGroup.alpha = 1f - Mathf.Pow(1f - t, 3f);
            yield return null;
        }

        canvasGroup.alpha = 1f;
        animationRoutine = null;
    }

    IEnumerator FadeOut(float duration)
    {
        float startAlpha = canvasGroup.alpha;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        float elapsed = 0f;
        duration = Mathf.Max(0.01f, duration);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
            yield return null;
        }

        canvasGroup.alpha = 0f;
        animationRoutine = null;
        gameObject.SetActive(false);
    }

    void StartAnimation(bool showing, float hiddenScale, float duration)
    {
        if (animationRoutine != null)
        {
            StopCoroutine(animationRoutine);
        }

        animationRoutine = StartCoroutine(Animate(showing, hiddenScale, duration));
    }

    IEnumerator Animate(bool showing, float hiddenScale, float duration)
    {
        float startAlpha = canvasGroup.alpha;
        float targetAlpha = showing ? 1f : 0f;
        Vector3 startScale = rectTransform != null ? rectTransform.localScale : Vector3.one;
        Vector3 targetScale = Vector3.one * (showing ? 1f : hiddenScale);

        if (showing)
        {
            startAlpha = 0f;
            canvasGroup.alpha = 0f;
            startScale = Vector3.one * hiddenScale;
            if (rectTransform != null)
            {
                rectTransform.localScale = startScale;
            }
        }

        canvasGroup.interactable = showing;
        canvasGroup.blocksRaycasts = showing;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = 1f - Mathf.Pow(1f - t, 3f);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, easedT);

            if (rectTransform != null)
            {
                rectTransform.localScale = Vector3.Lerp(startScale, targetScale, easedT);
            }

            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        if (rectTransform != null)
        {
            rectTransform.localScale = targetScale;
        }

        animationRoutine = null;
        if (!showing)
        {
            gameObject.SetActive(false);
        }
    }
}
