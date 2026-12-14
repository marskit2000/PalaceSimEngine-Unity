using System;
using GameEngine.Core.Math;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace GameEngine.Core.State
{
    [JsonConverter(typeof(StringEnumConverter))]
    public enum CurrencyType
    {
        Silver,
        Grain,
        Soldiers,
        Gems
    }

    [JsonConverter(typeof(StringEnumConverter))]
    public enum LevyType
    {
        Silver,
        Grain,
        Soldiers
    }

    [JsonConverter(typeof(StringEnumConverter))]
    public enum AttributeType
    {
        Force,
        Intelligence,
        Politics,
        Charisma
    }

    public sealed class Attributes
    {
        [JsonProperty("force")]
        public BigNumber Force { get; set; }

        [JsonProperty("intelligence")]
        public BigNumber Intelligence { get; set; }

        [JsonProperty("politics")]
        public BigNumber Politics { get; set; }

        [JsonProperty("charisma")]
        public BigNumber Charisma { get; set; }

        [JsonIgnore]
        public BigNumber Total => Force + Intelligence + Politics + Charisma;

        public Attributes()
        {
            Force = BigNumber.Zero;
            Intelligence = BigNumber.Zero;
            Politics = BigNumber.Zero;
            Charisma = BigNumber.Zero;
        }

        public Attributes(BigNumber force, BigNumber intelligence, BigNumber politics, BigNumber charisma)
        {
            Force = force;
            Intelligence = intelligence;
            Politics = politics;
            Charisma = charisma;
        }

        public BigNumber Get(AttributeType type)
        {
            switch (type)
            {
                case AttributeType.Force: return Force;
                case AttributeType.Intelligence: return Intelligence;
                case AttributeType.Politics: return Politics;
                case AttributeType.Charisma: return Charisma;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public void Add(Attributes other)
        {
            if (other == null) return;
            Force += other.Force;
            Intelligence += other.Intelligence;
            Politics += other.Politics;
            Charisma += other.Charisma;
        }

        public void AddAll(BigNumber flatAmount)
        {
            Force += flatAmount;
            Intelligence += flatAmount;
            Politics += flatAmount;
            Charisma += flatAmount;
        }

        public Attributes Clone()
        {
            return new Attributes(Force, Intelligence, Politics, Charisma);
        }
    }

    public sealed class ResourceChargeState
    {
        [JsonProperty("currentCharges")]
        public int CurrentCharges { get; set; }

        [JsonProperty("lastRechargeUnixTimestamp")]
        public long LastRechargeUnixTimestamp { get; set; }

        public ResourceChargeState()
        {
        }

        public ResourceChargeState(int initialCharges, long timestamp)
        {
            CurrentCharges = initialCharges;
            LastRechargeUnixTimestamp = timestamp;
        }

        public int SyncCharges(long currentUnixTime, int maxCharges, long rechargeIntervalSeconds)
        {
            if (CurrentCharges >= maxCharges)
            {
                LastRechargeUnixTimestamp = currentUnixTime;
                return 0;
            }

            if (rechargeIntervalSeconds <= 0)
            {
                int fill = maxCharges - CurrentCharges;
                CurrentCharges = maxCharges;
                LastRechargeUnixTimestamp = currentUnixTime;
                return fill;
            }

            long elapsed = currentUnixTime - LastRechargeUnixTimestamp;
            if (elapsed <= 0)
            {
                return 0;
            }

            long generated = elapsed / rechargeIntervalSeconds;
            if (generated <= 0)
            {
                return 0;
            }

            int space = maxCharges - CurrentCharges;
            int added = (int)System.Math.Min(generated, space);
            CurrentCharges += added;

            if (CurrentCharges >= maxCharges)
            {
                LastRechargeUnixTimestamp = currentUnixTime;
            }
            else
            {
                LastRechargeUnixTimestamp += added * rechargeIntervalSeconds;
            }

            return added;
        }

        public bool TryConsume(long currentUnixTime, int maxCharges, long rechargeIntervalSeconds)
        {
            SyncCharges(currentUnixTime, maxCharges, rechargeIntervalSeconds);
            if (CurrentCharges <= 0)
            {
                return false;
            }

            bool wasAtOrAboveMax = CurrentCharges >= maxCharges;
            CurrentCharges -= 1;
            if (wasAtOrAboveMax)
            {
                LastRechargeUnixTimestamp = currentUnixTime;
            }
            return true;
        }

        public long GetSecondsUntilNextCharge(long currentUnixTime, int maxCharges, long rechargeIntervalSeconds)
        {
            SyncCharges(currentUnixTime, maxCharges, rechargeIntervalSeconds);
            if (CurrentCharges >= maxCharges || rechargeIntervalSeconds <= 0)
            {
                return 0;
            }

            long elapsed = System.Math.Max(0, currentUnixTime - LastRechargeUnixTimestamp);
            long remaining = rechargeIntervalSeconds - elapsed;
            return System.Math.Max(0, remaining);
        }

        /// <summary>
        /// Non-mutating, zero-allocation peek at the next Unix timestamp when a charge will be ready,
        /// or null when charges are already at max.
        /// </summary>
        public long? PeekNextChargeUnixTime(int maxCharges, long rechargeIntervalSeconds)
        {
            if (CurrentCharges >= maxCharges || rechargeIntervalSeconds <= 0)
            {
                return null;
            }

            return LastRechargeUnixTimestamp + rechargeIntervalSeconds;
        }
    }

    public sealed class RetainerState
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("level")]
        public int Level { get; set; } = 1;

        [JsonProperty("aptitude")]
        public int Aptitude { get; set; }

        [JsonProperty("starLevel")]
        public int StarLevel { get; set; }

        [JsonProperty("skillLevel")]
        public int SkillLevel { get; set; }

        [JsonProperty("skillXp")]
        public double SkillXp { get; set; }

        [JsonProperty("aptitudeXp")]
        public double AptitudeXp { get; set; }

        [JsonProperty("flatBonuses")]
        public Attributes FlatBonuses { get; set; } = new Attributes();
    }

    public sealed class ConsortState
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("intimacy")]
        public int Intimacy { get; set; }

        [JsonProperty("charm")]
        public int Charm { get; set; }

        [JsonProperty("intimacyXp")]
        public double IntimacyXp { get; set; }

        [JsonProperty("starLevel")]
        public int StarLevel { get; set; }
    }

    public sealed class HeirState
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("motherConsortId")]
        public string MotherConsortId { get; set; }

        [JsonProperty("birthUnixTime")]
        public long BirthUnixTime { get; set; }

        [JsonProperty("endUnixTime")]
        public long EndUnixTime { get; set; }

        [JsonProperty("currentNurtureXp")]
        public double CurrentNurtureXp { get; set; }

        [JsonProperty("requiredNurtureXp")]
        public double RequiredNurtureXp { get; set; }

        [JsonProperty("nurtureCount")]
        public int NurtureCount { get; set; }

        [JsonProperty("isAdult")]
        public bool IsAdult { get; set; }

        [JsonProperty("permanentStatBonus")]
        public Attributes PermanentStatBonus { get; set; } = new Attributes();
    }

    public sealed class AcademySlotState
    {
        [JsonProperty("slotIndex")]
        public int SlotIndex { get; set; }

        [JsonProperty("retainerId")]
        public string RetainerId { get; set; }

        [JsonProperty("startUnixTime")]
        public long StartUnixTime { get; set; }

        [JsonProperty("endUnixTime")]
        public long EndUnixTime { get; set; }

        [JsonProperty("rewardSkillXp")]
        public double RewardSkillXp { get; set; }

        [JsonProperty("rewardAptitudeXp")]
        public double RewardAptitudeXp { get; set; }

        [JsonIgnore]
        public bool IsOccupied => !string.IsNullOrEmpty(RetainerId);

        public void Clear()
        {
            RetainerId = null;
            StartUnixTime = 0;
            EndUnixTime = 0;
            RewardSkillXp = 0;
            RewardAptitudeXp = 0;
        }
    }

    public sealed class GachaBannerState
    {
        [JsonProperty("pityGroupId")]
        public string PityGroupId { get; set; }

        [JsonProperty("pullsSinceLastSR")]
        public int PullsSinceLastSR { get; set; }

        [JsonProperty("pullsSinceLastSSR")]
        public int PullsSinceLastSSR { get; set; }

        [JsonProperty("pullsSinceLastUR")]
        public int PullsSinceLastUR { get; set; }

        [JsonProperty("guaranteedFeaturedUR")]
        public bool GuaranteedFeaturedUR { get; set; }

        [JsonProperty("totalPulls")]
        public int TotalPulls { get; set; }

        [JsonProperty("lastFreePullUnixTimestamp")]
        public long LastFreePullUnixTimestamp { get; set; }
    }
}
