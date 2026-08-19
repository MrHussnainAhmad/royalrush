using System.Collections;
using UnityEngine;

public class RockSpawner : MonoBehaviour
{
    [SerializeField] GameObject rockPrefab;
    [SerializeField] float spawnDistanceZ = 30f;
    [SerializeField] float spawnHeightY = 0f;
    [SerializeField] float[] lanes = { -2.5f, 0f, 2.5f };

    LevelGenerator levelGenerator;

    void Start()
    {
        levelGenerator = FindAnyObjectByType<LevelGenerator>();
        if (rockPrefab != null)
        {
            StartCoroutine(SpawnRoutine());
        }
    }

    float GetSpawnInterval()
    {
        if (levelGenerator == null) return 50f;
        float speed = levelGenerator.MoveSpeed;
        
        if (speed < 30f) return 50f;
        if (speed < 50f) return 45f;
        if (speed < 80f) return 35f;
        return 25f;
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

            if (rockPrefab == null) continue;

            float laneX = lanes[Random.Range(0, lanes.Length)];
            Vector3 spawnPos = new Vector3(laneX, spawnHeightY, spawnDistanceZ);

            Quaternion rotation = rockPrefab.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
            GameObject rock = Instantiate(rockPrefab, spawnPos, rotation);
            
            rock.tag = "ROCK";

            if (rock.GetComponent<ObstacleMover>() == null)
            {
                rock.AddComponent<ObstacleMover>();
            }
        }
    }
}
