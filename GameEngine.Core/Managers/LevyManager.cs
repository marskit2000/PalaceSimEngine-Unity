using System;
using System.Collections.Generic;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;

namespace GameEngine.Core.Managers
{
    public sealed class LevyResult
    {
        public bool Success { get; set; }
        public LevyType LevyType { get; set; }
        public BigNumber AmountCollected { get; set; }
        public BigNumber GrainConsumed { get; set; }
        public int RemainingCharges { get; set; }
        public string FailureReason { get; set; }
    }

    /// <summary>
    /// Handles passive/cooldown-based resource levies for Silver (Politics), Grain (Intelligence),
    /// and Soldiers (Charisma, capped by available Grain).
    /// </summary>
    public sealed class LevyManager
    {
        private readonly SimulationContext _ctx;
        private readonly RetainerManager _retainers;

        public LevyManager(SimulationContext context, RetainerManager retainerManager)
        {
            _ctx = context ?? throw new ArgumentNullException(nameof(context));
            _retainers = retainerManager ?? throw new ArgumentNullException(nameof(retainerManager));
        }

        public long GetRechargeIntervalSeconds(LevyType levyType)
        {
            LevySettingsConfig cfg = _ctx.Config.Settings.Levy;
            switch (levyType)
            {
                case LevyType.Silver: return cfg.SilverRechargeSeconds;
                case LevyType.Grain: return cfg.GrainRechargeSeconds;
                case LevyType.Soldiers: return cfg.SoldiersRechargeSeconds;
                default: throw new ArgumentOutOfRangeException(nameof(levyType));
            }
        }

        public int GetMaxCharges() => _ctx.GetMaxLevyCharges();

        private ResourceChargeState GetOrCreateChargeState(LevyType levyType)
        {
            if (!_ctx.State.LevyCharges.TryGetValue(levyType, out ResourceChargeState chargeState))
            {
                chargeState = new ResourceChargeState(GetMaxCharges(), _ctx.Time.GetCurrentUnixTimeSeconds());
                _ctx.State.LevyCharges[levyType] = chargeState;
            }
            return chargeState;
        }

        public int SyncCharges(LevyType levyType)
        {
            ResourceChargeState chargeState = GetOrCreateChargeState(levyType);
            return chargeState.SyncCharges(
                _ctx.Time.GetCurrentUnixTimeSeconds(),
                GetMaxCharges(),
                GetRechargeIntervalSeconds(levyType));
        }

        public int GetAvailableCharges(LevyType levyType)
        {
            SyncCharges(levyType);
            return GetOrCreateChargeState(levyType).CurrentCharges;
        }

        public long GetSecondsUntilNextCharge(LevyType levyType)
        {
            ResourceChargeState chargeState = GetOrCreateChargeState(levyType);
            return chargeState.GetSecondsUntilNextCharge(
                _ctx.Time.GetCurrentUnixTimeSeconds(),
                GetMaxCharges(),
                GetRechargeIntervalSeconds(levyType));
        }

        /// <summary>
        /// Non-mutating, zero-allocation peek at when the next levy charge will be ready,
        /// or null when already at maximum charges.
        /// </summary>
        public long? PeekNextChargeUnixTime(LevyType levyType)
        {
            if (!_ctx.State.LevyCharges.TryGetValue(levyType, out ResourceChargeState chargeState))
            {
                return null;
            }
            return chargeState.PeekNextChargeUnixTime(GetMaxCharges(), GetRechargeIntervalSeconds(levyType));
        }

        /// <summary>
        /// Calculates the uncapped levy output for a single collection of the specified resource.
        /// Silver scales with Politics, Grain with Intelligence, Soldiers with Charisma.
        /// </summary>
        public BigNumber CalculateLevyOutput(LevyType levyType)
        {
            Attributes totalAttrs = _retainers.GetTotalPlayerAttributes();
            LevySettingsConfig cfg = _ctx.Config.Settings.Levy;

            switch (levyType)
            {
                case LevyType.Silver:
                    return BigNumber.Floor(cfg.SilverBaseAmount + (totalAttrs.Politics * new BigNumber(cfg.SilverPoliticsMultiplier)));
                case LevyType.Grain:
                    return BigNumber.Floor(cfg.GrainBaseAmount + (totalAttrs.Intelligence * new BigNumber(cfg.GrainIntelligenceMultiplier)));
                case LevyType.Soldiers:
                    return BigNumber.Floor(cfg.SoldiersBaseAmount + (totalAttrs.Charisma * new BigNumber(cfg.SoldiersCharismaMultiplier)));
                default:
                    throw new ArgumentOutOfRangeException(nameof(levyType));
            }
        }

        /// <summary>
        /// Calculates the effective levy output, accounting for available Grain cap when recruiting Soldiers.
        /// </summary>
        public BigNumber CalculateEffectiveLevyOutput(LevyType levyType)
        {
            BigNumber baseOutput = CalculateLevyOutput(levyType);
            if (levyType != LevyType.Soldiers)
            {
                return baseOutput;
            }

            double grainRatio = _ctx.Config.Settings.Levy.GrainCostPerSoldier;
            if (grainRatio <= 0)
            {
                return baseOutput;
            }

            BigNumber maxAffordableSoldiers = BigNumber.Floor(_ctx.State.Grain / new BigNumber(grainRatio));
            return BigNumber.Min(baseOutput, maxAffordableSoldiers);
        }

        public LevyResult CollectLevy(LevyType levyType)
        {
            long now = _ctx.Time.GetCurrentUnixTimeSeconds();
            int maxCharges = GetMaxCharges();
            long interval = GetRechargeIntervalSeconds(levyType);
            ResourceChargeState chargeState = GetOrCreateChargeState(levyType);

            chargeState.SyncCharges(now, maxCharges, interval);
            if (chargeState.CurrentCharges <= 0)
            {
                return new LevyResult
                {
                    Success = false,
                    LevyType = levyType,
                    RemainingCharges = 0,
                    FailureReason = "No levy charges available."
                };
            }

            BigNumber output = CalculateEffectiveLevyOutput(levyType);
            BigNumber grainConsumed = BigNumber.Zero;

            if (levyType == LevyType.Soldiers)
            {
                if (output <= BigNumber.Zero)
                {
                    return new LevyResult
                    {
                        Success = false,
                        LevyType = levyType,
                        RemainingCharges = chargeState.CurrentCharges,
                        FailureReason = "Insufficient Grain to recruit Soldiers."
                    };
                }

                double grainRatio = _ctx.Config.Settings.Levy.GrainCostPerSoldier;
                if (grainRatio > 0)
                {
                    grainConsumed = BigNumber.Ceiling(output * new BigNumber(grainRatio));
                    if (grainConsumed > _ctx.State.Grain)
                    {
                        grainConsumed = _ctx.State.Grain;
                    }
                    _ctx.TrySpendCurrency(CurrencyType.Grain, grainConsumed, "LevySoldiers");
                }
            }

            chargeState.TryConsume(now, maxCharges, interval);

            CurrencyType currency = MapLevyToCurrency(levyType);
            _ctx.AddCurrency(currency, output, "Levy:" + levyType);

            _ctx.Events.RaiseLevyCollected(new LevyCollectedEventArgs
            {
                LevyType = levyType,
                AmountCollected = output,
                GrainConsumed = grainConsumed,
                RemainingCharges = chargeState.CurrentCharges
            });

            return new LevyResult
            {
                Success = true,
                LevyType = levyType,
                AmountCollected = output,
                GrainConsumed = grainConsumed,
                RemainingCharges = chargeState.CurrentCharges
            };
        }

        /// <summary>
        /// Collects all available charges in optimal order (Silver, then Grain, then Soldiers so freshly levied Grain can fund Soldiers).
        /// </summary>
        public List<LevyResult> CollectAllAvailableLevies()
        {
            var results = new List<LevyResult>();
            LevyType[] order = { LevyType.Silver, LevyType.Grain, LevyType.Soldiers };

            foreach (LevyType levyType in order)
            {
                while (GetAvailableCharges(levyType) > 0)
                {
                    LevyResult res = CollectLevy(levyType);
                    if (!res.Success) break;
                    results.Add(res);
                }
            }

            return results;
        }

        private static CurrencyType MapLevyToCurrency(LevyType levyType)
        {
            switch (levyType)
            {
                case LevyType.Silver: return CurrencyType.Silver;
                case LevyType.Grain: return CurrencyType.Grain;
                case LevyType.Soldiers: return CurrencyType.Soldiers;
                default: throw new ArgumentOutOfRangeException(nameof(levyType));
            }
        }
    }
}
