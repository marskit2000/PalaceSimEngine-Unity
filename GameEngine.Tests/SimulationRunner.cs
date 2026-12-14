using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameEngine.Core;
using GameEngine.Core.Config;
using GameEngine.Core.Managers;
using GameEngine.Core.Math;
using GameEngine.Core.Random;
using GameEngine.Core.State;
using GameEngine.Core.Time;

namespace GameEngine.Tests
{
    public sealed class DailySnapshot
    {
        public int Day { get; set; }
        public int OfficialRank { get; set; }
        public int HighestStageCleared { get; set; }
        public BigNumber CombatPower { get; set; }
        public BigNumber TotalForce { get; set; }
        public BigNumber Silver { get; set; }
        public BigNumber Grain { get; set; }
        public BigNumber Soldiers { get; set; }
        public int RetainerCount { get; set; }
        public int StrongestRetainerLevel { get; set; }
        public int ConsortCount { get; set; }
        public int AdultHeirs { get; set; }
    }

    public sealed class SimulationReport
    {
        public int DaysSimulated { get; set; }
        public int Seed { get; set; }
        public int TotalLeviesCollected { get; set; }
        public int TotalRetainerLevelUps { get; set; }
        public int TotalVisitsPerformed { get; set; }
        public int TotalSummonsPerformed { get; set; }
        public int TotalHeirsBorn { get; set; }
        public int TotalHeirsGraduated { get; set; }
        public int TotalAcademyCompletions { get; set; }
        public int TotalCampaignVictories { get; set; }
        public List<DailySnapshot> DailySnapshots { get; set; } = new List<DailySnapshot>();
        public SimulationEngine FinalEngine { get; set; }
    }

    public static class SimulationRunner
    {
        public static SimulationReport Run(int days = 14, int seed = 2026)
        {
            string dataDir = TestHelpers.ResolveDataDirectory();
            GameConfigDatabase config = ConfigLoader.LoadFromDirectory(dataDir);
            var time = new SimulatedTimeProvider(TestHelpers.BaseUnixTime);
            var random = new SystemRandomProvider(seed);
            var engine = new SimulationEngine(config, null, time, random);

            var report = new SimulationReport
            {
                DaysSimulated = days,
                Seed = seed,
                FinalEngine = engine
            };

            // Subscribe to engine events to gather telemetry cleanly (mirroring how a UI/analytics layer hooks in)
            engine.Events.OnLevyCollected += _ => report.TotalLeviesCollected++;
            engine.Events.OnRetainerLeveledUp += _ => report.TotalRetainerLevelUps++;
            engine.Events.OnVisitCompleted += _ => report.TotalVisitsPerformed++;
            engine.Events.OnHeirBorn += _ => report.TotalHeirsBorn++;
            engine.Events.OnHeirGraduated += _ => report.TotalHeirsGraduated++;
            engine.Events.OnAcademySlotCompleted += _ => report.TotalAcademyCompletions++;
            engine.Events.OnCampaignStageCompleted += _ => report.TotalCampaignVictories++;

            // 4 check-in sessions per day: +0h, +4h, +4h, +4h, then 12h overnight offline gap
            int[] sessionGapsHours = { 4, 4, 4 };

            for (int day = 1; day <= days; day++)
            {
                // Morning check-in (with overnight offline progress on days 2+)
                if (day > 1)
                {
                    string savedJson = engine.SaveToJson();
                    time.AdvanceHours(12);
                    engine.LoadFromJson(savedJson, processOfflineProgress: true);
                }

                ExecutePlayerSession(engine, report);

                // Midday, afternoon, and evening check-ins
                for (int s = 0; s < sessionGapsHours.Length; s++)
                {
                    time.AdvanceHours(sessionGapsHours[s]);
                    engine.SyncAllTimers();
                    ExecutePlayerSession(engine, report);
                }

                string strongestId = engine.Retainers.GetStrongestRetainerId();
                int strongestLv = !string.IsNullOrEmpty(strongestId) ? engine.State.Retainers[strongestId].Level : 0;

                report.DailySnapshots.Add(new DailySnapshot
                {
                    Day = day,
                    OfficialRank = engine.State.OfficialRank,
                    HighestStageCleared = engine.State.HighestClearedStage,
                    CombatPower = engine.Retainers.GetTotalCombatPower(),
                    TotalForce = engine.Retainers.GetTotalPlayerAttributes().Force,
                    Silver = engine.State.Silver,
                    Grain = engine.State.Grain,
                    Soldiers = engine.State.Soldiers,
                    RetainerCount = engine.State.Retainers.Count,
                    StrongestRetainerLevel = strongestLv,
                    ConsortCount = engine.State.Consorts.Count,
                    AdultHeirs = engine.Heirs.AdultHeirCount
                });
            }

            return report;
        }

        private static void ExecutePlayerSession(SimulationEngine engine, SimulationReport report)
        {
            // 1. Complete finished Academy timers and fill empty slots with top retainers
            engine.Academy.ProcessCompletedTimers();
            List<string> retainersByPower = engine.State.Retainers.Keys
                .OrderByDescending(id => engine.Retainers.CalculateRetainerPower(id))
                .ToList();

            foreach (string retainerId in retainersByPower)
            {
                if (engine.Academy.AssignRetainerToFirstFreeSlot(retainerId) < 0)
                {
                    break;
                }
            }

            // 2. Collect all available levies (Silver, Grain, Soldiers)
            engine.Levies.CollectAllAvailableLevies();

            // 3. Level up the strongest retainer (or next strongest below rank cap)
            int safetyLevelOps = 0;
            while (safetyLevelOps++ < 50)
            {
                string targetId = FindStrongestLevelableRetainer(engine);
                if (targetId == null) break;
                if (!engine.Retainers.LevelUpRetainer(targetId)) break;
            }

            // 4. Perform all available Consort Visits and Random Summons
            while (engine.Consorts.GetAvailableVisitStamina() > 0)
            {
                if (!engine.Consorts.PerformVisit().Success) break;
            }

            while (engine.Consorts.GetAvailableSummonEnergy() > 0)
            {
                var summon = engine.Consorts.RandomSummon();
                if (!summon.Success) break;
                report.TotalSummonsPerformed++;
            }

            // 5. Nurture all ready Heirs
            engine.Heirs.NurtureAllReadyHeirs();

            // 6. Push campaign stages whenever soldiers are sufficient
            while (engine.Campaign.HasMoreStages)
            {
                CampaignStageConfig stage = engine.Campaign.GetCurrentStageConfig();
                BigNumber required = engine.Campaign.EstimateSoldiersRequired(stage.StageId);
                if (engine.State.Soldiers < required)
                {
                    break;
                }

                CampaignBattleResult battle = engine.Campaign.ChallengeCurrentStage();
                if (!battle.Victory) break;
            }
        }

        private static string FindStrongestLevelableRetainer(SimulationEngine engine)
        {
            string bestId = null;
            BigNumber bestPower = new BigNumber(-1);

            foreach (string id in engine.State.Retainers.Keys)
            {
                if (!engine.Retainers.CanLevelUp(id)) continue;
                BigNumber power = engine.Retainers.CalculateRetainerPower(id);
                if (power > bestPower)
                {
                    bestPower = power;
                    bestId = id;
                }
            }

            return bestId;
        }

        public static string FormatReport(SimulationReport report)
        {
            var sb = new StringBuilder();
            sb.AppendLine("========================================================================================================");
            sb.AppendLine($"  PALACE SIM ENGINE - {report.DaysSimulated}-DAY AUTOMATED BALANCE SIMULATION (Seed: {report.Seed})");
            sb.AppendLine("========================================================================================================");
            sb.AppendLine(
                $"{"Day",3} | {"Rank",4} | {"Stage",5} | {"Power",10} | {"Force",9} | {"Silver",10} | {"Grain",10} | {"Soldiers",10} | {"TopLv",5} | {"Consorts",8} | {"Heirs",5}");
            sb.AppendLine(new string('-', 104));

            foreach (DailySnapshot snap in report.DailySnapshots)
            {
                sb.AppendLine(
                    $"{snap.Day,3} | {snap.OfficialRank,4} | {snap.HighestStageCleared,5} | {snap.CombatPower.ToFormattedString(2),10} | {snap.TotalForce.ToFormattedString(2),9} | {snap.Silver.ToFormattedString(2),10} | {snap.Grain.ToFormattedString(2),10} | {snap.Soldiers.ToFormattedString(2),10} | {snap.StrongestRetainerLevel,5} | {snap.ConsortCount,8} | {snap.AdultHeirs,5}");
            }

            SimulationEngine engine = report.FinalEngine;
            OfficialRankConfig rankCfg = engine.Config.GetOfficialRankOrDefault(engine.State.OfficialRank);

            sb.AppendLine("========================================================================================================");
            sb.AppendLine("  FINAL BALANCE SUMMARY");
            sb.AppendLine("========================================================================================================");
            sb.AppendLine($"  Official Rank      : {rankCfg?.Title ?? engine.State.OfficialRank.ToString()} (Prestige: {engine.State.Prestige.ToFormattedString(2)})");
            sb.AppendLine($"  Combat Power       : {engine.Retainers.GetTotalCombatPower().ToFormattedString(2)}");
            sb.AppendLine($"  Campaign Cleared   : {engine.State.HighestClearedStage} / {engine.Config.OrderedCampaignStages.Count}");
            sb.AppendLine($"  Currencies         : Silver={engine.State.Silver.ToFormattedString(2)}, Grain={engine.State.Grain.ToFormattedString(2)}, Soldiers={engine.State.Soldiers.ToFormattedString(2)}, Gems={engine.State.Gems.ToFormattedString(2)}");
            sb.AppendLine($"  Activity Totals    : Levies={report.TotalLeviesCollected}, LevelUps={report.TotalRetainerLevelUps}, Visits={report.TotalVisitsPerformed}, Summons={report.TotalSummonsPerformed}");
            sb.AppendLine($"  Progression Totals : HeirsBorn={report.TotalHeirsBorn}, HeirsAdult={report.TotalHeirsGraduated}, AcademyDone={report.TotalAcademyCompletions}, BattlesWon={report.TotalCampaignVictories}");
            sb.AppendLine("--------------------------------------------------------------------------------------------------------");
            sb.AppendLine("  OWNED RETAINERS:");
            foreach (RetainerState r in engine.State.Retainers.Values.OrderByDescending(x => engine.Retainers.CalculateRetainerPower(x.Id)))
            {
                RetainerConfig cfg = engine.Config.Retainers[r.Id];
                Attributes attrs = engine.Retainers.CalculateRetainerAttributes(r.Id);
                double buffPct = engine.Retainers.GetConsortBuffPercent(r.Id) * 100.0;
                sb.AppendLine(
                    $"    - {cfg.Name,-18} ({r.Id}) | Lv.{r.Level,-3} | Apt.{r.Aptitude,-2} | SkillLv.{r.SkillLevel,-2} | Buff:+{buffPct:F1}% | Power:{attrs.Total.ToFormattedString(2),9} (F:{attrs.Force.ToFormattedString(1)}, I:{attrs.Intelligence.ToFormattedString(1)}, P:{attrs.Politics.ToFormattedString(1)}, C:{attrs.Charisma.ToFormattedString(1)})");
            }
            sb.AppendLine("========================================================================================================");

            return sb.ToString();
        }
    }
}
