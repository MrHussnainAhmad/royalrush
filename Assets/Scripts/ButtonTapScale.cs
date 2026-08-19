using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class ButtonTapScale : MonoBehaviour, IPointerDownHandler,
    IPointerUpHandler, IPointerExitHandler
{
    [SerializeField, Range(0.75f, 0.99f)] float pressedScale = 0.92f;
    [SerializeField, Min(0.01f)] float shrinkDuration = 0.055f;
    [SerializeField, Min(0.01f)] float returnDuration = 0.09f;
    [SerializeField, Min(0f)] float minimumPressedTime = 0.065f;

    Button button;
    Vector3 restingScale;
    Vector3 animationStartScale;
    Vector3 targetScale;
    float animationStartedAt;
    float animationDuration;
    float earliestReturnTime;
    bool pointerHeld;
    bool returning;

    void Awake()
    {
        button = GetComponent<Button>();
        CaptureRestingScale();
    }

    void OnEnable()
    {
        button ??= GetComponent<Button>();
        CaptureRestingScale();
    }

    void Update()
    {
        if (!pointerHeld && !returning &&
            Time.unscaledTime >= earliestReturnTime &&
            transform.localScale != restingScale)
        {
            BeginAnimation(restingScale, returnDuration);
            returning = true;
        }

        float duration = Mathf.Max(0.01f, animationDuration);
        float progress = Mathf.Clamp01((Time.unscaledTime - animationStartedAt) /
            duration);
        float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);
        transform.localScale = Vector3.LerpUnclamped(animationStartScale,
            targetScale, easedProgress);

        if (progress >= 1f && returning)
        {
            transform.localScale = restingScale;
            returning = false;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (button == null || !button.IsInteractable())
        {
            return;
        }

        if (!pointerHeld && !returning)
        {
            CaptureRestingScale();
        }

        pointerHeld = true;
        returning = false;
        earliestReturnTime = Time.unscaledTime + minimumPressedTime;
        BeginAnimation(restingScale * pressedScale, shrinkDuration);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ReleasePointer();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ReleasePointer();
    }

    void ReleasePointer()
    {
        if (!pointerHeld)
        {
            return;
        }

        pointerHeld = false;
        if (Time.unscaledTime >= earliestReturnTime)
        {
            BeginAnimation(restingScale, returnDuration);
            returning = true;
        }
    }

    void CaptureRestingScale()
    {
        restingScale = transform.localScale;
        animationStartScale = restingScale;
        targetScale = restingScale;
        animationStartedAt = Time.unscaledTime;
        animationDuration = 0.01f;
        earliestReturnTime = 0f;
        pointerHeld = false;
        returning = false;
    }

    void BeginAnimation(Vector3 destination, float duration)
    {
        animationStartScale = transform.localScale;
        targetScale = destination;
        animationStartedAt = Time.unscaledTime;
        animationDuration = Mathf.Max(0.01f, duration);
    }

    void OnDisable()
    {
        transform.localScale = restingScale;
        pointerHeld = false;
        returning = false;
    }
}

public static class ButtonTapScaleInstaller
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        ButtonTapScaleDriver.EnsureExists();
    }
}

sealed class ButtonTapScaleDriver : MonoBehaviour
{
    const float ScanInterval = 1f;
    static ButtonTapScaleDriver instance;
    float nextScanTime;

    public static void EnsureExists()
    {
        if (instance != null)
        {
            instance.AddEffectsToButtons();
            return;
        }

        GameObject driverObject = new GameObject("Button Tap Effect System");
        driverObject.hideFlags = HideFlags.HideAndDontSave;
        DontDestroyOnLoad(driverObject);
        instance = driverObject.AddComponent<ButtonTapScaleDriver>();
        instance.AddEffectsToButtons();
    }

    void Update()
    {
        if (Time.unscaledTime < nextScanTime)
        {
            return;
        }

        AddEffectsToButtons();
    }

    void AddEffectsToButtons()
    {
        nextScanTime = Time.unscaledTime + ScanInterval;
        Button[] buttons = Object.FindObjectsByType<Button>(
            FindObjectsInactive.Include);

        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button != null && button.GetComponent<ButtonTapScale>() == null)
            {
                button.gameObject.AddComponent<ButtonTapScale>();
            }
        }
    }
}
