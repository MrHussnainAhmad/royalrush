using UnityEngine;

public class PlayerCollisionHandler : MonoBehaviour
{
    public const int FatalFenceHitCount = 3;

    [SerializeField] Animator animator;
    [Tooltip("Use the Animator on the currently selected runtime character instead of the assigned fallback Animator.")]
    [SerializeField] bool useActiveCharacterAnimator = true;
    [SerializeField] float collisionCoolDown = 0.5f;
    [SerializeField] float adjustChangeMoveSpeed = -0.5f;
    [SerializeField, Min(0f)] float fenceRepeatHitWindow = 1f;
    [SerializeField, Min(0f)] float normalFenceJumpClearanceHeight = 0.9f;

    float nextAllowedCollisionTime;
    float lastFenceStumbleTime = float.NegativeInfinity;
    int fenceHitStreak;

    LevelGenerator levelGenerator;
    PlayerContoller playerController;

    void Start()
    {
        // The selected skin is installed during PlayerContoller.Awake. Always
        // resolve the live Animator here instead of keeping the scene's old King.
        Animator activeAnimator = useActiveCharacterAnimator
            ? GetComponentInChildren<Animator>()
            : null;
        if (activeAnimator != null || animator == null)
        {
            animator = activeAnimator;
        }

        levelGenerator = FindAnyObjectByType<LevelGenerator>();
        playerController = GetComponent<PlayerContoller>();
        nextAllowedCollisionTime = Time.time;
    }

    void OnCollisionEnter(Collision other)
    {
        TryHandleObstacleHit(other.collider);
    }

    bool TryHandleObstacleHit(Collider other)
    {
        Transform hazardRoot = FindHazardRoot(other);
        if (hazardRoot == null)
        {
            return false;
        }

        // A physics callback is the authoritative proof that the player's
        // collider touched a rock. Some rocks sit beside the outer lane and
        // use a wide trigger, so their transform centre is intentionally
        // outside the lane even when the trigger itself overlaps the player.
        // Handle them before the centre-based lane filter below.
        if (IsRockHazard(other))
        {
            if (PowerUpManager.IsFlashActive)
            {
                return false;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.PlayerGameOver(
                    GameManager.GameOverReason.Rock);
            }
            return true;
        }

        // During a smooth lane change the capsule passes between lane centers.
        // Only the selected destination lane is authoritative for a hit. This
        // prevents the player from stumbling on the obstacle they have already
        // dodged or on decorative side-rock triggers outside the playable lane.
        if (playerController != null &&
            !playerController.IsWorldXInTargetLane(hazardRoot.position.x))
        {
            return false;
        }

        if (IsFenceHazardName(hazardRoot.name))
        {
            var surprise = hazardRoot.GetComponent<SurpriseFence>();
            bool isSurprise = surprise != null && surprise.IsSurprise;

            // The player's full-height gameplay capsule intentionally remains
            // enabled in the air for pickups and other hazards. Its lower edge
            // can still overlap a low fence even when the visible character has
            // clearly jumped it, so normal fences use jump clearance as the
            // authoritative gameplay rule.
            if (!isSurprise && playerController != null &&
                playerController.HasJumpClearance(
                    normalFenceJumpClearanceHeight))
            {
                return false;
            }

            bool hit = HandleFenceObstacleHit(isSurprise);
            
            // Only disable colliders for normal fences so player passes through.
            // Surprise fences cause instant game over, so they should remain solid.
            if (hit && hazardRoot != null && !isSurprise)
            {
                var cols = hazardRoot.GetComponentsInChildren<Collider>();
                foreach (var c in cols) c.enabled = false;
            }
            return hit;
        }

        bool rockHit = HandleIncomingObstacleHit();
        if (rockHit && hazardRoot != null)
        {
            var cols = hazardRoot.GetComponentsInChildren<Collider>();
            foreach (var c in cols) c.enabled = false;
        }
        return rockHit;
    }

    bool HandleFenceObstacleHit(bool isSurprise = false)
    {
        if (!CanProcessObstacleHit())
        {
            return false;
        }

        float now = Time.time;
        int nextStreak = NextFenceHitStreak(fenceHitStreak, lastFenceStumbleTime,
            now, fenceRepeatHitWindow);

        if (isSurprise)
        {
            nextStreak = FatalFenceHitCount;
        }

        // Third consecutive fence hit in the window ends the run with Stumble.
        if (nextStreak >= FatalFenceHitCount)
        {
            fenceHitStreak = 0;
            lastFenceStumbleTime = float.NegativeInfinity;
            nextAllowedCollisionTime = now + collisionCoolDown;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.PlayerGameOver(
                    GameManager.GameOverReason.Fence);
            }

            return true;
        }

        if (!HandleIncomingObstacleHit())
        {
            return false;
        }

        fenceHitStreak = nextStreak;
        lastFenceStumbleTime = now;
        return true;
    }

    public bool HandleIncomingObstacleHit()
    {
        if (!CanProcessObstacleHit())
        {
            return false;
        }

        levelGenerator?.ChangeChunkSpeed(adjustChangeMoveSpeed);
        
        if (playerController != null)
        {
            playerController.PlayRockStumble();
        }
        else if (animator != null)
        {
            animator.SetTrigger("Hit");
        }
        
        nextAllowedCollisionTime = Time.time + collisionCoolDown;
        return true;
    }

    bool CanProcessObstacleHit()
    {
        return !PowerUpManager.IsFlashActive && animator != null &&
            Time.time >= nextAllowedCollisionTime;
    }

    void OnTriggerEnter(Collider other)
    {
        TryHandleObstacleHit(other);
    }

    public void ResetFenceHitSequence()
    {
        fenceHitStreak = 0;
        lastFenceStumbleTime = float.NegativeInfinity;
    }

    public static bool IsFenceHazardName(string hazardName)
    {
        return !string.IsNullOrEmpty(hazardName) &&
            hazardName.StartsWith("Fence",
                System.StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsWithinFenceRepeatWindow(float previousHitTime,
        float currentHitTime, float windowSeconds)
    {
        return !float.IsNegativeInfinity(previousHitTime) &&
            currentHitTime >= previousHitTime &&
            currentHitTime - previousHitTime <= Mathf.Max(0f, windowSeconds);
    }

    public static int NextFenceHitStreak(int currentStreak, float previousHitTime,
        float currentHitTime, float windowSeconds)
    {
        if (IsWithinFenceRepeatWindow(previousHitTime, currentHitTime,
            windowSeconds))
        {
            return Mathf.Max(1, currentStreak) + 1;
        }

        return 1;
    }

    static Transform FindHazardRoot(Collider other)
    {
        if (other == null)
        {
            return null;
        }

        Transform current = other.transform;
        while (current != null)
        {
            if (current.CompareTag("OBSTACLE") || current.CompareTag("ROCK"))
            {
                return current;
            }

            current = current.parent;
        }

        Rigidbody attachedRigidbody = other.attachedRigidbody;
        if (attachedRigidbody != null &&
            (attachedRigidbody.CompareTag("OBSTACLE") ||
             attachedRigidbody.CompareTag("ROCK")))
        {
            return attachedRigidbody.transform;
        }

        return null;
    }

    public static bool IsRockHazard(Collider other)
    {
        return HasTagInHierarchy(other, "ROCK");
    }

    public static bool HasTagInHierarchy(Collider other, string requiredTag)
    {
        if (other == null || string.IsNullOrEmpty(requiredTag))
        {
            return false;
        }

        Transform current = other.transform;
        while (current != null)
        {
            if (current.CompareTag(requiredTag))
            {
                return true;
            }

            current = current.parent;
        }

        Rigidbody attachedRigidbody = other.attachedRigidbody;
        if (attachedRigidbody != null &&
            attachedRigidbody.CompareTag(requiredTag))
        {
            return true;
        }

        return false;
    }
}
