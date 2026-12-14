using System;
using System.Collections.Generic;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Managers;
using GameEngine.Core.Math;

namespace GameEngine.Core.State
{
    /// <summary>
    /// Computes DeltaTime = CurrentUnixTime - LastSavedUnixTimestamp on load and batch-processes
    /// regenerated charges, accrued offline levies, and completed timestamp-based timers.
    /// </summary>
    public sealed class OfflineProgressCalculator
    {
        private readonly SimulationContext _ctx;
        private readonly LevyManager _levies;
        private readonly ConsortManager _consorts;
        private readonly AcademyManager _academy;
        private readonly HeirManager _heirs;

        public OfflineProgressCalculator(
            SimulationContext context,
            LevyManager levyManager,
            ConsortManager consortManager,
            AcademyManager academyManager,
            HeirManager heirManager)
        {
            _ctx = context ?? throw new ArgumentNullException(nameof(context));
            _levies = levyManager ?? throw new ArgumentNullException(nameof(levyManager));
            _consorts = consortManager ?? throw new ArgumentNullException(nameof(consortManager));
            _academy = academyManager ?? throw new ArgumentNullException(nameof(academyManager));
            _heirs = heirManager ?? throw new ArgumentNullException(nameof(heirManager));
        }

        public OfflineProgressReport ProcessOfflineProgress()
        {
            long now = _ctx.Time.GetCurrentUnixTimeSeconds();
            long deltaTime = System.Math.Max(0L, now - _ctx.State.LastSavedUnixTimestamp);

            OfflineSettingsConfig offlineCfg = _ctx.Config.Settings.Offline;
            long effectiveSeconds = offlineCfg.MaxOfflineSeconds > 0
                ? System.Math.Min(deltaTime, offlineCfg.MaxOfflineSeconds)
                : deltaTime;

            var report = new OfflineProgressReport
            {
                DeltaTimeSeconds = deltaTime,
                EffectiveOfflineSeconds = effectiveSeconds,
                AccruedSilver = BigNumber.Zero,
                AccruedGrain = BigNumber.Zero,
                AccruedSoldiers = BigNumber.Zero
            };

            // 1. Batch-regenerate all cooldown-based charges
            report.SilverChargesRegenerated = _levies.SyncCharges(LevyType.Silver);
            report.GrainChargesRegenerated = _levies.SyncCharges(LevyType.Grain);
            report.SoldiersChargesRegenerated = _levies.SyncCharges(LevyType.Soldiers);
            report.VisitStaminaRegenerated = _consorts.SyncVisitStamina();
            report.SummonEnergyRegenerated = _consorts.SyncSummonEnergy();

            // 2. Batch-process accrued passive offline levies if enabled
            if (offlineCfg.AutoAccrueOfflineLevies &&
                offlineCfg.OfflineLevyTickSeconds > 0 &&
                effectiveSeconds >= offlineCfg.OfflineLevyTickSeconds)
            {
                long ticks = effectiveSeconds / offlineCfg.OfflineLevyTickSeconds;
                BigNumber scale = new BigNumber(ticks * offlineCfg.OfflineLevyEfficiency);

                BigNumber accruedSilver = BigNumber.Floor(_levies.CalculateLevyOutput(LevyType.Silver) * scale);
                BigNumber accruedGrain = BigNumber.Floor(_levies.CalculateLevyOutput(LevyType.Grain) * scale);

                if (accruedSilver > BigNumber.Zero)
                {
                    _ctx.AddCurrency(CurrencyType.Silver, accruedSilver, "OfflineLevy:Silver");
                    report.AccruedSilver = accruedSilver;
                }

                if (accruedGrain > BigNumber.Zero)
                {
                    _ctx.AddCurrency(CurrencyType.Grain, accruedGrain, "OfflineLevy:Grain");
                    report.AccruedGrain = accruedGrain;
                }

                // Offline soldiers remain capped by available Grain
                BigNumber desiredSoldiers = BigNumber.Floor(_levies.CalculateLevyOutput(LevyType.Soldiers) * scale);
                double grainRatio = _ctx.Config.Settings.Levy.GrainCostPerSoldier;
                BigNumber accruedSoldiers = desiredSoldiers;

                if (grainRatio > 0 && desiredSoldiers > BigNumber.Zero)
                {
                    BigNumber maxByGrain = BigNumber.Floor(_ctx.State.Grain / new BigNumber(grainRatio));
                    accruedSoldiers = BigNumber.Min(desiredSoldiers, maxByGrain);
                    if (accruedSoldiers > BigNumber.Zero)
                    {
                        BigNumber grainCost = BigNumber.Min(_ctx.State.Grain, BigNumber.Ceiling(accruedSoldiers * new BigNumber(grainRatio)));
                        _ctx.TrySpendCurrency(CurrencyType.Grain, grainCost, "OfflineLevy:SoldiersGrainCost");
                    }
                }

                if (accruedSoldiers > BigNumber.Zero)
                {
                    _ctx.AddCurrency(CurrencyType.Soldiers, accruedSoldiers, "OfflineLevy:Soldiers");
                    report.AccruedSoldiers = accruedSoldiers;
                }
            }

            // 3. Batch-process completed Academy timers and check ready Heirs
            List<AcademySlotEventArgs> completedAcademy = _academy.ProcessCompletedTimers();
            report.CompletedAcademySessions.AddRange(completedAcademy);
            report.ReadyHeirsCount = _heirs.GetReadyHeirs().Count;

            _ctx.State.LastSavedUnixTimestamp = now;
            _ctx.Events.RaiseOfflineProgressProcessed(report);

            return report;
        }
    }
}
