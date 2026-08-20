using UnityEngine;

public class SurpriseFence : MonoBehaviour
{
    [SerializeField] float triggerDistance = 15f;
    [SerializeField] float extraHeight = 2f;
    [SerializeField] float growSpeed = 10f;
    [SerializeField, Range(0f, 1f)] float surpriseChance = 0.2f;
    [Tooltip("Visual child that grows for a surprise fence. The collider root is never scaled.")]
    [SerializeField] Transform visualRoot;

    Transform playerTransform;
    bool isSurprise;
    bool triggered;
    Vector3 originalVisualScale;
    Vector3 targetVisualScale;
    float runtimeSurpriseChance = -1f;

    public bool IsSurprise => isSurprise;

    void OnEnable()
    {
        // Re-enable any colliders that might have been disabled during a hit.
        var colliders = GetComponentsInChildren<Collider>(true);
        foreach (var col in colliders) col.enabled = true;

        RollSurpriseState();
        triggered = false;
        
        ResolveVisualRoot();

        // Only the rendered model grows. Scaling this component's transform
        // also scaled the root BoxCollider, making surprise fences collide
        // much earlier than normal fences.
        if (visualRoot != null)
        {
            originalVisualScale = visualRoot.localScale;
            targetVisualScale = originalVisualScale +
                new Vector3(0f, extraHeight, 0f);
        }

        if (isSurprise && playerTransform == null)
        {
            var player = FindAnyObjectByType<PlayerContoller>();
            if (player != null) playerTransform = player.transform;
        }
    }

    void OnDisable()
    {
        // Reset only the presentation for object-pool reuse.
        if (visualRoot != null)
        {
            visualRoot.localScale = originalVisualScale;
        }

        runtimeSurpriseChance = -1f;
    }

    public void ConfigureSurpriseChance(float chance)
    {
        runtimeSurpriseChance = Mathf.Clamp01(chance);
        RollSurpriseState();
        triggered = false;

        if (isSurprise && playerTransform == null)
        {
            PlayerContoller player = FindAnyObjectByType<PlayerContoller>();
            playerTransform = player != null ? player.transform : null;
        }
    }

    void RollSurpriseState()
    {
        float chance = runtimeSurpriseChance >= 0f
            ? runtimeSurpriseChance
            : surpriseChance;
        isSurprise = Random.value <= Mathf.Clamp01(chance);
    }

    void Update()
    {
        if (!isSurprise || playerTransform == null) return;

        if (!triggered)
        {
            // Check distance on Z axis (player running forward).
            float distanceZ = transform.position.z - playerTransform.position.z;
            if (distanceZ > 0f && distanceZ <= triggerDistance)
            {
                triggered = true;
            }
        }

        if (triggered)
        {
            // Grow the visual child while preserving the normal collider.
            if (visualRoot != null)
            {
                visualRoot.localScale = Vector3.Lerp(
                    visualRoot.localScale, targetVisualScale,
                    Time.deltaTime * growSpeed);
            }
        }
    }

    void ResolveVisualRoot()
    {
        if (visualRoot == null)
        {
            visualRoot = transform.Find("Model");
        }
    }
}
