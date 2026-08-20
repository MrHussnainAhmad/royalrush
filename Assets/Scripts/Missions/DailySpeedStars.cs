using System;
using System.Globalization;
using UnityEngine;

public static class DailySpeedStars
{
    const string StarCountKey = "DailySpeedStars_v1";
    const string LastAwardDateKey = "DailySpeedStarAwardDate_v1";

    public const int StartingStars = 1;
    public const int MaximumStars = 8;

    public static int Count => Mathf.Clamp(
        PlayerPrefs.GetInt(StarCountKey, StartingStars), StartingStars,
        MaximumStars);

    public static int SpeedBonus => Count - StartingStars;
    public static bool IsAtMaximum => Count >= MaximumStars;

    public static int GetDisplayedCount(int scoreMultiplier)
    {
        return GetDisplayedCount(Count, scoreMultiplier);
    }

    public static int GetDisplayedCount(int baseStars, int scoreMultiplier)
    {
        int adjustedBase = Mathf.Max(1, baseStars);
        if (GameManager.Instance != null && GameManager.Instance.ActiveCharacterPower == CharacterPower.ScoreMultiplier)
        {
            adjustedBase *= 2;
        }
        return adjustedBase * Mathf.Max(1, scoreMultiplier);
    }

    public static bool TryAwardToday()
    {
        return TryAward(DateTime.Now);
    }

    public static bool TryAward(DateTime localDate)
    {
        if (IsAtMaximum)
        {
            return false;
        }

        string dateKey = localDate.ToString("yyyy-MM-dd",
            CultureInfo.InvariantCulture);
        string lastAwardDate = PlayerPrefs.GetString(LastAwardDateKey,
            string.Empty);
        if (!string.IsNullOrEmpty(lastAwardDate) &&
            string.CompareOrdinal(dateKey, lastAwardDate) <= 0)
        {
            return false;
        }

        PlayerPrefs.SetInt(StarCountKey, Count + 1);
        PlayerPrefs.SetString(LastAwardDateKey, dateKey);
        PlayerPrefs.Save();
        return true;
    }
}
