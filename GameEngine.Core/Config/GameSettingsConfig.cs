using System.Collections.Generic;
using GameEngine.Core.Math;
using Newtonsoft.Json;

namespace GameEngine.Core.Config
{
    public sealed class GameSettingsConfig
    {
        [JsonProperty("startingResources")]
        public Dictionary<string, BigNumber> StartingResources { get; set; } = new Dictionary<string, BigNumber>();

        [JsonProperty("startingInventory")]
        public Dictionary<string, long> StartingInventory { get; set; } = new Dictionary<string, long>();

        [JsonProperty("startingOfficialRank")]
        public int StartingOfficialRank { get; set; } = 1;

        [JsonProperty("startingRetainerIds")]
        public List<string> StartingRetainerIds { get; set; } = new List<string>();

        [JsonProperty("startingConsortIds")]
        public List<string> StartingConsortIds { get; set; } = new List<string>();

        [JsonProperty("levy")]
        public LevySettingsConfig Levy { get; set; } = new LevySettingsConfig();

        [JsonProperty("offline")]
        public OfflineSettingsConfig Offline { get; set; } = new OfflineSettingsConfig();

        [JsonProperty("consort")]
        public ConsortSettingsConfig Consort { get; set; } = new ConsortSettingsConfig();

        [JsonProperty("heir")]
        public HeirSettingsConfig Heir { get; set; } = new HeirSettingsConfig();

        [JsonProperty("academy")]
        public AcademySettingsConfig Academy { get; set; } = new AcademySettingsConfig();

        [JsonProperty("campaign")]
        public CampaignSettingsConfig Campaign { get; set; } = new CampaignSettingsConfig();
    }

    public sealed class LevySettingsConfig
    {
        [JsonProperty("baseMaxCharges")]
        public int BaseMaxCharges { get; set; } = 3;

        [JsonProperty("silverRechargeSeconds")]
        public long SilverRechargeSeconds { get; set; } = 1800;

        [JsonProperty("grainRechargeSeconds")]
        public long GrainRechargeSeconds { get; set; } = 1800;

        [JsonProperty("soldiersRechargeSeconds")]
        public long SoldiersRechargeSeconds { get; set; } = 1800;

        [JsonProperty("silverBaseAmount")]
        public BigNumber SilverBaseAmount { get; set; } = 500;

        [JsonProperty("silverPoliticsMultiplier")]
        public double SilverPoliticsMultiplier { get; set; } = 15.0;

        [JsonProperty("grainBaseAmount")]
        public BigNumber GrainBaseAmount { get; set; } = 500;

        [JsonProperty("grainIntelligenceMultiplier")]
        public double GrainIntelligenceMultiplier { get; set; } = 15.0;

        [JsonProperty("soldiersBaseAmount")]
        public BigNumber SoldiersBaseAmount { get; set; } = 300;

        [JsonProperty("soldiersCharismaMultiplier")]
        public double SoldiersCharismaMultiplier { get; set; } = 12.0;

        [JsonProperty("grainCostPerSoldier")]
        public double GrainCostPerSoldier { get; set; } = 1.0;
    }

    public sealed class OfflineSettingsConfig
    {
        [JsonProperty("maxOfflineSeconds")]
        public long MaxOfflineSeconds { get; set; } = 86400;

        [JsonProperty("autoAccrueOfflineLevies")]
        public bool AutoAccrueOfflineLevies { get; set; } = true;

        [JsonProperty("offlineLevyTickSeconds")]
        public long OfflineLevyTickSeconds { get; set; } = 3600;

        [JsonProperty("offlineLevyEfficiency")]
        public double OfflineLevyEfficiency { get; set; } = 0.5;
    }

    public sealed class ConsortSettingsConfig
    {
        [JsonProperty("maxVisitStamina")]
        public int MaxVisitStamina { get; set; } = 3;

        [JsonProperty("visitStaminaRechargeSeconds")]
        public long VisitStaminaRechargeSeconds { get; set; } = 1800;

        [JsonProperty("maxSummonEnergy")]
        public int MaxSummonEnergy { get; set; } = 3;

        [JsonProperty("summonEnergyRechargeSeconds")]
        public long SummonEnergyRechargeSeconds { get; set; } = 1800;

        [JsonProperty("summonBaseIntimacyXp")]
        public double SummonBaseIntimacyXp { get; set; } = 25.0;

        [JsonProperty("summonCharmXpMultiplier")]
        public double SummonCharmXpMultiplier { get; set; } = 0.5;

        [JsonProperty("intimacyXpPerLevel")]
        public double IntimacyXpPerLevel { get; set; } = 100.0;

        [JsonProperty("baseHeirBirthChance")]
        public double BaseHeirBirthChance { get; set; } = 0.25;

        [JsonProperty("heirBirthChancePerIntimacy")]
        public double HeirBirthChancePerIntimacy { get; set; } = 0.01;

        [JsonProperty("maxHeirBirthChance")]
        public double MaxHeirBirthChance { get; set; } = 0.65;
    }

    public sealed class HeirSettingsConfig
    {
        [JsonProperty("maxActiveHeirs")]
        public int MaxActiveHeirs { get; set; } = 3;

        [JsonProperty("nurtureCooldownSeconds")]
        public long NurtureCooldownSeconds { get; set; } = 3600;

        [JsonProperty("baseNurtureXp")]
        public double BaseNurtureXp { get; set; } = 25.0;

        [JsonProperty("nurtureXpPerMotherCharm")]
        public double NurtureXpPerMotherCharm { get; set; } = 0.5;

        [JsonProperty("requiredNurtureXpForAdulthood")]
        public double RequiredNurtureXpForAdulthood { get; set; } = 100.0;

        [JsonProperty("baseAdultStatBonus")]
        public double BaseAdultStatBonus { get; set; } = 150.0;

        [JsonProperty("adultStatBonusPerMotherIntimacy")]
        public double AdultStatBonusPerMotherIntimacy { get; set; } = 20.0;

        [JsonProperty("adultStatBonusPerMotherCharm")]
        public double AdultStatBonusPerMotherCharm { get; set; } = 5.0;

        [JsonProperty("defaultNamePrefix")]
        public string DefaultNamePrefix { get; set; } = "Heir";
    }

    public sealed class AcademySettingsConfig
    {
        [JsonProperty("baseSlotCount")]
        public int BaseSlotCount { get; set; } = 2;

        [JsonProperty("trainingDurationSeconds")]
        public long TrainingDurationSeconds { get; set; } = 10800;

        [JsonProperty("rewardSkillXp")]
        public double RewardSkillXp { get; set; } = 60.0;

        [JsonProperty("rewardAptitudeXp")]
        public double RewardAptitudeXp { get; set; } = 50.0;
    }

    public sealed class CampaignSettingsConfig
    {
        [JsonProperty("defeatSoldierLossRatio")]
        public double DefeatSoldierLossRatio { get; set; } = 0.0;

        [JsonProperty("autoPromoteOfficialRank")]
        public bool AutoPromoteOfficialRank { get; set; } = true;
    }
}
