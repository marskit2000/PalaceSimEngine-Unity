using System;
using System.Collections.Generic;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;

namespace GameEngine.Core.Managers
{
    /// <summary>
    /// Manages retainer progression, stat calculations, consort buff aggregation, and total Combat Power.
    /// Stat formula: Attribute = (BaseStat * Level * AptitudeMultiplier) + FlatBonuses + ConsortBuffs
    /// </summary>
    public sealed class RetainerManager
    {
        private readonly SimulationContext _ctx;

        public RetainerManager(SimulationContext context)
        {
            _ctx = context ?? throw new ArgumentNullException(nameof(context));
        }

        public bool UnlockRetainer(string retainerId, string reason = "Unlock")
        {
            if (string.IsNullOrEmpty(retainerId)) return false;
            if (!_ctx.Config.Retainers.TryGetValue(retainerId, out RetainerConfig cfg)) return false;
            if (_ctx.State.Retainers.ContainsKey(cfg.Id)) return false;

            _ctx.State.Retainers[cfg.Id] = new RetainerState
            {
                Id = cfg.Id,
                Level = 1,
                Aptitude = cfg.BaseAptitude,
                SkillLevel = 0,
                SkillXp = 0,
                AptitudeXp = 0,
                FlatBonuses = new Attributes()
            };

            _ctx.Events.RaiseRetainerUnlocked(new RetainerUnlockedEventArgs
            {
                RetainerId = cfg.Id,
                Reason = reason
            });
            _ctx.Events.RaiseCombatPowerChanged(GetTotalCombatPower());
            return true;
        }

        public double GetAptitudeMultiplier(int aptitude)
        {
            return aptitude * _ctx.Config.LevelCurves.RetainerStatFormulas.AptitudeMultiplierPerPoint;
        }

        /// <summary>
        /// Computes total percentage stat boost (e.g., 0.15 = +15%) granted to a retainer from all linked owned Consorts.
        /// </summary>
        public double GetConsortBuffPercent(string retainerId)
        {
            double totalPercent = 0.0;
            foreach (ConsortState consortState in _ctx.State.Consorts.Values)
            {
                if (!_ctx.Config.Consorts.TryGetValue(consortState.Id, out ConsortConfig consortCfg))
                {
                    continue;
                }

                if (consortCfg.LinkedRetainerIds == null) continue;

                bool linked = false;
                for (int i = 0; i < consortCfg.LinkedRetainerIds.Count; i++)
                {
                    if (string.Equals(consortCfg.LinkedRetainerIds[i], retainerId, StringComparison.OrdinalIgnoreCase))
                    {
                        linked = true;
                        break;
                    }
                }

                if (!linked) continue;

                double starBonus = consortState.StarLevel * _ctx.Config.LevelCurves.StarBreakthrough.ConsortBuffPercentBonusPerStar;
                double buff = consortCfg.BaseBuffPercent + (consortState.Intimacy * consortCfg.BuffPercentPerIntimacy) + starBonus;
                double cap = consortCfg.MaxBuffPercent > 0 ? consortCfg.MaxBuffPercent + starBonus : double.MaxValue;
                if (buff > cap)
                {
                    buff = cap;
                }
                totalPercent += buff;
            }

            return totalPercent;
        }

        public Attributes CalculateRetainerAttributes(string retainerId)
        {
            if (!_ctx.State.Retainers.TryGetValue(retainerId, out RetainerState state))
            {
                return new Attributes();
            }

            if (!_ctx.Config.Retainers.TryGetValue(state.Id, out RetainerConfig cfg))
            {
                return new Attributes();
            }

            double aptitudeMult = GetAptitudeMultiplier(state.Aptitude);
            BigNumber levelAndApt = new BigNumber(state.Level * aptitudeMult);
            double consortBuffPct = GetConsortBuffPercent(state.Id);
            double starBuffPct = state.StarLevel * _ctx.Config.LevelCurves.StarBreakthrough.RetainerStatPercentPerStar;
            BigNumber totalPctBuff = new BigNumber(consortBuffPct + starBuffPct);

            BigNumber force = CalculateSingleAttribute(cfg.BaseForce, levelAndApt, state.FlatBonuses.Force, totalPctBuff);
            BigNumber intelligence = CalculateSingleAttribute(cfg.BaseIntelligence, levelAndApt, state.FlatBonuses.Intelligence, totalPctBuff);
            BigNumber politics = CalculateSingleAttribute(cfg.BasePolitics, levelAndApt, state.FlatBonuses.Politics, totalPctBuff);
            BigNumber charisma = CalculateSingleAttribute(cfg.BaseCharisma, levelAndApt, state.FlatBonuses.Charisma, totalPctBuff);

            return new Attributes(force, intelligence, politics, charisma);
        }

        private static BigNumber CalculateSingleAttribute(
            BigNumber baseStat,
            BigNumber levelAndAptitude,
            BigNumber flatBonus,
            BigNumber consortBuffPercent)
        {
            // Formula: Attribute = (BaseStat * Level * AptitudeMultiplier) + FlatBonuses + ConsortBuffs
            BigNumber core = baseStat * levelAndAptitude;
            BigNumber consortBuff = core * consortBuffPercent;
            return core + flatBonus + consortBuff;
        }

        public BigNumber CalculateRetainerPower(string retainerId)
        {
            return CalculateRetainerAttributes(retainerId).Total;
        }

        /// <summary>
        /// Sum of all owned Retainers' attributes plus permanent Heir bonuses.
        /// </summary>
        public Attributes GetTotalPlayerAttributes()
        {
            var total = new Attributes();
            foreach (string retainerId in _ctx.State.Retainers.Keys)
            {
                total.Add(CalculateRetainerAttributes(retainerId));
            }
            total.Add(_ctx.State.PermanentHeirBonuses);
            return total;
        }

        /// <summary>
        /// Total Combat Power = Sum of all 4 attributes across all owned Retainers + Heir bonuses.
        /// </summary>
        public BigNumber GetTotalCombatPower()
        {
            return GetTotalPlayerAttributes().Total;
        }

        public BigNumber GetLevelUpCost(string retainerId)
        {
            if (!_ctx.State.Retainers.TryGetValue(retainerId, out RetainerState state))
            {
                return BigNumber.Zero;
            }

            return GetLevelUpCostForLevel(state.Level);
        }

        public BigNumber GetLevelUpCostForLevel(int currentLevel)
        {
            RetainerLevelCostCurve curve = _ctx.Config.LevelCurves.RetainerLevelCost;
            BigNumber growth = BigNumber.Pow(new BigNumber(curve.GrowthMultiplier), System.Math.Max(0, currentLevel - 1));
            BigNumber raw = (curve.BaseCost * growth) + (curve.LinearOffset * new BigNumber(currentLevel));
            return BigNumber.Ceiling(raw);
        }

        public int GetMaxLevelForRetainer(string retainerId)
        {
            int rankCap = _ctx.GetMaxRetainerLevel();
            if (_ctx.State.Retainers.TryGetValue(retainerId, out RetainerState state))
            {
                return rankCap + (state.StarLevel * _ctx.Config.LevelCurves.StarBreakthrough.RetainerMaxLevelBonusPerStar);
            }
            return rankCap;
        }

        public bool CanLevelUp(string retainerId)
        {
            if (!_ctx.State.Retainers.TryGetValue(retainerId, out RetainerState state)) return false;
            if (state.Level >= GetMaxLevelForRetainer(retainerId)) return false;
            BigNumber cost = GetLevelUpCostForLevel(state.Level);
            return _ctx.State.Silver >= cost;
        }

        public bool LevelUpRetainer(string retainerId)
        {
            if (!_ctx.State.Retainers.TryGetValue(retainerId, out RetainerState state)) return false;
            if (state.Level >= GetMaxLevelForRetainer(retainerId)) return false;

            BigNumber cost = GetLevelUpCostForLevel(state.Level);
            if (!_ctx.TrySpendCurrency(CurrencyType.Silver, cost, "RetainerLevelUp:" + state.Id))
            {
                return false;
            }

            int oldLevel = state.Level;
            state.Level += 1;

            BigNumber newCombatPower = GetTotalCombatPower();
            _ctx.Events.RaiseRetainerLeveledUp(new RetainerLeveledUpEventArgs
            {
                RetainerId = state.Id,
                OldLevel = oldLevel,
                NewLevel = state.Level,
                SilverSpent = cost,
                NewCombatPower = newCombatPower
            });
            _ctx.Events.RaiseCombatPowerChanged(newCombatPower);
            return true;
        }

        public string GetStrongestRetainerId()
        {
            string bestId = null;
            BigNumber bestPower = new BigNumber(-1);

            foreach (string id in _ctx.State.Retainers.Keys)
            {
                BigNumber power = CalculateRetainerPower(id);
                if (power > bestPower)
                {
                    bestPower = power;
                    bestId = id;
                }
            }

            return bestId;
        }

        public double GetRequiredAptitudeXp(int currentAptitude)
        {
            RetainerStatFormulasConfig formulas = _ctx.Config.LevelCurves.RetainerStatFormulas;
            int step = System.Math.Max(0, currentAptitude - 1);
            return formulas.BaseAptitudeXpCost * System.Math.Pow(formulas.AptitudeXpGrowth, step * 0.25);
        }

        public double GetRequiredSkillXp(int currentSkillLevel)
        {
            RetainerStatFormulasConfig formulas = _ctx.Config.LevelCurves.RetainerStatFormulas;
            return formulas.BaseSkillXpCost * System.Math.Pow(formulas.SkillXpGrowth, System.Math.Max(0, currentSkillLevel));
        }

        /// <summary>
        /// Grants SkillXP and AptitudeXP (e.g., from Academy completion) and automatically converts thresholds into upgrades.
        /// </summary>
        public void GrantTrainingXp(string retainerId, double skillXp, double aptitudeXp)
        {
            if (!_ctx.State.Retainers.TryGetValue(retainerId, out RetainerState state)) return;

            state.SkillXp += System.Math.Max(0, skillXp);
            state.AptitudeXp += System.Math.Max(0, aptitudeXp);

            int aptitudeGained = 0;
            while (true)
            {
                double reqApt = GetRequiredAptitudeXp(state.Aptitude);
                if (state.AptitudeXp < reqApt) break;
                state.AptitudeXp -= reqApt;
                state.Aptitude += 1;
                aptitudeGained += 1;
            }

            int skillGained = 0;
            BigNumber flatPerSkill = _ctx.Config.LevelCurves.RetainerStatFormulas.FlatBonusPerSkillLevel;
            while (true)
            {
                double reqSkill = GetRequiredSkillXp(state.SkillLevel);
                if (state.SkillXp < reqSkill) break;
                state.SkillXp -= reqSkill;
                state.SkillLevel += 1;
                state.FlatBonuses.AddAll(flatPerSkill);
                skillGained += 1;
            }

            _ctx.Events.RaiseRetainerTrainingGained(new RetainerTrainingGainedEventArgs
            {
                RetainerId = state.Id,
                SkillXpGained = skillXp,
                AptitudeXpGained = aptitudeXp,
                AptitudeLevelsGained = aptitudeGained,
                SkillLevelsGained = skillGained
            });

            if (aptitudeGained > 0 || skillGained > 0)
            {
                _ctx.Events.RaiseCombatPowerChanged(GetTotalCombatPower());
            }
        }

        public int GetBreakthroughShardCost(string retainerId)
        {
            if (!_ctx.State.Retainers.TryGetValue(retainerId, out RetainerState state)) return 0;
            return _ctx.Config.LevelCurves.StarBreakthrough.GetShardCostForNextStar(state.StarLevel);
        }

        public bool CanBreakthroughRetainer(string retainerId)
        {
            if (!_ctx.State.Retainers.TryGetValue(retainerId, out RetainerState state)) return false;
            StarBreakthroughConfig cfg = _ctx.Config.LevelCurves.StarBreakthrough;
            if (state.StarLevel >= cfg.MaxStarLevel) return false;
            int cost = cfg.GetShardCostForNextStar(state.StarLevel);
            return _ctx.State.GetItemCount(PlayerState.GetShardItemId(state.Id)) >= cost;
        }

        public bool BreakthroughRetainer(string retainerId)
        {
            if (!CanBreakthroughRetainer(retainerId)) return false;

            RetainerState state = _ctx.State.Retainers[retainerId];
            StarBreakthroughConfig cfg = _ctx.Config.LevelCurves.StarBreakthrough;
            int cost = cfg.GetShardCostForNextStar(state.StarLevel);
            string shardId = PlayerState.GetShardItemId(state.Id);

            if (!_ctx.TrySpendItem(shardId, cost, "RetainerBreakthrough:" + state.Id))
            {
                return false;
            }

            int oldStar = state.StarLevel;
            state.StarLevel += 1;
            state.Aptitude += cfg.RetainerAptitudeBonusPerStar;

            BigNumber newPower = GetTotalCombatPower();
            _ctx.Events.RaiseRetainerBreakthrough(new CharacterBreakthroughEventArgs
            {
                CharacterId = state.Id,
                IsConsort = false,
                OldStarLevel = oldStar,
                NewStarLevel = state.StarLevel,
                ShardsSpent = cost,
                NewCombatPower = newPower
            });
            _ctx.Events.RaiseCombatPowerChanged(newPower);
            return true;
        }

        public bool CanUnlockRetainerFromShards(string retainerId)
        {
            if (string.IsNullOrEmpty(retainerId) || _ctx.State.Retainers.ContainsKey(retainerId)) return false;
            if (!_ctx.Config.Retainers.TryGetValue(retainerId, out RetainerConfig cfg)) return false;
            int cost = _ctx.Config.LevelCurves.StarBreakthrough.GetUnlockShardCost(cfg.Rarity);
            return _ctx.State.GetItemCount(PlayerState.GetShardItemId(cfg.Id)) >= cost;
        }

        public bool UnlockRetainerFromShards(string retainerId)
        {
            if (!CanUnlockRetainerFromShards(retainerId)) return false;
            RetainerConfig cfg = _ctx.Config.Retainers[retainerId];
            int cost = _ctx.Config.LevelCurves.StarBreakthrough.GetUnlockShardCost(cfg.Rarity);
            if (!_ctx.TrySpendItem(PlayerState.GetShardItemId(cfg.Id), cost, "RecruitFromShards:" + cfg.Id))
            {
                return false;
            }
            return UnlockRetainer(cfg.Id, "ShardRecruit");
        }
    }
}
