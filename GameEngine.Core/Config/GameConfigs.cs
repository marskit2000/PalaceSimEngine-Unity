using System.Collections.Generic;
using GameEngine.Core.Math;
using Newtonsoft.Json;

namespace GameEngine.Core.Config
{
    public sealed class RetainerConfigList
    {
        [JsonProperty("retainers")]
        public List<RetainerConfig> Retainers { get; set; } = new List<RetainerConfig>();
    }

    public sealed class RetainerConfig
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("specialty")]
        public string Specialty { get; set; }

        [JsonProperty("rarity")]
        public string Rarity { get; set; } = "SR";

        [JsonProperty("isGachaExclusive")]
        public bool IsGachaExclusive { get; set; }

        [JsonProperty("baseAptitude")]
        public int BaseAptitude { get; set; }

        [JsonProperty("baseForce")]
        public BigNumber BaseForce { get; set; }

        [JsonProperty("baseIntelligence")]
        public BigNumber BaseIntelligence { get; set; }

        [JsonProperty("basePolitics")]
        public BigNumber BasePolitics { get; set; }

        [JsonProperty("baseCharisma")]
        public BigNumber BaseCharisma { get; set; }
    }

    public sealed class ConsortConfigList
    {
        [JsonProperty("consorts")]
        public List<ConsortConfig> Consorts { get; set; } = new List<ConsortConfig>();
    }

    public sealed class ConsortConfig
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("rarity")]
        public string Rarity { get; set; } = "SR";

        [JsonProperty("isGachaExclusive")]
        public bool IsGachaExclusive { get; set; }

        [JsonProperty("baseIntimacy")]
        public int BaseIntimacy { get; set; }

        [JsonProperty("baseCharm")]
        public int BaseCharm { get; set; }

        [JsonProperty("baseBuffPercent")]
        public double BaseBuffPercent { get; set; }

        [JsonProperty("buffPercentPerIntimacy")]
        public double BuffPercentPerIntimacy { get; set; }

        [JsonProperty("maxBuffPercent")]
        public double MaxBuffPercent { get; set; } = 5.0;

        [JsonProperty("linkedRetainerIds")]
        public List<string> LinkedRetainerIds { get; set; } = new List<string>();
    }

    public sealed class VisitDropTableConfig
    {
        [JsonProperty("dropTable")]
        public List<VisitDropEntryConfig> DropTable { get; set; } = new List<VisitDropEntryConfig>();
    }

    public sealed class VisitDropEntryConfig
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("weight")]
        public double Weight { get; set; }

        [JsonProperty("rewardType")]
        public string RewardType { get; set; }

        [JsonProperty("targetConsortId")]
        public string TargetConsortId { get; set; }

        [JsonProperty("fallbackIntimacyGain")]
        public int FallbackIntimacyGain { get; set; }

        [JsonProperty("fallbackCharmGain")]
        public int FallbackCharmGain { get; set; }

        [JsonProperty("currencyType")]
        public string CurrencyType { get; set; }

        [JsonProperty("amount")]
        public BigNumber Amount { get; set; }
    }

    public sealed class LevelCurvesConfig
    {
        [JsonProperty("retainerLevelCost")]
        public RetainerLevelCostCurve RetainerLevelCost { get; set; } = new RetainerLevelCostCurve();

        [JsonProperty("retainerStatFormulas")]
        public RetainerStatFormulasConfig RetainerStatFormulas { get; set; } = new RetainerStatFormulasConfig();

        [JsonProperty("starBreakthrough")]
        public StarBreakthroughConfig StarBreakthrough { get; set; } = new StarBreakthroughConfig();

        [JsonProperty("officialRanks")]
        public List<OfficialRankConfig> OfficialRanks { get; set; } = new List<OfficialRankConfig>();
    }

    public sealed class RetainerLevelCostCurve
    {
        [JsonProperty("baseCost")]
        public BigNumber BaseCost { get; set; } = 150;

        [JsonProperty("growthMultiplier")]
        public double GrowthMultiplier { get; set; } = 1.11;

        [JsonProperty("linearOffset")]
        public BigNumber LinearOffset { get; set; } = 50;
    }

    public sealed class RetainerStatFormulasConfig
    {
        [JsonProperty("aptitudeMultiplierPerPoint")]
        public double AptitudeMultiplierPerPoint { get; set; } = 0.1;

        [JsonProperty("baseAptitudeXpCost")]
        public double BaseAptitudeXpCost { get; set; } = 100.0;

        [JsonProperty("aptitudeXpGrowth")]
        public double AptitudeXpGrowth { get; set; } = 1.15;

        [JsonProperty("baseSkillXpCost")]
        public double BaseSkillXpCost { get; set; } = 100.0;

        [JsonProperty("skillXpGrowth")]
        public double SkillXpGrowth { get; set; } = 1.10;

        [JsonProperty("flatBonusPerSkillLevel")]
        public BigNumber FlatBonusPerSkillLevel { get; set; } = 40;
    }

    public sealed class OfficialRankConfig
    {
        [JsonProperty("rankId")]
        public int RankId { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("requiredPrestige")]
        public BigNumber RequiredPrestige { get; set; }

        [JsonProperty("maxRetainerLevel")]
        public int MaxRetainerLevel { get; set; }

        [JsonProperty("bonusLevyCharges")]
        public int BonusLevyCharges { get; set; }

        [JsonProperty("bonusAcademySlots")]
        public int BonusAcademySlots { get; set; }
    }

    public sealed class CampaignStageListConfig
    {
        [JsonProperty("stages")]
        public List<CampaignStageConfig> Stages { get; set; } = new List<CampaignStageConfig>();
    }

    public sealed class CampaignStageConfig
    {
        [JsonProperty("stageId")]
        public int StageId { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("enemyName")]
        public string EnemyName { get; set; }

        [JsonProperty("enemyHp")]
        public BigNumber EnemyHp { get; set; }

        [JsonProperty("rewardSilver")]
        public BigNumber RewardSilver { get; set; }

        [JsonProperty("rewardGrain")]
        public BigNumber RewardGrain { get; set; }

        [JsonProperty("rewardPrestige")]
        public BigNumber RewardPrestige { get; set; }

        [JsonProperty("rewardGems")]
        public BigNumber RewardGems { get; set; }

        [JsonProperty("unlockRetainerId")]
        public string UnlockRetainerId { get; set; }
    }
}
