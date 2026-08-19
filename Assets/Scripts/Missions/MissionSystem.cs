using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public enum MissionMetric
{
    CollectCoins,
    CollectApples,
    EarnScore,
    SurviveSeconds,
    ChangeLanes,
    Jump,
    Slide,
    DailyLogin
}

public enum MissionRewardType
{
    Coins,
    MagicRune
}

[Serializable]
public sealed class MissionDefinition
{
    public string id;
    public string title;
    public string metric;
    public int target;
    public int reward;
    public int difficulty;
    public string rewardType;

    public MissionMetric Metric
    {
        get
        {
            return Enum.TryParse(metric, true, out MissionMetric parsed)
                ? parsed
                : MissionMetric.CollectCoins;
        }
    }

    public MissionRewardType RewardType
    {
        get
        {
            return Enum.TryParse(rewardType, true,
                out MissionRewardType parsed)
                ? parsed
                : MissionRewardType.Coins;
        }
    }
}

[Serializable]
sealed class MissionCatalogData
{
    public MissionDefinition[] missions = Array.Empty<MissionDefinition>();
}

[Serializable]
sealed class SavedMissionEntry
{
    public string id;
    public int progress;
    public bool claimed;
}

[Serializable]
sealed class SavedDailyMissions
{
    public string localDate;
    public SavedMissionEntry[] missions;
}

public sealed class DailyMission
{
    internal DailyMission(MissionDefinition definition, int progress, bool claimed)
    {
        Definition = definition;
        Progress = Mathf.Clamp(progress, 0, Mathf.Max(1, definition.target));
        Claimed = claimed;
    }

    internal MissionDefinition Definition { get; }
    public string Id => Definition.id;
    public string Title => Definition.title;
    public MissionMetric Metric => Definition.Metric;
    public int Target => Mathf.Max(1, Definition.target);
    public int Reward => Mathf.Max(1, Definition.reward);
    public MissionRewardType RewardType => Definition.RewardType;
    public int Difficulty => Mathf.Clamp(Definition.difficulty, 1, 5);
    public int Progress { get; internal set; }
    public bool Claimed { get; internal set; }
    public bool IsComplete => Progress >= Target;
}

public static class MissionSystem
{
    const string StateKey = "DailyMissionsState_v1";
    const string ScoreProgressVersionKey = "DailyMissionScoreProgressVersion";
    const int ScoreProgressVersion = 3;
    const string InstallationSeedKey = "DailyMissionsSeed_v1";
    const string CatalogResourceName = "Missions";
    const string DailyLoginMissionId = "daily_login";
    const int RandomDailyMissionCount = 4;
    public const int DailyMissionCount = 5;

    static readonly List<DailyMission> activeMissions =
        new List<DailyMission>(DailyMissionCount);
    static readonly Dictionary<string, MissionDefinition> definitionsById =
        new Dictionary<string, MissionDefinition>(StringComparer.Ordinal);
    static MissionDefinition[] catalog = Array.Empty<MissionDefinition>();
    static string activeLocalDate;
    static DateTime activeDayStartLocal;
    static DateTime activeDayEndLocal;
    static bool catalogLoaded;
    static bool stateLoaded;
    static bool dirty;

    public static event Action Changed;

    public static IReadOnlyList<DailyMission> DailyMissions
    {
        get
        {
            EnsureToday();
            return activeMissions;
        }
    }

    public static int CatalogCount
    {
        get
        {
            EnsureCatalogLoaded();
            return catalog.Length;
        }
    }

    public static bool HasClaimableReward
    {
        get
        {
            EnsureToday();
            for (int i = 0; i < activeMissions.Count; i++)
            {
                if (activeMissions[i].IsComplete &&
                    !activeMissions[i].Claimed)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public static TimeSpan TimeUntilRefresh
    {
        get
        {
            DateTime now = DateTime.Now;
            TimeSpan remaining = now.Date.AddDays(1) - now;
            return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
        }
    }

    public static void EnsureToday()
    {
        MagicRuneInventory.EnsureWelcomeGift();
        EnsureCatalogLoaded();
        DateTime now = DateTime.Now;
        if (stateLoaded && activeMissions.Count == DailyMissionCount &&
            now >= activeDayStartLocal && now < activeDayEndLocal)
        {
            return;
        }

        string today = GetLocalDateKey(now);

        if (!stateLoaded)
        {
            stateLoaded = true;
            if (TryLoadSavedState(today))
            {
                SetActiveDayBounds(now);
                if (dirty)
                {
                    Save(true);
                }
                return;
            }
        }

        if (activeLocalDate == today && activeMissions.Count == DailyMissionCount)
        {
            SetActiveDayBounds(now);
            return;
        }

        SetActiveDayBounds(now);
        GenerateDailyMissions(today);
    }

    public static void Report(MissionMetric metric, int amount = 1)
    {
        if (amount <= 0)
        {
            return;
        }

        EnsureToday();
        if (metric == MissionMetric.CollectCoins)
        {
            AchievementSystem.ReportCoinsCollected(amount);
        }
        bool changed = false;
        bool completedMission = false;

        for (int i = 0; i < activeMissions.Count; i++)
        {
            DailyMission mission = activeMissions[i];
            if (mission.Metric != metric || mission.Claimed || mission.IsComplete)
            {
                continue;
            }

            int oldProgress = mission.Progress;
            long nextProgress = (long)oldProgress + amount;
            mission.Progress = (int)Math.Min(mission.Target, nextProgress);
            changed |= mission.Progress != oldProgress;
            completedMission |= oldProgress < mission.Target && mission.IsComplete;
        }

        if (!changed)
        {
            return;
        }

        dirty = true;
        if (completedMission)
        {
            Save(false);
            TryAwardDailySpeedStar();
        }

        Changed?.Invoke();
    }

    public static void ReportSingleRunScore(int runScore)
    {
        if (runScore < 0)
        {
            return;
        }

        EnsureToday();
        bool changed = false;
        bool completedMission = false;

        for (int i = 0; i < activeMissions.Count; i++)
        {
            DailyMission mission = activeMissions[i];
            if (mission.Metric != MissionMetric.EarnScore || mission.Claimed ||
                mission.IsComplete || runScore <= mission.Progress)
            {
                continue;
            }

            int oldProgress = mission.Progress;
            mission.Progress = Mathf.Min(mission.Target, runScore);
            changed = true;
            completedMission |= oldProgress < mission.Target && mission.IsComplete;
        }

        if (!changed)
        {
            return;
        }

        dirty = true;
        if (completedMission)
        {
            Save(false);
            TryAwardDailySpeedStar();
        }

        Changed?.Invoke();
    }

    public static bool Claim(string missionId)
    {
        EnsureToday();
        DailyMission mission = activeMissions.Find(entry => entry.Id == missionId);
        if (mission == null || mission.Claimed || !mission.IsComplete)
        {
            return false;
        }

        mission.Claimed = true;
        if (mission.RewardType == MissionRewardType.MagicRune)
        {
            MagicRuneInventory.Add(mission.Reward);
        }
        else
        {
            CoinWallet.AddCoins(mission.Reward);
        }
        TryAwardDailySpeedStar();
        dirty = true;
        Save(true);
        Changed?.Invoke();
        return true;
    }

    public static void Save(bool flushToDisk = true)
    {
        EnsureToday();
        if (dirty)
        {
            SavedDailyMissions state = new SavedDailyMissions
            {
                localDate = activeLocalDate,
                missions = new SavedMissionEntry[activeMissions.Count]
            };

            for (int i = 0; i < activeMissions.Count; i++)
            {
                DailyMission mission = activeMissions[i];
                state.missions[i] = new SavedMissionEntry
                {
                    id = mission.Id,
                    progress = mission.Progress,
                    claimed = mission.Claimed
                };
            }

            PlayerPrefs.SetString(StateKey, JsonUtility.ToJson(state));
            dirty = false;
        }

        if (flushToDisk)
        {
            PlayerPrefs.Save();
        }
    }

    static void EnsureCatalogLoaded()
    {
        if (catalogLoaded)
        {
            return;
        }

        catalogLoaded = true;
        TextAsset catalogAsset = Resources.Load<TextAsset>(CatalogResourceName);
        MissionCatalogData data = catalogAsset != null
            ? JsonUtility.FromJson<MissionCatalogData>(catalogAsset.text)
            : null;
        catalog = data != null && data.missions != null
            ? Array.FindAll(data.missions, IsValidDefinition)
            : Array.Empty<MissionDefinition>();

        definitionsById.Clear();
        for (int i = 0; i < catalog.Length; i++)
        {
            definitionsById[catalog[i].id] = catalog[i];
        }

        if (catalog.Length < DailyMissionCount ||
            !definitionsById.TryGetValue(DailyLoginMissionId,
                out MissionDefinition dailyLoginDefinition) ||
            dailyLoginDefinition.Metric != MissionMetric.DailyLogin ||
            dailyLoginDefinition.RewardType != MissionRewardType.MagicRune)
        {
            Debug.LogError("Missions.json must contain four regular missions " +
                "and a Magic Rune daily_login mission.");
        }
    }

    static bool TryLoadSavedState(string today)
    {
        string json = PlayerPrefs.GetString(StateKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        SavedDailyMissions state = JsonUtility.FromJson<SavedDailyMissions>(json);
        if (state == null || state.localDate != today || state.missions == null ||
            (state.missions.Length != DailyMissionCount &&
             state.missions.Length != DailyMissionCount - 1))
        {
            return false;
        }

        activeMissions.Clear();
        HashSet<string> loadedIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < state.missions.Length; i++)
        {
            SavedMissionEntry saved = state.missions[i];
            if (saved == null || !loadedIds.Add(saved.id) ||
                !definitionsById.TryGetValue(saved.id, out MissionDefinition definition))
            {
                activeMissions.Clear();
                return false;
            }

            activeMissions.Add(new DailyMission(definition, saved.progress,
                saved.claimed));
        }

        activeLocalDate = today;
        bool hadExpectedMissionSet = HasExpectedMissionSet();
        bool extendedMissionSet = FillMissionSet(today);
        if (!extendedMissionSet)
        {
            activeMissions.Clear();
            return false;
        }

        bool requiresSave = state.missions.Length != DailyMissionCount ||
            !hadExpectedMissionSet;
        requiresSave |= ApplyDailyLoginReward(today);
        dirty = requiresSave;
        MigrateScoreProgressIfNeeded();
        dirty |= requiresSave;
        TryAwardDailySpeedStar();
        return true;
    }

    static void GenerateDailyMissions(string today)
    {
        activeLocalDate = today;
        activeMissions.Clear();

        if (catalog.Length == 0)
        {
            return;
        }

        if (!FillMissionSet(today))
        {
            dirty = false;
            Debug.LogError("The mission catalog needs four unique regular " +
                "missions and the daily_login mission.");
            Changed?.Invoke();
            return;
        }

        dirty = true;
        ApplyDailyLoginReward(today);
        PlayerPrefs.SetInt(ScoreProgressVersionKey, ScoreProgressVersion);
        Save(true);
        Changed?.Invoke();
    }

    static bool FillMissionSet(string today)
    {
        DailyMission savedLoginMission = null;
        for (int i = activeMissions.Count - 1; i >= 0; i--)
        {
            if (activeMissions[i].Id != DailyLoginMissionId)
            {
                continue;
            }

            savedLoginMission = activeMissions[i];
            activeMissions.RemoveAt(i);
        }

        while (activeMissions.Count > RandomDailyMissionCount)
        {
            activeMissions.RemoveAt(activeMissions.Count - 1);
        }

        HashSet<string> selectedIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < activeMissions.Count; i++)
        {
            selectedIds.Add(activeMissions[i].Id);
        }

        int seed = GetInstallationSeed() ^ StableHash(today);
        System.Random random = new System.Random(seed);
        int[] difficultyPlan =
        {
            1,
            2,
            3,
            random.Next(0, 2) == 0 ? 4 : 5
        };

        for (int i = activeMissions.Count; i < RandomDailyMissionCount; i++)
        {
            MissionDefinition selected = PickMission(random, difficultyPlan[i],
                selectedIds);
            if (selected == null)
            {
                break;
            }

            selectedIds.Add(selected.id);
            activeMissions.Add(new DailyMission(selected, 0, false));
        }

        int fallbackStart = random.Next(catalog.Length);
        for (int i = 0; i < catalog.Length &&
            activeMissions.Count < RandomDailyMissionCount; i++)
        {
            MissionDefinition selected = catalog[(fallbackStart + i) % catalog.Length];
            if (selected.Metric == MissionMetric.DailyLogin ||
                !selectedIds.Add(selected.id))
            {
                continue;
            }

            activeMissions.Add(new DailyMission(selected, 0, false));
        }

        if (activeMissions.Count != RandomDailyMissionCount ||
            !definitionsById.TryGetValue(DailyLoginMissionId,
                out MissionDefinition loginDefinition))
        {
            return false;
        }

        DailyMission loginMission = savedLoginMission != null
            ? new DailyMission(loginDefinition, savedLoginMission.Progress,
                savedLoginMission.Claimed)
            : new DailyMission(loginDefinition, 0, false);
        activeMissions.Add(loginMission);
        return true;
    }

    static bool HasExpectedMissionSet()
    {
        if (activeMissions.Count != DailyMissionCount ||
            activeMissions[DailyMissionCount - 1].Id != DailyLoginMissionId)
        {
            return false;
        }

        for (int i = 0; i < RandomDailyMissionCount; i++)
        {
            if (activeMissions[i].Metric == MissionMetric.DailyLogin)
            {
                return false;
            }
        }

        return true;
    }

    static bool ApplyDailyLoginReward(string today)
    {
        DailyMission loginMission = activeMissions.Count == DailyMissionCount
            ? activeMissions[DailyMissionCount - 1]
            : null;
        if (loginMission == null || loginMission.Id != DailyLoginMissionId)
        {
            return false;
        }

        bool changed = loginMission.Progress != loginMission.Target;
        loginMission.Progress = loginMission.Target;

        AchievementSystem.ReportDailyLogin(today);
        return changed;
    }

    static void MigrateScoreProgressIfNeeded()
    {
        if (PlayerPrefs.GetInt(ScoreProgressVersionKey, 1) >=
            ScoreProgressVersion)
        {
            return;
        }

        bool resetAnyScoreMission = false;
        for (int i = 0; i < activeMissions.Count; i++)
        {
            DailyMission mission = activeMissions[i];
            if (mission.Metric != MissionMetric.EarnScore || mission.Claimed)
            {
                continue;
            }

            mission.Progress = 0;
            resetAnyScoreMission = true;
        }

        PlayerPrefs.SetInt(ScoreProgressVersionKey, ScoreProgressVersion);
        dirty |= resetAnyScoreMission;
        if (dirty)
        {
            Save(false);
        }
    }

    static MissionDefinition PickMission(System.Random random, int difficulty,
        HashSet<string> selectedIds)
    {
        List<MissionDefinition> candidates = new List<MissionDefinition>();
        for (int i = 0; i < catalog.Length; i++)
        {
            MissionDefinition mission = catalog[i];
            if (mission.Metric != MissionMetric.DailyLogin &&
                mission.difficulty == difficulty &&
                !selectedIds.Contains(mission.id))
            {
                candidates.Add(mission);
            }
        }

        if (candidates.Count == 0)
        {
            for (int i = 0; i < catalog.Length; i++)
            {
                MissionDefinition mission = catalog[i];
                if (mission.Metric != MissionMetric.DailyLogin &&
                    !selectedIds.Contains(mission.id))
                {
                    candidates.Add(mission);
                }
            }
        }

        return candidates.Count > 0 ? candidates[random.Next(candidates.Count)] : null;
    }

    static bool IsValidDefinition(MissionDefinition mission)
    {
        return mission != null && !string.IsNullOrWhiteSpace(mission.id) &&
            !string.IsNullOrWhiteSpace(mission.title) && mission.target > 0 &&
            mission.reward > 0 && mission.difficulty >= 1 &&
            mission.difficulty <= 5 &&
            Enum.TryParse(mission.metric, true, out MissionMetric _);
    }

    static bool TryAwardDailySpeedStar()
    {
        if (activeMissions.Count != DailyMissionCount)
        {
            return false;
        }

        for (int i = 0; i < activeMissions.Count; i++)
        {
            if (!activeMissions[i].IsComplete || !activeMissions[i].Claimed)
            {
                return false;
            }
        }

        return DailySpeedStars.TryAwardToday();
    }

    static string GetLocalDateKey(DateTime localTime)
    {
        return localTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    static void SetActiveDayBounds(DateTime localTime)
    {
        activeDayStartLocal = localTime.Date;
        activeDayEndLocal = activeDayStartLocal.AddDays(1);
    }

    static int GetInstallationSeed()
    {
        if (PlayerPrefs.HasKey(InstallationSeedKey))
        {
            return PlayerPrefs.GetInt(InstallationSeedKey);
        }

        int seed = unchecked((int)DateTime.UtcNow.Ticks ^ Environment.TickCount);
        if (seed == 0)
        {
            seed = 19349663;
        }

        PlayerPrefs.SetInt(InstallationSeedKey, seed);
        PlayerPrefs.Save();
        return seed;
    }

    static int StableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            for (int i = 0; i < value.Length; i++)
            {
                hash = (hash ^ value[i]) * 16777619;
            }

            return (int)hash;
        }
    }
}
