using UnityEngine;

public static class CoinWallet
{
    const string TotalCoinsKey = "TotalCoins";

    public static int Balance => PlayerPrefs.GetInt(TotalCoinsKey, 0);

    public static void AddCoins(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        long newBalance = (long)Balance + amount;
        int clampedBalance = newBalance > int.MaxValue ? int.MaxValue : (int)newBalance;
        PlayerPrefs.SetInt(TotalCoinsKey, clampedBalance);
    }

    public static void RemoveCoins(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        PlayerPrefs.SetInt(TotalCoinsKey, Mathf.Max(0, Balance - amount));
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }
}
