using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    [SerializeField] float checkPointTimeExtension = 25f;
    [SerializeField] float speedIncrease = 1.5f;
    [SerializeField] float scoreSpeedIncrease = 1f;

    GameManager gameManager;
    LevelGenerator levelGenerator;
    ScoreManager scoreManager;
    Transform playerTransform;
    BoxCollider checkpointTrigger;
    bool checkpointUsed = false;

    void Awake()
    {
        checkpointTrigger = GetComponent<BoxCollider>();
    }

    public void ResetForReuse()
    {
        checkpointUsed = false;
    }

    void Start()
    {
        ResolveReferences();
    }

    void Update()
    {
        if (checkpointUsed ||
            (GameManager.Instance != null && GameManager.Instance.GameOver))
        {
            return;
        }

        if (playerTransform == null)
        {
            PlayerContoller player = FindAnyObjectByType<PlayerContoller>();
            playerTransform = player != null ? player.transform : null;
        }

        if (playerTransform == null)
        {
            return;
        }

        // The checkpoint moves toward a stationary player. A thin trigger can
        // be skipped during an occasional long frame on a phone. Treat crossing
        // the checkpoint plane as a second, deterministic way to clear it so
        // LevelGenerator can never remain locked waiting for OnTriggerEnter.
        float checkpointPlaneZ = checkpointTrigger != null
            ? checkpointTrigger.transform.TransformPoint(
                checkpointTrigger.center).z
            : transform.position.z;
        if (checkpointPlaneZ <= playerTransform.position.z)
        {
            ActivateCheckpoint();
        }

    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && !checkpointUsed)
        {
            playerTransform = other.transform;
            ActivateCheckpoint();
        }
    }

    void ResolveReferences()
    {
        gameManager ??= FindAnyObjectByType<GameManager>();
        levelGenerator ??= FindAnyObjectByType<LevelGenerator>();
        scoreManager ??= FindAnyObjectByType<ScoreManager>();

        if (playerTransform == null)
        {
            PlayerContoller player = FindAnyObjectByType<PlayerContoller>();
            playerTransform = player != null ? player.transform : null;
        }
    }

    void ActivateCheckpoint()
    {
        if (checkpointUsed)
        {
            return;
        }

        ResolveReferences();
        if (levelGenerator == null)
        {
            return;
        }

        checkpointUsed = true;
        gameManager?.StartTime(checkPointTimeExtension);
        levelGenerator.AdvanceCheckpointSpeed(speedIncrease);
        scoreManager?.IncreaseScoreSpeed(scoreSpeedIncrease);
        levelGenerator.StartNextSection(transform);
    }
}
