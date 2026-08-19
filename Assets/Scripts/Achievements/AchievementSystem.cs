using System;
using System.Collections.Generic;
using UnityEngine;

public enum AchievementTier { Easy, Medium, Hard }
public enum AchievementMetric
{
    CollectCoins,
    UseAnyPower,
    UseSpecificPower,
    LoginDays
}
public enum AchievementRewardType { Coins, MagicRune }

[Serializable]
public sealed class AchievementDefinition
{
    public string Id;
    public string Title;
    public string Description;
    public AchievementTier Tier;
    public AchievementMetric Metric;
    public PowerType PowerType;
    public int Target;
    public AchievementRewardType RewardType;
    public int RewardAmount;
}

public static class AchievementSystem
{
    const string ProgressKeyPrefix = "AchievementProgress_v2_";
    const string RewardedKeyPrefix = "AchievementRewarded_v2_";
    const string LastLoginDateKey = "AchievementLastLoginDate_v1";

    static readonly PowerType[] PowerTypes =
    {
        PowerType.DoubleCoins, PowerType.DoubleScore, PowerType.QuadScore,
        PowerType.Flash, PowerType.Magnet, PowerType.SuperBoot
    };

    static readonly string[] PowerNames =
    {
        "Double Coins", "Double Score", "Quad Score", "Flash", "Magnet",
        "Super Boot"
    };

    static readonly AchievementDefinition[] definitions = BuildDefinitions();
    static bool dirty;

    public static event Action Changed;
    public static IReadOnlyList<AchievementDefinition> Definitions => definitions;

    public static int CompletedCount
    {
        get
        {
            int completed = 0;
            for (int i = 0; i < definitions.Length; i++)
            {
                if (IsComplete(definitions[i])) completed++;
            }
            return completed;
        }
    }

    public static bool HasClaimableReward
    {
        get
        {
            for (int i = 0; i < definitions.Length; i++)
            {
                if (IsComplete(definitions[i]) &&
                    !IsRewarded(definitions[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public static int TotalHardRuneRewards
    {
        get
        {
            int total = 0;
            for (int i = 0; i < definitions.Length; i++)
            {
                AchievementDefinition item = definitions[i];
                if (item.Tier == AchievementTier.Hard &&
                    item.RewardType == AchievementRewardType.MagicRune)
                {
                    total += item.RewardAmount;
                }
            }
            return total;
        }
    }

    public static int GetProgress(AchievementDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.Id))
        {
            return 0;
        }
        return Mathf.Clamp(PlayerPrefs.GetInt(ProgressKeyPrefix + definition.Id,
            0), 0, Mathf.Max(1, definition.Target));
    }

    public static bool IsComplete(AchievementDefinition definition)
    {
        return definition != null && GetProgress(definition) >=
            Mathf.Max(1, definition.Target);
    }

    public static bool IsRewarded(AchievementDefinition definition)
    {
        return definition != null &&
            PlayerPrefs.GetInt(RewardedKeyPrefix + definition.Id, 0) != 0;
    }

    public static void ReportCoinsCollected(int amount)
    {
        Report(AchievementMetric.CollectCoins, amount, default);
    }

    public static void ReportPowerUsed(PowerType powerType)
    {
        Report(AchievementMetric.UseAnyPower, 1, powerType);
        Report(AchievementMetric.UseSpecificPower, 1, powerType);
    }

    public static void ReportDailyLogin(string localDateKey)
    {
        if (string.IsNullOrWhiteSpace(localDateKey)) return;

        string previousDate = PlayerPrefs.GetString(LastLoginDateKey,
            string.Empty);
        if (previousDate == localDateKey ||
            (!string.IsNullOrEmpty(previousDate) &&
             string.CompareOrdinal(localDateKey, previousDate) <= 0))
        {
            return;
        }

        PlayerPrefs.SetString(LastLoginDateKey, localDateKey);
        dirty = true;
        Report(AchievementMetric.LoginDays, 1, default);
        Save();
    }

    public static bool Claim(string achievementId)
    {
        if (string.IsNullOrWhiteSpace(achievementId))
        {
            return false;
        }

        for (int i = 0; i < definitions.Length; i++)
        {
            AchievementDefinition definition = definitions[i];
            if (definition.Id != achievementId)
            {
                continue;
            }

            if (!IsComplete(definition) || IsRewarded(definition))
            {
                return false;
            }

            Award(definition);
            Save();
            Changed?.Invoke();
            return true;
        }

        return false;
    }

    public static void Save()
    {
        if (!dirty) return;
        PlayerPrefs.Save();
        dirty = false;
    }

    static void Report(AchievementMetric metric, int amount, PowerType usedPower)
    {
        if (amount <= 0) return;

        bool changed = false;
        for (int i = 0; i < definitions.Length; i++)
        {
            AchievementDefinition definition = definitions[i];
            if (definition.Metric != metric ||
                (metric == AchievementMetric.UseSpecificPower &&
                 definition.PowerType != usedPower) || IsComplete(definition))
            {
                continue;
            }

            int oldProgress = GetProgress(definition);
            int newProgress = (int)Math.Min(definition.Target,
                (long)oldProgress + amount);
            PlayerPrefs.SetInt(ProgressKeyPrefix + definition.Id, newProgress);
            changed |= newProgress != oldProgress;
        }

        if (!changed) return;
        dirty = true;
        Changed?.Invoke();
    }

    static void Award(AchievementDefinition definition)
    {
        PlayerPrefs.SetInt(RewardedKeyPrefix + definition.Id, 1);
        if (definition.RewardType == AchievementRewardType.MagicRune)
        {
            MagicRuneInventory.Add(definition.RewardAmount);
        }
        else
        {
            CoinWallet.AddCoins(definition.RewardAmount);
        }
        dirty = true;
    }

    static AchievementDefinition[] BuildDefinitions()
    {
        List<AchievementDefinition> result = new List<AchievementDefinition>(86);
        AddCoinSeries(result, AchievementTier.Easy, new[] { 100, 500, 1000 },
            new[] { 250, 500, 1000 });
        AddAnyPowerSeries(result, AchievementTier.Easy, new[] { 5, 15, 30 },
            new[] { 200, 500, 1000 });
        AddSpecificPowerSeries(result, AchievementTier.Easy, new[] { 5 },
            new[] { 250 });

        AddCoinSeries(result, AchievementTier.Medium,
            new[] { 5000, 15000, 50000 }, new[] { 5000, 10000, 25000 });
        AddAnyPowerSeries(result, AchievementTier.Medium,
            new[] { 100, 250, 500 }, new[] { 3000, 7500, 15000 });
        AddSpecificPowerSeries(result, AchievementTier.Medium,
            new[] { 50, 150 }, new[] { 3000, 10000 });

        AddLoginSeries(result, new[] { 30, 60, 120, 240, 360 },
            new[] { 5, 15, 40, 100, 1000 });

        int hardRewardIndex = 0;
        AddHardCoinSeries(result, new[] { 250000, 1000000, 5000000 },
            ref hardRewardIndex);
        AddHardAnyPowerSeries(result,
            new[] { 1000, 2500, 5000, 7500, 9000, 10000 },
            ref hardRewardIndex);
        AddHardSpecificPowerSeries(result,
            new[] { 100, 250, 500, 1000, 2000, 3500, 5000 },
            ref hardRewardIndex);
        return result.ToArray();
    }

    static void AddLoginSeries(List<AchievementDefinition> list,
        int[] targets, int[] rewards)
    {
        for (int i = 0; i < targets.Length; i++)
        {
            list.Add(Create("hard_login_days_" + targets[i],
                targets[i] + " Day Login", "Log in on " + targets[i] +
                " different days", AchievementTier.Hard,
                AchievementMetric.LoginDays, default, targets[i],
                AchievementRewardType.MagicRune, rewards[i]));
        }
    }

    static void AddCoinSeries(List<AchievementDefinition> list,
        AchievementTier tier, int[] targets, int[] rewards)
    {
        for (int i = 0; i < targets.Length; i++)
        {
            list.Add(Create(tier.ToString().ToLowerInvariant() + "_coins_" +
                (i + 1), tier + " Coin Collector " + (i + 1), "Collect " +
                targets[i].ToString("N0") + " coins", tier,
                AchievementMetric.CollectCoins, default, targets[i],
                AchievementRewardType.Coins, rewards[i]));
        }
    }

    static void AddAnyPowerSeries(List<AchievementDefinition> list,
        AchievementTier tier, int[] targets, int[] rewards)
    {
        for (int i = 0; i < targets.Length; i++)
        {
            list.Add(Create(tier.ToString().ToLowerInvariant() +
                "_all_powers_" + (i + 1), tier + " Power User " + (i + 1),
                "Use any powers " + targets[i].ToString("N0") + " times",
                tier, AchievementMetric.UseAnyPower, default, targets[i],
                AchievementRewardType.Coins, rewards[i]));
        }
    }

    static void AddSpecificPowerSeries(List<AchievementDefinition> list,
        AchievementTier tier, int[] targets, int[] rewards)
    {
        for (int power = 0; power < PowerTypes.Length; power++)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                list.Add(Create(tier.ToString().ToLowerInvariant() + "_" +
                    PowerTypes[power].ToString().ToLowerInvariant() + "_" +
                    (i + 1), tier + " " + PowerNames[power] + " User " +
                    (i + 1), "Use " + PowerNames[power] + " " +
                    targets[i].ToString("N0") + " times", tier,
                    AchievementMetric.UseSpecificPower, PowerTypes[power],
                    targets[i], AchievementRewardType.Coins, rewards[i]));
            }
        }
    }

    static void AddHardCoinSeries(List<AchievementDefinition> list,
        int[] targets, ref int rewardIndex)
    {
        for (int i = 0; i < targets.Length; i++)
        {
            list.Add(CreateHard("hard_coins_" + (i + 1),
                "Hard Coin Legend " + (i + 1), "Collect " +
                targets[i].ToString("N0") + " coins",
                AchievementMetric.CollectCoins, default, targets[i],
                ref rewardIndex));
        }
    }

    static void AddHardAnyPowerSeries(List<AchievementDefinition> list,
        int[] targets, ref int rewardIndex)
    {
        for (int i = 0; i < targets.Length; i++)
        {
            list.Add(CreateHard("hard_all_powers_" + (i + 1),
                "Hard Power Master " + (i + 1), "Use any powers " +
                targets[i].ToString("N0") + " times",
                AchievementMetric.UseAnyPower, default, targets[i],
                ref rewardIndex));
        }
    }

    static void AddHardSpecificPowerSeries(List<AchievementDefinition> list,
        int[] targets, ref int rewardIndex)
    {
        for (int power = 0; power < PowerTypes.Length; power++)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                list.Add(CreateHard("hard_" +
                    PowerTypes[power].ToString().ToLowerInvariant() + "_" +
                    (i + 1), "Hard " + PowerNames[power] + " Master " +
                    (i + 1), "Use " + PowerNames[power] + " " +
                    targets[i].ToString("N0") + " times",
                    AchievementMetric.UseSpecificPower, PowerTypes[power],
                    targets[i], ref rewardIndex));
            }
        }
    }

    static AchievementDefinition CreateHard(string id, string title,
        string description, AchievementMetric metric, PowerType powerType,
        int target, ref int rewardIndex)
    {
        int reward = rewardIndex < 2 ? 99 : 98;
        rewardIndex++;
        return Create(id, title, description, AchievementTier.Hard, metric,
            powerType, target, AchievementRewardType.MagicRune, reward);
    }

    static AchievementDefinition Create(string id, string title,
        string description, AchievementTier tier, AchievementMetric metric,
        PowerType powerType, int target, AchievementRewardType rewardType,
        int rewardAmount)
    {
        return new AchievementDefinition
        {
            Id = id, Title = title, Description = description, Tier = tier,
            Metric = metric, PowerType = powerType, Target = target,
            RewardType = rewardType, RewardAmount = rewardAmount
        };
    }
}
