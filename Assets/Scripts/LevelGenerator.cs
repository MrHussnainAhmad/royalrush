using System.Collections.Generic;
using UnityEngine;

public class LevelGenerator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] GameObject[] ChunkPrefabs;
    [SerializeField] Transform ChunkParent;
    [SerializeField] CameraController cameraController;
    [SerializeField] ScoreManager scoreManager;
    [SerializeField] GameManager gameManager;
    [SerializeField] GameObject checkPointChunkPrefab;
    [SerializeField] GameObject startingNoChunkPrefab;

    [Header("Chunk Candles")]
    [SerializeField] GameObject[] candlePrefabs;

    [Header("Powerups")]
    [SerializeField] GameObject[] powerPrefabs;

    [Header("Level Settings")]
    [SerializeField] int startingChunkAmount = 8;
    [SerializeField] int startingNoChunkCount = 2;
    [SerializeField] int checkPointChunkInerval = 12;
    [SerializeField] float appleTimeRemaining = 5f;
    [SerializeField] int chunksAfterApple = 2;
    [SerializeField] float highSpeedAppleThreshold = 7f;
    [SerializeField] int highSpeedAppleAmount = 2;
    [SerializeField] float mediumSpeedAppleThreshold = 5f;
    [SerializeField] int mediumSpeedAppleAmount = 3;
    [SerializeField] float lowSpeedAppleThreshold = 3f;
    [SerializeField] int lowSpeedAppleAmount = 4;
    [SerializeField] int minimumSpeedAppleAmount = 5;

    [SerializeField] float chunkLength = 12f;
    [SerializeField] float moveSpeed = 15f;
    [SerializeField] float minMoveSpeed = 1f;
    [SerializeField] float maxMoveSpeed = 15f;
    [SerializeField] float minGravityZ = -22f;
    [SerializeField] float maxGravityZ = -2f;
    [SerializeField] float baseGravityZ = -9.81f;

    [Header("Special Chunk Frequency")]
    [SerializeField, Range(0.05f, 1f)] float nonCheckpointChunkWeight = 0.2f;
    [SerializeField, Min(1)] int normalChunksBetweenNonCheckpointChunks = 4;

    [Header("Progressive Difficulty")]
    [SerializeField, Range(1, 8)] int maximumDifficultyStage = 5;
    [SerializeField, Range(0f, 1f)] float startingFenceSpawnChance = 0.42f;
    [SerializeField, Range(0f, 0.3f)] float fenceChancePerStage = 0.12f;
    [SerializeField, Range(0f, 1f)] float maximumFenceSpawnChance = 0.9f;
    [SerializeField, Min(1)] int surpriseFenceUnlockStage = 2;
    [SerializeField, Range(0f, 0.2f)] float surpriseChancePerStage = 0.05f;
    [SerializeField, Range(0f, 1f)] float maximumSurpriseFenceChance = 0.2f;
    [SerializeField, Min(1f)] float absoluteMaximumMoveSpeed = 22f;

    [Header("Streaming")]
    [Tooltip("Minimum road distance kept ready in front of the camera.")]
    [SerializeField, Min(120f)] float minimumPreparedDistance = 340f;
    [Tooltip("Extra prepared distance used when a temporary speed power is active.")]
    [SerializeField, Min(2f)] float speedLookAheadSeconds = 6f;
    [SerializeField, Min(16)] int maximumActiveChunks = 52;
    [SerializeField, Range(1, 4)] int chunksPreparedPerFrame = 2;
    [Tooltip("Distance in front of the camera where prepared chunk renderers become active.")]
    [SerializeField, Min(80f)] float visualActivationDistance = 310f;
    [Tooltip("Only existing lights this close to the camera remain enabled. " +
        "This keeps light count intact while avoiding distant light cost.")]
    [SerializeField, Min(8f)] float lightActivationDistance = 32f;
    [SerializeField, Range(2, 16)] int maximumActiveChunkLights = 8;
    [SerializeField, Range(0.02f, 0.25f)] float lightRefreshInterval = 0.08f;
    [SerializeField, Min(40f)] float minimumPhysicsPreparationDistance = 100f;
    [SerializeField, Min(1f)] float physicsLookAheadSeconds = 2f;
    [SerializeField, Min(60f)] float minimumContentPreparationDistance = 140f;
    [SerializeField, Min(1f)] float contentLookAheadSeconds = 3f;
    [SerializeField, Range(1, 4)] int contentInitializationsPerFrame = 1;
    [SerializeField, Range(0, 4)] int poolCopiesPerPrefab = 2;
    [Tooltip("Keeps the next section unplanned until its checkpoint is actually cleared.")]
    [SerializeField, Min(4)] int maximumChunksBeyondCheckpoint = 34;

    readonly List<GameObject> Chunks = new List<GameObject>();
    readonly List<GameObject> powerSpawnCandidates = new List<GameObject>();
    readonly List<GameObject> poolPrefabs = new List<GameObject>();
    readonly Dictionary<GameObject, Stack<GameObject>> chunkPools =
        new Dictionary<GameObject, Stack<GameObject>>();
    readonly Dictionary<GameObject, GameObject> chunkSources =
        new Dictionary<GameObject, GameObject>();
    readonly Dictionary<GameObject, ChunkRuntimeState> chunkRuntimeStates =
        new Dictionary<GameObject, ChunkRuntimeState>();
    readonly Dictionary<GameObject, int> prewarmedPoolCounts =
        new Dictionary<GameObject, int>();
    int randomChunksSinceCheckpoint = 0;
    int applesToSpawn = 0;
    int applesSpawned = 0;
    bool spawnAppleOnNextChunk = false;
    bool spawningStartingChunks = true;
    int chunksBeforeCheckpoint;
    int recoveryAppleChunk;
    bool checkpointSpawned;
    GameObject pendingCheckpointChunk;
    int nonCheckpointChunkCooldown;
    Transform mainCameraTransform;
    Transform playerTransform;
    PowerSpawner powerSpawner;
    int powerSpeedMultiplier = 1;
    int poolPrefabIndex;
    float startingMoveSpeed;
    float currentMoveSpeed;
    float currentMaxMoveSpeed;
    bool speedInitialized;
    int completedCheckpoints;
    float nextLightRefreshTime;
    readonly List<Light> lightCandidates = new List<Light>(24);
    Vector3 gravityBeforeRun;
    bool gravityInitialized;

    static LevelGenerator gravityOwner;

    static readonly Vector3 CandlePositionA =
        new Vector3(-5.63500023f, 0f, 0f);
    static readonly Vector3 CandlePositionB =
        new Vector3(5.36600018f, 0f, 0f);
    static readonly Color CandleLightColor =
        new Color(1f, 0.48f, 0.18f, 1f);

    sealed class ChunkRuntimeState
    {
        public readonly Transform Transform;
        public readonly FenceChunk FenceChunk;
        public readonly Checkpoint Checkpoint;
        public readonly Renderer[] Renderers;
        public readonly Collider[] Colliders;
        public readonly Light[] Lights;
        public readonly bool[] DefaultRendererStates;
        public readonly bool[] DefaultColliderStates;
        public readonly bool[] DefaultLightStates;
        public readonly float BackExtent;
        public readonly float FrontExtent;

        public bool RenderersNear = true;
        public bool CollidersNear = true;
        public bool SpawnContent;
        public bool SpawnApple;
        public bool AllowFences;
        public bool ContentInitialized;
        public readonly bool IsRoofed;
        public bool RoofedBonusGiven;

        public ChunkRuntimeState(GameObject chunk, float defaultExtent)
        {
            Transform = chunk.transform;
            FenceChunk = chunk.GetComponent<FenceChunk>();
            Checkpoint = chunk.GetComponent<Checkpoint>();
            ChunkDimensions dimensions = chunk.GetComponent<ChunkDimensions>();
            float fallbackExtent = Mathf.Max(0.1f, defaultExtent);

            BackExtent = dimensions != null
                ? dimensions.BackExtent
                : fallbackExtent;
            FrontExtent = dimensions != null
                ? dimensions.FrontExtent
                : fallbackExtent;
            Renderers = chunk.GetComponentsInChildren<Renderer>(true);
            Colliders = chunk.GetComponentsInChildren<Collider>(true);
            Lights = chunk.GetComponentsInChildren<Light>(true);
            DefaultRendererStates = new bool[Renderers.Length];
            DefaultColliderStates = new bool[Colliders.Length];
            DefaultLightStates = new bool[Lights.Length];
            IsRoofed = chunk.CompareTag("roofed");

            for (int i = 0; i < Renderers.Length; i++)
            {
                DefaultRendererStates[i] = Renderers[i].enabled;
            }

            for (int i = 0; i < Colliders.Length; i++)
            {
                DefaultColliderStates[i] = Colliders[i].enabled;
            }

            for (int i = 0; i < Lights.Length; i++)
            {
                DefaultLightStates[i] = Lights[i].enabled;
            }
        }
    }

    public float MoveSpeed => (speedInitialized ? currentMoveSpeed : moveSpeed) *
        powerSpeedMultiplier;
    public int DifficultyStage => Mathf.Clamp(completedCheckpoints, 0,
        Mathf.Max(1, maximumDifficultyStage));
    public int MaximumFencesPerChunk => GetMaximumFencesForStage(
        DifficultyStage);
    public float FenceSpawnChance => CalculateFenceSpawnChance(
        DifficultyStage, startingFenceSpawnChance, fenceChancePerStage,
        maximumFenceSpawnChance);
    public float SurpriseFenceChance => CalculateSurpriseFenceChance(
        DifficultyStage, surpriseFenceUnlockStage, surpriseChancePerStage,
        maximumSurpriseFenceChance);

    public static int GetMaximumFencesForStage(int stage)
    {
        return Mathf.Max(0, stage) < 2 ? 1 : 2;
    }

    public static float CalculateFenceSpawnChance(int stage, float startChance,
        float chancePerStage, float maximumChance)
    {
        return Mathf.Clamp(Mathf.Max(0f, startChance) +
            Mathf.Max(0, stage) * Mathf.Max(0f, chancePerStage), 0f,
            Mathf.Clamp01(maximumChance));
    }

    public static float CalculateSurpriseFenceChance(int stage,
        int unlockStage, float chancePerStage, float maximumChance)
    {
        int safeStage = Mathf.Max(0, stage);
        int safeUnlockStage = Mathf.Max(1, unlockStage);
        if (safeStage < safeUnlockStage)
        {
            return 0f;
        }

        return Mathf.Min(Mathf.Clamp01(maximumChance),
            (safeStage - safeUnlockStage + 1) *
            Mathf.Max(0f, chancePerStage));
    }

    public float PreparedTrackFrontierZ
    {
        get
        {
            if (Chunks.Count == 0)
            {
                return GetCameraPositionZ();
            }

            ChunkRuntimeState lastState =
                GetChunkRuntimeState(Chunks[Chunks.Count - 1]);
            return lastState.Transform.position.z + lastState.FrontExtent;
        }
    }


    void Start()
    {
        int dailySpeedBonus = DailySpeedStars.SpeedBonus;
        currentMoveSpeed = moveSpeed + dailySpeedBonus;
        currentMaxMoveSpeed = maxMoveSpeed + dailySpeedBonus;
        speedInitialized = true;
        startingMoveSpeed = currentMoveSpeed;
        gravityBeforeRun = gravityOwner != null && gravityOwner != this
            ? gravityOwner.gravityBeforeRun
            : Physics.gravity;
        gravityOwner = this;
        gravityInitialized = true;
        ApplyGravityForSpeed();

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            mainCameraTransform = mainCamera.transform;
        }

        if (gameManager == null)
        {
            gameManager = FindAnyObjectByType<GameManager>();
        }

        PlayerContoller player = FindAnyObjectByType<PlayerContoller>();
        if (player != null)
        {
            playerTransform = player.transform;
        }

        PlanNextCheckpoint();
        BuildPoolPrefabList();

        // Prevent the SceneTransition from clearing the black screen until track is built.
        SceneTransition.WaitCondition = () => !spawningStartingChunks;
        StartCoroutine(SpawnStartingChunksAsync());

        UpdateChunkActivation();
        PrepareNearbyChunkContent(3);

        if (powerPrefabs != null && powerPrefabs.Length > 0)
        {
            powerSpawner = new PowerSpawner(this, gameManager, powerPrefabs);
        }
    }

    void Update()
    {
        // SpawnStartingChunksAsync deliberately yields to spread construction
        // across frames. Do not let normal streaming interleave random chunks
        // between the two opening nochunk prefabs while that coroutine yields.
        if (spawningStartingChunks)
        {
            UpdateChunkActivation();
            PrepareNearbyChunkContent(contentInitializationsPerFrame);
            return;
        }

        bool preControlPresentation = gameManager != null &&
                                      !gameManager.GameStarted &&
                                      !gameManager.GameOver;
        float movementDeltaTime = preControlPresentation
            ? Time.unscaledDeltaTime
            : Time.deltaTime;

        moveChunks(movementDeltaTime, preControlPresentation);
        int chunksSpawned = MaintainPreparedTrack();
        UpdateChunkActivation();
        PrepareNearbyChunkContent(contentInitializationsPerFrame);

        if (chunksSpawned == 0)
        {
            WarmOnePooledChunk();
        }

        powerSpawner?.Tick();
    }

    public void ChangeChunkSpeed(float speedAmount)
    {
        float newMoveSpeed = currentMoveSpeed + speedAmount;
        newMoveSpeed = Mathf.Clamp(newMoveSpeed, minMoveSpeed,
            currentMaxMoveSpeed);
        SetChunkSpeed(newMoveSpeed);

        if (speedAmount > 0f)
        {
            cameraController.PlayAppleBoost();
        }
    }

    public void AdvanceCheckpointSpeed(float speedAmount)
    {
        completedCheckpoints = Mathf.Min(completedCheckpoints + 1,
            Mathf.Max(1, maximumDifficultyStage));
        float dailyAdjustedMaximum = absoluteMaximumMoveSpeed +
            DailySpeedStars.SpeedBonus;
        currentMaxMoveSpeed = Mathf.Min(currentMaxMoveSpeed + speedAmount,
            dailyAdjustedMaximum);
        SetChunkSpeed(currentMaxMoveSpeed);
        cameraController.PlayCheckpointPullback();
    }

    void SetChunkSpeed(float newMoveSpeed)
    {
        float actualSpeedChange = newMoveSpeed - currentMoveSpeed;

        if (actualSpeedChange != 0f)
        {
            currentMoveSpeed = newMoveSpeed;
            ApplyGravityForSpeed();
            if (actualSpeedChange > 0f)
            {
                cameraController.PlaySpeedUpParticle();
            }
        }
    }

    void ApplyGravityForSpeed()
    {
        float speedOffset = currentMoveSpeed - startingMoveSpeed;
        float gravityZ = Mathf.Clamp(baseGravityZ - speedOffset,
            minGravityZ, maxGravityZ);
        Physics.gravity = new Vector3(Physics.gravity.x, Physics.gravity.y,
            gravityZ);
    }

    void OnDestroy()
    {
        if (!gravityInitialized || gravityOwner != this)
        {
            return;
        }

        Physics.gravity = gravityBeforeRun;
        gravityOwner = null;
    }

    public void SetPowerSpeedMultiplier(int multiplier)
    {
        int clampedMultiplier = Mathf.Clamp(multiplier, 1, 4);
        powerSpeedMultiplier = clampedMultiplier;
        cameraController?.SetContinuousSpeedEffect(powerSpeedMultiplier > 1);
    }

    System.Collections.IEnumerator SpawnStartingChunksAsync()
    {
        if (startingNoChunkPrefab != null)
        {
            for (int i = 0; i < startingNoChunkCount; i++)
            {
                SpawnSpecificChunk(startingNoChunkPrefab, false);
                yield return null; // Wait one frame to avoid CPU spike
            }
        }

        for (int i = 0; i < startingChunkAmount; i++)
        {
            SpawnOneChunk();
            // Spawn 2 chunks per frame to speed up loading while still being smooth
            if (i % 2 == 1)
            {
                yield return null; 
            }
        }

        spawningStartingChunks = false;
    }

    private bool SpawnOneChunk()
    {
        bool spawnContent = !(spawningStartingChunks && Chunks.Count < 2);
        GameObject chunkToSpawn = ChooseChunkToSpawn(spawnContent);
        if (chunkToSpawn == null)
        {
            return false;
        }

        float spawnPositionZ = GetNextSpawnPositionZ(chunkToSpawn);
        Vector3 ChunkSpawnPos = new Vector3(transform.position.x,
            transform.position.y, spawnPositionZ);

        SpawnSpecificChunk(chunkToSpawn, spawnContent, ChunkSpawnPos);
        return true;
    }

    void SpawnSpecificChunk(GameObject chunkPrefab, bool spawnContent)
    {
        Vector3 spawnPosition = new Vector3(transform.position.x, transform.position.y,
            GetNextSpawnPositionZ(chunkPrefab));
        SpawnSpecificChunk(chunkPrefab, spawnContent, spawnPosition);
    }

    void SpawnSpecificChunk(GameObject chunkPrefab, bool spawnContent,
        Vector3 spawnPosition)
    {
        if (chunkPrefab == null)
        {
            return;
        }

        GameObject newChunkGO = GetChunk(chunkPrefab, spawnPosition);

        Chunks.Add(newChunkGO);
        ChunkRuntimeState state = GetChunkRuntimeState(newChunkGO);
        if (state.Checkpoint != null)
        {
            state.Checkpoint.ResetForReuse();
            pendingCheckpointChunk = newChunkGO;
        }

        bool contentRestricted =
            FenceChunk.IsContentRestrictedChunk(newChunkGO);
        state.SpawnContent = spawnContent && state.FenceChunk != null &&
            !contentRestricted;
        state.SpawnApple = state.SpawnContent && spawnAppleOnNextChunk;
        state.AllowFences = !contentRestricted;
        state.ContentInitialized = !state.SpawnContent;

        float cameraPositionZ = GetCameraPositionZ();
        SetChunkRenderersNear(state,
            IsChunkWithinForwardDistance(state, cameraPositionZ,
                visualActivationDistance), true);
        SetChunkCollidersNear(state,
            IsChunkWithinForwardDistance(state, cameraPositionZ,
                GetPhysicsPreparationDistance()), true);
        DisableChunkLights(state);
    }

    GameObject GetChunk(GameObject chunkPrefab, Vector3 spawnPosition)
    {
        if (chunkPools.TryGetValue(chunkPrefab, out Stack<GameObject> pool) &&
            pool.Count > 0)
        {
            GameObject pooledChunk = pool.Pop();
            pooledChunk.transform.SetParent(ChunkParent, false);
            pooledChunk.transform.SetPositionAndRotation(spawnPosition,
                Quaternion.identity);
            pooledChunk.SetActive(true);
            return pooledChunk;
        }

        GameObject newChunk = Instantiate(chunkPrefab, spawnPosition,
            Quaternion.identity, ChunkParent);
        AddChunkCandles(newChunk);
        chunkSources[newChunk] = chunkPrefab;
        GetChunkRuntimeState(newChunk);
        return newChunk;
    }

    void AddChunkCandles(GameObject chunk)
    {
        if (chunk == null || chunk.CompareTag("roofed") ||
            candlePrefabs == null || candlePrefabs.Length == 0)
        {
            return;
        }

        int firstIndex = Random.Range(0, candlePrefabs.Length);
        int secondIndex = Random.Range(0, candlePrefabs.Length);
        if (candlePrefabs.Length > 1 && secondIndex == firstIndex)
        {
            secondIndex = (firstIndex + Random.Range(1,
                candlePrefabs.Length)) % candlePrefabs.Length;
        }

        AddChunkCandle(chunk.transform, "Chunk Candle A",
            candlePrefabs[firstIndex], CandlePositionA);
        AddChunkCandle(chunk.transform, "Chunk Candle B",
            candlePrefabs[secondIndex], CandlePositionB);
    }

    static void AddChunkCandle(Transform chunk, string markerName,
        GameObject candlePrefab, Vector3 localPosition)
    {
        if (chunk == null || candlePrefab == null ||
            chunk.Find(markerName) != null)
        {
            return;
        }

        GameObject marker = new GameObject(markerName);
        marker.transform.SetParent(chunk, false);
        marker.transform.localPosition = localPosition;

        GameObject candle = Instantiate(candlePrefab, marker.transform);
        candle.name = candlePrefab.name;
        candle.transform.localPosition = Vector3.zero;
        candle.transform.localRotation = Quaternion.identity;

        Light[] lights = candle.GetComponentsInChildren<Light>(true);
        if (lights.Length == 0)
        {
            GameObject lightObject = new GameObject("Point Light");
            lightObject.transform.SetParent(candle.transform, false);
            lightObject.transform.localPosition = Vector3.up * 0.65f;
            lights = new[] { lightObject.AddComponent<Light>() };
        }

        for (int i = 0; i < lights.Length; i++)
        {
            Light candleLight = lights[i];
            candleLight.type = LightType.Point;
            candleLight.enabled = true;
            candleLight.color = CandleLightColor;
            candleLight.range = 3.6f;
            candleLight.intensity = 1.65f;
            candleLight.shadows = LightShadows.None;
        }
    }

    void RecycleChunk(GameObject chunk)
    {
        ChunkRuntimeState state = GetChunkRuntimeState(chunk);
        state.RoofedBonusGiven = false;

        // A missed checkpoint trigger used to leave checkpointSpawned true
        // forever. Once the finite prepared track drained, the road and all of
        // its content disappeared. Never allow that gate to survive after its
        // checkpoint chunk has already passed and is being recycled.
        if (chunk == pendingCheckpointChunk)
        {
            pendingCheckpointChunk = null;
            if (checkpointSpawned)
            {
                PlanNextCheckpoint();
            }
        }

        if (state.FenceChunk != null)
        {
            state.FenceChunk.ReleaseRuntimeContent();
        }

        state.SpawnContent = false;
        state.ContentInitialized = true;

        if (!chunkSources.TryGetValue(chunk, out GameObject sourcePrefab))
        {
            Destroy(chunk);
            return;
        }

        if (!chunkPools.TryGetValue(sourcePrefab, out Stack<GameObject> pool))
        {
            pool = new Stack<GameObject>();
            chunkPools.Add(sourcePrefab, pool);
        }

        chunk.SetActive(false);
        pool.Push(chunk);
    }

    ChunkRuntimeState GetChunkRuntimeState(GameObject chunk)
    {
        if (!chunkRuntimeStates.TryGetValue(chunk, out ChunkRuntimeState state))
        {
            state = new ChunkRuntimeState(chunk,
                Mathf.Max(0.1f, chunkLength * 0.5f));
            chunkRuntimeStates.Add(chunk, state);
        }

        return state;
    }

    private GameObject ChooseChunkToSpawn(bool spawnContent)
    {
        GameObject chunkToSpawn;
        if (!checkpointSpawned && chunksBeforeCheckpoint > 0 &&
            randomChunksSinceCheckpoint >= chunksBeforeCheckpoint)
        {
            chunkToSpawn = checkPointChunkPrefab;
            spawnAppleOnNextChunk = false;
            checkpointSpawned = true;
        }
        else
        {
            bool beforeCheckpoint = randomChunksSinceCheckpoint == chunksBeforeCheckpoint - 1;
            bool shouldSpawnAppleOnChunk = spawnContent &&
                (randomChunksSinceCheckpoint == recoveryAppleChunk ||
                    ShouldSpawnApple());
            chunkToSpawn = ChooseRandomChunk(!spawningStartingChunks &&
                !beforeCheckpoint && !shouldSpawnAppleOnChunk);
            bool contentRestricted =
                FenceChunk.IsContentRestrictedChunk(chunkToSpawn);
            spawnAppleOnNextChunk = shouldSpawnAppleOnChunk && !contentRestricted;

            if (spawnAppleOnNextChunk)
            {
                applesSpawned++;
            }

            randomChunksSinceCheckpoint++;
        }

        return chunkToSpawn;
    }

    GameObject ChooseRandomChunk(bool allowNonCheckpointChunk)
    {
        float totalWeight = 0f;
        foreach (GameObject chunk in ChunkPrefabs)
        {
            if (CanSpawnRandomly(chunk, allowNonCheckpointChunk))
            {
                totalWeight += GetChunkSelectionWeight(chunk);
            }
        }

        if (totalWeight <= 0f)
        {
            return ChunkPrefabs[0];
        }

        float selection = Random.value * totalWeight;
        foreach (GameObject chunk in ChunkPrefabs)
        {
            if (!CanSpawnRandomly(chunk, allowNonCheckpointChunk))
            {
                continue;
            }

            selection -= GetChunkSelectionWeight(chunk);
            if (selection <= 0f)
            {
                RecordRandomChunkSelection(chunk);
                return chunk;
            }
        }

        return ChunkPrefabs[0];
    }

    bool CanSpawnRandomly(GameObject chunk, bool allowNonCheckpointChunk)
    {
        if (chunk == null || chunk.CompareTag("nochunk"))
        {
            return false;
        }

        bool isNonCheckpointChunk = FenceChunk.IsNonCheckpointChunk(chunk);
        return !isNonCheckpointChunk ||
            (allowNonCheckpointChunk && nonCheckpointChunkCooldown <= 0);
    }

    float GetChunkSelectionWeight(GameObject chunk)
    {
        float categoryWeight = FenceChunk.IsNonCheckpointChunk(chunk)
            ? Mathf.Clamp(nonCheckpointChunkWeight, 0.05f, 1f)
            : 1f;
        float prefabWeight = chunk != null &&
            chunk.TryGetComponent(out ChunkDimensions dimensions)
                ? dimensions.RandomSelectionWeight
                : 1f;
        return categoryWeight * prefabWeight;
    }

    void RecordRandomChunkSelection(GameObject chunk)
    {
        if (FenceChunk.IsNonCheckpointChunk(chunk))
        {
            nonCheckpointChunkCooldown =
                Mathf.Max(1, normalChunksBetweenNonCheckpointChunks);
        }
        else if (nonCheckpointChunkCooldown > 0)
        {
            nonCheckpointChunkCooldown--;
        }
    }

    bool ShouldSpawnApple()
    {
        int chunksRemaining = recoveryAppleChunk - randomChunksSinceCheckpoint;
        int applesRemaining = applesToSpawn - applesSpawned - 1;

        if (chunksRemaining <= 0 || applesRemaining <= 0)
        {
            return false;
        }

        bool shouldSpawn = Random.Range(0, chunksRemaining) < applesRemaining;

        return shouldSpawn;
    }

    void PlanNextCheckpoint()
    {
        float timeAvailable = gameManager != null ? gameManager.TimeLeft : 25f;
        float secondsUntilApple = Mathf.Max(0f, timeAvailable - appleTimeRemaining);

        recoveryAppleChunk = Mathf.CeilToInt(secondsUntilApple *
            currentMoveSpeed / chunkLength);
        recoveryAppleChunk = Mathf.Max(1, recoveryAppleChunk);
        chunksBeforeCheckpoint = Mathf.Max(checkPointChunkInerval,
            recoveryAppleChunk + chunksAfterApple);

        randomChunksSinceCheckpoint = 0;
        applesToSpawn = GetAppleAmountForSpeed();
        applesSpawned = 0;
        spawnAppleOnNextChunk = false;
        checkpointSpawned = false;
    }

    public void StartNextSection(Transform checkpoint)
    {
        GameObject checkpointChunk = null;

        foreach (GameObject chunk in Chunks)
        {
            if (checkpoint == chunk.transform || checkpoint.IsChildOf(chunk.transform))
            {
                checkpointChunk = chunk;
                break;
            }
        }

        if (checkpointChunk == null)
        {
            return;
        }

        if (checkpointChunk == pendingCheckpointChunk)
        {
            pendingCheckpointChunk = null;
        }

        float checkpointZ = checkpointChunk.transform.position.z;
        int existingFutureChunks = CountChunksAfter(checkpointZ);

        PlanNextCheckpoint();
        randomChunksSinceCheckpoint = existingFutureChunks;
    }

    int CountChunksAfter(float positionZ)
    {
        int count = 0;

        foreach (GameObject chunk in Chunks)
        {
            if (chunk.transform.position.z > positionZ)
            {
                count++;
            }
        }

        return count;
    }

    int GetAppleAmountForSpeed()
    {
        if (currentMoveSpeed >= highSpeedAppleThreshold)
            return highSpeedAppleAmount;
        if (currentMoveSpeed >= mediumSpeedAppleThreshold)
            return mediumSpeedAppleAmount;
        if (currentMoveSpeed >= lowSpeedAppleThreshold)
            return lowSpeedAppleAmount;
        return minimumSpeedAppleAmount;
    }

    float GetNextSpawnPositionZ(GameObject nextPrefab)
    {
        if (Chunks.Count == 0)
        {
            return transform.position.z;
        }

        ChunkRuntimeState previous =
            GetChunkRuntimeState(Chunks[Chunks.Count - 1]);
        return previous.Transform.position.z + previous.FrontExtent +
            GetPrefabBackExtent(nextPrefab);
    }

    float GetPrefabBackExtent(GameObject prefab)
    {
        if (prefab != null &&
            prefab.TryGetComponent(out ChunkDimensions dimensions))
        {
            return dimensions.BackExtent;
        }

        return Mathf.Max(0.1f, chunkLength * 0.5f);
    }

    int MaintainPreparedTrack()
    {
        int spawnedChunks = 0;
        int spawnBudget = Mathf.Max(1, chunksPreparedPerFrame);
        float targetFrontierZ = GetCameraPositionZ() + GetPreparedDistance();

        while (spawnedChunks < spawnBudget &&
            Chunks.Count < Mathf.Max(16, maximumActiveChunks) &&
            PreparedTrackFrontierZ <= targetFrontierZ &&
            CanPrepareAnotherChunk())
        {
            if (!SpawnOneChunk())
            {
                break;
            }

            spawnedChunks++;
        }

        return spawnedChunks;
    }

    bool CanPrepareAnotherChunk()
    {
        if (!checkpointSpawned)
        {
            return true;
        }

        int chunksBeyondCheckpoint = randomChunksSinceCheckpoint - chunksBeforeCheckpoint;
        return chunksBeyondCheckpoint < Mathf.Max(4, maximumChunksBeyondCheckpoint);
    }

    float GetPreparedDistance()
    {
        float fogSafeMinimum = Mathf.Max(minimumPreparedDistance,
            visualActivationDistance + chunkLength * 2f);
        float requestedDistance = Mathf.Max(fogSafeMinimum,
            MoveSpeed * speedLookAheadSeconds);
        float countLimitedDistance = Mathf.Max(fogSafeMinimum,
            (Mathf.Max(16, maximumActiveChunks) - 2) * chunkLength);
        return Mathf.Min(requestedDistance, countLimitedDistance);
    }

    float GetPhysicsPreparationDistance()
    {
        return Mathf.Min(visualActivationDistance,
            Mathf.Max(minimumPhysicsPreparationDistance,
                MoveSpeed * physicsLookAheadSeconds));
    }

    float GetContentPreparationDistance()
    {
        float contentDistance = Mathf.Max(minimumContentPreparationDistance,
            MoveSpeed * contentLookAheadSeconds);
        return Mathf.Min(contentDistance,
            Mathf.Max(minimumContentPreparationDistance,
                visualActivationDistance - chunkLength));
    }

    float GetCameraPositionZ()
    {
        return mainCameraTransform != null ? mainCameraTransform.position.z : 0f;
    }

    void UpdateChunkActivation()
    {
        float cameraPositionZ = GetCameraPositionZ();
        float rendererThresholdZ = cameraPositionZ + visualActivationDistance;
        float physicsThresholdZ = cameraPositionZ + GetPhysicsPreparationDistance();
        bool refreshLights = Time.unscaledTime >= nextLightRefreshTime;

        for (int i = 0; i < Chunks.Count; i++)
        {
            GameObject chunk = Chunks[i];
            ChunkRuntimeState state = GetChunkRuntimeState(chunk);
            SetChunkRenderersNear(state,
                state.Transform.position.z - state.BackExtent <=
                    rendererThresholdZ, false);
            SetChunkCollidersNear(state,
                state.Transform.position.z - state.BackExtent <=
                    physicsThresholdZ, false);
        }

        if (refreshLights)
        {
            nextLightRefreshTime = Time.unscaledTime +
                Mathf.Max(0.02f, lightRefreshInterval);
            RefreshChunkLights(cameraPositionZ);
        }
    }

    void PrepareNearbyChunkContent(int initializationBudget)
    {
        int remainingBudget = Mathf.Max(0, initializationBudget);
        if (remainingBudget == 0)
        {
            return;
        }

        float contentThresholdZ = GetCameraPositionZ() +
            GetContentPreparationDistance();

        for (int i = 0; i < Chunks.Count && remainingBudget > 0; i++)
        {
            ChunkRuntimeState state = GetChunkRuntimeState(Chunks[i]);
            if (state.Transform.position.z - state.BackExtent >
                contentThresholdZ)
            {
                break;
            }

            if (!state.SpawnContent || state.ContentInitialized ||
                state.FenceChunk == null)
            {
                continue;
            }

            state.ContentInitialized = true;
            state.FenceChunk.Init(this, scoreManager, state.SpawnApple,
                true, state.AllowFences);
            remainingBudget--;
        }
    }

    static void SetChunkRenderersNear(ChunkRuntimeState state, bool near,
        bool force)
    {
        if (!force && state.RenderersNear == near)
        {
            return;
        }

        state.RenderersNear = near;
        for (int i = 0; i < state.Renderers.Length; i++)
        {
            Renderer renderer = state.Renderers[i];
            if (renderer != null)
            {
                renderer.enabled = near && state.DefaultRendererStates[i];
            }
        }
    }

    static void SetChunkCollidersNear(ChunkRuntimeState state, bool near,
        bool force)
    {
        if (!force && state.CollidersNear == near)
        {
            return;
        }

        state.CollidersNear = near;
        for (int i = 0; i < state.Colliders.Length; i++)
        {
            Collider collider = state.Colliders[i];
            if (collider != null)
            {
                collider.enabled = near && state.DefaultColliderStates[i];
            }
        }
    }

    bool IsChunkWithinForwardDistance(ChunkRuntimeState state,
        float cameraPositionZ, float distance)
    {
        return state.Transform.position.z - state.BackExtent <=
            cameraPositionZ + distance;
    }

    void RefreshChunkLights(float cameraPositionZ)
    {
        lightCandidates.Clear();
        float activeDistance = Mathf.Max(8f, lightActivationDistance);

        for (int chunkIndex = 0; chunkIndex < Chunks.Count; chunkIndex++)
        {
            ChunkRuntimeState state = GetChunkRuntimeState(Chunks[chunkIndex]);
            for (int lightIndex = 0; lightIndex < state.Lights.Length;
                 lightIndex++)
            {
                Light chunkLight = state.Lights[lightIndex];
                if (chunkLight == null)
                {
                    continue;
                }

                chunkLight.enabled = false;
                if (!state.DefaultLightStates[lightIndex] ||
                    Mathf.Abs(chunkLight.transform.position.z -
                        cameraPositionZ) > activeDistance)
                {
                    continue;
                }

                int insertionIndex = lightCandidates.Count;
                lightCandidates.Add(chunkLight);
                float candidateDistance = Mathf.Abs(
                    chunkLight.transform.position.z - cameraPositionZ);
                while (insertionIndex > 0)
                {
                    Light previous = lightCandidates[insertionIndex - 1];
                    float previousDistance = Mathf.Abs(
                        previous.transform.position.z - cameraPositionZ);
                    if (previousDistance <= candidateDistance)
                    {
                        break;
                    }

                    lightCandidates[insertionIndex] = previous;
                    insertionIndex--;
                }
                lightCandidates[insertionIndex] = chunkLight;
            }
        }

        int lightBudget = Mathf.Max(2, maximumActiveChunkLights);
        for (int i = 0; i < lightCandidates.Count && i < lightBudget; i++)
        {
            lightCandidates[i].enabled = true;
        }
    }

    static void DisableChunkLights(ChunkRuntimeState state)
    {
        for (int i = 0; i < state.Lights.Length; i++)
        {
            if (state.Lights[i] != null)
            {
                state.Lights[i].enabled = false;
            }
        }
    }

    void BuildPoolPrefabList()
    {
        poolPrefabs.Clear();

        if (ChunkPrefabs != null)
        {
            for (int i = 0; i < ChunkPrefabs.Length; i++)
            {
                AddPoolPrefab(ChunkPrefabs[i]);
            }
        }

        AddPoolPrefab(checkPointChunkPrefab);
    }

    void AddPoolPrefab(GameObject prefab)
    {
        if (prefab == null || prefab.CompareTag("nochunk") ||
            poolPrefabs.Contains(prefab))
        {
            return;
        }

        poolPrefabs.Add(prefab);
    }

    void WarmOnePooledChunk()
    {
        if (poolCopiesPerPrefab <= 0 || poolPrefabs.Count == 0)
        {
            return;
        }

        while (poolPrefabIndex < poolPrefabs.Count)
        {
            GameObject prefab = poolPrefabs[poolPrefabIndex];
            prewarmedPoolCounts.TryGetValue(prefab, out int warmedCount);

            if (warmedCount >= poolCopiesPerPrefab)
            {
                poolPrefabIndex++;
                continue;
            }

            GameObject pooledChunk = Instantiate(prefab,
                new Vector3(0f, -1000f, 0f), Quaternion.identity, ChunkParent);
            AddChunkCandles(pooledChunk);
            chunkSources[pooledChunk] = prefab;
            ChunkRuntimeState state = GetChunkRuntimeState(pooledChunk);
            SetChunkRenderersNear(state, false, true);
            SetChunkCollidersNear(state, false, true);
            DisableChunkLights(state);
            pooledChunk.SetActive(false);

            if (!chunkPools.TryGetValue(prefab, out Stack<GameObject> pool))
            {
                pool = new Stack<GameObject>();
                chunkPools.Add(prefab, pool);
            }

            pool.Push(pooledChunk);
            prewarmedPoolCounts[prefab] = warmedCount + 1;
            return;
        }
    }

    public bool TrySpawnPower(GameObject powerPrefab)
    {
        float playerPositionZ = playerTransform != null
            ? playerTransform.position.z
            : 0f;

        return FenceChunk.TrySpawnPowerAhead(powerPrefab, playerPositionZ,
            chunkLength * 2f, chunkLength * 7f);
    }

    public bool IsNearNonCheckpointChunk(float worldZ, float extraClearance)
    {
        for (int i = 0; i < Chunks.Count; i++)
        {
            GameObject chunk = Chunks[i];
            ChunkRuntimeState state = GetChunkRuntimeState(chunk);
            float clearance = Mathf.Max(0f, extraClearance);
            float startZ = state.Transform.position.z - state.BackExtent -
                clearance;
            float endZ = state.Transform.position.z + state.FrontExtent +
                clearance;
            if (FenceChunk.IsNonCheckpointChunk(chunk) && worldZ >= startZ &&
                worldZ <= endZ)
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGetTrackSurfaceHeight(float worldX, float worldZ,
        out float surfaceHeight)
    {
        surfaceHeight = float.NegativeInfinity;
        Ray ray = new Ray(new Vector3(worldX, 50f, worldZ), Vector3.down);
        bool foundSurface = false;

        for (int i = 0; i < Chunks.Count; i++)
        {
            ChunkRuntimeState state = GetChunkRuntimeState(Chunks[i]);
            float searchPadding = chunkLength * 0.25f;
            if (worldZ < state.Transform.position.z - state.BackExtent -
                    searchPadding ||
                worldZ > state.Transform.position.z + state.FrontExtent +
                    searchPadding)
            {
                continue;
            }

            for (int colliderIndex = 0;
                colliderIndex < state.Colliders.Length; colliderIndex++)
            {
                Collider chunkCollider = state.Colliders[colliderIndex];
                if (chunkCollider == null || !chunkCollider.enabled ||
                    chunkCollider.isTrigger ||
                    !chunkCollider.Raycast(ray, out RaycastHit hit, 100f) ||
                    hit.normal.y < 0.5f)
                {
                    continue;
                }

                if (!foundSurface || hit.point.y > surfaceHeight)
                {
                    surfaceHeight = hit.point.y;
                    foundSurface = true;
                }
            }
        }

        return foundSurface;
    }

    void moveChunks(float deltaTime, bool presentationOnly)
    {
        Vector3 movement = Vector3.back * (MoveSpeed * deltaTime);
        float recyclePositionZ = GetCameraPositionZ() - chunkLength;
        float playerZ = playerTransform != null ? playerTransform.position.z : 0f;

        for (int i = Chunks.Count - 1; i >= 0; i--)
        {
            GameObject Chunk = Chunks[i];
            Chunk.transform.position += movement;
            ChunkRuntimeState state = GetChunkRuntimeState(Chunk);

            if (!presentationOnly && state.IsRoofed && !state.RoofedBonusGiven)
            {
                if (state.Transform.position.z - state.FrontExtent <= playerZ)
                {
                    state.RoofedBonusGiven = true;
                    if (GameManager.Instance != null)
                    {
                        GameManager.Instance.StartTime(5f);
                    }
                }
            }

            if (state.Transform.position.z + state.FrontExtent <= recyclePositionZ)
            {
                Chunks.RemoveAt(i);
                RecycleChunk(Chunk);
            }
        }
    }
}
