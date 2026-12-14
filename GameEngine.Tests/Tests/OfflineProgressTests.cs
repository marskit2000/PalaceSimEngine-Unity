using GameEngine.Core;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;
using GameEngine.Core.Time;
using Xunit;

namespace GameEngine.Tests.Tests
{
    public class OfflineProgressTests
    {
        [Fact]
        public void OfflineProgress_EightHoursOffline_RegeneratesChargesAccruesLeviesAndCompletesTimers()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time);

            // Spend all levy charges, visit stamina, and summon energy
            while (engine.Levies.GetAvailableCharges(LevyType.Silver) > 0) engine.Levies.CollectLevy(LevyType.Silver);
            while (engine.Levies.GetAvailableCharges(LevyType.Grain) > 0) engine.Levies.CollectLevy(LevyType.Grain);
            while (engine.Levies.GetAvailableCharges(LevyType.Soldiers) > 0) engine.Levies.CollectLevy(LevyType.Soldiers);
            while (engine.Consorts.GetAvailableVisitStamina() > 0) engine.Consorts.PerformVisit();
            while (engine.Consorts.GetAvailableSummonEnergy() > 0) engine.Consorts.RandomSummon();

            // Assign a retainer to Academy (3-hour training duration)
            Assert.True(engine.Academy.AssignRetainer(0, "retainer_01"));
            double initialSkillXp = engine.State.Retainers["retainer_01"].SkillXp;
            int initialSkillLevel = engine.State.Retainers["retainer_01"].SkillLevel;
            double initialAptXp = engine.State.Retainers["retainer_01"].AptitudeXp;
            int initialAptitude = engine.State.Retainers["retainer_01"].Aptitude;

            // Create and nurture an heir once so its 1-hour nurture cooldown is active
            HeirState heir = engine.Heirs.CreateHeir("consort_01");
            Assert.NotNull(heir);
            Assert.True(engine.Heirs.NurtureHeir(heir.Id).Success);
            Assert.False(engine.Heirs.IsReadyToNurture(heir));

            BigNumber silverBeforeOffline = engine.State.Silver;
            BigNumber grainBeforeOffline = engine.State.Grain;
            BigNumber soldiersBeforeOffline = engine.State.Soldiers;

            // Save state, simulate 8 hours offline, and reload
            string savedJson = engine.SaveToJson();
            time.AdvanceHours(8);

            OfflineProgressReport eventReport = null;
            engine.Events.OnOfflineProgressProcessed += r => eventReport = r;

            OfflineProgressReport report = engine.LoadFromJson(savedJson, processOfflineProgress: true);

            Assert.NotNull(report);
            Assert.Same(report, eventReport);
            Assert.Equal(8 * 3600L, report.DeltaTimeSeconds);
            Assert.Equal(8 * 3600L, report.EffectiveOfflineSeconds);

            // Charges regenerated to max (8h > 3 * 30m)
            Assert.Equal(engine.Levies.GetMaxCharges(), engine.Levies.GetAvailableCharges(LevyType.Silver));
            Assert.Equal(engine.Levies.GetMaxCharges(), engine.Levies.GetAvailableCharges(LevyType.Grain));
            Assert.Equal(engine.Levies.GetMaxCharges(), engine.Levies.GetAvailableCharges(LevyType.Soldiers));
            Assert.Equal(engine.Config.Settings.Consort.MaxVisitStamina, engine.Consorts.GetAvailableVisitStamina());
            Assert.Equal(engine.Config.Settings.Consort.MaxSummonEnergy, engine.Consorts.GetAvailableSummonEnergy());

            // Passive offline levies accrued (8 ticks * 0.5 efficiency = 4x output)
            Assert.True(report.AccruedSilver > BigNumber.Zero);
            Assert.True(report.AccruedGrain > BigNumber.Zero);
            Assert.True(report.AccruedSoldiers > BigNumber.Zero);
            Assert.Equal(silverBeforeOffline + report.AccruedSilver, engine.State.Silver);
            Assert.Equal(soldiersBeforeOffline + report.AccruedSoldiers, engine.State.Soldiers);
            Assert.True(engine.State.Grain >= BigNumber.Zero);

            // Academy session (3h) completed during 8h offline
            Assert.Single(report.CompletedAcademySessions);
            Assert.Equal("retainer_01", report.CompletedAcademySessions[0].RetainerId);
            Assert.False(engine.State.AcademySlots[0].IsOccupied);

            RetainerState r1 = engine.State.Retainers["retainer_01"];
            Assert.True(r1.SkillXp > initialSkillXp || r1.SkillLevel > initialSkillLevel);
            Assert.True(r1.AptitudeXp > initialAptXp || r1.Aptitude > initialAptitude);

            // Heir nurture timer (1h) is now ready
            Assert.True(report.ReadyHeirsCount >= 1);
            Assert.True(engine.Heirs.IsReadyToNurture(engine.State.Heirs.Find(h => h.Id == heir.Id)));
        }
    }
}
