using UnityEngine;

public class SurpriseFence : MonoBehaviour
{
    [SerializeField] float triggerDistance = 15f;
    [SerializeField] float extraHeight = 2f;
    [SerializeField] float growSpeed = 10f;
    [SerializeField, Range(0f, 1f)] float surpriseChance = 0.2f;

    Transform playerTransform;
    bool isSurprise;
    bool triggered;
    Vector3 originalScale;
    Vector3 targetScale;

    public bool IsSurprise => isSurprise;

    void OnEnable()
    {
        // Re-enable any colliders that might have been disabled during a hit.
        var colliders = GetComponentsInChildren<Collider>(true);
        foreach (var col in colliders) col.enabled = true;

        // Only a random few fences become surprise fences.
        isSurprise = Random.value <= surpriseChance;
        triggered = false;
        
        // Save base scale so we can reset it when returned to object pool.
        originalScale = transform.localScale;
        targetScale = originalScale + new Vector3(0f, extraHeight, 0f);

        if (isSurprise && playerTransform == null)
        {
            var player = FindAnyObjectByType<PlayerContoller>();
            if (player != null) playerTransform = player.transform;
        }
    }

    void OnDisable()
    {
        // Reset scale for object pool.
        transform.localScale = originalScale;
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
            // Grow the fence quickly.
            transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.deltaTime * growSpeed);
        }
    }
}
