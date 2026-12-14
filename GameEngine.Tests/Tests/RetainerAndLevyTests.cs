using GameEngine.Core;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;
using GameEngine.Core.Time;
using Xunit;

namespace GameEngine.Tests.Tests
{
    public class RetainerAndLevyTests
    {
        [Fact]
        public void RetainerStatFormula_MatchesSpec_AndUpdatesCombatPowerAndLeviesOnLevelUp()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider _);

            // Verify exact stat formula on retainer_01 (linked to starter consort_01)
            // Formula: Attribute = (BaseStat * Level * AptitudeMultiplier) + FlatBonuses + ConsortBuffs
            RetainerState r1 = engine.State.Retainers["retainer_01"];
            RetainerConfig r1Cfg = engine.Config.Retainers["retainer_01"];
            r1.FlatBonuses.Force = new BigNumber(100);

            double aptMult = engine.Retainers.GetAptitudeMultiplier(r1.Aptitude); // 12 * 0.1 = 1.2
            double consortBuffPct = engine.Retainers.GetConsortBuffPercent("retainer_01"); // 0.05 + 1*0.02 = 0.07
            BigNumber expectedCoreForce = r1Cfg.BaseForce * new BigNumber(r1.Level * aptMult);
            BigNumber expectedForce = expectedCoreForce + new BigNumber(100) + (expectedCoreForce * new BigNumber(consortBuffPct));

            Attributes actualAttrs = engine.Retainers.CalculateRetainerAttributes("retainer_01");
            Assert.Equal(expectedForce, actualAttrs.Force);

            // Capture baseline Combat Power and Levy outputs
            BigNumber powerBefore = engine.Retainers.GetTotalCombatPower();
            BigNumber silverLevyBefore = engine.Levies.CalculateLevyOutput(LevyType.Silver);
            BigNumber grainLevyBefore = engine.Levies.CalculateLevyOutput(LevyType.Grain);
            BigNumber soldiersLevyBefore = engine.Levies.CalculateLevyOutput(LevyType.Soldiers);

            RetainerLeveledUpEventArgs leveledUpEvent = null;
            CurrencyChangedEventArgs silverSpentEvent = null;
            engine.Events.OnRetainerLeveledUp += e => leveledUpEvent = e;
            engine.Events.OnCurrencyChanged += e =>
            {
                if (e.Currency == CurrencyType.Silver) silverSpentEvent = e;
            };

            // Give ample silver and level up retainer_01 five times
            engine.State.Silver = new BigNumber(100000);
            BigNumber expectedCost = engine.Retainers.GetLevelUpCost("retainer_01");

            Assert.True(engine.Retainers.LevelUpRetainer("retainer_01"));
            Assert.NotNull(leveledUpEvent);
            Assert.Equal(1, leveledUpEvent.OldLevel);
            Assert.Equal(2, leveledUpEvent.NewLevel);
            Assert.Equal(expectedCost, leveledUpEvent.SilverSpent);
            Assert.NotNull(silverSpentEvent);
            Assert.Equal(-expectedCost, silverSpentEvent.Delta);

            for (int i = 0; i < 4; i++)
            {
                Assert.True(engine.Retainers.LevelUpRetainer("retainer_01"));
            }

            Assert.Equal(6, engine.State.Retainers["retainer_01"].Level);
            Assert.True(engine.Retainers.GetTotalCombatPower() > powerBefore);
            Assert.True(engine.Levies.CalculateLevyOutput(LevyType.Silver) > silverLevyBefore);
            Assert.True(engine.Levies.CalculateLevyOutput(LevyType.Grain) > grainLevyBefore);
            Assert.True(engine.Levies.CalculateLevyOutput(LevyType.Soldiers) > soldiersLevyBefore);
        }

        [Fact]
        public void LevyManager_CapsSoldiersByAvailableGrain_AndRechargesOverTime()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time);

            BigNumber uncappedSoldiers = engine.Levies.CalculateLevyOutput(LevyType.Soldiers);
            Assert.True(uncappedSoldiers > new BigNumber(500));

            // Set Grain lower than uncapped soldiers levy output
            engine.State.Grain = new BigNumber(200);
            BigNumber soldiersBefore = engine.State.Soldiers;

            var result = engine.Levies.CollectLevy(LevyType.Soldiers);
            Assert.True(result.Success);
            Assert.Equal(new BigNumber(200), result.AmountCollected);
            Assert.Equal(new BigNumber(200), result.GrainConsumed);
            Assert.Equal(BigNumber.Zero, engine.State.Grain);
            Assert.Equal(soldiersBefore + new BigNumber(200), engine.State.Soldiers);

            // Further soldier levy fails cleanly when Grain is 0
            var failed = engine.Levies.CollectLevy(LevyType.Soldiers);
            Assert.False(failed.Success);

            // Spend all Silver levy charges and verify recharge interval
            int maxCharges = engine.Levies.GetMaxCharges();
            for (int i = 0; i < maxCharges; i++)
            {
                Assert.True(engine.Levies.CollectLevy(LevyType.Silver).Success);
            }
            Assert.Equal(0, engine.Levies.GetAvailableCharges(LevyType.Silver));
            Assert.False(engine.Levies.CollectLevy(LevyType.Silver).Success);

            // Advance by 1 recharge interval (30 min) -> exactly 1 charge restored
            time.AdvanceSeconds(engine.Levies.GetRechargeIntervalSeconds(LevyType.Silver));
            Assert.Equal(1, engine.Levies.GetAvailableCharges(LevyType.Silver));
        }
    }
}
