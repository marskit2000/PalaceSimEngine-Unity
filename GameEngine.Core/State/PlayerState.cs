using System;
using System.Collections.Generic;
using System.Linq;
using GameEngine.Core.Config;
using GameEngine.Core.Math;
using Newtonsoft.Json;

namespace GameEngine.Core.State
{
    /// <summary>
    /// Single root serializable object representing the entire player progression state.
    /// </summary>
    public sealed class PlayerState
    {
        [JsonProperty("silver")]
        public BigNumber Silver { get; set; }

        [JsonProperty("grain")]
        public BigNumber Grain { get; set; }

        [JsonProperty("soldiers")]
        public BigNumber Soldiers { get; set; }

        [JsonProperty("gems")]
        public BigNumber Gems { get; set; }

        [JsonProperty("officialRank")]
        public int OfficialRank { get; set; } = 1;

        [JsonProperty("prestige")]
        public BigNumber Prestige { get; set; }

        [JsonProperty("retainers")]
        public Dictionary<string, RetainerState> Retainers { get; set; } = new Dictionary<string, RetainerState>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty("consorts")]
        public Dictionary<string, ConsortState> Consorts { get; set; } = new Dictionary<string, ConsortState>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty("heirs")]
        public List<HeirState> Heirs { get; set; } = new List<HeirState>();

        [JsonProperty("permanentHeirBonuses")]
        public Attributes PermanentHeirBonuses { get; set; } = new Attributes();

        [JsonProperty("levyCharges")]
        public Dictionary<LevyType, ResourceChargeState> LevyCharges { get; set; } = new Dictionary<LevyType, ResourceChargeState>();

        [JsonProperty("visitStamina")]
        public ResourceChargeState VisitStamina { get; set; } = new ResourceChargeState();

        [JsonProperty("summonEnergy")]
        public ResourceChargeState SummonEnergy { get; set; } = new ResourceChargeState();

        [JsonProperty("academySlots")]
        public List<AcademySlotState> AcademySlots { get; set; } = new List<AcademySlotState>();

        [JsonProperty("inventory")]
        public Dictionary<string, long> Inventory { get; set; } = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty("gachaStates")]
        public Dictionary<string, GachaBannerState> GachaStates { get; set; } = new Dictionary<string, GachaBannerState>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty("campaignStage")]
        public int CampaignStage { get; set; } = 1;

        [JsonProperty("highestClearedStage")]
        public int HighestClearedStage { get; set; }

        [JsonProperty("nextHeirSequence")]
        public int NextHeirSequence { get; set; } = 1;

        [JsonProperty("createdUnixTimestamp")]
        public long CreatedUnixTimestamp { get; set; }

        [JsonProperty("lastSavedUnixTimestamp")]
        public long LastSavedUnixTimestamp { get; set; }

        [JsonIgnore]
        public IEnumerable<HeirState> ActiveHeirs => Heirs.Where(h => !h.IsAdult);

        [JsonIgnore]
        public IEnumerable<HeirState> AdultHeirs => Heirs.Where(h => h.IsAdult);

        /// <summary>
        /// Zero-allocation count of non-adult heirs (preferred over LINQ in Unity UI loops).
        /// </summary>
        public int CountActiveHeirs()
        {
            if (Heirs == null) return 0;
            int count = 0;
            for (int i = 0; i < Heirs.Count; i++)
            {
                if (!Heirs[i].IsAdult) count++;
            }
            return count;
        }

        /// <summary>
        /// Zero-allocation count of adult heirs (preferred over LINQ in Unity UI loops).
        /// </summary>
        public int CountAdultHeirs()
        {
            if (Heirs == null) return 0;
            int count = 0;
            for (int i = 0; i < Heirs.Count; i++)
            {
                if (Heirs[i].IsAdult) count++;
            }
            return count;
        }

        /// <summary>
        /// Populates a caller-owned buffer with active heirs without allocating an iterator or list.
        /// </summary>
        public int FillActiveHeirs(List<HeirState> buffer)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            buffer.Clear();
            if (Heirs == null) return 0;

            for (int i = 0; i < Heirs.Count; i++)
            {
                if (!Heirs[i].IsAdult)
                {
                    buffer.Add(Heirs[i]);
                }
            }
            return buffer.Count;
        }

        /// <summary>
        /// Populates a caller-owned buffer with adult heirs without allocating an iterator or list.
        /// </summary>
        public int FillAdultHeirs(List<HeirState> buffer)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            buffer.Clear();
            if (Heirs == null) return 0;

            for (int i = 0; i < Heirs.Count; i++)
            {
                if (Heirs[i].IsAdult)
                {
                    buffer.Add(Heirs[i]);
                }
            }
            return buffer.Count;
        }

        public BigNumber GetCurrency(CurrencyType type)
        {
            switch (type)
            {
                case CurrencyType.Silver: return Silver;
                case CurrencyType.Grain: return Grain;
                case CurrencyType.Soldiers: return Soldiers;
                case CurrencyType.Gems: return Gems;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public void SetCurrency(CurrencyType type, BigNumber amount)
        {
            if (amount < BigNumber.Zero)
            {
                amount = BigNumber.Zero;
            }

            switch (type)
            {
                case CurrencyType.Silver: Silver = amount; break;
                case CurrencyType.Grain: Grain = amount; break;
                case CurrencyType.Soldiers: Soldiers = amount; break;
                case CurrencyType.Gems: Gems = amount; break;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public static string GetShardItemId(string characterId)
        {
            return "shard_" + characterId;
        }

        public long GetItemCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || Inventory == null) return 0;
            return Inventory.TryGetValue(itemId, out long count) ? count : 0;
        }

        public void SetItemCount(string itemId, long count)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            if (Inventory == null) Inventory = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            if (count <= 0)
            {
                Inventory.Remove(itemId);
            }
            else
            {
                Inventory[itemId] = count;
            }
        }

        public static PlayerState CreateNew(GameConfigDatabase config, long currentUnixTime)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            var state = new PlayerState
            {
                OfficialRank = config.Settings.StartingOfficialRank,
                Prestige = BigNumber.Zero,
                CampaignStage = config.OrderedCampaignStages.Count > 0 ? config.OrderedCampaignStages[0].StageId : 1,
                HighestClearedStage = 0,
                CreatedUnixTimestamp = currentUnixTime,
                LastSavedUnixTimestamp = currentUnixTime
            };

            foreach (var kvp in config.Settings.StartingResources)
            {
                if (Enum.TryParse(kvp.Key, true, out CurrencyType currency))
                {
                    state.SetCurrency(currency, kvp.Value);
                }
            }

            if (config.Settings.StartingInventory != null)
            {
                foreach (var kvp in config.Settings.StartingInventory)
                {
                    if (kvp.Value > 0)
                    {
                        state.SetItemCount(kvp.Key, kvp.Value);
                    }
                }
            }

            foreach (string retainerId in config.Settings.StartingRetainerIds)
            {
                if (config.Retainers.TryGetValue(retainerId, out RetainerConfig rCfg) && !state.Retainers.ContainsKey(retainerId))
                {
                    state.Retainers[rCfg.Id] = new RetainerState
                    {
                        Id = rCfg.Id,
                        Level = 1,
                        Aptitude = rCfg.BaseAptitude,
                        SkillLevel = 0,
                        SkillXp = 0,
                        AptitudeXp = 0,
                        FlatBonuses = new Attributes()
                    };
                }
            }

            foreach (string consortId in config.Settings.StartingConsortIds)
            {
                if (config.Consorts.TryGetValue(consortId, out ConsortConfig cCfg) && !state.Consorts.ContainsKey(consortId))
                {
                    state.Consorts[cCfg.Id] = new ConsortState
                    {
                        Id = cCfg.Id,
                        Intimacy = cCfg.BaseIntimacy,
                        Charm = cCfg.BaseCharm,
                        IntimacyXp = 0
                    };
                }
            }

            OfficialRankConfig rankCfg = config.GetOfficialRankOrDefault(state.OfficialRank);
            int maxLevyCharges = config.Settings.Levy.BaseMaxCharges + (rankCfg?.BonusLevyCharges ?? 0);
            state.LevyCharges[LevyType.Silver] = new ResourceChargeState(maxLevyCharges, currentUnixTime);
            state.LevyCharges[LevyType.Grain] = new ResourceChargeState(maxLevyCharges, currentUnixTime);
            state.LevyCharges[LevyType.Soldiers] = new ResourceChargeState(maxLevyCharges, currentUnixTime);

            state.VisitStamina = new ResourceChargeState(config.Settings.Consort.MaxVisitStamina, currentUnixTime);
            state.SummonEnergy = new ResourceChargeState(config.Settings.Consort.MaxSummonEnergy, currentUnixTime);

            int totalAcademySlots = config.Settings.Academy.BaseSlotCount + (rankCfg?.BonusAcademySlots ?? 0);
            for (int i = 0; i < totalAcademySlots; i++)
            {
                state.AcademySlots.Add(new AcademySlotState { SlotIndex = i });
            }

            return state;
        }
    }
}
