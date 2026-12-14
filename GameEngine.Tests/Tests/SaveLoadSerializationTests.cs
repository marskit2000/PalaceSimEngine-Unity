using GameEngine.Core;
using GameEngine.Core.Math;
using GameEngine.Core.State;
using GameEngine.Core.Time;
using Xunit;

namespace GameEngine.Tests.Tests
{
    public class SaveLoadSerializationTests
    {
        [Fact]
        public void SaveAndLoad_PreservesFullPlayerStateIdentically()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time, seed: 77);

            // Mutate every subsystem to create a rich, non-trivial PlayerState
            engine.State.Silver = BigNumber.Parse("1.234567e15"); // 1.23 Quadrillion
            engine.State.Grain = BigNumber.Parse("9.876543e12");  // 9.88 Trillion
            engine.State.Soldiers = new BigNumber(250000);
            engine.State.Gems = new BigNumber(999);

            engine.Retainers.LevelUpRetainer("retainer_01");
            engine.Retainers.LevelUpRetainer("retainer_02");
            engine.Campaign.ChallengeCurrentStage();
            engine.Levies.CollectLevy(LevyType.Silver);
            engine.Consorts.PerformVisit();
            engine.Academy.AssignRetainer(0, "retainer_03");

            HeirState heir = engine.Heirs.CreateHeir("consort_01");
            engine.Heirs.NurtureHeir(heir.Id);

            BigNumber powerBefore = engine.Retainers.GetTotalCombatPower();
            string json = engine.SaveToJson();

            // Load into a brand-new engine instance at the exact same timestamp (no offline delta)
            SimulationEngine restoredEngine = TestHelpers.CreateTestEngine(out _, seed: 77, startUnixTime: time.GetCurrentUnixTimeSeconds());
            restoredEngine.LoadFromJson(json, processOfflineProgress: false);

            PlayerState orig = engine.State;
            PlayerState loaded = restoredEngine.State;

            Assert.Equal(orig.Silver, loaded.Silver);
            Assert.Equal(orig.Grain, loaded.Grain);
            Assert.Equal(orig.Soldiers, loaded.Soldiers);
            Assert.Equal(orig.Gems, loaded.Gems);
            Assert.Equal(orig.OfficialRank, loaded.OfficialRank);
            Assert.Equal(orig.Prestige, loaded.Prestige);
            Assert.Equal(orig.CampaignStage, loaded.CampaignStage);
            Assert.Equal(orig.HighestClearedStage, loaded.HighestClearedStage);
            Assert.Equal(orig.LastSavedUnixTimestamp, loaded.LastSavedUnixTimestamp);

            Assert.Equal(orig.Retainers.Count, loaded.Retainers.Count);
            foreach (var kvp in orig.Retainers)
            {
                Assert.True(loaded.Retainers.ContainsKey(kvp.Key));
                Assert.Equal(kvp.Value.Level, loaded.Retainers[kvp.Key].Level);
                Assert.Equal(kvp.Value.Aptitude, loaded.Retainers[kvp.Key].Aptitude);
                Assert.Equal(kvp.Value.FlatBonuses.Total, loaded.Retainers[kvp.Key].FlatBonuses.Total);
            }

            Assert.Equal(orig.Consorts.Count, loaded.Consorts.Count);
            Assert.Equal(orig.Heirs.Count, loaded.Heirs.Count);
            Assert.Equal(orig.Heirs[0].EndUnixTime, loaded.Heirs[0].EndUnixTime);
            Assert.Equal(orig.Heirs[0].CurrentNurtureXp, loaded.Heirs[0].CurrentNurtureXp);

            Assert.Equal(orig.AcademySlots[0].RetainerId, loaded.AcademySlots[0].RetainerId);
            Assert.Equal(orig.AcademySlots[0].EndUnixTime, loaded.AcademySlots[0].EndUnixTime);
            Assert.Equal(orig.LevyCharges[LevyType.Silver].CurrentCharges, loaded.LevyCharges[LevyType.Silver].CurrentCharges);
            Assert.Equal(powerBefore, restoredEngine.Retainers.GetTotalCombatPower());
        }
    }
}
