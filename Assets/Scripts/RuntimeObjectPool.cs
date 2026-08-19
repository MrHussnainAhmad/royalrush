using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public interface IRuntimePoolable
{
    void OnSpawnedFromPool();
    void OnReturnedToPool();
}

public static class RuntimeObjectPool
{
    static readonly Dictionary<GameObject, Stack<GameObject>> InactiveObjects =
        new Dictionary<GameObject, Stack<GameObject>>();
    static readonly Dictionary<GameObject, int> CreatedObjectCounts =
        new Dictionary<GameObject, int>();
    static readonly Dictionary<ulong, Transform> SceneRoots =
        new Dictionary<ulong, Transform>();

    static RuntimeObjectPool()
    {
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    public static GameObject Spawn(GameObject prefab, Vector3 position,
        Quaternion rotation, Transform parent = null)
    {
        if (prefab == null)
        {
            return null;
        }

        GameObject instance = TakeInactive(prefab);
        RuntimePoolMember member;

        if (instance == null)
        {
            instance = Object.Instantiate(prefab, position, rotation, parent);
            member = instance.GetComponent<RuntimePoolMember>();
            if (member == null)
            {
                member = instance.AddComponent<RuntimePoolMember>();
            }

            member.Configure(prefab);
            IncrementCreatedCount(prefab);
        }
        else
        {
            member = instance.GetComponent<RuntimePoolMember>();
            Transform instanceTransform = instance.transform;
            instanceTransform.SetParent(parent, false);
            instanceTransform.SetPositionAndRotation(position, rotation);
            member.RestoreScale();
            instance.SetActive(true);
        }

        member.MarkSpawned();
        member.NotifySpawned();
        return instance;
    }

    public static T Spawn<T>(GameObject prefab, Vector3 position,
        Quaternion rotation, Transform parent = null) where T : Component
    {
        GameObject instance = Spawn(prefab, position, rotation, parent);
        return instance != null ? instance.GetComponent<T>() : null;
    }

    public static void Release(GameObject instance)
    {
        if (instance == null)
        {
            return;
        }

        RuntimePoolMember member = instance.GetComponent<RuntimePoolMember>();
        if (member == null || member.SourcePrefab == null)
        {
            Object.Destroy(instance);
            return;
        }

        if (!member.TryMarkReturned())
        {
            return;
        }

        member.NotifyReturned();
        instance.SetActive(false);

        Transform poolRoot = GetPoolRoot(instance.scene);
        instance.transform.SetParent(poolRoot, false);

        if (!InactiveObjects.TryGetValue(member.SourcePrefab,
            out Stack<GameObject> pool))
        {
            pool = new Stack<GameObject>();
            InactiveObjects.Add(member.SourcePrefab, pool);
        }

        pool.Push(instance);
    }

    public static void Prewarm(GameObject prefab, int inactiveCount)
    {
        if (prefab == null || inactiveCount <= 0)
        {
            return;
        }

        while (GetCreatedCount(prefab) < inactiveCount)
        {
            PrewarmOne(prefab);
        }
    }

    public static void SchedulePrewarm(GameObject prefab, int totalCount)
    {
        if (prefab == null || totalCount <= GetCreatedCount(prefab))
        {
            return;
        }

        Transform root = GetPoolRoot(SceneManager.GetActiveScene());
        RuntimePoolWarmupDriver driver =
            root.GetComponent<RuntimePoolWarmupDriver>();
        if (driver == null)
        {
            driver = root.gameObject.AddComponent<RuntimePoolWarmupDriver>();
        }

        driver.Schedule(prefab, totalCount);
    }

    public static void RefreshCallbacks(GameObject instance)
    {
        if (instance == null)
        {
            return;
        }

        RuntimePoolMember member = instance.GetComponent<RuntimePoolMember>();
        member?.RefreshCallbacks();
    }

    static GameObject TakeInactive(GameObject prefab)
    {
        if (!InactiveObjects.TryGetValue(prefab, out Stack<GameObject> pool))
        {
            return null;
        }

        while (pool.Count > 0)
        {
            GameObject instance = pool.Pop();
            if (instance != null)
            {
                return instance;
            }
        }

        return null;
    }

    static Transform GetPoolRoot(Scene scene)
    {
        if (!scene.IsValid())
        {
            scene = SceneManager.GetActiveScene();
        }

        ulong sceneHandle = scene.handle.GetRawData();
        if (SceneRoots.TryGetValue(sceneHandle, out Transform existingRoot) &&
            existingRoot != null)
        {
            return existingRoot;
        }

        GameObject rootObject = new GameObject("Runtime Object Pool");
        rootObject.hideFlags = HideFlags.HideInHierarchy;
        if (rootObject.scene != scene)
        {
            SceneManager.MoveGameObjectToScene(rootObject, scene);
        }

        Transform root = rootObject.transform;
        SceneRoots[sceneHandle] = root;
        return root;
    }

    internal static int GetCreatedCount(GameObject prefab)
    {
        return prefab != null && CreatedObjectCounts.TryGetValue(prefab,
            out int count) ? count : 0;
    }

    internal static void PrewarmOne(GameObject prefab)
    {
        if (prefab == null)
        {
            return;
        }

        if (!InactiveObjects.TryGetValue(prefab, out Stack<GameObject> pool))
        {
            pool = new Stack<GameObject>();
            InactiveObjects.Add(prefab, pool);
        }

        Transform root = GetPoolRoot(SceneManager.GetActiveScene());
        GameObject instance = Object.Instantiate(prefab, root);
        RuntimePoolMember member = instance.GetComponent<RuntimePoolMember>();
        if (member == null)
        {
            member = instance.AddComponent<RuntimePoolMember>();
        }

        member.Configure(prefab);
        member.TryMarkReturned();
        member.NotifyReturned();
        instance.SetActive(false);
        pool.Push(instance);
        IncrementCreatedCount(prefab);
    }

    static void IncrementCreatedCount(GameObject prefab)
    {
        CreatedObjectCounts.TryGetValue(prefab, out int count);
        CreatedObjectCounts[prefab] = count + 1;
    }

    static void HandleSceneUnloaded(Scene scene)
    {
        SceneRoots.Remove(scene.handle.GetRawData());
        InactiveObjects.Clear();
        CreatedObjectCounts.Clear();
    }

}

sealed class RuntimePoolWarmupDriver : MonoBehaviour
{
    const int ObjectsPerFrame = 2;

    readonly List<GameObject> prefabs = new List<GameObject>();
    readonly List<int> targetCounts = new List<int>();
    int cursor;

    public void Schedule(GameObject prefab, int totalCount)
    {
        int index = prefabs.IndexOf(prefab);
        if (index >= 0)
        {
            targetCounts[index] = Mathf.Max(targetCounts[index], totalCount);
        }
        else
        {
            prefabs.Add(prefab);
            targetCounts.Add(totalCount);
        }

        enabled = true;
    }

    void Update()
    {
        int createdThisFrame = 0;
        int checksRemaining = prefabs.Count;

        while (createdThisFrame < ObjectsPerFrame && prefabs.Count > 0 &&
            checksRemaining > 0)
        {
            if (cursor >= prefabs.Count)
            {
                cursor = 0;
            }

            GameObject prefab = prefabs[cursor];
            if (prefab == null || RuntimeObjectPool.GetCreatedCount(prefab) >=
                targetCounts[cursor])
            {
                RemoveAt(cursor);
                checksRemaining = prefabs.Count;
                continue;
            }

            RuntimeObjectPool.PrewarmOne(prefab);
            createdThisFrame++;
            cursor++;
            checksRemaining--;
        }

        if (prefabs.Count == 0)
        {
            enabled = false;
        }
    }

    void RemoveAt(int index)
    {
        int lastIndex = prefabs.Count - 1;
        prefabs[index] = prefabs[lastIndex];
        targetCounts[index] = targetCounts[lastIndex];
        prefabs.RemoveAt(lastIndex);
        targetCounts.RemoveAt(lastIndex);
        if (cursor >= prefabs.Count)
        {
            cursor = 0;
        }
    }
}

sealed class RuntimePoolMember : MonoBehaviour
{
    public GameObject SourcePrefab { get; private set; }

    Vector3 originalLocalScale;
    IRuntimePoolable[] callbacks;
    bool returned;

    public void Configure(GameObject sourcePrefab)
    {
        SourcePrefab = sourcePrefab;
        originalLocalScale = transform.localScale;
        returned = false;
        RefreshCallbacks();
    }

    public void RefreshCallbacks()
    {
        MonoBehaviour[] behaviours = GetComponents<MonoBehaviour>();
        int callbackCount = 0;

        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IRuntimePoolable)
            {
                callbackCount++;
            }
        }

        callbacks = new IRuntimePoolable[callbackCount];
        int callbackIndex = 0;

        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IRuntimePoolable poolable)
            {
                callbacks[callbackIndex++] = poolable;
            }
        }
    }

    public void RestoreScale()
    {
        transform.localScale = originalLocalScale;
    }

    public void MarkSpawned()
    {
        returned = false;
    }

    public bool TryMarkReturned()
    {
        if (returned)
        {
            return false;
        }

        returned = true;
        return true;
    }

    public void NotifySpawned()
    {
        if (callbacks == null)
        {
            return;
        }

        for (int i = 0; i < callbacks.Length; i++)
        {
            callbacks[i].OnSpawnedFromPool();
        }
    }

    public void NotifyReturned()
    {
        if (callbacks == null)
        {
            return;
        }

        for (int i = 0; i < callbacks.Length; i++)
        {
            callbacks[i].OnReturnedToPool();
        }
    }
}
