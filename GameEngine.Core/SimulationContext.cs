using System;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.Random;
using GameEngine.Core.State;
using GameEngine.Core.Time;

namespace GameEngine.Core
{
    /// <summary>
    /// Shared runtime context passed to engine managers. Centralizes currency mutations and rank promotions
    /// so all state changes reliably emit events.
    /// </summary>
    public sealed class SimulationContext
    {
        public GameConfigDatabase Config { get; }
        public PlayerState State { get; private set; }
        public ITimeProvider Time { get; }
        public IRandomProvider Random { get; }
        public GameEventBus Events { get; }

        public SimulationContext(
            GameConfigDatabase config,
            PlayerState state,
            ITimeProvider timeProvider,
            IRandomProvider randomProvider,
            GameEventBus eventBus)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            State = state ?? throw new ArgumentNullException(nameof(state));
            Time = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
            Random = randomProvider ?? throw new ArgumentNullException(nameof(randomProvider));
            Events = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        internal void ReplaceState(PlayerState newState)
        {
            State = newState ?? throw new ArgumentNullException(nameof(newState));
        }

        public void AddCurrency(CurrencyType type, BigNumber amount, string reason)
        {
            if (amount <= BigNumber.Zero) return;

            BigNumber oldVal = State.GetCurrency(type);
            BigNumber newVal = oldVal + amount;
            State.SetCurrency(type, newVal);

            Events.RaiseCurrencyChanged(new CurrencyChangedEventArgs
            {
                Currency = type,
                OldAmount = oldVal,
                NewAmount = newVal,
                Delta = amount,
                Reason = reason
            });
        }

        public bool TrySpendCurrency(CurrencyType type, BigNumber amount, string reason)
        {
            if (amount < BigNumber.Zero) throw new ArgumentOutOfRangeException(nameof(amount));
            if (amount.IsZero) return true;

            BigNumber oldVal = State.GetCurrency(type);
            if (oldVal < amount)
            {
                return false;
            }

            BigNumber newVal = oldVal - amount;
            State.SetCurrency(type, newVal);

            Events.RaiseCurrencyChanged(new CurrencyChangedEventArgs
            {
                Currency = type,
                OldAmount = oldVal,
                NewAmount = newVal,
                Delta = -amount,
                Reason = reason
            });

            return true;
        }

        public void AddItem(string itemId, long amount, string reason)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0) return;

            long oldCount = State.GetItemCount(itemId);
            long newCount = oldCount + amount;
            State.SetItemCount(itemId, newCount);

            Events.RaiseInventoryChanged(new InventoryChangedEventArgs
            {
                ItemId = itemId,
                OldCount = oldCount,
                NewCount = newCount,
                Delta = amount,
                Reason = reason
            });
        }

        public bool TrySpendItem(string itemId, long amount, string reason)
        {
            if (string.IsNullOrEmpty(itemId) || amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (amount == 0) return true;

            long oldCount = State.GetItemCount(itemId);
            if (oldCount < amount)
            {
                return false;
            }

            long newCount = oldCount - amount;
            State.SetItemCount(itemId, newCount);

            Events.RaiseInventoryChanged(new InventoryChangedEventArgs
            {
                ItemId = itemId,
                OldCount = oldCount,
                NewCount = newCount,
                Delta = -amount,
                Reason = reason
            });

            return true;
        }

        public void AddPrestige(BigNumber amount)
        {
            if (amount <= BigNumber.Zero) return;

            State.Prestige += amount;
            Events.RaisePrestigeChanged(State.Prestige);

            if (Config.Settings.Campaign.AutoPromoteOfficialRank)
            {
                TryPromoteOfficialRank();
            }
        }

        public bool TryPromoteOfficialRank()
        {
            bool promoted = false;
            foreach (OfficialRankConfig rank in Config.OrderedOfficialRanks)
            {
                if (rank.RankId <= State.OfficialRank) continue;
                if (State.Prestige >= rank.RequiredPrestige)
                {
                    int oldRank = State.OfficialRank;
                    State.OfficialRank = rank.RankId;
                    EnsureAcademySlotsForRank(rank);
                    promoted = true;

                    Events.RaiseOfficialRankChanged(new OfficialRankChangedEventArgs
                    {
                        OldRank = oldRank,
                        NewRank = rank.RankId,
                        NewTitle = rank.Title
                    });
                }
            }
            return promoted;
        }

        public int GetMaxLevyCharges()
        {
            OfficialRankConfig rank = Config.GetOfficialRankOrDefault(State.OfficialRank);
            return Config.Settings.Levy.BaseMaxCharges + (rank?.BonusLevyCharges ?? 0);
        }

        public int GetMaxRetainerLevel()
        {
            OfficialRankConfig rank = Config.GetOfficialRankOrDefault(State.OfficialRank);
            return rank != null ? rank.MaxRetainerLevel : 100;
        }

        public int GetAcademySlotCount()
        {
            OfficialRankConfig rank = Config.GetOfficialRankOrDefault(State.OfficialRank);
            return Config.Settings.Academy.BaseSlotCount + (rank?.BonusAcademySlots ?? 0);
        }

        private void EnsureAcademySlotsForRank(OfficialRankConfig rank)
        {
            int targetSlots = Config.Settings.Academy.BaseSlotCount + (rank?.BonusAcademySlots ?? 0);
            while (State.AcademySlots.Count < targetSlots)
            {
                State.AcademySlots.Add(new AcademySlotState { SlotIndex = State.AcademySlots.Count });
            }
        }
    }
}
