using GameEngine.Core;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Managers;
using GameEngine.Core.Math;
using GameEngine.Core.Time;
using Xunit;

namespace GameEngine.Tests.Tests
{
    public class CampaignTests
    {
        [Fact]
        public void Campaign_WinDeductsExactSoldiers_AdvancesStage_AndGrantsRewards()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider _);

            CampaignStageConfig stage1 = engine.Campaign.GetCurrentStageConfig();
            Assert.NotNull(stage1);
            Assert.Equal(1, stage1.StageId);

            BigNumber totalForce = engine.Retainers.GetTotalPlayerAttributes().Force;
            BigNumber expectedSoldiersLost = BigNumber.Ceiling(stage1.EnemyHp / totalForce);

            // Ensure player has enough soldiers to win
            engine.State.Soldiers = expectedSoldiersLost + new BigNumber(500);
            BigNumber silverBefore = engine.State.Silver;
            BigNumber prestigeBefore = engine.State.Prestige;

            CampaignBattleEventArgs completedEvent = null;
            engine.Events.OnCampaignStageCompleted += e => completedEvent = e;

            CampaignBattleResult result = engine.Campaign.ChallengeCurrentStage();

            Assert.True(result.Victory);
            Assert.Equal(expectedSoldiersLost, result.SoldiersLost);
            Assert.Equal(new BigNumber(500), engine.State.Soldiers);
            Assert.Equal(2, engine.State.CampaignStage);
            Assert.Equal(1, engine.State.HighestClearedStage);
            Assert.Equal(silverBefore + stage1.RewardSilver, engine.State.Silver);
            Assert.Equal(prestigeBefore + stage1.RewardPrestige, engine.State.Prestige);

            Assert.NotNull(completedEvent);
            Assert.True(completedEvent.Victory);
            Assert.Equal(stage1.StageId, completedEvent.StageId);
        }

        [Fact]
        public void Campaign_LossDoesNotAdvanceStage_WhenSoldiersBelowRequired()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider _);

            BigNumber required = engine.Campaign.EstimateSoldiersRequired(1);
            engine.State.Soldiers = required - BigNumber.One;
            BigNumber silverBefore = engine.State.Silver;

            CampaignBattleEventArgs failedEvent = null;
            engine.Events.OnCampaignStageFailed += e => failedEvent = e;

            CampaignBattleResult result = engine.Campaign.ChallengeCurrentStage();

            Assert.False(result.Victory);
            Assert.Equal(1, engine.State.CampaignStage);
            Assert.Equal(0, engine.State.HighestClearedStage);
            Assert.Equal(required, result.RequiredSoldiers);
            Assert.Equal(silverBefore, engine.State.Silver);
            Assert.NotNull(failedEvent);
            Assert.False(failedEvent.Victory);
        }
    }
}
