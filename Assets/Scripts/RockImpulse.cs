using Unity.Cinemachine;
using UnityEngine;

public class RockImpulse : MonoBehaviour
{
    [SerializeField] float shakeModifier = 10f;
    CinemachineImpulseSource cinemachineImpulseSource;
    Transform cameraTransform;

    void Awake()
    {
        cinemachineImpulseSource = GetComponent<CinemachineImpulseSource>();
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            cameraTransform = mainCamera.transform;
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if (GameManager.Instance != null && GameManager.Instance.GameOver)
        {
            return;
        }

        if (cinemachineImpulseSource == null || cameraTransform == null)
        {
            return;
        }

        float distance = Mathf.Max(0.1f,
            Vector3.Distance(transform.position, cameraTransform.position));
        float shakeIntensity = shakeModifier / distance;
        shakeIntensity = Mathf.Min(shakeIntensity, 1f);
        cinemachineImpulseSource.GenerateImpulse(shakeIntensity);
    }
}
