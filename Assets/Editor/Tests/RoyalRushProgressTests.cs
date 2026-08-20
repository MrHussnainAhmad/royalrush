using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class RoyalRushProgressTests
{
    const string TotalCoinsKey = "TotalCoins";
    const string MagicRuneCountKey = "MagicRuneCount_v1";
    const string WelcomeGiftClaimedKey = "MagicRuneWelcomeGiftClaimed_v1";
    const string AchievementLoginDateKey = "AchievementLastLoginDate_v1";

    [Test]
    public void SlideAnimationHasNoHorizontalRootTravel()
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            "Assets/Mixamo/slide.anim");
        Assert.That(clip, Is.Not.Null);

        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
        int checkedCurves = 0;
        for (int i = 0; i < bindings.Length; i++)
        {
            EditorCurveBinding binding = bindings[i];
            if (binding.propertyName != "RootT.x" &&
                binding.propertyName != "RootT.z")
            {
                continue;
            }

            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip,
                binding);
            Assert.That(curve, Is.Not.Null);
            float start = curve.Evaluate(0f);
            float end = curve.Evaluate(clip.length);
            Assert.That(end, Is.EqualTo(start).Within(0.0001f),
                binding.propertyName + " must remain in place.");
            checkedCurves++;
        }

        Assert.That(checkedCurves, Is.EqualTo(2));
    }

    [TestCase(2.5f, 2.5f, 2.5f, true)]
    [TestCase(0f, 2.5f, 2.5f, false)]
    [TestCase(5.3f, 2.5f, 2.5f, false)]
    [TestCase(-2.5f, -2.5f, 2.5f, true)]
    public void LaneCollisionFilterUsesTheDestinationLane(float hazardX,
        float destinationLaneX, float laneSpacing, bool expected)
    {
        Assert.That(PlayerContoller.IsWorldXInLane(hazardX,
            destinationLaneX, laneSpacing), Is.EqualTo(expected));
    }

    [TestCase("Fence", true)]
    [TestCase("Fence(Clone)", true)]
    [TestCase("fence damaged", true)]
    [TestCase("Base Obstacle(Clone)", false)]
    [TestCase("Rock", false)]
    public void FenceHazardDetectionUsesTheTaggedRootName(string objectName,
        bool expected)
    {
        Assert.That(PlayerCollisionHandler.IsFenceHazardName(objectName),
            Is.EqualTo(expected));
    }

    [TestCase(10f, 11.99f, 2f, true)]
    [TestCase(10f, 12f, 2f, true)]
    [TestCase(10f, 12.01f, 2f, false)]
    [TestCase(10f, 9f, 2f, false)]
    [TestCase(float.NegativeInfinity, 1f, 2f, false)]
    public void FenceRepeatHitRequiresTwoHitsWithinTheWindow(float firstHit,
        float secondHit, float window, bool expected)
    {
        Assert.That(PlayerCollisionHandler.IsWithinFenceRepeatWindow(firstHit,
            secondHit, window), Is.EqualTo(expected));
    }

    [TestCase(0, float.NegativeInfinity, 1f, 2.5f, 1)]
    [TestCase(1, 1f, 2f, 2.5f, 2)]
    [TestCase(2, 2f, 3f, 2.5f, 3)]
    [TestCase(2, 1f, 4f, 2.5f, 1)]
    public void FenceHitStreakBuildsUntilFatalThirdHit(int currentStreak,
        float previousHit, float currentHit, float window, int expectedStreak)
    {
        Assert.That(PlayerCollisionHandler.NextFenceHitStreak(currentStreak,
            previousHit, currentHit, window), Is.EqualTo(expectedStreak));
        Assert.That(PlayerCollisionHandler.FatalFenceHitCount, Is.EqualTo(3));
    }

    [TestCase(0f, 0f)]
    [TestCase(0.25f, 1.5f)]
    [TestCase(0.5f, 2f)]
    [TestCase(0.75f, 1.5f)]
    [TestCase(1f, 0f)]
    public void ResponsiveJumpArcStartsAndEndsGrounded(float progress,
        float expectedHeight)
    {
        Assert.That(PlayerContoller.GetResponsiveJumpHeight(progress, 2f),
            Is.EqualTo(expectedHeight).Within(0.0001f));
    }

    [TestCase(0, 1, 0.42f, 0f)]
    [TestCase(1, 1, 0.54f, 0f)]
    [TestCase(2, 2, 0.66f, 0.05f)]
    [TestCase(5, 2, 0.9f, 0.2f)]
    public void ProgressiveDifficultyRampsWithoutRemovingSafeLane(int stage,
        int expectedMaximumFences, float expectedFenceChance,
        float expectedSurpriseChance)
    {
        Assert.That(LevelGenerator.GetMaximumFencesForStage(stage),
            Is.EqualTo(expectedMaximumFences));
        Assert.That(LevelGenerator.CalculateFenceSpawnChance(stage, 0.42f,
            0.12f, 0.9f), Is.EqualTo(expectedFenceChance).Within(0.0001f));
        Assert.That(LevelGenerator.CalculateSurpriseFenceChance(stage, 2,
            0.05f, 0.2f),
            Is.EqualTo(expectedSurpriseChance).Within(0.0001f));
        Assert.That(expectedMaximumFences, Is.LessThan(3));
    }

    [TestCase(CharacterPower.FreeRespawn,
        "FIRST RESPAWN COSTS 0 MAGIC RUNES")]
    [TestCase(CharacterPower.DoubleCoins,
        "EVERY COLLECTED COIN IS WORTH 2X")]
    [TestCase(CharacterPower.ShieldBoost,
        "FLASH SHIELD LASTS 2X LONGER")]
    [TestCase(CharacterPower.MagnetBoost,
        "MAGNET POWER LASTS 2X LONGER")]
    public void CharacterPowerDescriptionsStateExactBenefit(
        CharacterPower power, string expectedBenefit)
    {
        Assert.That(CharacterPowerDetails.GetExactBenefit(power),
            Is.EqualTo(expectedBenefit));
    }

    [TestCase(0f, 0f, 0f, true)]
    [TestCase(0.7f, 1.6f, 2f, true)]
    [TestCase(0.71f, 1.6f, 2f, false)]
    [TestCase(0.7f, 1.61f, 2f, false)]
    [TestCase(0.7f, 1.6f, 2.01f, false)]
    public void SlideCoinPickupRangeMatchesVisibleSlideReach(float x,
        float y, float z, bool expected)
    {
        Assert.That(Pickup.IsWithinPickupRange(new Vector3(x, y, z),
            Vector3.zero, 0f, 0.7f, 2f, 1.6f), Is.EqualTo(expected));
    }

    [TearDown]
    public void ClearAchievementProgress()
    {
        IReadOnlyList<AchievementDefinition> definitions =
            AchievementSystem.Definitions;
        for (int i = 0; i < definitions.Count; i++)
        {
            PlayerPrefs.DeleteKey("AchievementProgress_v2_" +
                definitions[i].Id);
            PlayerPrefs.DeleteKey("AchievementRewarded_v2_" +
                definitions[i].Id);
        }

        PlayerPrefs.DeleteKey(TotalCoinsKey);
        PlayerPrefs.DeleteKey(MagicRuneCountKey);
        PlayerPrefs.DeleteKey(WelcomeGiftClaimedKey);
        PlayerPrefs.DeleteKey(AchievementLoginDateKey);
    }

    [Test]
    public void AchievementTiersAndRewardsMatchTheProgressionPlan()
    {
        IReadOnlyList<AchievementDefinition> definitions =
            AchievementSystem.Definitions;
        int easy = 0;
        int medium = 0;
        int hard = 0;
        for (int i = 0; i < definitions.Count; i++)
        {
            AchievementDefinition definition = definitions[i];
            if (definition.Tier == AchievementTier.Easy)
            {
                easy++;
                Assert.That(definition.RewardType,
                    Is.EqualTo(AchievementRewardType.Coins));
            }
            else if (definition.Tier == AchievementTier.Medium)
            {
                medium++;
                Assert.That(definition.RewardType,
                    Is.EqualTo(AchievementRewardType.Coins));
                Assert.That(definition.RewardAmount, Is.GreaterThanOrEqualTo(3000));
            }
            else
            {
                hard++;
                Assert.That(definition.RewardType,
                    Is.EqualTo(AchievementRewardType.MagicRune));
                if (definition.Metric != AchievementMetric.LoginDays)
                {
                    Assert.That(definition.RewardAmount, Is.LessThan(100));
                }
            }
        }

        Assert.That(easy, Is.EqualTo(12));
        Assert.That(medium, Is.EqualTo(18));
        Assert.That(hard, Is.EqualTo(56));
        Assert.That(AchievementSystem.TotalHardRuneRewards, Is.EqualTo(6160));
    }

    [Test]
    public void WelcomeGiftAwardsExactlyOneHundredTwentyRunesOnce()
    {
        PlayerPrefs.DeleteKey(MagicRuneCountKey);
        PlayerPrefs.DeleteKey(WelcomeGiftClaimedKey);

        Assert.That(MagicRuneInventory.EnsureWelcomeGift(), Is.True);
        Assert.That(MagicRuneInventory.Count, Is.EqualTo(120));
        Assert.That(MagicRuneInventory.EnsureWelcomeGift(), Is.False);
        Assert.That(MagicRuneInventory.Count, Is.EqualTo(120));
    }

    [TestCase(30, 5)]
    [TestCase(60, 15)]
    [TestCase(120, 40)]
    [TestCase(240, 100)]
    [TestCase(360, 1000)]
    public void LoginAchievementUsesConfiguredTargetAndRuneReward(
        int days, int runes)
    {
        AchievementDefinition definition =
            FindAchievement("hard_login_days_" + days);

        Assert.That(definition.Metric,
            Is.EqualTo(AchievementMetric.LoginDays));
        Assert.That(definition.Target, Is.EqualTo(days));
        Assert.That(definition.RewardType,
            Is.EqualTo(AchievementRewardType.MagicRune));
        Assert.That(definition.RewardAmount, Is.EqualTo(runes));
    }

    [Test]
    public void LoginAchievementCountsEachCalendarDayOnlyOnce()
    {
        AchievementDefinition login30 =
            FindAchievement("hard_login_days_30");
        PlayerPrefs.DeleteKey(MagicRuneCountKey);
        PlayerPrefs.DeleteKey(AchievementLoginDateKey);
        DateTime firstDay = new DateTime(2030, 1, 1);

        for (int i = 0; i < 30; i++)
        {
            string date = firstDay.AddDays(i).ToString("yyyy-MM-dd");
            AchievementSystem.ReportDailyLogin(date);
            AchievementSystem.ReportDailyLogin(date);
        }

        Assert.That(AchievementSystem.GetProgress(login30), Is.EqualTo(30));
        Assert.That(AchievementSystem.IsRewarded(login30), Is.False);
        Assert.That(AchievementSystem.HasClaimableReward, Is.True);
        Assert.That(MagicRuneInventory.Count, Is.EqualTo(0));
        Assert.That(AchievementSystem.Claim(login30.Id), Is.True);
        Assert.That(AchievementSystem.IsRewarded(login30), Is.True);
        Assert.That(MagicRuneInventory.Count, Is.EqualTo(5));
    }

    [Test]
    public void CoinAchievementWaitsForClaimBeforeAwardingCoins()
    {
        AchievementDefinition coinAchievement = FindAchievement("easy_coins_1");
        PlayerPrefs.DeleteKey(TotalCoinsKey);

        AchievementSystem.ReportCoinsCollected(60);
        AchievementSystem.ReportCoinsCollected(60);

        Assert.That(AchievementSystem.GetProgress(coinAchievement),
            Is.EqualTo(coinAchievement.Target));
        Assert.That(AchievementSystem.IsComplete(coinAchievement), Is.True);
        Assert.That(AchievementSystem.IsRewarded(coinAchievement), Is.False);
        Assert.That(CoinWallet.Balance, Is.EqualTo(0));
        Assert.That(AchievementSystem.Claim(coinAchievement.Id), Is.True);
        Assert.That(AchievementSystem.IsRewarded(coinAchievement), Is.True);
        Assert.That(CoinWallet.Balance, Is.EqualTo(250));
    }

    [Test]
    public void PowerUseAdvancesAnyAndSpecificPowerAchievements()
    {
        AchievementDefinition anyPower = FindAchievement("easy_all_powers_1");
        AchievementDefinition magnet = FindAchievement("easy_magnet_1");
        PlayerPrefs.DeleteKey(TotalCoinsKey);

        for (int i = 0; i < 5; i++)
        {
            AchievementSystem.ReportPowerUsed(PowerType.Magnet);
        }

        Assert.That(AchievementSystem.GetProgress(anyPower), Is.EqualTo(5));
        Assert.That(AchievementSystem.GetProgress(magnet), Is.EqualTo(5));
        Assert.That(AchievementSystem.IsRewarded(anyPower), Is.False);
        Assert.That(AchievementSystem.IsRewarded(magnet), Is.False);
        Assert.That(CoinWallet.Balance, Is.EqualTo(0));
        Assert.That(AchievementSystem.Claim(anyPower.Id), Is.True);
        Assert.That(AchievementSystem.Claim(magnet.Id), Is.True);
        Assert.That(CoinWallet.Balance, Is.EqualTo(450));
    }

    static AchievementDefinition FindAchievement(string id)
    {
        IReadOnlyList<AchievementDefinition> definitions =
            AchievementSystem.Definitions;
        for (int i = 0; i < definitions.Count; i++)
        {
            if (definitions[i].Id == id) return definitions[i];
        }

        Assert.Fail("Achievement not found: " + id);
        return null;
    }

    [TestCase(0, 1)]
    [TestCase(1, 2)]
    [TestCase(2, 4)]
    [TestCase(3, 8)]
    [TestCase(4, 16)]
    [TestCase(5, 32)]
    [TestCase(6, 64)]
    [TestCase(7, 128)]
    public void RespawnRuneCostDoublesAfterEachSuccessfulRespawn(
        int successfulRespawns, int expectedCost)
    {
        Assert.That(MagicRuneInventory.GetRespawnCost(successfulRespawns),
            Is.EqualTo(expectedCost));
    }

    [Test]
    public void RespawnRunesAreOnlyRemovedBySuccessfulSpend()
    {
        PlayerPrefs.SetInt(MagicRuneCountKey, 3);
        try
        {
            Assert.That(MagicRuneInventory.TrySpend(4), Is.False);
            Assert.That(MagicRuneInventory.Count, Is.EqualTo(3));
            Assert.That(MagicRuneInventory.TrySpend(2), Is.True);
            Assert.That(MagicRuneInventory.Count, Is.EqualTo(1));
        }
        finally
        {
            PlayerPrefs.DeleteKey(MagicRuneCountKey);
        }
    }

    [Test]
    public void DailyLoginRewardWaitsForPlayerClaim()
    {
        Type systemType = typeof(MissionSystem);
        FieldInfo activeField = systemType.GetField("activeMissions",
            BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo rewardMethod = systemType.GetMethod("ApplyDailyLoginReward",
            BindingFlags.Static | BindingFlags.NonPublic);
        List<DailyMission> active =
            (List<DailyMission>)activeField.GetValue(null);
        active.Clear();
        PlayerPrefs.DeleteKey(MagicRuneCountKey);

        try
        {
            for (int i = 0; i < 4; i++)
            {
                active.Add(CreateMission("regular_" + i,
                    MissionMetric.CollectCoins, 10));
            }

            DailyMission loginMission = CreateMission("daily_login",
                MissionMetric.DailyLogin, 1, 0,
                MissionRewardType.MagicRune, 1);
            active.Add(loginMission);

            const string testDate = "2030-04-07";
            Assert.That((bool)rewardMethod.Invoke(null,
                new object[] { testDate }), Is.True);
            Assert.That(loginMission.IsComplete, Is.True);
            Assert.That(loginMission.Claimed, Is.False);
            Assert.That(MagicRuneInventory.Count, Is.EqualTo(0));

            Assert.That((bool)rewardMethod.Invoke(null,
                new object[] { testDate }), Is.False);
            Assert.That(MagicRuneInventory.Count, Is.EqualTo(0));
        }
        finally
        {
            active.Clear();
            PlayerPrefs.DeleteKey(MagicRuneCountKey);
        }
    }

    [TestCase(-1f, 30)]
    [TestCase(0f, 30)]
    [TestCase(0.5f, 60)]
    [TestCase(1f, 120)]
    [TestCase(2f, 120)]
    public void FpsPreferenceMapsToSupportedTarget(float preference,
        int expectedTarget)
    {
        Assert.That(GameSettings.GetTargetFrameRate(preference),
            Is.EqualTo(expectedTarget));
    }

    [Test]
    public void RunCoinsAreCommittedExactlyOnce()
    {
        PlayerPrefs.DeleteKey(TotalCoinsKey);
        GameObject scoreObject = new GameObject("Score Manager Test");
        scoreObject.SetActive(false);

        try
        {
            ScoreManager scoreManager = scoreObject.AddComponent<ScoreManager>();
            FieldInfo coinsField = typeof(ScoreManager).GetField("coins",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(coinsField, Is.Not.Null);
            coinsField.SetValue(scoreManager, 7);

            scoreManager.CommitRunCoins();
            scoreManager.CommitRunCoins();

            Assert.That(CoinWallet.Balance, Is.EqualTo(7));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(scoreObject);
            PlayerPrefs.DeleteKey(TotalCoinsKey);
        }
    }

    [TestCase(0f, 100f)]
    [TestCase(1f, 100f)]
    [TestCase(10f, 500f)]
    [TestCase(11f, 550f)]
    [TestCase(480f, 480f)]
    public void ScoreCountingRateUsesSmoothAcceleration(float baseRate,
        float expectedRate)
    {
        Assert.That(ScoreManager.GetEffectiveScoreRate(baseRate),
            Is.EqualTo(expectedRate));
    }

    [Test]
    public void PowerUpgradeUpdatesWalletAndLevelTogether()
    {
        const string powerLevelKey = "PowerLevel_DoubleCoins";
        PlayerPrefs.SetInt(TotalCoinsKey, 1000);
        PlayerPrefs.DeleteKey(powerLevelKey);

        try
        {
            bool upgraded = PowerProgress.TryUpgrade(PowerType.DoubleCoins,
                out int requiredCoins);

            Assert.That(upgraded, Is.True);
            Assert.That(requiredCoins, Is.EqualTo(500));
            Assert.That(PowerProgress.GetLevel(PowerType.DoubleCoins), Is.EqualTo(2));
            Assert.That(CoinWallet.Balance, Is.EqualTo(500));
        }
        finally
        {
            PlayerPrefs.DeleteKey(powerLevelKey);
            PlayerPrefs.DeleteKey(TotalCoinsKey);
        }
    }

    [Test]
    public void MissionProgressUpdatesEveryMatchingActiveMission()
    {
        Type systemType = typeof(MissionSystem);
        FieldInfo activeField = systemType.GetField("activeMissions",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo stateLoadedField = systemType.GetField("stateLoaded",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo dayStartField = systemType.GetField("activeDayStartLocal",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo dayEndField = systemType.GetField("activeDayEndLocal",
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(activeField, Is.Not.Null);

        List<DailyMission> active =
            (List<DailyMission>)activeField.GetValue(null);
        active.Clear();

        try
        {
            active.Add(CreateMission("coins_100", MissionMetric.CollectCoins, 100));
            active.Add(CreateMission("coins_500", MissionMetric.CollectCoins, 500));
            active.Add(CreateMission("coins_1000", MissionMetric.CollectCoins, 1000));
            active.Add(CreateMission("jump_10", MissionMetric.Jump, 10));
            active.Add(CreateMission("slide_10", MissionMetric.Slide, 10));
            stateLoadedField.SetValue(null, true);
            dayStartField.SetValue(null, DateTime.Now.Date);
            dayEndField.SetValue(null, DateTime.Now.Date.AddDays(1));

            MissionSystem.Report(MissionMetric.CollectCoins, 200);

            Assert.That(active[0].Progress, Is.EqualTo(100));
            Assert.That(active[1].Progress, Is.EqualTo(200));
            Assert.That(active[2].Progress, Is.EqualTo(200));
            Assert.That(active[3].Progress, Is.Zero);
            Assert.That(active[4].Progress, Is.Zero);
        }
        finally
        {
            active.Clear();
            stateLoadedField.SetValue(null, false);
            PlayerPrefs.DeleteKey("DailyMissionsState_v1");
        }
    }

    [Test]
    public void ScoreMissionRequiresOneRunToReachTheTarget()
    {
        Type systemType = typeof(MissionSystem);
        FieldInfo activeField = systemType.GetField("activeMissions",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo stateLoadedField = systemType.GetField("stateLoaded",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo dayStartField = systemType.GetField("activeDayStartLocal",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo dayEndField = systemType.GetField("activeDayEndLocal",
            BindingFlags.Static | BindingFlags.NonPublic);
        List<DailyMission> active =
            (List<DailyMission>)activeField.GetValue(null);
        active.Clear();

        try
        {
            active.Add(CreateMission("score_10000", MissionMetric.EarnScore,
                10000));
            active.Add(CreateMission("coins_100", MissionMetric.CollectCoins, 100));
            active.Add(CreateMission("jump_10", MissionMetric.Jump, 10));
            active.Add(CreateMission("slide_10", MissionMetric.Slide, 10));
            active.Add(CreateMission("lanes_10", MissionMetric.ChangeLanes, 10));
            stateLoadedField.SetValue(null, true);
            dayStartField.SetValue(null, DateTime.Now.Date);
            dayEndField.SetValue(null, DateTime.Now.Date.AddDays(1));

            MissionSystem.ReportSingleRunScore(6000);
            MissionSystem.ReportSingleRunScore(5000);
            Assert.That(active[0].Progress, Is.EqualTo(6000));
            Assert.That(active[0].IsComplete, Is.False);

            MissionSystem.ReportSingleRunScore(10000);
            Assert.That(active[0].Progress, Is.EqualTo(10000));
            Assert.That(active[0].IsComplete, Is.True);
        }
        finally
        {
            active.Clear();
            stateLoadedField.SetValue(null, false);
            PlayerPrefs.DeleteKey("DailyMissionsState_v1");
        }
    }

    [Test]
    public void ScoreRecordStartsEmptyAndOnlyKeepsTheHighestRun()
    {
        PlayerPrefs.DeleteKey("BestRunScore_v1");
        PlayerPrefs.DeleteKey("HasRunScoreRecord_v1");
        PlayerPrefs.DeleteKey("HasScoredRunRecord_v2");

        try
        {
            Assert.That(ScoreRecord.HasRecord, Is.False);
            Assert.That(ScoreRecord.DisplayText, Is.EqualTo("No Record"));

            ScoreRecord.Submit(0, false);
            Assert.That(ScoreRecord.HasRecord, Is.False,
                "A zero-score run must not reveal the menu record.");

            ScoreRecord.Submit(9999, false);
            ScoreRecord.Submit(5000, false);
            Assert.That(ScoreRecord.HasRecord, Is.True);
            Assert.That(ScoreRecord.BestScore, Is.EqualTo(9999));

            ScoreRecord.Submit(12000, false);
            Assert.That(ScoreRecord.BestScore, Is.EqualTo(12000));
        }
        finally
        {
            PlayerPrefs.DeleteKey("BestRunScore_v1");
            PlayerPrefs.DeleteKey("HasRunScoreRecord_v1");
            PlayerPrefs.DeleteKey("HasScoredRunRecord_v2");
        }
    }

    [Test]
    public void DailySpeedStarCanOnlyBeAwardedOncePerDay()
    {
        const string starCountKey = "DailySpeedStars_v1";
        const string awardDateKey = "DailySpeedStarAwardDate_v1";
        PlayerPrefs.DeleteKey(starCountKey);
        PlayerPrefs.DeleteKey(awardDateKey);

        try
        {
            DateTime testDay = new DateTime(2030, 4, 7);
            Assert.That(DailySpeedStars.Count, Is.EqualTo(1));
            Assert.That(DailySpeedStars.TryAward(testDay), Is.True);
            Assert.That(DailySpeedStars.TryAward(testDay), Is.False);
            Assert.That(DailySpeedStars.Count, Is.EqualTo(2));
            Assert.That(DailySpeedStars.SpeedBonus, Is.EqualTo(1));
        }
        finally
        {
            PlayerPrefs.DeleteKey(starCountKey);
            PlayerPrefs.DeleteKey(awardDateKey);
        }
    }

    [TestCase(1, 1, 1)]
    [TestCase(2, 1, 2)]
    [TestCase(2, 2, 4)]
    [TestCase(3, 4, 12)]
    [TestCase(8, 4, 32)]
    public void StarHudAppliesTheActiveScorePowerMultiplier(int level,
        int multiplier, int expectedDisplay)
    {
        Assert.That(DailySpeedStars.GetDisplayedCount(level, multiplier),
            Is.EqualTo(expectedDisplay));
    }

    [Test]
    public void StaticRockTriggerIsRecognizedWithoutARigidbody()
    {
        GameObject rock = new GameObject("Static Rock Trigger");
        rock.tag = "ROCK";
        BoxCollider collider = rock.AddComponent<BoxCollider>();
        collider.isTrigger = true;

        try
        {
            Assert.That(collider.attachedRigidbody, Is.Null);
            Assert.That(PlayerCollisionHandler.IsRockHazard(collider), Is.True);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rock);
        }
    }

    [Test]
    public void ChildColliderUsesRockTagFromItsParent()
    {
        GameObject rock = new GameObject("Rock Root");
        rock.tag = "ROCK";
        GameObject child = new GameObject("Rock Collider");
        child.transform.SetParent(rock.transform);
        BoxCollider collider = child.AddComponent<BoxCollider>();

        try
        {
            Assert.That(PlayerCollisionHandler.IsRockHazard(collider), Is.True);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rock);
        }
    }

    [Test]
    public void CompletingTheFullDailyMissionSetAwardsOneSpeedStar()
    {
        const string starCountKey = "DailySpeedStars_v1";
        const string awardDateKey = "DailySpeedStarAwardDate_v1";
        Type systemType = typeof(MissionSystem);
        FieldInfo activeField = systemType.GetField("activeMissions",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo stateLoadedField = systemType.GetField("stateLoaded",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo dayStartField = systemType.GetField("activeDayStartLocal",
            BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo dayEndField = systemType.GetField("activeDayEndLocal",
            BindingFlags.Static | BindingFlags.NonPublic);
        List<DailyMission> active =
            (List<DailyMission>)activeField.GetValue(null);
        active.Clear();
        PlayerPrefs.DeleteKey(starCountKey);
        PlayerPrefs.DeleteKey(awardDateKey);

        try
        {
            for (int i = 0; i < MissionSystem.DailyMissionCount; i++)
            {
                active.Add(CreateMission("daily_" + i,
                    MissionMetric.CollectCoins, 1));
            }

            stateLoadedField.SetValue(null, true);
            dayStartField.SetValue(null, DateTime.Now.Date);
            dayEndField.SetValue(null, DateTime.Now.Date.AddDays(1));

            MissionSystem.Report(MissionMetric.CollectCoins);

            Assert.That(active.TrueForAll(mission => mission.IsComplete), Is.True);
            Assert.That(DailySpeedStars.Count, Is.EqualTo(2));
            Assert.That(DailySpeedStars.SpeedBonus, Is.EqualTo(1));
        }
        finally
        {
            active.Clear();
            stateLoadedField.SetValue(null, false);
            PlayerPrefs.DeleteKey(starCountKey);
            PlayerPrefs.DeleteKey(awardDateKey);
            PlayerPrefs.DeleteKey("DailyMissionsState_v1");
        }
    }

    static DailyMission CreateMission(string id, MissionMetric metric, int target,
        int progress = 0,
        MissionRewardType rewardType = MissionRewardType.Coins,
        int reward = 25)
    {
        MissionDefinition definition = new MissionDefinition
        {
            id = id,
            title = id,
            metric = metric.ToString(),
            target = target,
            reward = reward,
            difficulty = 1,
            rewardType = rewardType.ToString()
        };

        return (DailyMission)Activator.CreateInstance(typeof(DailyMission),
            BindingFlags.Instance | BindingFlags.NonPublic, null,
            new object[] { definition, progress, false }, null);
    }
}
