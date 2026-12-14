using System;
using System.Collections.Generic;
using System.Linq;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.State;

namespace GameEngine.Core.Managers
{
    /// <summary>
    /// Timestamp-based Academy training queue (CurrentUnixTime >= EndUnixTime).
    /// Retainers train for a fixed duration and earn SkillXP & AptitudeXP upon completion.
    /// </summary>
    public sealed class AcademyManager
    {
        private readonly SimulationContext _ctx;
        private readonly RetainerManager _retainers;

        public AcademyManager(SimulationContext context, RetainerManager retainerManager)
        {
            _ctx = context ?? throw new ArgumentNullException(nameof(context));
            _retainers = retainerManager ?? throw new ArgumentNullException(nameof(retainerManager));
        }

        public void EnsureSlotCount()
        {
            int target = _ctx.GetAcademySlotCount();
            while (_ctx.State.AcademySlots.Count < target)
            {
                _ctx.State.AcademySlots.Add(new AcademySlotState { SlotIndex = _ctx.State.AcademySlots.Count });
            }
        }

        public bool IsRetainerInTraining(string retainerId)
        {
            List<AcademySlotState> slots = _ctx.State.AcademySlots;
            for (int i = 0; i < slots.Count; i++)
            {
                AcademySlotState slot = slots[i];
                if (slot.IsOccupied && string.Equals(slot.RetainerId, retainerId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Non-mutating, zero-allocation peek at the earliest Academy slot completion Unix timestamp,
        /// or null when no slots are occupied.
        /// </summary>
        public long? PeekNextCompletionUnixTime()
        {
            long? earliest = null;
            List<AcademySlotState> slots = _ctx.State.AcademySlots;
            for (int i = 0; i < slots.Count; i++)
            {
                AcademySlotState slot = slots[i];
                if (!slot.IsOccupied) continue;
                if (!earliest.HasValue || slot.EndUnixTime < earliest.Value)
                {
                    earliest = slot.EndUnixTime;
                }
            }
            return earliest;
        }

        public bool AssignRetainer(int slotIndex, string retainerId)
        {
            EnsureSlotCount();
            ProcessCompletedTimers();

            if (slotIndex < 0 || slotIndex >= _ctx.State.AcademySlots.Count) return false;
            if (string.IsNullOrEmpty(retainerId) || !_ctx.State.Retainers.ContainsKey(retainerId)) return false;
            if (IsRetainerInTraining(retainerId)) return false;

            AcademySlotState slot = _ctx.State.AcademySlots[slotIndex];
            if (slot.IsOccupied) return false;

            long now = _ctx.Time.GetCurrentUnixTimeSeconds();
            AcademySettingsConfig cfg = _ctx.Config.Settings.Academy;

            slot.RetainerId = retainerId;
            slot.StartUnixTime = now;
            slot.EndUnixTime = now + cfg.TrainingDurationSeconds;
            slot.RewardSkillXp = cfg.RewardSkillXp;
            slot.RewardAptitudeXp = cfg.RewardAptitudeXp;

            _ctx.Events.RaiseAcademySlotStarted(new AcademySlotEventArgs
            {
                SlotIndex = slot.SlotIndex,
                RetainerId = slot.RetainerId,
                StartUnixTime = slot.StartUnixTime,
                EndUnixTime = slot.EndUnixTime,
                SkillXpAwarded = 0,
                AptitudeXpAwarded = 0
            });

            return true;
        }

        public int AssignRetainerToFirstFreeSlot(string retainerId)
        {
            EnsureSlotCount();
            ProcessCompletedTimers();

            for (int i = 0; i < _ctx.State.AcademySlots.Count; i++)
            {
                if (!_ctx.State.AcademySlots[i].IsOccupied)
                {
                    if (AssignRetainer(i, retainerId))
                    {
                        return i;
                    }
                    return -1;
                }
            }

            return -1;
        }

        public List<AcademySlotEventArgs> ProcessCompletedTimers()
        {
            EnsureSlotCount();
            long now = _ctx.Time.GetCurrentUnixTimeSeconds();
            var completed = new List<AcademySlotEventArgs>();

            for (int i = 0; i < _ctx.State.AcademySlots.Count; i++)
            {
                AcademySlotState slot = _ctx.State.AcademySlots[i];
                if (!slot.IsOccupied) continue;
                if (now < slot.EndUnixTime) continue;

                string retainerId = slot.RetainerId;
                double skillXp = slot.RewardSkillXp;
                double aptitudeXp = slot.RewardAptitudeXp;
                long start = slot.StartUnixTime;
                long end = slot.EndUnixTime;

                slot.Clear();

                _retainers.GrantTrainingXp(retainerId, skillXp, aptitudeXp);

                var evt = new AcademySlotEventArgs
                {
                    SlotIndex = slot.SlotIndex,
                    RetainerId = retainerId,
                    StartUnixTime = start,
                    EndUnixTime = end,
                    SkillXpAwarded = skillXp,
                    AptitudeXpAwarded = aptitudeXp
                };
                completed.Add(evt);
                _ctx.Events.RaiseAcademySlotCompleted(evt);
            }

            return completed;
        }
    }
}
