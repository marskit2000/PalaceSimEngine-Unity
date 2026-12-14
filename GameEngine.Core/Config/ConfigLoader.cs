using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace GameEngine.Core.Config
{
    /// <summary>
    /// Immutable in-memory database of all JSON-loaded game configurations.
    /// </summary>
    public sealed class GameConfigDatabase
    {
        public GameSettingsConfig Settings { get; }
        public IReadOnlyDictionary<string, RetainerConfig> Retainers { get; }
        public IReadOnlyDictionary<string, ConsortConfig> Consorts { get; }
        public IReadOnlyList<VisitDropEntryConfig> VisitDropTable { get; }
        public LevelCurvesConfig LevelCurves { get; }
        public IReadOnlyDictionary<int, OfficialRankConfig> OfficialRanks { get; }
        public IReadOnlyList<OfficialRankConfig> OrderedOfficialRanks { get; }
        public IReadOnlyDictionary<int, CampaignStageConfig> CampaignStages { get; }
        public IReadOnlyList<CampaignStageConfig> OrderedCampaignStages { get; }
        public IReadOnlyDictionary<string, GachaBannerConfig> GachaBanners { get; }
        public IReadOnlyList<GachaBannerConfig> OrderedGachaBanners { get; }

        public GameConfigDatabase(
            GameSettingsConfig settings,
            IEnumerable<RetainerConfig> retainers,
            IEnumerable<ConsortConfig> consorts,
            IEnumerable<VisitDropEntryConfig> visitDropTable,
            LevelCurvesConfig levelCurves,
            IEnumerable<CampaignStageConfig> campaignStages,
            IEnumerable<GachaBannerConfig> gachaBanners = null)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            LevelCurves = levelCurves ?? throw new ArgumentNullException(nameof(levelCurves));

            Retainers = (retainers ?? throw new ArgumentNullException(nameof(retainers)))
                .ToDictionary(r => r.Id, r => r, StringComparer.OrdinalIgnoreCase);

            Consorts = (consorts ?? throw new ArgumentNullException(nameof(consorts)))
                .ToDictionary(c => c.Id, c => c, StringComparer.OrdinalIgnoreCase);

            VisitDropTable = (visitDropTable ?? throw new ArgumentNullException(nameof(visitDropTable))).ToList();

            OrderedOfficialRanks = (levelCurves.OfficialRanks ?? new List<OfficialRankConfig>())
                .OrderBy(r => r.RankId)
                .ToList();
            OfficialRanks = OrderedOfficialRanks.ToDictionary(r => r.RankId, r => r);

            OrderedCampaignStages = (campaignStages ?? throw new ArgumentNullException(nameof(campaignStages)))
                .OrderBy(s => s.StageId)
                .ToList();
            CampaignStages = OrderedCampaignStages.ToDictionary(s => s.StageId, s => s);

            OrderedGachaBanners = (gachaBanners ?? Enumerable.Empty<GachaBannerConfig>()).ToList();
            GachaBanners = OrderedGachaBanners.ToDictionary(b => b.Id, b => b, StringComparer.OrdinalIgnoreCase);
        }

        public OfficialRankConfig GetOfficialRankOrDefault(int rankId)
        {
            if (OfficialRanks.TryGetValue(rankId, out OfficialRankConfig rank))
            {
                return rank;
            }
            return OrderedOfficialRanks.FirstOrDefault();
        }
    }

    /// <summary>
    /// Loads and validates external JSON configuration files from a directory or raw JSON strings
    /// (allowing Unity Resources/Addressables/StreamingAssets integration without Unity dependencies).
    /// </summary>
    public static class ConfigLoader
    {
        public static GameConfigDatabase LoadFromDirectory(string dataDirectoryPath)
        {
            if (string.IsNullOrWhiteSpace(dataDirectoryPath) || !Directory.Exists(dataDirectoryPath))
            {
                throw new DirectoryNotFoundException("Game data directory not found: " + dataDirectoryPath);
            }

            string settingsJson = File.ReadAllText(Path.Combine(dataDirectoryPath, "game_settings.json"));
            string retainersJson = File.ReadAllText(Path.Combine(dataDirectoryPath, "retainers.json"));
            string consortsJson = File.ReadAllText(Path.Combine(dataDirectoryPath, "consorts.json"));
            string visitsJson = File.ReadAllText(Path.Combine(dataDirectoryPath, "consort_visits.json"));
            string levelCurvesJson = File.ReadAllText(Path.Combine(dataDirectoryPath, "level_curves.json"));
            string campaignJson = File.ReadAllText(Path.Combine(dataDirectoryPath, "campaign_stages.json"));
            string gachaPath = Path.Combine(dataDirectoryPath, "gacha_banners.json");
            string gachaJson = File.Exists(gachaPath) ? File.ReadAllText(gachaPath) : null;

            return LoadFromJsonStrings(
                settingsJson,
                retainersJson,
                consortsJson,
                visitsJson,
                levelCurvesJson,
                campaignJson,
                gachaJson);
        }

        public static GameConfigDatabase LoadFromJsonStrings(
            string settingsJson,
            string retainersJson,
            string consortsJson,
            string visitsJson,
            string levelCurvesJson,
            string campaignJson,
            string gachaBannersJson = null)
        {
            var settings = JsonConvert.DeserializeObject<GameSettingsConfig>(settingsJson)
                ?? throw new InvalidDataException("Failed to deserialize game_settings.json.");
            var retainers = JsonConvert.DeserializeObject<RetainerConfigList>(retainersJson)
                ?? throw new InvalidDataException("Failed to deserialize retainers.json.");
            var consorts = JsonConvert.DeserializeObject<ConsortConfigList>(consortsJson)
                ?? throw new InvalidDataException("Failed to deserialize consorts.json.");
            var visits = JsonConvert.DeserializeObject<VisitDropTableConfig>(visitsJson)
                ?? throw new InvalidDataException("Failed to deserialize consort_visits.json.");
            var levelCurves = JsonConvert.DeserializeObject<LevelCurvesConfig>(levelCurvesJson)
                ?? throw new InvalidDataException("Failed to deserialize level_curves.json.");
            var campaign = JsonConvert.DeserializeObject<CampaignStageListConfig>(campaignJson)
                ?? throw new InvalidDataException("Failed to deserialize campaign_stages.json.");

            GachaBannerListConfig gacha = null;
            if (!string.IsNullOrWhiteSpace(gachaBannersJson))
            {
                gacha = JsonConvert.DeserializeObject<GachaBannerListConfig>(gachaBannersJson)
                    ?? throw new InvalidDataException("Failed to deserialize gacha_banners.json.");
            }

            var db = new GameConfigDatabase(
                settings,
                retainers.Retainers,
                consorts.Consorts,
                visits.DropTable,
                levelCurves,
                campaign.Stages,
                gacha?.Banners);

            ValidateDatabase(db);
            return db;
        }

        private static void ValidateDatabase(GameConfigDatabase db)
        {
            foreach (ConsortConfig consort in db.Consorts.Values)
            {
                if (consort.LinkedRetainerIds == null) continue;
                foreach (string retainerId in consort.LinkedRetainerIds)
                {
                    if (!db.Retainers.ContainsKey(retainerId))
                    {
                        throw new InvalidDataException(
                            $"Consort '{consort.Id}' references unknown Retainer '{retainerId}'.");
                    }
                }
            }

            foreach (VisitDropEntryConfig entry in db.VisitDropTable)
            {
                if (entry.Weight <= 0)
                {
                    throw new InvalidDataException($"Visit drop entry '{entry.Id}' must have positive weight.");
                }
                if (!string.IsNullOrEmpty(entry.TargetConsortId) && !db.Consorts.ContainsKey(entry.TargetConsortId))
                {
                    throw new InvalidDataException(
                        $"Visit drop entry '{entry.Id}' references unknown Consort '{entry.TargetConsortId}'.");
                }
            }

            foreach (CampaignStageConfig stage in db.OrderedCampaignStages)
            {
                if (!string.IsNullOrEmpty(stage.UnlockRetainerId) && !db.Retainers.ContainsKey(stage.UnlockRetainerId))
                {
                    throw new InvalidDataException(
                        $"Campaign stage '{stage.StageId}' references unknown Retainer '{stage.UnlockRetainerId}'.");
                }
            }

            foreach (GachaBannerConfig banner in db.OrderedGachaBanners)
            {
                if (banner.Pool == null || banner.Pool.Count == 0)
                {
                    throw new InvalidDataException($"Gacha banner '{banner.Id}' must define at least one pool entry.");
                }
                foreach (GachaPoolEntryConfig entry in banner.Pool)
                {
                    if (entry.Weight <= 0)
                    {
                        throw new InvalidDataException($"Gacha entry '{entry.Id}' in banner '{banner.Id}' must have positive weight.");
                    }
                    if (entry.RewardType == "Retainer" && !db.Retainers.ContainsKey(entry.TargetId))
                    {
                        throw new InvalidDataException($"Gacha entry '{entry.Id}' references unknown Retainer '{entry.TargetId}'.");
                    }
                    if (entry.RewardType == "Consort" && !db.Consorts.ContainsKey(entry.TargetId))
                    {
                        throw new InvalidDataException($"Gacha entry '{entry.Id}' references unknown Consort '{entry.TargetId}'.");
                    }
                    if (entry.RewardType == "Shards" &&
                        !db.Retainers.ContainsKey(entry.TargetId) &&
                        !db.Consorts.ContainsKey(entry.TargetId))
                    {
                        throw new InvalidDataException($"Gacha shard entry '{entry.Id}' references unknown character '{entry.TargetId}'.");
                    }
                }
            }
        }
    }
}
