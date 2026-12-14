using System;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;

namespace GameEngine.Core.Managers
{
    public sealed class CampaignBattleResult
    {
        public bool Victory { get; set; }
        public int StageId { get; set; }
        public string StageName { get; set; }
        public BigNumber EnemyHp { get; set; }
        public BigNumber PlayerTotalForce { get; set; }
        public BigNumber RequiredSoldiers { get; set; }
        public BigNumber SoldiersLost { get; set; }
        public BigNumber RemainingSoldiers { get; set; }
        public BigNumber RewardSilver { get; set; }
        public BigNumber RewardGrain { get; set; }
        public BigNumber RewardPrestige { get; set; }
        public BigNumber RewardGems { get; set; }
        public string UnlockedRetainerId { get; set; }
        public string FailureReason { get; set; }
    }

    /// <summary>
    /// Resolves turn-based campaign battles using: SoldiersLost = EnemyHP / PlayerTotalForce.
    /// Deducts soldiers, advances stage, and grants rewards if PlayerSoldiers >= SoldiersLost.
    /// </summary>
    public sealed class CampaignManager
    {
        private readonly SimulationContext _ctx;
        private readonly RetainerManager _retainers;

        public CampaignManager(SimulationContext context, RetainerManager retainerManager)
        {
            _ctx = context ?? throw new ArgumentNullException(nameof(context));
            _retainers = retainerManager ?? throw new ArgumentNullException(nameof(retainerManager));
        }

        public CampaignStageConfig GetCurrentStageConfig()
        {
            if (_ctx.Config.CampaignStages.TryGetValue(_ctx.State.CampaignStage, out CampaignStageConfig stage))
            {
                return stage;
            }
            return null;
        }

        public bool HasMoreStages => GetCurrentStageConfig() != null;

        public BigNumber EstimateSoldiersRequired(int stageId)
        {
            if (!_ctx.Config.CampaignStages.TryGetValue(stageId, out CampaignStageConfig stage))
            {
                return BigNumber.Zero;
            }

            BigNumber totalForce = _retainers.GetTotalPlayerAttributes().Force;
            if (totalForce <= BigNumber.Zero)
            {
                return new BigNumber(double.MaxValue);
            }

            return CalculateSoldiersLost(stage.EnemyHp, totalForce);
        }

        public static BigNumber CalculateSoldiersLost(BigNumber enemyHp, BigNumber playerTotalForce)
        {
            if (enemyHp <= BigNumber.Zero) return BigNumber.Zero;
            if (playerTotalForce <= BigNumber.Zero) throw new InvalidOperationException("Player total Force must be positive.");
            return BigNumber.Ceiling(enemyHp / playerTotalForce);
        }

        public CampaignBattleResult ChallengeCurrentStage()
        {
            CampaignStageConfig stage = GetCurrentStageConfig();
            if (stage == null)
            {
                return new CampaignBattleResult
                {
                    Victory = false,
                    StageId = _ctx.State.CampaignStage,
                    RemainingSoldiers = _ctx.State.Soldiers,
                    FailureReason = "All configured campaign stages have been cleared."
                };
            }

            BigNumber playerTotalForce = _retainers.GetTotalPlayerAttributes().Force;
            if (playerTotalForce <= BigNumber.Zero)
            {
                return new CampaignBattleResult
                {
                    Victory = false,
                    StageId = stage.StageId,
                    StageName = stage.Name,
                    EnemyHp = stage.EnemyHp,
                    PlayerTotalForce = BigNumber.Zero,
                    RemainingSoldiers = _ctx.State.Soldiers,
                    FailureReason = "Player has no Force."
                };
            }

            BigNumber requiredSoldiers = CalculateSoldiersLost(stage.EnemyHp, playerTotalForce);

            if (_ctx.State.Soldiers >= requiredSoldiers)
            {
                _ctx.TrySpendCurrency(CurrencyType.Soldiers, requiredSoldiers, "CampaignStage:" + stage.StageId);

                if (stage.StageId > _ctx.State.HighestClearedStage)
                {
                    _ctx.State.HighestClearedStage = stage.StageId;
                }
                _ctx.State.CampaignStage = stage.StageId + 1;

                if (stage.RewardSilver > BigNumber.Zero)
                {
                    _ctx.AddCurrency(CurrencyType.Silver, stage.RewardSilver, "CampaignReward:" + stage.StageId);
                }
                if (stage.RewardGrain > BigNumber.Zero)
                {
                    _ctx.AddCurrency(CurrencyType.Grain, stage.RewardGrain, "CampaignReward:" + stage.StageId);
                }
                if (stage.RewardGems > BigNumber.Zero)
                {
                    _ctx.AddCurrency(CurrencyType.Gems, stage.RewardGems, "CampaignReward:" + stage.StageId);
                }
                if (stage.RewardPrestige > BigNumber.Zero)
                {
                    _ctx.AddPrestige(stage.RewardPrestige);
                }

                string unlockedRetainer = null;
                if (!string.IsNullOrEmpty(stage.UnlockRetainerId))
                {
                    if (_retainers.UnlockRetainer(stage.UnlockRetainerId, "CampaignStage:" + stage.StageId))
                    {
                        unlockedRetainer = stage.UnlockRetainerId;
                    }
                }

                var args = new CampaignBattleEventArgs
                {
                    StageId = stage.StageId,
                    StageName = stage.Name,
                    Victory = true,
                    RequiredSoldiers = requiredSoldiers,
                    SoldiersLost = requiredSoldiers,
                    RewardSilver = stage.RewardSilver,
                    RewardGrain = stage.RewardGrain,
                    RewardPrestige = stage.RewardPrestige,
                    RewardGems = stage.RewardGems,
                    UnlockedRetainerId = unlockedRetainer
                };
                _ctx.Events.RaiseCampaignStageCompleted(args);

                return new CampaignBattleResult
                {
                    Victory = true,
                    StageId = stage.StageId,
                    StageName = stage.Name,
                    EnemyHp = stage.EnemyHp,
                    PlayerTotalForce = playerTotalForce,
                    RequiredSoldiers = requiredSoldiers,
                    SoldiersLost = requiredSoldiers,
                    RemainingSoldiers = _ctx.State.Soldiers,
                    RewardSilver = stage.RewardSilver,
                    RewardGrain = stage.RewardGrain,
                    RewardPrestige = stage.RewardPrestige,
                    RewardGems = stage.RewardGems,
                    UnlockedRetainerId = unlockedRetainer
                };
            }

            // Defeat: insufficient soldiers
            BigNumber defeatLoss = BigNumber.Zero;
            double lossRatio = _ctx.Config.Settings.Campaign.DefeatSoldierLossRatio;
            if (lossRatio > 0 && _ctx.State.Soldiers > BigNumber.Zero)
            {
                defeatLoss = BigNumber.Min(_ctx.State.Soldiers, BigNumber.Floor(_ctx.State.Soldiers * new BigNumber(lossRatio)));
                if (defeatLoss > BigNumber.Zero)
                {
                    _ctx.TrySpendCurrency(CurrencyType.Soldiers, defeatLoss, "CampaignDefeat:" + stage.StageId);
                }
            }

            _ctx.Events.RaiseCampaignStageFailed(new CampaignBattleEventArgs
            {
                StageId = stage.StageId,
                StageName = stage.Name,
                Victory = false,
                RequiredSoldiers = requiredSoldiers,
                SoldiersLost = defeatLoss
            });

            return new CampaignBattleResult
            {
                Victory = false,
                StageId = stage.StageId,
                StageName = stage.Name,
                EnemyHp = stage.EnemyHp,
                PlayerTotalForce = playerTotalForce,
                RequiredSoldiers = requiredSoldiers,
                SoldiersLost = defeatLoss,
                RemainingSoldiers = _ctx.State.Soldiers,
                FailureReason = $"Insufficient Soldiers. Required: {requiredSoldiers}, Available: {_ctx.State.Soldiers}."
            };
        }
    }
}
