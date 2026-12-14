using System;
using System.Collections.Generic;
using System.IO;
using GameEngine.Core;
using GameEngine.Core.State;
using GameEngine.Core.Time;
using Xunit;

namespace GameEngine.Tests.Tests
{
    public class UnityReadinessTests
    {
        [Fact]
        public void SaveToJson_DefaultsToCompactAndSupportsPrettyPrint()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out _, seed: 101);
            engine.Retainers.LevelUpRetainer("retainer_01");

            string compact = engine.SaveToJson();
            string pretty = engine.SaveToJson(prettyPrint: true);

            Assert.DoesNotContain("\n", compact);
            Assert.Contains("\n", pretty);
            Assert.True(compact.Length < pretty.Length);

            PlayerState fromCompact = engine.SaveManager.Deserialize(compact);
            PlayerState fromPretty = engine.SaveManager.Deserialize(pretty);

            Assert.Equal(fromPretty.Silver, fromCompact.Silver);
            Assert.Equal(fromPretty.Retainers["retainer_01"].Level, fromCompact.Retainers["retainer_01"].Level);
        }

        [Fact]
        public void SaveToFile_AtomicWriteAndOverwriteLeavesNoTempOrBackupFiles()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time, seed: 202);
            string tempDir = Path.Combine(Path.GetTempPath(), "PalaceSimUnityTests_" + Guid.NewGuid().ToString("N"));
            string savePath = Path.Combine(tempDir, "palace_save.json");

            try
            {
                engine.SaveManager.SaveToFile(engine.State, savePath, time);
                Assert.True(File.Exists(savePath));
                Assert.False(File.Exists(savePath + ".tmp"));
                Assert.False(File.Exists(savePath + ".bak"));

                engine.Levies.CollectLevy(LevyType.Silver);
                time.AdvanceSeconds(60);
                engine.SaveManager.SaveToFile(engine.State, savePath, time);

                Assert.True(File.Exists(savePath));
                Assert.False(File.Exists(savePath + ".tmp"));
                Assert.False(File.Exists(savePath + ".bak"));

                PlayerState reloaded = engine.SaveManager.LoadFromFile(savePath);
                Assert.Equal(engine.State.Silver, reloaded.Silver);
                Assert.Equal(time.GetCurrentUnixTimeSeconds(), reloaded.LastSavedUnixTimestamp);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
        }

        [Fact]
        public void ZeroAllocHeirHelpers_MatchLinqQueriesAndReuseBuffers()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time, seed: 303);

            HeirState h1 = engine.Heirs.CreateHeir("consort_01");
            HeirState h2 = engine.Heirs.CreateHeir("consort_01");
            Assert.NotNull(h1);
            Assert.NotNull(h2);

            // Graduate h1 to adulthood
            while (!h1.IsAdult)
            {
                engine.Heirs.NurtureHeir(h1.Id);
                time.AdvanceHours(2);
            }

            // Put h2 on cooldown
            engine.Heirs.NurtureHeir(h2.Id);

            Assert.Equal(1, engine.State.CountActiveHeirs());
            Assert.Equal(1, engine.State.CountAdultHeirs());
            Assert.Equal(1, engine.Heirs.ActiveHeirCount);
            Assert.Equal(1, engine.Heirs.AdultHeirCount);

            var buffer = new List<HeirState>(4);
            Assert.Equal(1, engine.State.FillActiveHeirs(buffer));
            Assert.Equal(h2.Id, buffer[0].Id);

            Assert.Equal(1, engine.State.FillAdultHeirs(buffer));
            Assert.Equal(h1.Id, buffer[0].Id);

            // h2 is on cooldown so ready buffer should be empty
            Assert.Equal(0, engine.Heirs.FillReadyHeirs(buffer));
            Assert.Empty(buffer);

            // Advance past nurture cooldown
            time.AdvanceHours(2);
            Assert.Equal(1, engine.Heirs.FillReadyHeirs(buffer));
            Assert.Equal(h2.Id, buffer[0].Id);
        }

        [Fact]
        public void SyncedTimeProvider_AdvancesMonotonicallyAndHandlesServerSync()
        {
            double monotonic = 100.0;
            var provider = new SyncedTimeProvider(
                initialServerUnixSeconds: 1_700_000_000L,
                monotonicSecondsProvider: () => monotonic);

            Assert.True(provider.IsSyncedWithServer);
            Assert.Equal(1_700_000_000L, provider.GetCurrentUnixTimeSeconds());

            monotonic += 45.9;
            Assert.Equal(1_700_000_045L, provider.GetCurrentUnixTimeSeconds());

            // Monotonic clock cannot move time backwards even if a platform glitch occurs
            monotonic -= 10.0;
            Assert.Equal(1_700_000_045L, provider.GetCurrentUnixTimeSeconds());

            // Server sync ahead updates anchor cleanly
            provider.SyncWithServerUnixTime(1_700_000_200L);
            Assert.Equal(1_700_000_200L, provider.GetCurrentUnixTimeSeconds());

            // By default, slightly stale server timestamp does not jump backwards
            provider.SyncWithServerUnixTime(1_700_000_150L);
            Assert.Equal(1_700_000_200L, provider.GetCurrentUnixTimeSeconds());
        }

        [Fact]
        public void DueOnlyTimerSync_OnlyExecutesWhenTimerExpires()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time, seed: 404);

            // Fresh state has full charges and no active Academy slots
            Assert.Null(engine.GetNextTimerExpiryUnixTime());
            Assert.False(engine.HasPendingTimerExpiry());
            Assert.False(engine.SyncTimersIfDue());

            // Spend one Silver levy charge (1800s recharge) and start an Academy slot (10800s)
            engine.Levies.CollectLevy(LevyType.Silver);
            engine.Academy.AssignRetainer(0, "retainer_01");

            long start = time.GetCurrentUnixTimeSeconds();
            long? nextExpiry = engine.GetNextTimerExpiryUnixTime();
            Assert.NotNull(nextExpiry);
            Assert.Equal(start + engine.Config.Settings.Levy.SilverRechargeSeconds, nextExpiry.Value);

            // Halfway through: still not due
            time.AdvanceSeconds(900);
            Assert.False(engine.HasPendingTimerExpiry());
            Assert.False(engine.SyncTimersIfDue());

            // Reach levy recharge expiry: due and syncs
            time.AdvanceSeconds(900);
            Assert.True(engine.HasPendingTimerExpiry());
            Assert.True(engine.SyncTimersIfDue());

            // After levy is full again, next expiry should now be the Academy slot completion
            long? nextAfterLevy = engine.GetNextTimerExpiryUnixTime();
            Assert.NotNull(nextAfterLevy);
            Assert.Equal(start + engine.Config.Settings.Academy.TrainingDurationSeconds, nextAfterLevy.Value);

            // Advance to Academy completion
            time.AdvanceSeconds(engine.Config.Settings.Academy.TrainingDurationSeconds);
            Assert.True(engine.SyncTimersIfDue());
            Assert.False(engine.Academy.IsRetainerInTraining("retainer_01"));
            Assert.Null(engine.GetNextTimerExpiryUnixTime());
        }
    }
}
