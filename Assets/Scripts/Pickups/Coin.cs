using UnityEngine;

public class Coin : Pickup
{
    [SerializeField] int coinAmount = 1;
    ScoreManager scoreManager;
    public void Init(ScoreManager scoreManager)
    {
        this.scoreManager = scoreManager;
    }
    protected override void OnPickup()
    {
        int awardedCoins = coinAmount * PowerUpManager.CoinMultiplier;
        scoreManager.IncreaseScore(awardedCoins);
        MissionSystem.Report(MissionMetric.CollectCoins, awardedCoins);
    }
}
