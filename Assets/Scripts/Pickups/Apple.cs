using UnityEngine;

public class Apple : Pickup
{
    [SerializeField] float adjustChangeMoveSpeed = 1.5f;
    [SerializeField] float timeBonus = 5f;

    LevelGenerator levelGenerator;
    GameManager gameManager;

    void Start()
    {
        gameManager = FindAnyObjectByType<GameManager>();
    }

    public void Init(LevelGenerator levelGenerator)
    {
        this.levelGenerator = levelGenerator;
    }
    protected override void OnPickup()
    {
        levelGenerator.ChangeChunkSpeed(adjustChangeMoveSpeed);
        gameManager.StartTime(timeBonus);
        MissionSystem.Report(MissionMetric.CollectApples);
    }
}
