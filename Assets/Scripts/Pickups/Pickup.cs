using System.Collections.Generic;
using UnityEngine;

public abstract class Pickup : MonoBehaviour, IRuntimePoolable
{
    [SerializeField] float RotationSpeed = 100f;
    [SerializeField] float hoverHeight = 0.35f;
    [SerializeField] float bobHeight = 0.12f;
    [SerializeField] float bobSpeed = 2.4f;
    [SerializeField] AudioClip pickupSound;
    [SerializeField, Range(0f, 1f)] float pickupSoundVolume = 1f;

    const string PlayerString = "Player";
    static readonly List<Pickup> AnimatedPickups = new List<Pickup>();
    static PickupAnimationDriver animationDriver;

    bool isCollected;
    Vector3 hoverLocalPosition;
    float bobOffset;
    bool isBeingAttracted;
    Transform attractionTarget;
    Vector3 attractionStartPosition;
    Vector3 attractionStartScale;
    float attractionDuration;
    float attractionElapsed;
    Collider[] pickupColliders;
    bool[] initialColliderStates;

    protected virtual void Awake()
    {
        pickupColliders = GetComponentsInChildren<Collider>(true);
        initialColliderStates = new bool[pickupColliders.Length];
        for (int i = 0; i < pickupColliders.Length; i++)
        {
            initialColliderStates[i] = pickupColliders[i].enabled;
        }

        ResetPresentationOrigin();
    }

    protected virtual void OnEnable()
    {
        if (!Application.isPlaying || AnimatedPickups.Contains(this))
        {
            return;
        }

        AnimatedPickups.Add(this);
        EnsureAnimationDriver();
    }

    protected virtual void OnDisable()
    {
        AnimatedPickups.Remove(this);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(PlayerString))
        {
            Collect();
        }
    }

    public void Collect()
    {
        if (isCollected ||
            (GameManager.Instance != null && GameManager.Instance.GameOver))
        {
            return;
        }

        isCollected = true;
        CompletePickup();
    }

    public void CollectTowards(Transform target, float duration = 0.22f)
    {
        if (isCollected || target == null ||
            (GameManager.Instance != null && GameManager.Instance.GameOver))
        {
            return;
        }

        isCollected = true;
        isBeingAttracted = true;

        for (int i = 0; i < pickupColliders.Length; i++)
        {
            pickupColliders[i].enabled = false;
        }

        transform.SetParent(null, true);
        attractionTarget = target;
        attractionStartPosition = transform.position;
        attractionStartScale = transform.localScale;
        attractionDuration = Mathf.Max(0.05f, duration);
        attractionElapsed = 0f;
    }

    public static void AttractNearby(Transform target, float centerLane,
        float lateralRange, float longitudinalRange, float verticalRange)
    {
        if (target == null)
        {
            return;
        }

        Vector3 targetPosition = target.position;

        for (int i = AnimatedPickups.Count - 1; i >= 0; i--)
        {
            Pickup pickup = AnimatedPickups[i];
            if (pickup == null)
            {
                AnimatedPickups.RemoveAt(i);
                continue;
            }

            if (pickup.isCollected || !(pickup is Coin || pickup is Apple))
            {
                continue;
            }

            Vector3 pickupPosition = pickup.transform.position;
            if (!IsWithinPickupRange(pickupPosition, targetPosition,
                centerLane, lateralRange, longitudinalRange, verticalRange))
            {
                continue;
            }

            pickup.CollectTowards(target);
        }
    }

    public static void CollectNearbyCoins(Transform target, float centerLane,
        float lateralRange, float longitudinalRange, float verticalRange)
    {
        if (target == null)
        {
            return;
        }

        Vector3 targetPosition = target.position;

        for (int i = AnimatedPickups.Count - 1; i >= 0; i--)
        {
            Pickup pickup = AnimatedPickups[i];
            if (pickup == null)
            {
                AnimatedPickups.RemoveAt(i);
                continue;
            }

            if (pickup.isCollected || !(pickup is Coin) ||
                !IsWithinPickupRange(pickup.transform.position,
                    targetPosition, centerLane, lateralRange,
                    longitudinalRange, verticalRange))
            {
                continue;
            }

            pickup.Collect();
        }
    }

    public static bool IsWithinPickupRange(Vector3 pickupPosition,
        Vector3 targetPosition, float centerLane, float lateralRange,
        float longitudinalRange, float verticalRange)
    {
        return Mathf.Abs(pickupPosition.x - centerLane) <=
                Mathf.Max(0f, lateralRange) &&
            Mathf.Abs(pickupPosition.z - targetPosition.z) <=
                Mathf.Max(0f, longitudinalRange) &&
            Mathf.Abs(pickupPosition.y - targetPosition.y) <=
                Mathf.Max(0f, verticalRange);
    }

    void CompletePickup()
    {
        if (GameManager.Instance == null || !GameManager.Instance.GameOver)
        {
            PickupSoundPlayer.Play(pickupSound, pickupSoundVolume);
            OnPickup();
        }

        RuntimeObjectPool.Release(gameObject);
    }

    public void OnSpawnedFromPool()
    {
        isCollected = false;
        isBeingAttracted = false;
        attractionTarget = null;
        attractionElapsed = 0f;

        for (int i = 0; i < pickupColliders.Length; i++)
        {
            pickupColliders[i].enabled = initialColliderStates[i];
        }

        ResetPresentationOrigin();
    }

    public void OnReturnedToPool()
    {
        isCollected = false;
        isBeingAttracted = false;
        attractionTarget = null;
        attractionElapsed = 0f;
    }

    void ResetPresentationOrigin()
    {
        hoverLocalPosition = transform.localPosition + Vector3.up * hoverHeight;
        bobOffset = transform.position.x * 0.37f + transform.position.z * 0.11f;
    }

    void UpdatePresentation(float presentationTime, float deltaTime)
    {
        if (isBeingAttracted)
        {
            UpdateAttraction(deltaTime);
            return;
        }

        if (isCollected)
        {
            return;
        }

        float bob = Mathf.Sin((presentationTime + bobOffset) * bobSpeed) * bobHeight;
        transform.localPosition = hoverLocalPosition + Vector3.up * bob;
        transform.Rotate(0f, RotationSpeed * deltaTime, 0f, Space.Self);
    }

    void UpdateAttraction(float deltaTime)
    {
        if (attractionTarget == null)
        {
            RuntimeObjectPool.Release(gameObject);
            return;
        }

        attractionElapsed += deltaTime;
        float progress = Mathf.Clamp01(attractionElapsed / attractionDuration);
        float easedProgress = progress * progress * (3f - 2f * progress);
        Vector3 targetPosition = attractionTarget.position + Vector3.up * 0.9f;

        transform.position = Vector3.Lerp(attractionStartPosition,
            targetPosition, easedProgress);
        transform.localScale = Vector3.Lerp(attractionStartScale,
            attractionStartScale * 0.35f, easedProgress);

        if (progress >= 1f)
        {
            CompletePickup();
        }
    }

    static void EnsureAnimationDriver()
    {
        if (animationDriver != null)
        {
            return;
        }

        GameObject driverObject = new GameObject("Pickup Animation System");
        driverObject.hideFlags = HideFlags.HideAndDontSave;
        DontDestroyOnLoad(driverObject);
        animationDriver = driverObject.AddComponent<PickupAnimationDriver>();
    }

    internal static void UpdatePresentations(float presentationTime, float deltaTime)
    {
        for (int i = AnimatedPickups.Count - 1; i >= 0; i--)
        {
            Pickup pickup = AnimatedPickups[i];
            if (pickup == null)
            {
                AnimatedPickups.RemoveAt(i);
                continue;
            }

            pickup.UpdatePresentation(presentationTime, deltaTime);
        }
    }

    protected abstract void OnPickup();
}

sealed class PickupAnimationDriver : MonoBehaviour
{
    void Update()
    {
        Pickup.UpdatePresentations(Time.time, Time.deltaTime);
    }
}

sealed class PickupSoundPlayer : MonoBehaviour
{
    static AudioSource audioSource;

    public static void Play(AudioClip clip, float volume)
    {
        if (clip == null || volume <= 0f || GameSettings.SoundVolume <= 0f)
        {
            return;
        }

        if (audioSource == null)
        {
            GameObject playerObject = new GameObject("Pickup Sound Player");
            playerObject.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(playerObject);
            audioSource = playerObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
            audioSource.dopplerLevel = 0f;
            audioSource.priority = 64;
        }

        audioSource.PlayOneShot(clip,
            Mathf.Clamp01(volume) * GameSettings.SoundVolume);
    }
}
