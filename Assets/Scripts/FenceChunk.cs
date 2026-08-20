using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FenceChunk : MonoBehaviour
{
    static readonly List<FenceChunk> ActiveChunks = new List<FenceChunk>();
    static readonly List<FenceChunk> PowerCandidates = new List<FenceChunk>();

    [SerializeField] GameObject FencePrefab;
    [SerializeField] GameObject ApplePrefab;
    [SerializeField] GameObject CoinPrefab;
    [Range(0f, 1f)]
    [SerializeField] float coinSpwanChance = .7f;

    [SerializeField] float coinSeperationLength = 2f;
    [SerializeField] float[] lanes = { -2.5f, 0f, 2.5f };
    [SerializeField, Min(1)] int maximumCoinsPerLine = 6;

    [Header("Runtime Pool Warmup")]
    [SerializeField, Min(0)] int fencePoolWarmCount = 8;
    [SerializeField, Min(0)] int applePoolWarmCount = 3;
    [SerializeField, Min(0)] int coinPoolWarmCount = 30;

    [Header("Power Spawn Area")]
    [SerializeField, Min(0f)] float powerSpawnLength = 12f;
    [SerializeField, Range(0f, 0.5f)] float powerSpawnRangeFraction = 0.3f;

    LevelGenerator levelGenerator;
    ScoreManager scoreManager;
    bool shouldSpawnApple;
    bool spawnContent;
    bool spawnFences;
    Transform generatedContentRoot;
    Coroutine contentGenerationRoutine;
    int activePowerCount;

    readonly List<int> availableLanes = new List<int>();

    void OnEnable()
    {
        if (!ActiveChunks.Contains(this))
        {
            ActiveChunks.Add(this);
        }
    }

    void OnDisable()
    {
        ActiveChunks.Remove(this);
    }

    public Transform RuntimeContentRoot
    {
        get
        {
            EnsureGeneratedContentRoot();
            return generatedContentRoot;
        }
    }

    public void Init(LevelGenerator levelGenerator, ScoreManager scoreManager,
        bool shouldSpawnApple, bool spawnContent, bool spawnFences = true)
    {
        bool contentAllowed = !IsContentRestrictedChunk(gameObject);
        this.levelGenerator = levelGenerator;
        this.scoreManager = scoreManager;
        this.shouldSpawnApple = shouldSpawnApple && contentAllowed;
        this.spawnContent = spawnContent && contentAllowed;
        this.spawnFences = spawnFences && contentAllowed;

        WarmRuntimeContentPools();

        StopContentGeneration();
        ClearGeneratedContent();
        activePowerCount = 0;
        availableLanes.Clear();

        if (this.spawnContent)
        {
            contentGenerationRoutine = StartCoroutine(GenerateContent());
        }
    }

    public void ReleaseRuntimeContent()
    {
        StopContentGeneration();
        ClearGeneratedContent();
        activePowerCount = 0;
        availableLanes.Clear();
    }

    IEnumerator GenerateContent()
    {
        // Keep chunk activation and pickup/fence creation out of the same frame.
        yield return null;

        for (int i = 0; i < lanes.Length; i++)
        {
            availableLanes.Add(i);
        }

        bool isRoofedChunk = CompareTag("roofed");
        int fencesToSpawn = 0;
        if (spawnFences && lanes.Length > 0)
        {
            // Roofed chunks are substantially longer than regular chunks. A
            // zero-fence roll followed by a failed coin roll made the whole
            // tunnel look empty, so reserve at least one lane for a fence and
            // leave the remaining lanes available for an apple and coin line.
            if (isRoofedChunk)
            {
                fencesToSpawn = 1;
            }
            else
            {
                float fenceChance = levelGenerator != null
                    ? levelGenerator.FenceSpawnChance
                    : 0.7f;
                int maximumFences = levelGenerator != null
                    ? levelGenerator.MaximumFencesPerChunk
                    : Mathf.Max(1, lanes.Length - 1);
                maximumFences = Mathf.Clamp(maximumFences, 1,
                    Mathf.Max(1, lanes.Length - 1));
                if (Random.value <= fenceChance)
                {
                    fencesToSpawn = Random.Range(1, maximumFences + 1);
                }
            }
        }

        for (int i = 0; i < fencesToSpawn; i++)
        {
            if (availableLanes.Count <= 0) break;
            int selectedLane = SelectLane();
            Vector3 spawnPosition = new Vector3(lanes[selectedLane], transform.position.y, transform.position.z);
            GameObject fence = RuntimeObjectPool.Spawn(FencePrefab,
                spawnPosition, Quaternion.identity, RuntimeContentRoot);
            SurpriseFence surpriseFence = fence != null
                ? fence.GetComponent<SurpriseFence>()
                : null;
            if (surpriseFence != null)
            {
                surpriseFence.ConfigureSurpriseChance(levelGenerator != null
                    ? levelGenerator.SurpriseFenceChance
                    : 0f);
            }
            yield return null;
        }

        if (shouldSpawnApple && availableLanes.Count > 0)
        {
            int selectedLane = SelectLane();
            Vector3 spawnPosition = new Vector3(lanes[selectedLane],
                transform.position.y, transform.position.z);
            Apple newApple = RuntimeObjectPool.Spawn<Apple>(ApplePrefab,
                spawnPosition, Quaternion.identity, RuntimeContentRoot);
            newApple.Init(levelGenerator);
            yield return null;
        }

        if ((isRoofedChunk || Random.value <= coinSpwanChance) &&
            availableLanes.Count > 0)
        {
            int selectedLane = SelectLane();

            int coinsToSpawn = Random.Range(1, maximumCoinsPerLine + 1);

            for (int i = 0; i < coinsToSpawn; i++)
            {
                float topOfChunk = transform.position.z +
                    (coinSeperationLength * 2f);
                float spawnPositionZ = topOfChunk - (i * coinSeperationLength);
                Vector3 spawnPosition = new Vector3(lanes[selectedLane],
                    transform.position.y, spawnPositionZ);
                Coin newCoin = RuntimeObjectPool.Spawn<Coin>(CoinPrefab,
                    spawnPosition, Quaternion.identity, RuntimeContentRoot);
                newCoin.Init(scoreManager);
                yield return null;
            }
        }

        contentGenerationRoutine = null;
    }

    void EnsureGeneratedContentRoot()
    {
        if (generatedContentRoot != null)
        {
            return;
        }

        GameObject rootObject = new GameObject("Runtime Content");
        generatedContentRoot = rootObject.transform;
        generatedContentRoot.SetParent(transform, false);
    }

    void StopContentGeneration()
    {
        if (contentGenerationRoutine == null)
        {
            return;
        }

        StopCoroutine(contentGenerationRoutine);
        contentGenerationRoutine = null;
    }

    void ClearGeneratedContent()
    {
        if (generatedContentRoot == null)
        {
            return;
        }

        for (int i = generatedContentRoot.childCount - 1; i >= 0; i--)
        {
            Transform generatedChild = generatedContentRoot.GetChild(i);
            RuntimeObjectPool.Release(generatedChild.gameObject);
        }
    }

    void WarmRuntimeContentPools()
    {
        WarmPrefab(FencePrefab, fencePoolWarmCount);
        WarmPrefab(ApplePrefab, applePoolWarmCount);
        WarmPrefab(CoinPrefab, coinPoolWarmCount);
    }

    static void WarmPrefab(GameObject prefab, int count)
    {
        if (prefab == null)
        {
            return;
        }

        RuntimeObjectPool.SchedulePrewarm(prefab, count);
    }

    public static bool TrySpawnPowerAhead(GameObject powerPrefab,
        float playerPositionZ, float minimumDistance, float maximumDistance)
    {
        if (powerPrefab == null)
        {
            return false;
        }

        float minimumSpawnZ = playerPositionZ + minimumDistance;
        float maximumSpawnZ = playerPositionZ + maximumDistance;
        PowerCandidates.Clear();

        for (int i = 0; i < ActiveChunks.Count; i++)
        {
            FenceChunk chunk = ActiveChunks[i];
            if (chunk == null || !chunk.isActiveAndEnabled ||
                IsContentRestrictedChunk(chunk.gameObject) ||
                chunk.activePowerCount > 0)
            {
                continue;
            }

            float chunkPositionZ = chunk.transform.position.z;
            if (chunkPositionZ < minimumSpawnZ || chunkPositionZ > maximumSpawnZ)
            {
                continue;
            }

            PowerCandidates.Add(chunk);
        }

        if (PowerCandidates.Count == 0)
        {
            return false;
        }

        FenceChunk selectedChunk = PowerCandidates[Random.Range(0,
            PowerCandidates.Count)];
        if (selectedChunk.lanes == null || selectedChunk.lanes.Length == 0)
        {
            return false;
        }

        float lane = selectedChunk.lanes[Random.Range(0,
            selectedChunk.lanes.Length)];
        float positionZ = selectedChunk.transform.position.z +
            Random.Range(-selectedChunk.powerSpawnLength *
                    selectedChunk.powerSpawnRangeFraction,
                selectedChunk.powerSpawnLength *
                    selectedChunk.powerSpawnRangeFraction);
        Vector3 spawnPosition = new Vector3(lane,
            selectedChunk.transform.position.y, positionZ);

        GameObject power = RuntimeObjectPool.Spawn(powerPrefab, spawnPosition,
            Quaternion.identity, selectedChunk.RuntimeContentRoot);
        PowerPickupPresentation presentation = power != null
            ? power.GetComponent<PowerPickupPresentation>()
            : null;
        if (presentation == null)
        {
            RuntimeObjectPool.Release(power);
            return false;
        }

        selectedChunk.activePowerCount++;
        presentation.SetRuntimeOwner(selectedChunk);
        return true;
    }

    public static bool IsContentRestrictedChunk(GameObject chunk)
    {
        if (chunk == null)
        {
            return false;
        }

        // The project historically used both "nochunk" and
        // "NON CHECKPOINT CHUNK". Also recognize the requested spelling if it
        // is introduced later, without CompareTag throwing when that tag is not
        // present in TagManager.
        string chunkTag = chunk.tag;
        return string.Equals(chunkTag, "nochunk",
                   System.StringComparison.OrdinalIgnoreCase) ||
               IsNonCheckpointChunk(chunk);
    }

    public static bool IsNonCheckpointChunk(GameObject chunk)
    {
        if (chunk == null)
        {
            return false;
        }

        string chunkTag = chunk.tag;
        return string.Equals(chunkTag, "NON CHECKPOINT CHUNK",
                   System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(chunkTag, "NO CHECKPOINT CHUNK",
                   System.StringComparison.OrdinalIgnoreCase);
    }

    public void NotifyPowerReleased()
    {
        activePowerCount = Mathf.Max(0, activePowerCount - 1);
    }

    int SelectLane()
    {
        int randomLaneIndex = Random.Range(0, availableLanes.Count);
        int selectedLane = availableLanes[randomLaneIndex];
        availableLanes.RemoveAt(randomLaneIndex);
        return selectedLane;
    }
}
