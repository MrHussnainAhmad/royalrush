using UnityEngine;

public static class MagicRuneInventory
{
    const string RuneCountKey = "MagicRuneCount_v1";
    const string WelcomeGiftClaimedKey = "MagicRuneWelcomeGiftClaimed_v1";
    public const int WelcomeGiftAmount = 120;

    public static int Count => Mathf.Max(0,
        PlayerPrefs.GetInt(RuneCountKey, 0));

    public static int GetRespawnCost(int successfulRespawns)
    {
        int safeRespawnCount = Mathf.Max(0, successfulRespawns);
        if (safeRespawnCount >= 31)
        {
            return int.MaxValue;
        }

        return 1 << safeRespawnCount;
    }

    public static bool CanAfford(int amount)
    {
        return amount > 0 && Count >= amount;
    }

    public static bool EnsureWelcomeGift()
    {
        if (PlayerPrefs.GetInt(WelcomeGiftClaimedKey, 0) != 0)
        {
            return false;
        }

        PlayerPrefs.SetInt(WelcomeGiftClaimedKey, 1);
        Add(WelcomeGiftAmount);
        return true;
    }

    public static bool TrySpend(int amount)
    {
        if (!CanAfford(amount))
        {
            return false;
        }

        PlayerPrefs.SetInt(RuneCountKey, Count - amount);
        PlayerPrefs.Save();
        return true;
    }

    // Acquisition is intentionally separate from the respawn flow. Shops,
    // rewards, or pickups can call this API when that feature is added.
    public static void Add(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        long increasedCount = (long)Count + amount;
        PlayerPrefs.SetInt(RuneCountKey,
            (int)System.Math.Min(increasedCount, int.MaxValue));
        PlayerPrefs.Save();
    }
}
