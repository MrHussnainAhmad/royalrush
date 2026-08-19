using UnityEngine;

public static class ScoreRecord
{
    const string BestScoreKey = "BestRunScore_v1";
    // v2 distinguishes a genuine scored run from the old flag, which could be
    // written with a zero score during development or an application shutdown.
    const string HasRecordKey = "HasScoredRunRecord_v2";

    public static bool HasRecord =>
        PlayerPrefs.GetInt(HasRecordKey, 0) != 0 && BestScore > 0;
    public static int BestScore => Mathf.Max(0, PlayerPrefs.GetInt(BestScoreKey, 0));

    public static bool Submit(int score, bool saveImmediately = true)
    {
        int validScore = Mathf.Max(0, score);
        if (validScore <= 0)
        {
            return false;
        }

        if (HasRecord && validScore <= BestScore)
        {
            return false;
        }

        PlayerPrefs.SetInt(BestScoreKey, validScore);
        PlayerPrefs.SetInt(HasRecordKey, 1);
        if (saveImmediately)
        {
            PlayerPrefs.Save();
        }

        return true;
    }

    public static string DisplayText => HasRecord
        ? string.Format("RECORD  {0:N0}", BestScore)
        : "No Record";
}
