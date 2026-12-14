using System;
using System.Collections.Generic;
using System.Linq;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;

namespace GameEngine.Core.Managers
{
    public sealed class VisitResult
    {
        public bool Success { get; set; }
        public string DropId { get; set; }
        public string Description { get; set; }
        public string RewardType { get; set; }
        public string ConsortId { get; set; }
        public bool ConsortUnlocked { get; set; }
        public int IntimacyGained { get; set; }
        public int CharmGained { get; set; }
        public long ShardsGained { get; set; }
        public CurrencyType? CurrencyAwarded { get; set; }
        public BigNumber CurrencyAmount { get; set; }
        public int RemainingStamina { get; set; }
        public string FailureReason { get; set; }
    }

    public sealed class SummonResult
    {
        public bool Success { get; set; }
        public string ConsortId { get; set; }
        public double IntimacyXpGained { get; set; }
        public int IntimacyLevelsGained { get; set; }
        public bool HeirBorn { get; set; }
        public HeirState NewbornHeir { get; set; }
        public int RemainingEnergy { get; set; }
        public string FailureReason { get; set; }
    }

    /// <summary>
    /// Manages Consort visits (weighted JSON gacha consuming Stamina), Consort buffs,
    /// and RandomSummon() (consuming Energy to grant Intimacy XP with % chance of Heir birth).
    /// </summary>
    public sealed class ConsortManager
    {
        private readonly SimulationContext _ctx;
        private readonly RetainerManager _retainers;
        private readonly HeirManager _heirs;

        public ConsortManager(SimulationContext context, RetainerManager retainerManager, HeirManager heirManager)
        {
            _ctx = context ?? throw new ArgumentNullException(nameof(context));
            _retainers = retainerManager ?? throw new ArgumentNullException(nameof(retainerManager));
            _heirs = heirManager ?? throw new ArgumentNullException(nameof(heirManager));
        }

        public int SyncVisitStamina()
        {
            ConsortSettingsConfig cfg = _ctx.Config.Settings.Consort;
            return _ctx.State.VisitStamina.SyncCharges(
                _ctx.Time.GetCurrentUnixTimeSeconds(),
                cfg.MaxVisitStamina,
                cfg.VisitStaminaRechargeSeconds);
        }

        public int SyncSummonEnergy()
        {
            ConsortSettingsConfig cfg = _ctx.Config.Settings.Consort;
            return _ctx.State.SummonEnergy.SyncCharges(
                _ctx.Time.GetCurrentUnixTimeSeconds(),
                cfg.MaxSummonEnergy,
                cfg.SummonEnergyRechargeSeconds);
        }

        public int GetAvailableVisitStamina()
        {
            SyncVisitStamina();
            return _ctx.State.VisitStamina.CurrentCharges;
        }

        public int GetAvailableSummonEnergy()
        {
            SyncSummonEnergy();
            return _ctx.State.SummonEnergy.CurrentCharges;
        }

        public long? PeekNextVisitStaminaUnixTime()
        {
            ConsortSettingsConfig cfg = _ctx.Config.Settings.Consort;
            return _ctx.State.VisitStamina?.PeekNextChargeUnixTime(cfg.MaxVisitStamina, cfg.VisitStaminaRechargeSeconds);
        }

        public long? PeekNextSummonEnergyUnixTime()
        {
            ConsortSettingsConfig cfg = _ctx.Config.Settings.Consort;
            return _ctx.State.SummonEnergy?.PeekNextChargeUnixTime(cfg.MaxSummonEnergy, cfg.SummonEnergyRechargeSeconds);
        }

        public double GetConsortBuffPercentForRetainer(string retainerId)
        {
            return _retainers.GetConsortBuffPercent(retainerId);
        }

        public bool UnlockConsort(string consortId, string reason = "Unlock")
        {
            if (string.IsNullOrEmpty(consortId)) return false;
            if (!_ctx.Config.Consorts.TryGetValue(consortId, out ConsortConfig consortCfg)) return false;
            if (_ctx.State.Consorts.ContainsKey(consortCfg.Id)) return false;

            var newState = new ConsortState
            {
                Id = consortCfg.Id,
                Intimacy = consortCfg.BaseIntimacy,
                Charm = consortCfg.BaseCharm,
                IntimacyXp = 0,
                StarLevel = 0
            };
            _ctx.State.Consorts[consortCfg.Id] = newState;

            var args = new ConsortUpdatedEventArgs
            {
                ConsortId = consortCfg.Id,
                NewlyUnlocked = true,
                Intimacy = newState.Intimacy,
                Charm = newState.Charm,
                IntimacyDelta = newState.Intimacy,
                CharmDelta = newState.Charm
            };
            _ctx.Events.RaiseConsortUnlocked(args);
            _ctx.Events.RaiseConsortUpdated(args);
            _ctx.Events.RaiseCombatPowerChanged(_retainers.GetTotalCombatPower());
            return true;
        }

        public int GetBreakthroughShardCost(string consortId)
        {
            if (!_ctx.State.Consorts.TryGetValue(consortId, out ConsortState state)) return 0;
            return _ctx.Config.LevelCurves.StarBreakthrough.GetShardCostForNextStar(state.StarLevel);
        }

        public bool CanBreakthroughConsort(string consortId)
        {
            if (!_ctx.State.Consorts.TryGetValue(consortId, out ConsortState state)) return false;
            StarBreakthroughConfig cfg = _ctx.Config.LevelCurves.StarBreakthrough;
            if (state.StarLevel >= cfg.MaxStarLevel) return false;
            int cost = cfg.GetShardCostForNextStar(state.StarLevel);
            return _ctx.State.GetItemCount(PlayerState.GetShardItemId(state.Id)) >= cost;
        }

        public bool BreakthroughConsort(string consortId)
        {
            if (!CanBreakthroughConsort(consortId)) return false;

            ConsortState state = _ctx.State.Consorts[consortId];
            StarBreakthroughConfig cfg = _ctx.Config.LevelCurves.StarBreakthrough;
            int cost = cfg.GetShardCostForNextStar(state.StarLevel);
            string shardId = PlayerState.GetShardItemId(state.Id);

            if (!_ctx.TrySpendItem(shardId, cost, "ConsortBreakthrough:" + state.Id))
            {
                return false;
            }

            int oldStar = state.StarLevel;
            state.StarLevel += 1;
            state.Charm += cfg.ConsortCharmBonusPerStar;

            BigNumber newPower = _retainers.GetTotalCombatPower();
            _ctx.Events.RaiseConsortBreakthrough(new CharacterBreakthroughEventArgs
            {
                CharacterId = state.Id,
                IsConsort = true,
                OldStarLevel = oldStar,
                NewStarLevel = state.StarLevel,
                ShardsSpent = cost,
                NewCombatPower = newPower
            });
            _ctx.Events.RaiseConsortUpdated(new ConsortUpdatedEventArgs
            {
                ConsortId = state.Id,
                NewlyUnlocked = false,
                Intimacy = state.Intimacy,
                Charm = state.Charm,
                IntimacyDelta = 0,
                CharmDelta = cfg.ConsortCharmBonusPerStar
            });
            _ctx.Events.RaiseCombatPowerChanged(newPower);
            return true;
        }

        public bool CanUnlockConsortFromShards(string consortId)
        {
            if (string.IsNullOrEmpty(consortId) || _ctx.State.Consorts.ContainsKey(consortId)) return false;
            if (!_ctx.Config.Consorts.TryGetValue(consortId, out ConsortConfig cfg)) return false;
            int cost = _ctx.Config.LevelCurves.StarBreakthrough.GetUnlockShardCost(cfg.Rarity);
            return _ctx.State.GetItemCount(PlayerState.GetShardItemId(cfg.Id)) >= cost;
        }

        public bool UnlockConsortFromShards(string consortId)
        {
            if (!CanUnlockConsortFromShards(consortId)) return false;
            ConsortConfig cfg = _ctx.Config.Consorts[consortId];
            int cost = _ctx.Config.LevelCurves.StarBreakthrough.GetUnlockShardCost(cfg.Rarity);
            if (!_ctx.TrySpendItem(PlayerState.GetShardItemId(cfg.Id), cost, "RecruitFromShards:" + cfg.Id))
            {
                return false;
            }
            return UnlockConsort(cfg.Id, "ShardRecruit");
        }

        public VisitResult PerformVisit()
        {
            ConsortSettingsConfig cfg = _ctx.Config.Settings.Consort;
            long now = _ctx.Time.GetCurrentUnixTimeSeconds();

            if (!_ctx.State.VisitStamina.TryConsume(now, cfg.MaxVisitStamina, cfg.VisitStaminaRechargeSeconds))
            {
                return new VisitResult
                {
                    Success = false,
                    RemainingStamina = _ctx.State.VisitStamina.CurrentCharges,
                    FailureReason = "Insufficient Visit Stamina."
                };
            }

            VisitDropEntryConfig entry = RollWeightedVisitDrop();
            if (entry == null)
            {
                return new VisitResult
                {
                    Success = false,
                    RemainingStamina = _ctx.State.VisitStamina.CurrentCharges,
                    FailureReason = "Visit drop table is empty."
                };
            }

            var result = new VisitResult
            {
                Success = true,
                DropId = entry.Id,
                Description = entry.Description,
                RewardType = entry.RewardType,
                RemainingStamina = _ctx.State.VisitStamina.CurrentCharges
            };

            string rewardSummary = ApplyVisitDrop(entry, result);

            _ctx.Events.RaiseVisitCompleted(new VisitCompletedEventArgs
            {
                DropId = entry.Id,
                Description = entry.Description,
                RewardSummary = rewardSummary,
                RemainingStamina = result.RemainingStamina
            });

            return result;
        }

        public SummonResult RandomSummon()
        {
            ConsortSettingsConfig cfg = _ctx.Config.Settings.Consort;
            long now = _ctx.Time.GetCurrentUnixTimeSeconds();

            if (_ctx.State.Consorts.Count == 0)
            {
                return new SummonResult
                {
                    Success = false,
                    RemainingEnergy = GetAvailableSummonEnergy(),
                    FailureReason = "No Consorts owned to summon."
                };
            }

            if (!_ctx.State.SummonEnergy.TryConsume(now, cfg.MaxSummonEnergy, cfg.SummonEnergyRechargeSeconds))
            {
                return new SummonResult
                {
                    Success = false,
                    RemainingEnergy = _ctx.State.SummonEnergy.CurrentCharges,
                    FailureReason = "Insufficient Summon Energy."
                };
            }

            List<ConsortState> owned = _ctx.State.Consorts.Values.OrderBy(c => c.Id, StringComparer.OrdinalIgnoreCase).ToList();
            ConsortState consort = owned[_ctx.Random.NextInt(0, owned.Count)];

            double xpGain = cfg.SummonBaseIntimacyXp + (consort.Charm * cfg.SummonCharmXpMultiplier);
            consort.IntimacyXp += xpGain;

            int levelsGained = 0;
            double xpThreshold = System.Math.Max(1.0, cfg.IntimacyXpPerLevel);
            while (consort.IntimacyXp >= xpThreshold)
            {
                consort.IntimacyXp -= xpThreshold;
                consort.Intimacy += 1;
                levelsGained += 1;
            }

            if (levelsGained > 0)
            {
                _ctx.Events.RaiseConsortUpdated(new ConsortUpdatedEventArgs
                {
                    ConsortId = consort.Id,
                    NewlyUnlocked = false,
                    Intimacy = consort.Intimacy,
                    Charm = consort.Charm,
                    IntimacyDelta = levelsGained,
                    CharmDelta = 0
                });
                _ctx.Events.RaiseCombatPowerChanged(_retainers.GetTotalCombatPower());
            }

            double birthChance = System.Math.Min(
                cfg.MaxHeirBirthChance,
                cfg.BaseHeirBirthChance + (consort.Intimacy * cfg.HeirBirthChancePerIntimacy));

            HeirState newborn = null;
            if (_heirs.CanAddActiveHeir() && _ctx.Random.NextDouble() < birthChance)
            {
                newborn = _heirs.CreateHeir(consort.Id);
            }

            return new SummonResult
            {
                Success = true,
                ConsortId = consort.Id,
                IntimacyXpGained = xpGain,
                IntimacyLevelsGained = levelsGained,
                HeirBorn = newborn != null,
                NewbornHeir = newborn,
                RemainingEnergy = _ctx.State.SummonEnergy.CurrentCharges
            };
        }

        private VisitDropEntryConfig RollWeightedVisitDrop()
        {
            IReadOnlyList<VisitDropEntryConfig> table = _ctx.Config.VisitDropTable;
            if (table == null || table.Count == 0) return null;

            double totalWeight = 0.0;
            for (int i = 0; i < table.Count; i++)
            {
                totalWeight += table[i].Weight;
            }

            double roll = _ctx.Random.NextDouble() * totalWeight;
            double cumulative = 0.0;
            for (int i = 0; i < table.Count; i++)
            {
                cumulative += table[i].Weight;
                if (roll <= cumulative)
                {
                    return table[i];
                }
            }

            return table[table.Count - 1];
        }

        private string ApplyVisitDrop(VisitDropEntryConfig entry, VisitResult result)
        {
            switch (entry.RewardType)
            {
                case "UnlockOrBoostConsort":
                    return HandleUnlockOrBoostConsort(entry, result);

                case "RandomConsortIntimacy":
                    return HandleRandomConsortStat(entry, isIntimacy: true, result);

                case "RandomConsortCharm":
                    return HandleRandomConsortStat(entry, isIntimacy: false, result);

                case "RandomOwnedConsortShards":
                    return HandleRandomConsortShards(entry, result);

                case "Resource":
                    return HandleResourceDrop(entry, result);

                default:
                    return "No reward applied.";
            }
        }

        private string HandleUnlockOrBoostConsort(VisitDropEntryConfig entry, VisitResult result)
        {
            if (string.IsNullOrEmpty(entry.TargetConsortId) ||
                !_ctx.Config.Consorts.TryGetValue(entry.TargetConsortId, out ConsortConfig consortCfg))
            {
                return "Unknown Consort target.";
            }

            result.ConsortId = consortCfg.Id;

            if (!_ctx.State.Consorts.TryGetValue(consortCfg.Id, out ConsortState existing))
            {
                var newState = new ConsortState
                {
                    Id = consortCfg.Id,
                    Intimacy = consortCfg.BaseIntimacy,
                    Charm = consortCfg.BaseCharm,
                    IntimacyXp = 0
                };
                _ctx.State.Consorts[consortCfg.Id] = newState;
                result.ConsortUnlocked = true;

                var args = new ConsortUpdatedEventArgs
                {
                    ConsortId = consortCfg.Id,
                    NewlyUnlocked = true,
                    Intimacy = newState.Intimacy,
                    Charm = newState.Charm,
                    IntimacyDelta = newState.Intimacy,
                    CharmDelta = newState.Charm
                };
                _ctx.Events.RaiseConsortUnlocked(args);
                _ctx.Events.RaiseConsortUpdated(args);
                _ctx.Events.RaiseCombatPowerChanged(_retainers.GetTotalCombatPower());
                return $"Unlocked Consort {consortCfg.Name}!";
            }

            int intimacyGain = System.Math.Max(0, entry.FallbackIntimacyGain);
            int charmGain = System.Math.Max(0, entry.FallbackCharmGain);
            existing.Intimacy += intimacyGain;
            existing.Charm += charmGain;

            result.IntimacyGained = intimacyGain;
            result.CharmGained = charmGain;

            _ctx.Events.RaiseConsortUpdated(new ConsortUpdatedEventArgs
            {
                ConsortId = existing.Id,
                NewlyUnlocked = false,
                Intimacy = existing.Intimacy,
                Charm = existing.Charm,
                IntimacyDelta = intimacyGain,
                CharmDelta = charmGain
            });

            if (intimacyGain > 0)
            {
                _ctx.Events.RaiseCombatPowerChanged(_retainers.GetTotalCombatPower());
            }

            return $"Boosted {consortCfg.Name}: +{intimacyGain} Intimacy, +{charmGain} Charm.";
        }

        private string HandleRandomConsortStat(VisitDropEntryConfig entry, bool isIntimacy, VisitResult result)
        {
            if (_ctx.State.Consorts.Count == 0)
            {
                return "No Consorts owned to receive boost.";
            }

            List<ConsortState> owned = _ctx.State.Consorts.Values.OrderBy(c => c.Id, StringComparer.OrdinalIgnoreCase).ToList();
            ConsortState consort = owned[_ctx.Random.NextInt(0, owned.Count)];
            int gain = System.Math.Max(1, (int)System.Math.Round(entry.Amount.ToDouble()));

            result.ConsortId = consort.Id;
            if (isIntimacy)
            {
                consort.Intimacy += gain;
                result.IntimacyGained = gain;
            }
            else
            {
                consort.Charm += gain;
                result.CharmGained = gain;
            }

            _ctx.Events.RaiseConsortUpdated(new ConsortUpdatedEventArgs
            {
                ConsortId = consort.Id,
                NewlyUnlocked = false,
                Intimacy = consort.Intimacy,
                Charm = consort.Charm,
                IntimacyDelta = isIntimacy ? gain : 0,
                CharmDelta = isIntimacy ? 0 : gain
            });

            if (isIntimacy)
            {
                _ctx.Events.RaiseCombatPowerChanged(_retainers.GetTotalCombatPower());
            }

            string statName = isIntimacy ? "Intimacy" : "Charm";
            return $"Increased {consort.Id} {statName} by +{gain}.";
        }

        private string HandleRandomConsortShards(VisitDropEntryConfig entry, VisitResult result)
        {
            if (_ctx.State.Consorts.Count == 0)
            {
                return "No Consorts owned to receive keepsake shards.";
            }

            List<ConsortState> owned = _ctx.State.Consorts.Values.OrderBy(c => c.Id, StringComparer.OrdinalIgnoreCase).ToList();
            ConsortState consort = owned[_ctx.Random.NextInt(0, owned.Count)];
            long amount = System.Math.Max(1, (long)System.Math.Round(entry.Amount.ToDouble()));
            string shardId = PlayerState.GetShardItemId(consort.Id);

            _ctx.AddItem(shardId, amount, "ConsortVisit:" + entry.Id);
            result.ConsortId = consort.Id;
            result.ShardsGained = amount;
            return $"Received +{amount} shards for {consort.Id}.";
        }

        private string HandleResourceDrop(VisitDropEntryConfig entry, VisitResult result)
        {
            if (!Enum.TryParse(entry.CurrencyType, true, out CurrencyType currency))
            {
                return "Invalid currency type in visit drop.";
            }

            BigNumber amount = entry.Amount;
            _ctx.AddCurrency(currency, amount, "ConsortVisit:" + entry.Id);

            result.CurrencyAwarded = currency;
            result.CurrencyAmount = amount;
            return $"Received {amount} {currency}.";
        }
    }
}
