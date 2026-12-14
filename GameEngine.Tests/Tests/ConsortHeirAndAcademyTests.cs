using System.Linq;
using GameEngine.Core;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;
using GameEngine.Core.Time;
using Xunit;

namespace GameEngine.Tests.Tests
{
    public class ConsortHeirAndAcademyTests
    {
        [Fact]
        public void ConsortVisit_AndRandomSummon_BoostAffinityShardsAndBirthHeirs()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time, seed: 123);

            double initialBuff = engine.Consorts.GetConsortBuffPercentForRetainer("retainer_01");
            int initialIntimacy = engine.State.Consorts["consort_01"].Intimacy;
            int initialCharm = engine.State.Consorts["consort_01"].Charm;
            int heirsBornCount = 0;
            long visitShardsGained = 0;
            engine.Events.OnHeirBorn += _ => heirsBornCount++;

            // Perform visits across regenerated stamina cycles
            int successfulVisits = 0;
            for (int cycle = 0; cycle < 15; cycle++)
            {
                while (engine.Consorts.GetAvailableVisitStamina() > 0)
                {
                    var visit = engine.Consorts.PerformVisit();
                    Assert.True(visit.Success);
                    visitShardsGained += visit.ShardsGained;
                    successfulVisits++;
                }

                while (engine.Consorts.GetAvailableSummonEnergy() > 0)
                {
                    var summon = engine.Consorts.RandomSummon();
                    Assert.True(summon.Success);
                    Assert.True(summon.IntimacyXpGained > 0);
                }

                time.AdvanceHours(2);
            }

            Assert.True(successfulVisits >= 40);
            Assert.True(engine.State.Consorts["consort_01"].Intimacy > initialIntimacy);
            Assert.True(engine.State.Consorts["consort_01"].Charm > initialCharm);
            Assert.True(visitShardsGained > 0, "Expected Consort Visits to award keepsake shards.");
            Assert.True(engine.Consorts.GetConsortBuffPercentForRetainer("retainer_01") > initialBuff);
            Assert.True(heirsBornCount >= 1, "Expected at least one Heir born from RandomSummon.");
        }

        [Fact]
        public void HeirNurture_TimestampQueue_GraduatesAndGrantsPermanentFlatStats()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time);

            BigNumber powerBefore = engine.Retainers.GetTotalCombatPower();
            HeirGraduatedEventArgs gradEvent = null;
            engine.Events.OnHeirGraduated += e => gradEvent = e;

            HeirState heir = engine.Heirs.CreateHeir("consort_01");
            Assert.NotNull(heir);

            // First nurture succeeds immediately; immediate retry fails due to cooldown
            var first = engine.Heirs.NurtureHeir(heir.Id);
            Assert.True(first.Success);
            Assert.False(first.ReachedAdulthood);

            var tooEarly = engine.Heirs.NurtureHeir(heir.Id);
            Assert.False(tooEarly.Success);

            // Advance time and nurture until adulthood
            int safety = 0;
            while (!heir.IsAdult && safety++ < 20)
            {
                time.AdvanceSeconds(engine.Config.Settings.Heir.NurtureCooldownSeconds);
                var res = engine.Heirs.NurtureHeir(heir.Id);
                Assert.True(res.Success);
            }

            Assert.True(heir.IsAdult);
            Assert.NotNull(gradEvent);
            Assert.True(gradEvent.PermanentBonus.Total > BigNumber.Zero);
            Assert.Equal(powerBefore + gradEvent.PermanentBonus.Total, engine.Retainers.GetTotalCombatPower());
        }

        [Fact]
        public void Academy_TimestampQueue_CompletesTrainingAndImprovesRetainer()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time);

            Assert.True(engine.Academy.AssignRetainer(0, "retainer_02"));
            Assert.False(engine.Academy.AssignRetainer(1, "retainer_02")); // Cannot assign same retainer twice

            // Before duration elapses, training should not complete
            time.AdvanceSeconds(engine.Config.Settings.Academy.TrainingDurationSeconds - 1);
            Assert.Empty(engine.Academy.ProcessCompletedTimers());
            Assert.True(engine.State.AcademySlots[0].IsOccupied);

            // At exact EndUnixTime, training completes
            time.AdvanceSeconds(1);
            var completed = engine.Academy.ProcessCompletedTimers();
            Assert.Single(completed);
            Assert.False(engine.State.AcademySlots[0].IsOccupied);
            Assert.Equal("retainer_02", completed[0].RetainerId);
            Assert.True(engine.State.Retainers["retainer_02"].SkillXp > 0 || engine.State.Retainers["retainer_02"].SkillLevel > 0);
        }
    }
}
