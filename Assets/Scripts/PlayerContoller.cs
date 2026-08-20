using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class PlayerContoller : MonoBehaviour
{
    enum BufferedAction
    {
        None,
        Jump,
        Slide
    }

    static readonly int JumpState = Animator.StringToHash("Base Layer.Jump");
    static readonly int SlideState = Animator.StringToHash("Base Layer.slide");
    static readonly int RunState = Animator.StringToHash("Base Layer.Run");
    static readonly int StumbleState =
        Animator.StringToHash("Base Layer.mixamo");
    static readonly int FallFlatState =
        Animator.StringToHash("Base Layer.FallFlat");
    static readonly int MenuIdleState =
        Animator.StringToHash("Base Layer.MenuIdle");

    Vector2 movement;
    Vector2 touchStartPosition;
    Rigidbody rigidbody;
    Animator animator;
    CapsuleCollider capsuleCollider;
    LevelGenerator levelGenerator;
    Transform characterVisual;
    Transform animatedVisualRoot;
    Vector3 animatedVisualBaseLocalPosition;
    Quaternion animatedVisualBaseLocalRotation;
    bool animatorBaseApplyRootMotion;
    AnimatorUpdateMode animatorBaseUpdateMode;
    float animatorBaseSpeed;

    bool isTrackingTouch;
    int heldHorizontalDirection;

    int targetLane;
    float laneTargetX;
    float laneVelocity;
    bool isChangingLane;
    Quaternion characterVisualBaseRotation;
    float visualLaneDirection;
    float visualLaneDirectionVelocity;

    float groundHeight;
    float jumpElapsed;
    float currentJumpHeight;
    float currentJumpDuration;
    bool isJumping;
    bool isSuperBootJump;
    float airbornePickupScanElapsed;
    float slideCoinPickupScanElapsed;

    float slideElapsed;
    bool isSliding;
    bool slideAnimationStarted;
    float standingColliderHeight;
    Vector3 standingColliderCenter;

    BufferedAction bufferedAction;
    float bufferedActionExpiresAt;

    bool stabilizeVisualRoot = true;

    bool hasJumpState;
    bool hasSlideState;
    bool hasRunState;

    [Header("Movement")]
    [SerializeField] float movementSpeed = 5f;
    [SerializeField] float xClamp = 2.5f;
    [SerializeField] float zClamp = 3f;
    [SerializeField] float laneChangeDuration = 0.16f;

    [Header("Animator")]
    [Tooltip("When enabled, gameplay translation stays on the Player Rigidbody instead of animation root motion.")]
    [SerializeField] bool disableAnimatorRootMotion = true;

    [Header("Lane Presentation")]
    [Tooltip("Optional visual root. It is found automatically when left empty.")]
    [SerializeField] Transform characterVisualOverride;
    [SerializeField, Range(0f, 15f)] float laneLeanAngle = 8f;
    [SerializeField, Range(0f, 12f)] float laneTurnAngle = 5f;
    [SerializeField, Min(0.01f)] float laneLeanSmoothTime = 0.065f;

    [Header("Jump")]
    [SerializeField] float jumpHeight = 1.5f;
    [SerializeField, Min(0.01f)] float jumpTravelDistance = 6f;
    [SerializeField] float jumpDuration = 0.4f;
    [SerializeField, Min(0.01f)] float jumpAnimationSpeedMultiplier = 1.3f;
    [SerializeField] float superBootJumpHeight = 2.2f;
    [SerializeField, Min(0.01f)] float superBootJumpTravelDistance = 9.5f;
    [SerializeField] float superBootJumpDuration = 0.6333333f;

    [Header("Slide")]
    [Tooltip("Safety fallback used only if the Animator cannot enter the slide state.")]
    [SerializeField] float slideDuration = 1f;
    [SerializeField] float slideColliderHeight = 1f;
    [SerializeField] Vector3 slideCoinPickupRange = new Vector3(0.7f, 1.6f, 2f);
    [SerializeField, Min(0.02f)] float slideCoinPickupScanInterval = 0.04f;

    [Header("Airborne Pickup")]
    [SerializeField] Vector3 airbornePickupHalfExtents = new Vector3(0.7f, 1f, 0.9f);
    [SerializeField, Min(0.02f)] float airbornePickupScanInterval = 0.04f;

    [Header("Swipe")]
    [Tooltip("Fallback/maximum swipe threshold. Mobile uses a smaller DPI-aware threshold for consistent response across screens.")]
    [SerializeField] float minimumSwipeDistance = 45f;
    [Tooltip("Smallest responsive swipe threshold allowed after DPI scaling.")]
    [SerializeField, Min(0f)] float minimumResponsiveSwipeDistance = 22f;
    [SerializeField, Min(0f)] float inputBufferDuration = 0.12f;

    [Header("Rock Stumble")]
    [SerializeField] bool rockStumbleApplyRootMotion;
    [SerializeField] AnimatorUpdateMode rockStumbleUpdateMode =
        AnimatorUpdateMode.UnscaledTime;
    [SerializeField, Min(0f)] float rockStumblePlaybackSpeed = 1f;
    [SerializeField, Min(0f)] float rockStumbleCrossFadeDuration = 0.12f;

    [Header("Fence Fall Flat")]
    [SerializeField] bool fenceFallFlatApplyRootMotion;
    [SerializeField] AnimatorUpdateMode fenceFallFlatUpdateMode =
        AnimatorUpdateMode.UnscaledTime;
    [SerializeField, Min(0f)] float fenceFallFlatPlaybackSpeed = 1f;
    [SerializeField, Min(0f)] float fenceFallFlatCrossFadeDuration = 0.12f;

    void Awake()
    {
        // Swap only the visual below Player/Model before any gameplay component
        // caches the Animator. The Player root, physics and input stay untouched.
        CharacterVisualLoader.TryApplySavedCharacterToPlayer(transform);

        rigidbody = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>();
        capsuleCollider = GetComponent<CapsuleCollider>();
        levelGenerator = FindAnyObjectByType<LevelGenerator>();

        if (animator != null)
        {
            // The Rigidbody/controller is authoritative for all translation.
            // Root motion on the child model otherwise fights lane/jump movement
            // and presents as small frame-to-frame drift on mobile.
            animator.applyRootMotion = !disableAnimatorRootMotion;
            animatorBaseApplyRootMotion = animator.applyRootMotion;
            animatorBaseUpdateMode = animator.updateMode;
            animatorBaseSpeed = animator.speed;
            hasJumpState = animator.HasState(0, JumpState);
            hasSlideState = animator.HasState(0, SlideState);
            hasRunState = animator.HasState(0, RunState);
        }

        characterVisual = characterVisualOverride;
        if (characterVisual == null)
        {
            characterVisual = transform.Find("Model");
        }

        if (characterVisual == null && animator != null)
        {
            Transform animatorParent = animator.transform.parent;
            characterVisual = animatorParent != null && animatorParent != transform
                ? animatorParent
                : animator.transform;
        }

        if (characterVisual != null && characterVisual != transform)
        {
            characterVisualBaseRotation = characterVisual.localRotation;
        }
        else
        {
            characterVisual = null;
        }

        if (animator != null && animator.transform != transform)
        {
            animatedVisualRoot = animator.transform;
            animatedVisualBaseLocalPosition = animatedVisualRoot.localPosition;
            animatedVisualBaseLocalRotation = animatedVisualRoot.localRotation;
        }

        if (capsuleCollider != null)
        {
            standingColliderHeight = capsuleCollider.height;
            standingColliderCenter = capsuleCollider.center;
        }

        Vector3 startPosition = rigidbody.position;
        groundHeight = startPosition.y;
        float laneWidth = Mathf.Max(0.01f, Mathf.Abs(xClamp));
        targetLane = Mathf.Clamp(Mathf.RoundToInt(startPosition.x / laneWidth), -1, 1);
        laneTargetX = targetLane * laneWidth;

        PrepareRunningPresentation();
    }

    /// <summary>
    /// Keeps the runner visibly moving while Main is paused behind its scene
    /// transition. Input and Rigidbody movement remain disabled.
    /// </summary>
    public void PrepareRunningPresentation()
    {
        if (animator == null || !hasRunState)
        {
            return;
        }

        stabilizeVisualRoot = true;
        animator.applyRootMotion = false;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.speed = animatorBaseSpeed;
        animator.ResetTrigger("Hit");
        animator.ResetTrigger("Jump");
        animator.Play(RunState, 0, 0f);
        animator.Update(0f);
    }

    /// <summary>
    /// Restores gameplay animation timing without restarting the Run state, so
    /// gaining control feels continuous instead of producing a visible pause.
    /// </summary>
    public void BeginGameplayControl()
    {
        if (animator == null)
        {
            return;
        }

        animator.applyRootMotion = animatorBaseApplyRootMotion;
        animator.updateMode = animatorBaseUpdateMode;
        animator.speed = animatorBaseSpeed;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (hasRunState && state.fullPathHash != RunState &&
            !animator.IsInTransition(0))
        {
            animator.Play(RunState, 0, 0f);
            animator.Update(0f);
        }
    }

    void OnDisable()
    {
        movement = Vector2.zero;
        heldHorizontalDirection = 0;
        isTrackingTouch = false;
        bufferedAction = BufferedAction.None;
        ClearSuperBootJumpTraversal();
        isJumping = false;
        RestoreAnimatorPlaybackSpeed();
        isSliding = false;
        slideAnimationStarted = false;
        SetSlidingCollider(false);

        StabilizeAnimatedVisualRoot();

        if (characterVisual != null)
        {
            characterVisual.localRotation = characterVisualBaseRotation;
            visualLaneDirection = 0f;
            visualLaneDirectionVelocity = 0f;
        }
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame ||
                keyboard.upArrowKey.wasPressedThisFrame)
            {
                TryJump();
            }

            if (keyboard.leftArrowKey.wasPressedThisFrame)
            {
                MoveLeft();
            }

            if (keyboard.rightArrowKey.wasPressedThisFrame)
            {
                MoveRight();
            }

            if (keyboard.downArrowKey.wasPressedThisFrame ||
                keyboard.sKey.wasPressedThisFrame)
            {
                TrySlide();
            }
        }

        HandleTouchInput();
    }

    void LateUpdate()
    {
        if (animator != null)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            
            if (!stabilizeVisualRoot)
            {
                if (info.fullPathHash == RunState || info.fullPathHash == JumpState || info.fullPathHash == SlideState)
                {
                    stabilizeVisualRoot = true;
                    animator.applyRootMotion = animatorBaseApplyRootMotion;
                }
            }

            if (info.fullPathHash == StumbleState && !animator.IsInTransition(0))
            {
                if (info.normalizedTime >= 1f && hasRunState)
                {
                    animator.CrossFadeInFixedTime(RunState, 0.08f, 0, 0f);
                    animator.updateMode = animatorBaseUpdateMode;
                }
            }
        }

        // Humanoid clips can contain root offsets even with root motion disabled.
        // Keep those offsets on the skeleton only so slide never pushes the visible
        // runner sideways/backward or snaps it when the state ends.
        StabilizeAnimatedVisualRoot();
        UpdateLanePresentation();
    }

    public void Move(InputAction.CallbackContext context)
    {
        Vector2 input = context.ReadValue<Vector2>();
        int horizontalDirection = input.x < -0.5f ? -1 : input.x > 0.5f ? 1 : 0;

        if (horizontalDirection != 0 && horizontalDirection != heldHorizontalDirection)
        {
            if (horizontalDirection < 0)
            {
                MoveLeft();
            }
            else
            {
                MoveRight();
            }
        }

        heldHorizontalDirection = horizontalDirection;
        bool keyboardSlideHeld = Keyboard.current != null &&
            Keyboard.current.sKey.isPressed;
        float verticalMovement = keyboardSlideHeld && input.y < 0f
            ? 0f
            : input.y;
        movement = new Vector2(0f, verticalMovement);
    }

    void FixedUpdate()
    {
        Vector3 currentPosition = rigidbody.position;
        float nextX = UpdateLanePosition(currentPosition.x);
        float nextY = UpdateJumpPosition();
        float nextZ = Mathf.Clamp(currentPosition.z +
            movement.y * movementSpeed * Time.fixedDeltaTime, -zClamp, zClamp);

        Vector3 nextPosition = new Vector3(nextX, nextY, nextZ);
        rigidbody.MovePosition(nextPosition);

        if (isSliding)
        {
            CollectCoinsDuringSlide(nextPosition);
        }

        UpdateSlide();

        if (isJumping)
        {
            CollectPickupsBelow(nextPosition);
        }

        ConsumeBufferedAction();
    }

    float UpdateLanePosition(float currentX)
    {
        if (!isChangingLane)
        {
            return laneTargetX;
        }

        // A critically damped spring reacts sooner than a traditional ease-in curve,
        // while preserving velocity when a second swipe arrives mid-lane-change.
        float smoothTime = Mathf.Max(0.025f, laneChangeDuration * 0.32f);
        float nextX = Mathf.SmoothDamp(currentX, laneTargetX, ref laneVelocity,
            smoothTime, Mathf.Infinity, Time.fixedDeltaTime);

        if (Mathf.Abs(nextX - laneTargetX) <= 0.008f &&
            Mathf.Abs(laneVelocity) <= 0.12f)
        {
            isChangingLane = false;
            nextX = laneTargetX;
            laneVelocity = 0f;
        }

        return nextX;
    }

    float UpdateJumpPosition()
    {
        if (!isJumping)
        {
            return groundHeight;
        }

        jumpElapsed += Time.fixedDeltaTime;
        float progress = Mathf.Clamp01(jumpElapsed / currentJumpDuration);
        float height = isSuperBootJump
            ? Mathf.Sin(progress * Mathf.PI) * currentJumpHeight
            : GetResponsiveJumpHeight(progress, currentJumpHeight);

        if (progress >= 1f)
        {
            isJumping = false;
            RestoreAnimatorPlaybackSpeed();
            ClearSuperBootJumpTraversal();
            return groundHeight;
        }

        return groundHeight + height;
    }

    void HandleTouchInput()
    {
        if (Touchscreen.current == null)
        {
            return;
        }

        var touch = Touchscreen.current.primaryTouch;

        if (touch.press.wasPressedThisFrame)
        {
            int touchId = touch.touchId.ReadValue();
            bool startedOverUI = EventSystem.current != null &&
                                 EventSystem.current.IsPointerOverGameObject(touchId);

            isTrackingTouch = !startedOverUI;
            if (isTrackingTouch)
            {
                touchStartPosition = touch.position.ReadValue();
            }
        }

        if (!isTrackingTouch)
        {
            return;
        }

        // A released or cancelled touch ends the continuous gesture. Check this
        // before measuring the delta so a final release frame cannot accidentally
        // trigger another action.
        if (touch.press.wasReleasedThisFrame || !touch.press.isPressed)
        {
            isTrackingTouch = false;
            return;
        }

        Vector2 currentTouchPosition = touch.position.ReadValue();
        Vector2 swipeDelta = currentTouchPosition - touchStartPosition;

        float swipeThreshold = GetSwipeThreshold();
        if (swipeDelta.sqrMagnitude < swipeThreshold * swipeThreshold)
        {
            return;
        }

        // One physical gesture must produce exactly one gameplay action. The old
        // segmented behavior could move from the left lane all the way to the
        // right lane during one long swipe on high-resolution phones.
        isTrackingTouch = false;

        if (Mathf.Abs(swipeDelta.x) > Mathf.Abs(swipeDelta.y))
        {
            if (swipeDelta.x < 0f)
            {
                MoveLeft();
            }
            else
            {
                MoveRight();
            }
        }
        else if (swipeDelta.y > 0f)
        {
            TryJump();
        }
        else
        {
            TrySlide();
        }
    }

    float GetSwipeThreshold()
    {
        float maximumThreshold = Mathf.Max(minimumResponsiveSwipeDistance,
            minimumSwipeDistance);
        float reportedDpi = Screen.dpi;

        if (reportedDpi > 0f)
        {
            // Roughly 1.4 mm of travel, clamped because Android DPI reports are
            // not always exact.
            return Mathf.Clamp(reportedDpi * 0.055f,
                minimumResponsiveSwipeDistance, maximumThreshold);
        }

        return Mathf.Clamp(Screen.height * 0.018f,
            minimumResponsiveSwipeDistance, maximumThreshold);
    }

    void TryJump()
    {
        if (isJumping)
        {
            BufferAction(BufferedAction.Jump);
            return;
        }

        StartJump();
    }

    void StartJump()
    {
        bufferedAction = BufferedAction.None;
        isJumping = true;
        jumpElapsed = 0f;
        isSuperBootJump = PowerUpManager.IsSuperBootActive;
        currentJumpHeight = isSuperBootJump ? superBootJumpHeight : jumpHeight;
        float fallbackDuration = isSuperBootJump
            ? superBootJumpDuration
            : jumpDuration;
        float travelDistance = isSuperBootJump
            ? superBootJumpTravelDistance
            : jumpTravelDistance;
        float trackSpeed = levelGenerator != null
            ? levelGenerator.MoveSpeed
            : 0f;
        currentJumpDuration = trackSpeed > 0.01f
            ? travelDistance / trackSpeed
            : fallbackDuration;

        airbornePickupScanElapsed = airbornePickupScanInterval;
        groundHeight = rigidbody.position.y;
        MissionSystem.Report(MissionMetric.Jump);

        if (animator == null)
        {
            return;
        }

        animator.speed = animatorBaseSpeed * Mathf.Max(0.01f,
            jumpAnimationSpeedMultiplier);

        if (hasJumpState)
        {
            animator.CrossFadeInFixedTime(JumpState, 0.04f, 0, 0f);
        }
        else
        {
            animator.SetTrigger("Jump");
        }
    }

    public static float GetResponsiveJumpHeight(float progress,
        float maximumHeight)
    {
        float normalizedProgress = Mathf.Clamp01(progress);
        return Mathf.Max(0f, maximumHeight) * 4f * normalizedProgress *
            (1f - normalizedProgress);
    }

    public bool HasJumpClearance(float minimumHeightAboveGround)
    {
        if (!isJumping || rigidbody == null)
        {
            return false;
        }

        float heightAboveGround = rigidbody.position.y - groundHeight;
        return heightAboveGround >= Mathf.Max(0f, minimumHeightAboveGround);
    }

    void RestoreAnimatorPlaybackSpeed()
    {
        if (animator != null)
        {
            animator.speed = animatorBaseSpeed;
        }
    }

    void ClearSuperBootJumpTraversal()
    {
        if (!isSuperBootJump)
        {
            return;
        }

        isSuperBootJump = false;
    }

    public bool PlayRockStumble()
    {
        return PlayUnscaledReaction(StumbleState, "mixamo",
            rockStumbleApplyRootMotion, rockStumbleUpdateMode,
            rockStumblePlaybackSpeed, rockStumbleCrossFadeDuration);
    }

    public bool PlayFallFlat()
    {
        return PlayUnscaledReaction(FallFlatState, "FallFlat",
            fenceFallFlatApplyRootMotion, fenceFallFlatUpdateMode,
            fenceFallFlatPlaybackSpeed, fenceFallFlatCrossFadeDuration);
    }

    /// <summary>
    /// Transitions the character to the idle animation while the respawn
    /// popup is on screen. Runs in UnscaledTime so it plays at timeScale 0.
    /// Call ResetAfterRespawn() when the player chooses to continue.
    /// </summary>
    public void PlayDeathIdle()
    {
        if (animator == null)
        {
            return;
        }

        // Restore animator to normal settings first, then switch to idle.
        // Keep UnscaledTime so the animation plays while timeScale == 0.
        animator.applyRootMotion = false;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.speed = animatorBaseSpeed;
        animator.ResetTrigger("Hit");
        animator.ResetTrigger("Jump");
        stabilizeVisualRoot = true;

        if (animator.HasState(0, MenuIdleState))
        {
            animator.CrossFadeInFixedTime("MenuIdle", 0.25f, 0, 0f);
        }
        else
        {
            // Fallback: just stop on whatever frame the stumble ended.
            animator.speed = 0f;
        }
    }

    bool PlayUnscaledReaction(int stateHash, string shortName, bool applyRootMotion,
        AnimatorUpdateMode updateMode, float playbackSpeed,
        float crossFadeDuration)
    {
        if (animator == null)
        {
            return false;
        }

        stabilizeVisualRoot = false;

        // Apply the specified root motion and update mode so the reaction behaves as configured
        // in the Inspector, allowing animations with built-in root movement to play correctly.
        animator.applyRootMotion = applyRootMotion;
        animator.updateMode = updateMode;
        animator.speed = playbackSpeed > 0f ? playbackSpeed : 1f;
        animator.ResetTrigger("Hit");
        animator.ResetTrigger("Jump");
        
        // Use CrossFadeInFixedTime for a smooth blend.
        animator.CrossFadeInFixedTime(shortName, crossFadeDuration, 0, 0f);
        
        // Force the animator to evaluate immediately to start the transition
        animator.Update(0f);
        
        return true;
    }

    public void ResetAfterRespawn()
    {
        ClearSuperBootJumpTraversal();
        isJumping = false;
        isSliding = false;
        slideAnimationStarted = false;
        jumpElapsed = 0f;
        slideElapsed = 0f;
        currentJumpHeight = 0f;
        bufferedAction = BufferedAction.None;
        bufferedActionExpiresAt = 0f;
        movement = Vector2.zero;
        heldHorizontalDirection = 0;
        SetSlidingCollider(false);
        stabilizeVisualRoot = true;

        if (rigidbody != null)
        {
            Vector3 position = rigidbody.position;
            position.y = groundHeight;
            rigidbody.position = position;
            rigidbody.linearVelocity = Vector3.zero;
            rigidbody.angularVelocity = Vector3.zero;
        }

        StabilizeAnimatedVisualRoot();
        if (animator == null)
        {
            return;
        }

        animator.applyRootMotion = animatorBaseApplyRootMotion;
        animator.updateMode = animatorBaseUpdateMode;
        animator.speed = animatorBaseSpeed;
        animator.ResetTrigger("Hit");
        animator.ResetTrigger("Jump");
        if (hasRunState)
        {
            animator.CrossFadeInFixedTime(RunState, 0.08f, 0, 0f);
        }
    }

    void MoveLeft()
    {
        SetTargetLane(targetLane - 1);
    }

    void MoveRight()
    {
        SetTargetLane(targetLane + 1);
    }

    void SetTargetLane(int lane)
    {
        int clampedLane = Mathf.Clamp(lane, -1, 1);
        if (clampedLane == targetLane)
        {
            return;
        }

        targetLane = clampedLane;
        laneTargetX = targetLane * Mathf.Max(0.01f, Mathf.Abs(xClamp));
        MissionSystem.Report(MissionMetric.ChangeLanes);

        float newDirection = Mathf.Sign(laneTargetX - rigidbody.position.x);
        if (newDirection * laneVelocity < 0f)
        {
            laneVelocity = 0f;
        }

        isChangingLane = true;
    }

    public bool IsWorldXInTargetLane(float worldX)
    {
        return IsWorldXInLane(worldX, laneTargetX,
            Mathf.Max(0.01f, Mathf.Abs(xClamp)));
    }

    public static bool IsWorldXInLane(float worldX, float laneCenterX,
        float laneSpacing)
    {
        return Mathf.Abs(worldX - laneCenterX) <=
            Mathf.Max(0.01f, laneSpacing) * 0.45f;
    }

    void TrySlide()
    {
        if (!hasSlideState || animator == null)
        {
            return;
        }

        if (isSliding)
        {
            BufferAction(BufferedAction.Slide);
            return;
        }

        StartSlide();
    }

    void StartSlide()
    {
        bufferedAction = BufferedAction.None;
        isSliding = true;
        slideElapsed = 0f;
        slideCoinPickupScanElapsed = slideCoinPickupScanInterval;
        slideAnimationStarted = false;
        MissionSystem.Report(MissionMetric.Slide);
        SetSlidingCollider(true);
        animator.CrossFadeInFixedTime(SlideState, 0.04f, 0, 0f);
    }

    void UpdateSlide()
    {
        if (!isSliding)
        {
            return;
        }

        slideElapsed += Time.fixedDeltaTime;

        if (animator != null)
        {
            AnimatorStateInfo slideState = animator.GetCurrentAnimatorStateInfo(0);
            if (slideState.fullPathHash == SlideState)
            {
                slideAnimationStarted = true;

                // Non-looping clip: wait for it to reach its natural end.
                // Looping clip: normalizedTime wraps and never reaches 1, so
                // fall through immediately to the slideDuration timer below
                // to prevent the player being stuck sliding forever.
                bool nonLoopingAndDone = !slideState.loop &&
                    slideState.normalizedTime >= 1f;
                bool timerExpired = slideElapsed >=
                    Mathf.Max(0.05f, slideDuration);

                if (!nonLoopingAndDone && !timerExpired)
                {
                    return;
                }
            }
            else if (slideAnimationStarted)
            {
                // Another explicit action already changed the animation state.
                FinishSlide();
                return;
            }
            else if (slideElapsed < Mathf.Max(0.05f, slideDuration))
            {
                // Animator transitions need a few frames before Slide becomes
                // the current state. Keep the timer only as a safe fallback.
                return;
            }
        }
        else if (slideElapsed < Mathf.Max(0.05f, slideDuration))
        {
            return;
        }

        FinishSlide();
    }

    void FinishSlide()
    {
        isSliding = false;
        slideAnimationStarted = false;
        SetSlidingCollider(false);

        if (animator == null)
        {
            return;
        }

        if (isJumping && hasJumpState)
        {
            float normalizedJumpTime = currentJumpDuration > 0f
                ? Mathf.Clamp01(jumpElapsed / currentJumpDuration)
                : 0f;
            animator.CrossFadeInFixedTime(JumpState, 0.04f, 0,
                normalizedJumpTime);
        }
        else if (hasRunState)
        {
            // Horizontal root travel is removed from the slide asset. Blend from
            // its final standing pose so the runner never snaps through an older
            // point in the slide before returning to Run.
            animator.CrossFadeInFixedTime(RunState, 0.08f, 0, 0f);
        }
    }

    void SetSlidingCollider(bool sliding)
    {
        if (capsuleCollider == null)
        {
            return;
        }

        if (!sliding)
        {
            capsuleCollider.height = standingColliderHeight;
            capsuleCollider.center = standingColliderCenter;
            return;
        }

        float minimumHeight = capsuleCollider.radius * 2f;
        float newHeight = Mathf.Clamp(slideColliderHeight, minimumHeight,
            standingColliderHeight);
        float standingBottom = standingColliderCenter.y - standingColliderHeight * 0.5f;

        capsuleCollider.height = newHeight;
        capsuleCollider.center = new Vector3(standingColliderCenter.x,
            standingBottom + newHeight * 0.5f, standingColliderCenter.z);
    }

    void CollectPickupsBelow(Vector3 playerPosition)
    {
        airbornePickupScanElapsed += Time.fixedDeltaTime;
        if (airbornePickupScanElapsed < airbornePickupScanInterval)
        {
            return;
        }

        airbornePickupScanElapsed = 0f;

        // Collect the coin line beneath the full jump arc immediately. This uses
        // the pickup registry, so road and obstacle colliders cannot crowd coins
        // out of the query while SuperBoot is active.
        Pickup.CollectNearbyCoins(transform, playerPosition.x,
            airbornePickupHalfExtents.x, airbornePickupHalfExtents.z,
            airbornePickupHalfExtents.y + currentJumpHeight + 0.5f);
    }

    void CollectCoinsDuringSlide(Vector3 playerPosition)
    {
        slideCoinPickupScanElapsed += Time.fixedDeltaTime;
        if (slideCoinPickupScanElapsed < slideCoinPickupScanInterval)
        {
            return;
        }

        slideCoinPickupScanElapsed = 0f;

        // The slide capsule stays short so it can pass under obstacles. Scan the
        // visible slide pose separately so coins are awarded when the runner
        // reaches them instead of after the standing capsule is restored.
        Pickup.CollectNearbyCoins(transform, playerPosition.x,
            slideCoinPickupRange.x, slideCoinPickupRange.z,
            slideCoinPickupRange.y);
    }

    void BufferAction(BufferedAction action)
    {
        if (inputBufferDuration <= 0f)
        {
            return;
        }

        bufferedAction = action;
        bufferedActionExpiresAt = Time.time + inputBufferDuration;
    }

    void ConsumeBufferedAction()
    {
        if (bufferedAction == BufferedAction.None)
        {
            return;
        }

        if (Time.time > bufferedActionExpiresAt)
        {
            bufferedAction = BufferedAction.None;
            return;
        }

        if (bufferedAction == BufferedAction.Jump && isJumping)
        {
            return;
        }

        if (bufferedAction == BufferedAction.Slide && isSliding)
        {
            return;
        }

        BufferedAction action = bufferedAction;
        bufferedAction = BufferedAction.None;

        if (action == BufferedAction.Jump)
        {
            StartJump();
        }
        else if (action == BufferedAction.Slide && hasSlideState && animator != null)
        {
            StartSlide();
        }
    }

    void StabilizeAnimatedVisualRoot()
    {
        if (animatedVisualRoot == null || !stabilizeVisualRoot)
        {
            return;
        }

        animatedVisualRoot.localPosition = animatedVisualBaseLocalPosition;
        if (animatedVisualRoot != characterVisual)
        {
            animatedVisualRoot.localRotation = animatedVisualBaseLocalRotation;
        }
    }

    void UpdateLanePresentation()
    {
        if (characterVisual == null)
        {
            return;
        }

        float targetDirection = 0f;
        if (isChangingLane)
        {
            targetDirection = Mathf.Sign(laneTargetX - rigidbody.position.x);
        }

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
        {
            return;
        }

        visualLaneDirection = Mathf.SmoothDamp(visualLaneDirection,
            targetDirection, ref visualLaneDirectionVelocity,
            Mathf.Max(0.01f, laneLeanSmoothTime), Mathf.Infinity, deltaTime);

        Quaternion laneRotation = Quaternion.Euler(0f,
            visualLaneDirection * laneTurnAngle,
            -visualLaneDirection * laneLeanAngle);
        characterVisual.localRotation = characterVisualBaseRotation * laneRotation;
    }
}
