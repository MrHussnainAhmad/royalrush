using Unity.Cinemachine;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public class CameraController : MonoBehaviour
{
    enum CameraEffectPhase
    {
        None,
        TransitionIn,
        Hold,
        Reset
    }

    [Header("Baseline")]
    [SerializeField] float baselineFov = 50f;

    [Header("Checkpoint Effect")]
    [SerializeField] float checkpointDistance = 8.5f;
    [SerializeField] float checkpointFov = 60f;

    [Header("Apple Effect")]
    [SerializeField] float appleDistance = 8f;
    [SerializeField] float appleFov = 55f;

    [Header("Effect Timing")]
    [SerializeField] float effectTransitionDuration = 0.45f;
    [SerializeField] float effectHoldDuration = 2f;
    [SerializeField] float effectResetDuration = 0.75f;
    [SerializeField] ParticleSystem speedUpParticle;

    [Header("Follow Smoothing")]
    [Tooltip("How much the camera follows lane changes. Lower values keep the runner framed more steadily.")]
    [SerializeField, Range(0f, 1f)] float lateralFollowAmount = 0.85f;
    [Tooltip("How much the camera follows the player's jump height.")]
    [SerializeField, Range(0f, 1f)] float verticalFollowAmount = 0.2f;
    [SerializeField, Min(0.01f)] float lateralSmoothTime = 0.12f;
    [SerializeField, Min(0.01f)] float verticalSmoothTime = 0.24f;
    [SerializeField, Min(0.01f)] float forwardSmoothTime = 0.08f;

    [Header("Framing Stability")]
    [Tooltip("Maximum horizontal separation between the runner and the camera target. Prevents outer-lane clipping on portrait screens.")]
    [SerializeField, Min(0.1f)] float maxLateralFramingOffset = 0.65f;
    [Tooltip("The script provides the main smoothing, so Cinemachine only needs light final damping.")]
    [SerializeField] bool overrideComposerDamping = true;
    [SerializeField] Vector3 composerDamping = new Vector3(0.03f, 0.06f, 0.03f);

    CinemachineCamera cinemachineCamera;
    CinemachinePositionComposer positionComposer;
    float baselineCameraDistance;
    Transform rawTrackingTarget;
    Transform smoothedTrackingTarget;
    Vector3 trackingOrigin;
    Vector3 followVelocity;
    bool continuousSpeedEffect;
    bool initialParticleLoop;

    CameraEffectPhase cameraEffectPhase;
    float cameraEffectElapsed;
    float cameraEffectStartDistance;
    float cameraEffectStartFov;
    float cameraEffectTargetDistance;
    float cameraEffectTargetFov;

    void Awake()
    {
        cinemachineCamera = GetComponent<CinemachineCamera>();
        positionComposer = GetComponent<CinemachinePositionComposer>();

        if (positionComposer != null)
        {
            baselineCameraDistance = positionComposer.CameraDistance;

            if (overrideComposerDamping)
            {
                positionComposer.Damping = new Vector3(
                    Mathf.Max(0f, composerDamping.x),
                    Mathf.Max(0f, composerDamping.y),
                    Mathf.Max(0f, composerDamping.z));
            }
        }

        if (cinemachineCamera != null)
        {
            cinemachineCamera.Lens.FieldOfView = baselineFov;
            CreateSmoothedTrackingTarget();
        }

        if (speedUpParticle != null)
        {
            initialParticleLoop = speedUpParticle.main.loop;
        }
    }

    void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        UpdateCameraEffect(deltaTime);

        if (rawTrackingTarget == null || smoothedTrackingTarget == null)
        {
            return;
        }

        Vector3 rawPosition = rawTrackingTarget.position;
        Vector3 desiredPosition = new Vector3(
            trackingOrigin.x + (rawPosition.x - trackingOrigin.x) * lateralFollowAmount,
            trackingOrigin.y + (rawPosition.y - trackingOrigin.y) * verticalFollowAmount,
            rawPosition.z);

        if (deltaTime <= 0f)
        {
            return;
        }

        Vector3 currentPosition = smoothedTrackingTarget.position;
        currentPosition.x = Mathf.SmoothDamp(currentPosition.x, desiredPosition.x,
            ref followVelocity.x, lateralSmoothTime, Mathf.Infinity, deltaTime);
        currentPosition.y = Mathf.SmoothDamp(currentPosition.y, desiredPosition.y,
            ref followVelocity.y, verticalSmoothTime, Mathf.Infinity, deltaTime);
        currentPosition.z = Mathf.SmoothDamp(currentPosition.z, desiredPosition.z,
            ref followVelocity.z, forwardSmoothTime, Mathf.Infinity, deltaTime);

        // The soft follow remains cinematic in the middle of a lane change, but
        // the hard framing limit guarantees the runner cannot drift off-screen.
        float lateralSeparation = rawPosition.x - currentPosition.x;
        float maximumSeparation = Mathf.Max(0.1f, maxLateralFramingOffset);
        if (Mathf.Abs(lateralSeparation) > maximumSeparation)
        {
            currentPosition.x = rawPosition.x -
                Mathf.Sign(lateralSeparation) * maximumSeparation;
        }

        smoothedTrackingTarget.SetPositionAndRotation(currentPosition,
            rawTrackingTarget.rotation);
    }

    void OnDestroy()
    {
        if (smoothedTrackingTarget != null)
        {
            if (cinemachineCamera != null &&
                cinemachineCamera.Target.TrackingTarget == smoothedTrackingTarget)
            {
                cinemachineCamera.Target.TrackingTarget = rawTrackingTarget;
            }

            Destroy(smoothedTrackingTarget.gameObject);
        }
    }

    void CreateSmoothedTrackingTarget()
    {
        rawTrackingTarget = cinemachineCamera.Target.TrackingTarget;
        if (rawTrackingTarget == null)
        {
            return;
        }

        trackingOrigin = rawTrackingTarget.position;
        GameObject followObject = new GameObject("Camera Follow Target");
        followObject.hideFlags = HideFlags.HideAndDontSave;
        smoothedTrackingTarget = followObject.transform;
        smoothedTrackingTarget.SetPositionAndRotation(trackingOrigin,
            rawTrackingTarget.rotation);
        cinemachineCamera.Target.TrackingTarget = smoothedTrackingTarget;
    }

    public void PlayCheckpointPullback()
    {
        PlayTemporaryCameraEffect(checkpointDistance, checkpointFov);
    }

    public void PlayAppleBoost()
    {
        PlayTemporaryCameraEffect(appleDistance, appleFov);
    }

    public void PlaySpeedUpParticle()
    {
        if (speedUpParticle == null)
        {
            return;
        }

        if (continuousSpeedEffect)
        {
            if (!speedUpParticle.isPlaying)
            {
                speedUpParticle.Play();
            }
            return;
        }

        speedUpParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        speedUpParticle.Play();
    }

    public void SetContinuousSpeedEffect(bool active)
    {
        if (speedUpParticle == null)
        {
            return;
        }

        ParticleSystem.MainModule main = speedUpParticle.main;

        if (active)
        {
            bool startingContinuousEffect = !continuousSpeedEffect;
            continuousSpeedEffect = true;
            if (!main.loop)
            {
                main.loop = true;
            }

            if (startingContinuousEffect || !speedUpParticle.isPlaying ||
                !speedUpParticle.isEmitting)
            {
                speedUpParticle.Stop(true,
                    ParticleSystemStopBehavior.StopEmittingAndClear);
                speedUpParticle.Play(true);
            }

            return;
        }

        if (!continuousSpeedEffect && main.loop == initialParticleLoop)
        {
            return;
        }

        continuousSpeedEffect = false;
        main.loop = initialParticleLoop;
        if (initialParticleLoop)
        {
            if (!speedUpParticle.isPlaying)
            {
                speedUpParticle.Play(true);
            }
        }
        else
        {
            speedUpParticle.Stop(true,
                ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    void PlayTemporaryCameraEffect(float targetDistance, float targetFov)
    {
        if (cinemachineCamera == null || positionComposer == null)
        {
            return;
        }

        cameraEffectStartDistance = positionComposer.CameraDistance;
        cameraEffectStartFov = cinemachineCamera.Lens.FieldOfView;
        cameraEffectTargetDistance = targetDistance;
        cameraEffectTargetFov = targetFov;
        cameraEffectElapsed = 0f;
        cameraEffectPhase = CameraEffectPhase.TransitionIn;
    }

    void UpdateCameraEffect(float deltaTime)
    {
        if (cameraEffectPhase == CameraEffectPhase.None ||
            cinemachineCamera == null || positionComposer == null || deltaTime <= 0f)
        {
            return;
        }

        if (cameraEffectPhase == CameraEffectPhase.Hold)
        {
            cameraEffectElapsed += deltaTime;
            if (cameraEffectElapsed < effectHoldDuration)
            {
                return;
            }

            cameraEffectStartDistance = positionComposer.CameraDistance;
            cameraEffectStartFov = cinemachineCamera.Lens.FieldOfView;
            cameraEffectTargetDistance = baselineCameraDistance;
            cameraEffectTargetFov = baselineFov;
            cameraEffectElapsed = 0f;
            cameraEffectPhase = CameraEffectPhase.Reset;
            return;
        }

        cameraEffectElapsed += deltaTime;
        float duration = cameraEffectPhase == CameraEffectPhase.TransitionIn
            ? effectTransitionDuration
            : effectResetDuration;
        duration = Mathf.Max(0.01f, duration);

        float progress = Mathf.Clamp01(cameraEffectElapsed / duration);
        float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);

        positionComposer.CameraDistance = Mathf.Lerp(cameraEffectStartDistance,
            cameraEffectTargetDistance, easedProgress);
        cinemachineCamera.Lens.FieldOfView = Mathf.Lerp(cameraEffectStartFov,
            cameraEffectTargetFov, easedProgress);

        if (progress < 1f)
        {
            return;
        }

        positionComposer.CameraDistance = cameraEffectTargetDistance;
        cinemachineCamera.Lens.FieldOfView = cameraEffectTargetFov;
        cameraEffectElapsed = 0f;

        if (cameraEffectPhase == CameraEffectPhase.TransitionIn)
        {
            cameraEffectPhase = CameraEffectPhase.Hold;
        }
        else
        {
            cameraEffectPhase = CameraEffectPhase.None;
        }
    }
}
