using GameEngine.Core.Math;
using Xunit;

namespace GameEngine.Tests.Tests
{
    public class SimulationRunnerTests
    {
        [Fact]
        public void FourteenDaySimulation_ExecutesCleanlyAndShowsMeaningfulProgression()
        {
            SimulationReport report = SimulationRunner.Run(days: 14, seed: 2026);

            Assert.Equal(14, report.DailySnapshots.Count);
            Assert.True(report.TotalLeviesCollected > 0);
            Assert.True(report.TotalRetainerLevelUps > 0);
            Assert.True(report.TotalVisitsPerformed > 0);
            Assert.True(report.TotalSummonsPerformed > 0);
            Assert.True(report.TotalCampaignVictories > 0);
            Assert.True(report.TotalAcademyCompletions > 0);
            Assert.True(report.TotalHeirsGraduated > 0);

            BigNumber day1Power = report.DailySnapshots[0].CombatPower;
            BigNumber day14Power = report.DailySnapshots[13].CombatPower;
            Assert.True(day14Power > day1Power, "Combat power should grow significantly over 14 days.");
        }
    }
}
