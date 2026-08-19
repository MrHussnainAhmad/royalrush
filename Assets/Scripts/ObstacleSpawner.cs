using System.Collections;
using UnityEngine;

public class ObstacleSpawner : MonoBehaviour
{
    [SerializeField] GameObject[] obstaclePrefabs;
    [SerializeField] float spawnInterval = 3f;
    [SerializeField] float spawnDistanceZ = 30f;
    [SerializeField] float spawnHeightY = 0f;
    [SerializeField] float[] lanes = { -2.5f, 0f, 2.5f };

    LevelGenerator levelGenerator;

    void Start()
    {
        levelGenerator = FindAnyObjectByType<LevelGenerator>();
        if (obstaclePrefabs != null && obstaclePrefabs.Length > 0)
        {
            StartCoroutine(SpawnRoutine());
        }
    }

    float GetSpawnInterval()
    {
        if (levelGenerator == null) return spawnInterval;
        float speed = levelGenerator.MoveSpeed;
        
        if (speed < 30f) return 3f;
        if (speed < 50f) return 4f / 2f; // 2 obstacles in 4 seconds
        if (speed < 80f) return 5f / 3f; // 3 obstacles in 5 seconds
        return 6f / 4f;                  // 4 obstacles in 6 seconds
    }

    IEnumerator SpawnRoutine()
    {
        while (true)
        {
            if (GameManager.Instance == null || !GameManager.Instance.GameStarted)
            {
                yield return null;
                continue;
            }

            yield return new WaitForSeconds(GetSpawnInterval());

            if (obstaclePrefabs == null || obstaclePrefabs.Length == 0) continue;

            GameObject prefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
            if (prefab == null) continue;

            float laneX = lanes[Random.Range(0, lanes.Length)];
            Vector3 spawnPos = new Vector3(laneX, spawnHeightY, spawnDistanceZ);

            Quaternion rotation = prefab.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
            GameObject obs = Instantiate(prefab, spawnPos, rotation);
            
            if (string.IsNullOrEmpty(obs.tag) || obs.tag == "Untagged")
            {
                obs.tag = "OBSTACLE";
            }

            if (obs.GetComponent<ObstacleMover>() == null)
            {
                obs.AddComponent<ObstacleMover>();
            }
        }
    }
}