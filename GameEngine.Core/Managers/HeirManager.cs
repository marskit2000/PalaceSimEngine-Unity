using System;
using System.Collections.Generic;
using System.Linq;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;

namespace GameEngine.Core.Managers
{
    public sealed class NurtureResult
    {
        public bool Success { get; set; }
        public string HeirId { get; set; }
        public double XpGained { get; set; }
        public double CurrentXp { get; set; }
        public double RequiredXp { get; set; }
        public bool ReachedAdulthood { get; set; }
        public Attributes PermanentBonusGranted { get; set; }
        public string FailureReason { get; set; }
    }

    /// <summary>
    /// Timestamp-based Heir growth & nurture queue (CurrentUnixTime >= EndUnixTime).
    /// Graduating heirs grant permanent flat stat boosts to PlayerState.
    /// </summary>
    public sealed class HeirManager
    {
        private readonly SimulationContext _ctx;
        private readonly RetainerManager _retainers;

        public HeirManager(SimulationContext context, RetainerManager retainerManager)
        {
            _ctx = context ?? throw new ArgumentNullException(nameof(context));
            _retainers = retainerManager ?? throw new ArgumentNullException(nameof(retainerManager));
        }

        public int ActiveHeirCount => _ctx.State.CountActiveHeirs();
        public int AdultHeirCount => _ctx.State.CountAdultHeirs();

        public bool CanAddActiveHeir()
        {
            return ActiveHeirCount < _ctx.Config.Settings.Heir.MaxActiveHeirs;
        }

        private HeirState FindHeirById(string heirId)
        {
            if (string.IsNullOrEmpty(heirId)) return null;
            List<HeirState> heirs = _ctx.State.Heirs;
            for (int i = 0; i < heirs.Count; i++)
            {
                if (string.Equals(heirs[i].Id, heirId, StringComparison.OrdinalIgnoreCase))
                {
                    return heirs[i];
                }
            }
            return null;
        }

        /// <summary>
        /// Zero-allocation query filling a caller-owned buffer with heirs ready to nurture.
        /// </summary>
        public int FillReadyHeirs(List<HeirState> buffer)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            buffer.Clear();
            long now = _ctx.Time.GetCurrentUnixTimeSeconds();
            List<HeirState> heirs = _ctx.State.Heirs;
            for (int i = 0; i < heirs.Count; i++)
            {
                HeirState h = heirs[i];
                if (!h.IsAdult && now >= h.EndUnixTime)
                {
                    buffer.Add(h);
                }
            }
            return buffer.Count;
        }

        /// <summary>
        /// Non-mutating, zero-allocation peek at the earliest upcoming heir nurture cooldown expiry,
        /// or null if no active heir is currently on cooldown.
        /// </summary>
        public long? PeekNextNurtureExpiryUnixTime()
        {
            long now = _ctx.Time.GetCurrentUnixTimeSeconds();
            long? earliest = null;
            List<HeirState> heirs = _ctx.State.Heirs;
            for (int i = 0; i < heirs.Count; i++)
            {
                HeirState h = heirs[i];
                if (h.IsAdult || h.EndUnixTime <= now) continue;
                if (!earliest.HasValue || h.EndUnixTime < earliest.Value)
                {
                    earliest = h.EndUnixTime;
                }
            }
            return earliest;
        }

        public HeirState CreateHeir(string motherConsortId)
        {
            if (!CanAddActiveHeir())
            {
                return null;
            }

            long now = _ctx.Time.GetCurrentUnixTimeSeconds();
            HeirSettingsConfig cfg = _ctx.Config.Settings.Heir;
            int seq = _ctx.State.NextHeirSequence++;

            var heir = new HeirState
            {
                Id = "heir_" + seq,
                Name = $"{cfg.DefaultNamePrefix} #{seq}",
                MotherConsortId = motherConsortId,
                BirthUnixTime = now,
                EndUnixTime = now, // Ready for initial nurture immediately
                CurrentNurtureXp = 0,
                RequiredNurtureXp = cfg.RequiredNurtureXpForAdulthood,
                NurtureCount = 0,
                IsAdult = false,
                PermanentStatBonus = new Attributes()
            };

            _ctx.State.Heirs.Add(heir);

            _ctx.Events.RaiseHeirBorn(new HeirBornEventArgs
            {
                HeirId = heir.Id,
                Name = heir.Name,
                MotherConsortId = motherConsortId
            });

            return heir;
        }

        public bool IsReadyToNurture(HeirState heir)
        {
            if (heir == null || heir.IsAdult) return false;
            return _ctx.Time.GetCurrentUnixTimeSeconds() >= heir.EndUnixTime;
        }

        public List<HeirState> GetReadyHeirs()
        {
            var ready = new List<HeirState>();
            FillReadyHeirs(ready);
            return ready;
        }

        public long GetSecondsUntilNextNurture(string heirId)
        {
            HeirState heir = FindHeirById(heirId);
            if (heir == null || heir.IsAdult) return 0;

            long remaining = heir.EndUnixTime - _ctx.Time.GetCurrentUnixTimeSeconds();
            return System.Math.Max(0, remaining);
        }

        public NurtureResult NurtureHeir(string heirId)
        {
            HeirState heir = FindHeirById(heirId);
            if (heir == null)
            {
                return new NurtureResult { Success = false, HeirId = heirId, FailureReason = "Heir not found." };
            }

            if (heir.IsAdult)
            {
                return new NurtureResult { Success = false, HeirId = heirId, FailureReason = "Heir has already reached adulthood." };
            }

            long now = _ctx.Time.GetCurrentUnixTimeSeconds();
            if (now < heir.EndUnixTime)
            {
                return new NurtureResult
                {
                    Success = false,
                    HeirId = heirId,
                    CurrentXp = heir.CurrentNurtureXp,
                    RequiredXp = heir.RequiredNurtureXp,
                    FailureReason = $"Heir nurture cooldown active ({heir.EndUnixTime - now}s remaining)."
                };
            }

            HeirSettingsConfig cfg = _ctx.Config.Settings.Heir;
            int motherIntimacy = 0;
            int motherCharm = 0;
            if (!string.IsNullOrEmpty(heir.MotherConsortId) &&
                _ctx.State.Consorts.TryGetValue(heir.MotherConsortId, out ConsortState mother))
            {
                motherIntimacy = mother.Intimacy;
                motherCharm = mother.Charm;
            }

            double xpGain = cfg.BaseNurtureXp + (motherCharm * cfg.NurtureXpPerMotherCharm);
            heir.CurrentNurtureXp += xpGain;
            heir.NurtureCount += 1;

            bool graduated = false;
            Attributes bonus = null;

            if (heir.CurrentNurtureXp >= heir.RequiredNurtureXp)
            {
                heir.CurrentNurtureXp = heir.RequiredNurtureXp;
                heir.IsAdult = true;
                heir.EndUnixTime = now;
                graduated = true;

                double statPerAttr = cfg.BaseAdultStatBonus
                    + (motherIntimacy * cfg.AdultStatBonusPerMotherIntimacy)
                    + (motherCharm * cfg.AdultStatBonusPerMotherCharm);

                BigNumber flatVal = BigNumber.Floor(new BigNumber(statPerAttr));
                bonus = new Attributes(flatVal, flatVal, flatVal, flatVal);
                heir.PermanentStatBonus = bonus.Clone();
                _ctx.State.PermanentHeirBonuses.Add(bonus);
            }
            else
            {
                heir.EndUnixTime = now + cfg.NurtureCooldownSeconds;
            }

            _ctx.Events.RaiseHeirNurtured(new HeirNurturedEventArgs
            {
                HeirId = heir.Id,
                CurrentXp = heir.CurrentNurtureXp,
                RequiredXp = heir.RequiredNurtureXp,
                ReachedAdulthood = graduated
            });

            if (graduated)
            {
                _ctx.Events.RaiseHeirGraduated(new HeirGraduatedEventArgs
                {
                    HeirId = heir.Id,
                    Name = heir.Name,
                    PermanentBonus = bonus.Clone()
                });
                _ctx.Events.RaiseCombatPowerChanged(_retainers.GetTotalCombatPower());
            }

            return new NurtureResult
            {
                Success = true,
                HeirId = heir.Id,
                XpGained = xpGain,
                CurrentXp = heir.CurrentNurtureXp,
                RequiredXp = heir.RequiredNurtureXp,
                ReachedAdulthood = graduated,
                PermanentBonusGranted = bonus
            };
        }

        public List<NurtureResult> NurtureAllReadyHeirs()
        {
            var results = new List<NurtureResult>();
            foreach (HeirState heir in GetReadyHeirs())
            {
                results.Add(NurtureHeir(heir.Id));
            }
            return results;
        }
    }
}
