using System;
using System.Collections.Generic;
using GameEngine.Core.Config;
using GameEngine.Core.Math;
using GameEngine.Core.State;

namespace GameEngine.Core.Events
{
    public sealed class CurrencyChangedEventArgs
    {
        public CurrencyType Currency { get; set; }
        public BigNumber OldAmount { get; set; }
        public BigNumber NewAmount { get; set; }
        public BigNumber Delta { get; set; }
        public string Reason { get; set; }
    }

    public sealed class RetainerLeveledUpEventArgs
    {
        public string RetainerId { get; set; }
        public int OldLevel { get; set; }
        public int NewLevel { get; set; }
        public BigNumber SilverSpent { get; set; }
        public BigNumber NewCombatPower { get; set; }
    }

    public sealed class RetainerUnlockedEventArgs
    {
        public string RetainerId { get; set; }
        public string Reason { get; set; }
    }

    public sealed class RetainerTrainingGainedEventArgs
    {
        public string RetainerId { get; set; }
        public double SkillXpGained { get; set; }
        public double AptitudeXpGained { get; set; }
        public int AptitudeLevelsGained { get; set; }
        public int SkillLevelsGained { get; set; }
    }

    public sealed class LevyCollectedEventArgs
    {
        public LevyType LevyType { get; set; }
        public BigNumber AmountCollected { get; set; }
        public BigNumber GrainConsumed { get; set; }
        public int RemainingCharges { get; set; }
    }

    public sealed class CampaignBattleEventArgs
    {
        public int StageId { get; set; }
        public string StageName { get; set; }
        public bool Victory { get; set; }
        public BigNumber RequiredSoldiers { get; set; }
        public BigNumber SoldiersLost { get; set; }
        public BigNumber RewardSilver { get; set; }
        public BigNumber RewardGrain { get; set; }
        public BigNumber RewardPrestige { get; set; }
        public BigNumber RewardGems { get; set; }
        public string UnlockedRetainerId { get; set; }
    }

    public sealed class OfficialRankChangedEventArgs
    {
        public int OldRank { get; set; }
        public int NewRank { get; set; }
        public string NewTitle { get; set; }
    }

    public sealed class ConsortUpdatedEventArgs
    {
        public string ConsortId { get; set; }
        public bool NewlyUnlocked { get; set; }
        public int Intimacy { get; set; }
        public int Charm { get; set; }
        public int IntimacyDelta { get; set; }
        public int CharmDelta { get; set; }
    }

    public sealed class VisitCompletedEventArgs
    {
        public string DropId { get; set; }
        public string Description { get; set; }
        public string RewardSummary { get; set; }
        public int RemainingStamina { get; set; }
    }

    public sealed class HeirBornEventArgs
    {
        public string HeirId { get; set; }
        public string Name { get; set; }
        public string MotherConsortId { get; set; }
    }

    public sealed class HeirNurturedEventArgs
    {
        public string HeirId { get; set; }
        public double CurrentXp { get; set; }
        public double RequiredXp { get; set; }
        public bool ReachedAdulthood { get; set; }
    }

    public sealed class HeirGraduatedEventArgs
    {
        public string HeirId { get; set; }
        public string Name { get; set; }
        public Attributes PermanentBonus { get; set; }
    }

    public sealed class AcademySlotEventArgs
    {
        public int SlotIndex { get; set; }
        public string RetainerId { get; set; }
        public long StartUnixTime { get; set; }
        public long EndUnixTime { get; set; }
        public double SkillXpAwarded { get; set; }
        public double AptitudeXpAwarded { get; set; }
    }

    public sealed class InventoryChangedEventArgs
    {
        public string ItemId { get; set; }
        public long OldCount { get; set; }
        public long NewCount { get; set; }
        public long Delta { get; set; }
        public string Reason { get; set; }
    }

    public sealed class GachaPullItemResult
    {
        public string EntryId { get; set; }
        public GachaRarity Rarity { get; set; }
        public string RewardType { get; set; }
        public string TargetId { get; set; }
        public string DisplayName { get; set; }
        public bool IsNew { get; set; }
        public bool IsDuplicate { get; set; }
        public bool IsFeatured { get; set; }
        public bool TriggeredPity { get; set; }
        public bool IsBonusPull { get; set; }
        public string ShardItemId { get; set; }
        public long ShardsAwarded { get; set; }
        public CurrencyType? CurrencyAwarded { get; set; }
        public BigNumber CurrencyAmount { get; set; }
    }

    public sealed class GachaPulledEventArgs
    {
        public string BannerId { get; set; }
        public string BannerName { get; set; }
        public int PullCount { get; set; }
        public int BonusPullCount { get; set; }
        public string TicketItemId { get; set; }
        public long TicketsSpent { get; set; }
        public BigNumber GemsSpent { get; set; }
        public bool WasFreePull { get; set; }
        public List<GachaPullItemResult> Results { get; set; } = new List<GachaPullItemResult>();
    }

    public sealed class CharacterBreakthroughEventArgs
    {
        public string CharacterId { get; set; }
        public bool IsConsort { get; set; }
        public int OldStarLevel { get; set; }
        public int NewStarLevel { get; set; }
        public long ShardsSpent { get; set; }
        public BigNumber NewCombatPower { get; set; }
    }

    public sealed class OfflineProgressReport
    {
        public long DeltaTimeSeconds { get; set; }
        public long EffectiveOfflineSeconds { get; set; }
        public BigNumber AccruedSilver { get; set; }
        public BigNumber AccruedGrain { get; set; }
        public BigNumber AccruedSoldiers { get; set; }
        public int SilverChargesRegenerated { get; set; }
        public int GrainChargesRegenerated { get; set; }
        public int SoldiersChargesRegenerated { get; set; }
        public int VisitStaminaRegenerated { get; set; }
        public int SummonEnergyRegenerated { get; set; }
        public List<AcademySlotEventArgs> CompletedAcademySessions { get; set; } = new List<AcademySlotEventArgs>();
        public int ReadyHeirsCount { get; set; }
    }

    /// <summary>
    /// Centralized event hub for headless communication with external UI layers (e.g., Unity).
    /// </summary>
    public sealed class GameEventBus
    {
        public event Action<CurrencyChangedEventArgs> OnCurrencyChanged;
        public event Action<BigNumber> OnPrestigeChanged;
        public event Action<OfficialRankChangedEventArgs> OnOfficialRankChanged;
        public event Action<BigNumber> OnCombatPowerChanged;

        public event Action<LevyCollectedEventArgs> OnLevyCollected;

        public event Action<RetainerUnlockedEventArgs> OnRetainerUnlocked;
        public event Action<RetainerLeveledUpEventArgs> OnRetainerLeveledUp;
        public event Action<RetainerTrainingGainedEventArgs> OnRetainerTrainingGained;

        public event Action<CampaignBattleEventArgs> OnCampaignStageCompleted;
        public event Action<CampaignBattleEventArgs> OnCampaignStageFailed;

        public event Action<ConsortUpdatedEventArgs> OnConsortUnlocked;
        public event Action<ConsortUpdatedEventArgs> OnConsortUpdated;
        public event Action<VisitCompletedEventArgs> OnVisitCompleted;

        public event Action<HeirBornEventArgs> OnHeirBorn;
        public event Action<HeirNurturedEventArgs> OnHeirNurtured;
        public event Action<HeirGraduatedEventArgs> OnHeirGraduated;

        public event Action<AcademySlotEventArgs> OnAcademySlotStarted;
        public event Action<AcademySlotEventArgs> OnAcademySlotCompleted;

        public event Action<InventoryChangedEventArgs> OnInventoryChanged;
        public event Action<GachaPulledEventArgs> OnGachaPulled;
        public event Action<CharacterBreakthroughEventArgs> OnRetainerBreakthrough;
        public event Action<CharacterBreakthroughEventArgs> OnConsortBreakthrough;

        public event Action<OfflineProgressReport> OnOfflineProgressProcessed;
        public event Action<PlayerState> OnStateLoaded;

        internal void RaiseCurrencyChanged(CurrencyChangedEventArgs args) => OnCurrencyChanged?.Invoke(args);
        internal void RaisePrestigeChanged(BigNumber newPrestige) => OnPrestigeChanged?.Invoke(newPrestige);
        internal void RaiseOfficialRankChanged(OfficialRankChangedEventArgs args) => OnOfficialRankChanged?.Invoke(args);
        internal void RaiseCombatPowerChanged(BigNumber newCombatPower) => OnCombatPowerChanged?.Invoke(newCombatPower);

        internal void RaiseLevyCollected(LevyCollectedEventArgs args) => OnLevyCollected?.Invoke(args);

        internal void RaiseRetainerUnlocked(RetainerUnlockedEventArgs args) => OnRetainerUnlocked?.Invoke(args);
        internal void RaiseRetainerLeveledUp(RetainerLeveledUpEventArgs args) => OnRetainerLeveledUp?.Invoke(args);
        internal void RaiseRetainerTrainingGained(RetainerTrainingGainedEventArgs args) => OnRetainerTrainingGained?.Invoke(args);

        internal void RaiseCampaignStageCompleted(CampaignBattleEventArgs args) => OnCampaignStageCompleted?.Invoke(args);
        internal void RaiseCampaignStageFailed(CampaignBattleEventArgs args) => OnCampaignStageFailed?.Invoke(args);

        internal void RaiseConsortUnlocked(ConsortUpdatedEventArgs args) => OnConsortUnlocked?.Invoke(args);
        internal void RaiseConsortUpdated(ConsortUpdatedEventArgs args) => OnConsortUpdated?.Invoke(args);
        internal void RaiseVisitCompleted(VisitCompletedEventArgs args) => OnVisitCompleted?.Invoke(args);

        internal void RaiseHeirBorn(HeirBornEventArgs args) => OnHeirBorn?.Invoke(args);
        internal void RaiseHeirNurtured(HeirNurturedEventArgs args) => OnHeirNurtured?.Invoke(args);
        internal void RaiseHeirGraduated(HeirGraduatedEventArgs args) => OnHeirGraduated?.Invoke(args);

        internal void RaiseAcademySlotStarted(AcademySlotEventArgs args) => OnAcademySlotStarted?.Invoke(args);
        internal void RaiseAcademySlotCompleted(AcademySlotEventArgs args) => OnAcademySlotCompleted?.Invoke(args);

        internal void RaiseInventoryChanged(InventoryChangedEventArgs args) => OnInventoryChanged?.Invoke(args);
        internal void RaiseGachaPulled(GachaPulledEventArgs args) => OnGachaPulled?.Invoke(args);
        internal void RaiseRetainerBreakthrough(CharacterBreakthroughEventArgs args) => OnRetainerBreakthrough?.Invoke(args);
        internal void RaiseConsortBreakthrough(CharacterBreakthroughEventArgs args) => OnConsortBreakthrough?.Invoke(args);

        internal void RaiseOfflineProgressProcessed(OfflineProgressReport report) => OnOfflineProgressProcessed?.Invoke(report);
        internal void RaiseStateLoaded(PlayerState state) => OnStateLoaded?.Invoke(state);
    }
}
