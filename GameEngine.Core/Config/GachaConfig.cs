using System.Collections.Generic;
using GameEngine.Core.Math;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace GameEngine.Core.Config
{
    [JsonConverter(typeof(StringEnumConverter))]
    public enum GachaRarity
    {
        Common = 1,
        Rare = 2,
        SR = 3,
        SSR = 4,
        UR = 5
    }

    public sealed class GachaBannerListConfig
    {
        [JsonProperty("banners")]
        public List<GachaBannerConfig> Banners { get; set; } = new List<GachaBannerConfig>();
    }

    public sealed class GachaBannerConfig
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("pityGroupId")]
        public string PityGroupId { get; set; }

        [JsonProperty("startUnixTime")]
        public long StartUnixTime { get; set; }

        [JsonProperty("endUnixTime")]
        public long EndUnixTime { get; set; }

        [JsonProperty("ticketItemId")]
        public string TicketItemId { get; set; }

        [JsonProperty("ticketDisplayName")]
        public string TicketDisplayName { get; set; }

        [JsonProperty("ticketCostPerPull")]
        public int TicketCostPerPull { get; set; } = 1;

        [JsonProperty("gemCostPerPull")]
        public BigNumber GemCostPerPull { get; set; } = 100;

        [JsonProperty("tenPullGemCost")]
        public BigNumber TenPullGemCost { get; set; } = 900;

        [JsonProperty("tenPullBonusPulls")]
        public int TenPullBonusPulls { get; set; }

        [JsonProperty("dailyFreePullCooldownSeconds")]
        public long DailyFreePullCooldownSeconds { get; set; } = 86400;

        [JsonProperty("rarityRates")]
        public Dictionary<GachaRarity, double> RarityRates { get; set; } = new Dictionary<GachaRarity, double>();

        [JsonProperty("pity")]
        public GachaPityConfig Pity { get; set; } = new GachaPityConfig();

        [JsonProperty("featuredEntryIds")]
        public List<string> FeaturedEntryIds { get; set; } = new List<string>();

        [JsonProperty("pool")]
        public List<GachaPoolEntryConfig> Pool { get; set; } = new List<GachaPoolEntryConfig>();
    }

    public sealed class GachaPityConfig
    {
        [JsonProperty("srGuaranteeInterval")]
        public int SrGuaranteeInterval { get; set; } = 10;

        [JsonProperty("ssrHardPity")]
        public int SsrHardPity { get; set; } = 50;

        [JsonProperty("urSoftPityStart")]
        public int UrSoftPityStart { get; set; } = 100;

        [JsonProperty("urSoftPityRateIncrement")]
        public double UrSoftPityRateIncrement { get; set; } = 0.025;

        [JsonProperty("urHardPity")]
        public int UrHardPity { get; set; } = 150;

        [JsonProperty("featuredRateUpChance")]
        public double FeaturedRateUpChance { get; set; } = 0.0;
    }

    public sealed class GachaPoolEntryConfig
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("rarity")]
        public GachaRarity Rarity { get; set; }

        [JsonProperty("rewardType")]
        public string RewardType { get; set; }

        [JsonProperty("targetId")]
        public string TargetId { get; set; }

        [JsonProperty("currencyType")]
        public string CurrencyType { get; set; }

        [JsonProperty("amount")]
        public BigNumber Amount { get; set; } = 1;

        [JsonProperty("weight")]
        public double Weight { get; set; } = 1.0;
    }

    public sealed class StarBreakthroughConfig
    {
        [JsonProperty("maxStarLevel")]
        public int MaxStarLevel { get; set; } = 5;

        [JsonProperty("shardCostPerStar")]
        public List<int> ShardCostPerStar { get; set; } = new List<int> { 20, 40, 60, 100, 150 };

        [JsonProperty("retainerAptitudeBonusPerStar")]
        public int RetainerAptitudeBonusPerStar { get; set; } = 3;

        [JsonProperty("retainerMaxLevelBonusPerStar")]
        public int RetainerMaxLevelBonusPerStar { get; set; } = 20;

        [JsonProperty("retainerStatPercentPerStar")]
        public double RetainerStatPercentPerStar { get; set; } = 0.15;

        [JsonProperty("consortBuffPercentBonusPerStar")]
        public double ConsortBuffPercentBonusPerStar { get; set; } = 0.10;

        [JsonProperty("consortCharmBonusPerStar")]
        public int ConsortCharmBonusPerStar { get; set; } = 10;

        [JsonProperty("duplicateShardsByRarity")]
        public Dictionary<string, int> DuplicateShardsByRarity { get; set; } = new Dictionary<string, int>();

        [JsonProperty("unlockShardCostByRarity")]
        public Dictionary<string, int> UnlockShardCostByRarity { get; set; } = new Dictionary<string, int>();

        public int GetShardCostForNextStar(int currentStarLevel)
        {
            if (currentStarLevel < 0 || currentStarLevel >= MaxStarLevel) return 0;
            if (ShardCostPerStar == null || ShardCostPerStar.Count == 0) return 20 * (currentStarLevel + 1);
            int idx = System.Math.Min(currentStarLevel, ShardCostPerStar.Count - 1);
            return ShardCostPerStar[idx];
        }

        public int GetDuplicateShards(string rarity)
        {
            if (!string.IsNullOrEmpty(rarity) && DuplicateShardsByRarity != null)
            {
                foreach (var kvp in DuplicateShardsByRarity)
                {
                    if (string.Equals(kvp.Key, rarity, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return kvp.Value;
                    }
                }
            }
            return 15;
        }

        public int GetUnlockShardCost(string rarity)
        {
            if (!string.IsNullOrEmpty(rarity) && UnlockShardCostByRarity != null)
            {
                foreach (var kvp in UnlockShardCostByRarity)
                {
                    if (string.Equals(kvp.Key, rarity, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return kvp.Value;
                    }
                }
            }
            return 30;
        }
    }
}
