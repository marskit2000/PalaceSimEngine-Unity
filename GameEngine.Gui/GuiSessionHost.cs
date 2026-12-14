using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameEngine.Core;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Managers;
using GameEngine.Core.Math;
using GameEngine.Core.Random;
using GameEngine.Core.State;
using GameEngine.Core.Time;

namespace GameEngine.Gui
{
    public sealed class HybridTimeProvider : ITimeProvider
    {
        private long _offsetSeconds;

        public long OffsetSeconds => _offsetSeconds;

        public long GetCurrentUnixTimeSeconds()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds() + _offsetSeconds;
        }

        public void AdvanceSeconds(long seconds)
        {
            if (seconds > 0)
            {
                _offsetSeconds += seconds;
            }
        }

        public void ResetOffset()
        {
            _offsetSeconds = 0;
        }
    }

    public sealed class EventLogItem
    {
        public int Id { get; set; }
        public string TimeLabel { get; set; }
        public string EventName { get; set; }
        public string Message { get; set; }
        public string Kind { get; set; }
    }

    public sealed class GuiSessionHost
    {
        private readonly object _sync = new object();
        private readonly string _dataDirectory;
        private readonly HybridTimeProvider _timeProvider;
        private readonly List<EventLogItem> _eventLog = new List<EventLogItem>();
        private int _nextEventId = 1;
        private SimulationEngine _engine;
        private object _lastGachaBatch;

        public GuiSessionHost()
        {
            _dataDirectory = ResolveDataDirectory();
            _timeProvider = new HybridTimeProvider();
            ResetGame();
        }

        private static string ResolveDataDirectory()
        {
            string outputData = Path.Combine(AppContext.BaseDirectory, "Data");
            if (Directory.Exists(outputData)) return outputData;

            DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Data");
                if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "game_settings.json")))
                {
                    return candidate;
                }
                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException("Could not locate /Data directory.");
        }

        public object ResetGame()
        {
            lock (_sync)
            {
                _timeProvider.ResetOffset();
                _eventLog.Clear();
                _nextEventId = 1;
                _lastGachaBatch = null;

                GameConfigDatabase config = ConfigLoader.LoadFromDirectory(_dataDirectory);
                _engine = new SimulationEngine(config, null, _timeProvider, new SystemRandomProvider());
                WireEvents(_engine);
                AddLog("System", "Started new game session from /Data JSON configs.", "info");
                return BuildSnapshotUnsafe("New game started.");
            }
        }

        private void WireEvents(SimulationEngine engine)
        {
            engine.Events.OnCurrencyChanged += e =>
            {
                string sign = e.Delta >= BigNumber.Zero ? "+" : "";
                AddLog("OnCurrencyChanged", $"{e.Currency}: {sign}{e.Delta.ToFormattedString(2)} -> {e.NewAmount.ToFormattedString(2)} ({e.Reason})", "currency");
            };
            engine.Events.OnOfficialRankChanged += e =>
                AddLog("OnOfficialRankChanged", $"Promoted from Rank {e.OldRank} to {e.NewTitle}!", "highlight");
            engine.Events.OnLevyCollected += e =>
                AddLog("OnLevyCollected", $"Collected {e.AmountCollected.ToFormattedString(2)} {e.LevyType}" + (e.GrainConsumed > BigNumber.Zero ? $" (-{e.GrainConsumed.ToFormattedString(2)} Grain)" : ""), "action");
            engine.Events.OnRetainerUnlocked += e =>
                AddLog("OnRetainerUnlocked", $"Unlocked retainer '{e.RetainerId}' ({e.Reason}).", "highlight");
            engine.Events.OnRetainerLeveledUp += e =>
                AddLog("OnRetainerLeveledUp", $"{e.RetainerId} Lv.{e.OldLevel} -> Lv.{e.NewLevel} (-{e.SilverSpent.ToFormattedString(2)} Silver, Power: {e.NewCombatPower.ToFormattedString(2)})", "action");
            engine.Events.OnRetainerTrainingGained += e =>
                AddLog("OnRetainerTrainingGained", $"{e.RetainerId} +{e.SkillXpGained:F0} SkillXP (+{e.SkillLevelsGained} Lv), +{e.AptitudeXpGained:F0} AptXP (+{e.AptitudeLevelsGained} Apt)", "action");
            engine.Events.OnCampaignStageCompleted += e =>
                AddLog("OnCampaignStageCompleted", $"Cleared Stage {e.StageId} ({e.StageName})! Lost {e.SoldiersLost.ToFormattedString(2)} Soldiers; +{e.RewardSilver.ToFormattedString(2)} Silver, +{e.RewardPrestige.ToFormattedString(2)} Prestige.", "highlight");
            engine.Events.OnCampaignStageFailed += e =>
                AddLog("OnCampaignStageFailed", $"Failed Stage {e.StageId} ({e.StageName}). Need {e.RequiredSoldiers.ToFormattedString(2)} Soldiers.", "warn");
            engine.Events.OnConsortUnlocked += e =>
                AddLog("OnConsortUnlocked", $"Unlocked Consort '{e.ConsortId}' (Intimacy {e.Intimacy}, Charm {e.Charm})!", "highlight");
            engine.Events.OnConsortUpdated += e =>
            {
                if (!e.NewlyUnlocked)
                {
                    AddLog("OnConsortUpdated", $"Consort '{e.ConsortId}': Intimacy {e.Intimacy} (+{e.IntimacyDelta}), Charm {e.Charm} (+{e.CharmDelta}).", "action");
                }
            };
            engine.Events.OnVisitCompleted += e =>
                AddLog("OnVisitCompleted", $"{e.Description} -> {e.RewardSummary}", "action");
            engine.Events.OnHeirBorn += e =>
                AddLog("OnHeirBorn", $"{e.Name} was born (Mother: {e.MotherConsortId})!", "highlight");
            engine.Events.OnHeirNurtured += e =>
                AddLog("OnHeirNurtured", $"Nurtured {e.HeirId}: {e.CurrentXp:F0}/{e.RequiredXp:F0} XP" + (e.ReachedAdulthood ? " [ADULT!]" : ""), "action");
            engine.Events.OnHeirGraduated += e =>
                AddLog("OnHeirGraduated", $"{e.Name} reached adulthood! Permanent bonus +{e.PermanentBonus.Force.ToFormattedString(1)} to all 4 attributes.", "highlight");
            engine.Events.OnAcademySlotStarted += e =>
                AddLog("OnAcademySlotStarted", $"Assigned {e.RetainerId} to Academy Slot #{e.SlotIndex + 1}.", "action");
            engine.Events.OnAcademySlotCompleted += e =>
                AddLog("OnAcademySlotCompleted", $"Academy Slot #{e.SlotIndex + 1} finished for {e.RetainerId} (+{e.SkillXpAwarded:F0} SkillXP, +{e.AptitudeXpAwarded:F0} AptXP).", "highlight");
            engine.Events.OnOfflineProgressProcessed += r =>
                AddLog("OnOfflineProgressProcessed", $"Offline {FormatDuration(r.DeltaTimeSeconds)}: +{r.AccruedSilver.ToFormattedString(2)} Silver, +{r.AccruedGrain.ToFormattedString(2)} Grain, +{r.AccruedSoldiers.ToFormattedString(2)} Soldiers, {r.CompletedAcademySessions.Count} Academy done.", "highlight");
            engine.Events.OnGachaPulled += e =>
            {
                int ur = e.Results.Count(x => x.Rarity == GachaRarity.UR);
                int ssr = e.Results.Count(x => x.Rarity == GachaRarity.SSR);
                string cost = e.WasFreePull ? "FREE" : $"{e.TicketsSpent} Tickets, {e.GemsSpent.ToFormattedString(0)} Gems";
                AddLog("OnGachaPulled", $"Pulled {e.PullCount}x on {e.BannerName} ({cost}) -> UR:{ur}, SSR:{ssr}.", ur > 0 || ssr > 0 ? "highlight" : "action");
            };
            engine.Events.OnRetainerBreakthrough += e =>
                AddLog("OnRetainerBreakthrough", $"Retainer {e.CharacterId} Star {e.OldStarLevel} -> {e.NewStarLevel} (-{e.ShardsSpent} shards, Power: {e.NewCombatPower.ToFormattedString(2)})", "highlight");
            engine.Events.OnConsortBreakthrough += e =>
                AddLog("OnConsortBreakthrough", $"Consort {e.CharacterId} Star {e.OldStarLevel} -> {e.NewStarLevel} (-{e.ShardsSpent} shards, Power: {e.NewCombatPower.ToFormattedString(2)})", "highlight");
            engine.Events.OnInventoryChanged += e =>
            {
                string sign = e.Delta >= 0 ? "+" : "";
                AddLog("OnInventoryChanged", $"{e.ItemId}: {sign}{e.Delta} -> {e.NewCount} ({e.Reason})", "currency");
            };
        }

        private void AddLog(string eventName, string message, string kind)
        {
            long now = _timeProvider.GetCurrentUnixTimeSeconds();
            string timeLabel = DateTimeOffset.FromUnixTimeSeconds(now).ToLocalTime().ToString("MM-dd HH:mm:ss");
            _eventLog.Insert(0, new EventLogItem
            {
                Id = _nextEventId++,
                TimeLabel = timeLabel,
                EventName = eventName,
                Message = message,
                Kind = kind
            });
            if (_eventLog.Count > 80)
            {
                _eventLog.RemoveAt(_eventLog.Count - 1);
            }
        }

        public object GetSnapshot()
        {
            lock (_sync)
            {
                _engine.SyncAllTimers();
                return BuildSnapshotUnsafe(null);
            }
        }

        public object CollectLevy(string levyTypeStr)
        {
            lock (_sync)
            {
                if (!Enum.TryParse(levyTypeStr, true, out LevyType levyType))
                {
                    return BuildSnapshotUnsafe("Invalid levy type: " + levyTypeStr, false);
                }

                LevyResult res = _engine.Levies.CollectLevy(levyType);
                string msg = res.Success
                    ? $"Collected {res.AmountCollected.ToFormattedString(2)} {levyType}."
                    : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success);
            }
        }

        public object CollectAllLevies()
        {
            lock (_sync)
            {
                var results = _engine.Levies.CollectAllAvailableLevies();
                string msg = results.Count > 0
                    ? $"Collected {results.Count} available levies."
                    : "No levies available to collect right now.";
                return BuildSnapshotUnsafe(msg, results.Count > 0);
            }
        }

        public object LevelUpRetainer(string retainerId, int count)
        {
            lock (_sync)
            {
                count = System.Math.Max(1, System.Math.Min(50, count));
                int done = 0;
                for (int i = 0; i < count; i++)
                {
                    if (!_engine.Retainers.LevelUpRetainer(retainerId)) break;
                    done++;
                }

                string msg = done > 0
                    ? $"Leveled up {retainerId} by +{done}."
                    : $"Cannot level up {retainerId} (insufficient Silver or at Rank level cap).";
                return BuildSnapshotUnsafe(msg, done > 0);
            }
        }

        public object ChallengeCampaignStage()
        {
            lock (_sync)
            {
                CampaignBattleResult res = _engine.Campaign.ChallengeCurrentStage();
                string msg = res.Victory
                    ? $"Victory at Stage {res.StageId} ({res.StageName})! Lost {res.SoldiersLost.ToFormattedString(2)} Soldiers."
                    : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Victory);
            }
        }

        public object PerformVisit()
        {
            lock (_sync)
            {
                VisitResult res = _engine.Consorts.PerformVisit();
                string msg = res.Success
                    ? $"Visit: {res.Description}"
                    : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success);
            }
        }

        public object RandomSummon()
        {
            lock (_sync)
            {
                SummonResult res = _engine.Consorts.RandomSummon();
                string msg = res.Success
                    ? $"Summoned {res.ConsortId} (+{res.IntimacyXpGained:F0} Intimacy XP)" + (res.HeirBorn ? $" - New Heir born: {res.NewbornHeir.Name}!" : ".")
                    : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success);
            }
        }

        public object NurtureHeir(string heirId)
        {
            lock (_sync)
            {
                NurtureResult res = _engine.Heirs.NurtureHeir(heirId);
                string msg = res.Success
                    ? (res.ReachedAdulthood ? $"Heir {heirId} graduated to adulthood!" : $"Nurtured {heirId} (+{res.XpGained:F0} XP).")
                    : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success);
            }
        }

        public object NurtureAllReadyHeirs()
        {
            lock (_sync)
            {
                var results = _engine.Heirs.NurtureAllReadyHeirs();
                string msg = results.Count > 0
                    ? $"Nurtured {results.Count} ready heir(s)."
                    : "No heirs ready for nurture right now.";
                return BuildSnapshotUnsafe(msg, results.Count > 0);
            }
        }

        public object AssignAcademy(int slotIndex, string retainerId)
        {
            lock (_sync)
            {
                bool ok = _engine.Academy.AssignRetainer(slotIndex, retainerId);
                string msg = ok
                    ? $"Assigned {retainerId} to Academy Slot #{slotIndex + 1}."
                    : "Could not assign retainer (slot occupied, retainer already training, or invalid).";
                return BuildSnapshotUnsafe(msg, ok);
            }
        }

        public object CollectAcademy()
        {
            lock (_sync)
            {
                var done = _engine.Academy.ProcessCompletedTimers();
                string msg = done.Count > 0
                    ? $"Completed {done.Count} Academy training session(s)."
                    : "No Academy timers have finished yet.";
                return BuildSnapshotUnsafe(msg, done.Count > 0);
            }
        }

        public object PullGacha(string bannerId, int count, string modeStr)
        {
            lock (_sync)
            {
                if (!Enum.TryParse(modeStr ?? "AutoTicketsFirst", true, out GachaPaymentMode mode))
                {
                    mode = GachaPaymentMode.AutoTicketsFirst;
                }

                GachaPullBatchResult res = _engine.Gacha.Pull(bannerId, count, mode);
                if (res.Success)
                {
                    _lastGachaBatch = new
                    {
                        bannerId = res.BannerId,
                        bannerName = res.BannerName,
                        pullCount = res.PullCount,
                        bonusPullCount = res.BonusPullCount,
                        ticketsSpent = res.TicketsSpent,
                        gemsSpent = res.GemsSpent.ToFormattedString(0),
                        wasFreePull = res.WasFreePull,
                        results = res.Results.Select(x => new
                        {
                            entryId = x.EntryId,
                            rarity = x.Rarity.ToString(),
                            rewardType = x.RewardType,
                            targetId = x.TargetId,
                            displayName = x.DisplayName,
                            isNew = x.IsNew,
                            isDuplicate = x.IsDuplicate,
                            isFeatured = x.IsFeatured,
                            triggeredPity = x.TriggeredPity,
                            isBonusPull = x.IsBonusPull,
                            shardsAwarded = x.ShardsAwarded,
                            currencyAwarded = x.CurrencyAwarded?.ToString(),
                            currencyAmount = x.CurrencyAwarded.HasValue ? x.CurrencyAmount.ToFormattedString(2) : null
                        }).ToList()
                    };
                }

                string msg = res.Success
                    ? $"Pulled {res.PullCount}x on {res.BannerName}!"
                    : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success);
            }
        }

        public object BreakthroughRetainer(string retainerId)
        {
            lock (_sync)
            {
                bool ok = _engine.Retainers.BreakthroughRetainer(retainerId);
                return BuildSnapshotUnsafe(ok ? $"Star Breakthrough succeeded for {retainerId}!" : $"Cannot breakthrough {retainerId}.", ok);
            }
        }

        public object UnlockRetainerFromShards(string retainerId)
        {
            lock (_sync)
            {
                bool ok = _engine.Retainers.UnlockRetainerFromShards(retainerId);
                return BuildSnapshotUnsafe(ok ? $"Recruited {retainerId} using shards!" : $"Insufficient shards for {retainerId}.", ok);
            }
        }

        public object BreakthroughConsort(string consortId)
        {
            lock (_sync)
            {
                bool ok = _engine.Consorts.BreakthroughConsort(consortId);
                return BuildSnapshotUnsafe(ok ? $"Star Breakthrough succeeded for {consortId}!" : $"Cannot breakthrough {consortId}.", ok);
            }
        }

        public object UnlockConsortFromShards(string consortId)
        {
            lock (_sync)
            {
                bool ok = _engine.Consorts.UnlockConsortFromShards(consortId);
                return BuildSnapshotUnsafe(ok ? $"Unlocked {consortId} using shards!" : $"Insufficient shards for {consortId}.", ok);
            }
        }

        public object AdvanceTime(long seconds, bool simulateOfflineReload)
        {
            lock (_sync)
            {
                if (seconds <= 0) return BuildSnapshotUnsafe("Advance seconds must be positive.", false);

                if (simulateOfflineReload)
                {
                    string saved = _engine.SaveToJson();
                    _timeProvider.AdvanceSeconds(seconds);
                    OfflineProgressReport report = _engine.LoadFromJson(saved, processOfflineProgress: true);
                    string msg = $"Simulated {FormatDuration(seconds)} offline: +{report.AccruedSilver.ToFormattedString(2)} Silver, +{report.AccruedGrain.ToFormattedString(2)} Grain, +{report.AccruedSoldiers.ToFormattedString(2)} Soldiers, {report.CompletedAcademySessions.Count} Academy done.";
                    return BuildSnapshotUnsafe(msg, true);
                }
                else
                {
                    _timeProvider.AdvanceSeconds(seconds);
                    _engine.SyncAllTimers();
                    AddLog("TimeTravel", $"Fast-forwarded clock by {FormatDuration(seconds)}.", "info");
                    return BuildSnapshotUnsafe($"Fast-forwarded {FormatDuration(seconds)}.", true);
                }
            }
        }

        public string ExportSaveJson()
        {
            lock (_sync)
            {
                return _engine.SaveToJson();
            }
        }

        public object ImportSaveJson(string json, bool processOffline)
        {
            lock (_sync)
            {
                try
                {
                    _engine.LoadFromJson(json, processOfflineProgress: processOffline);
                    AddLog("SaveManager", "Loaded PlayerState from JSON.", "info");
                    return BuildSnapshotUnsafe("Loaded PlayerState from JSON.", true);
                }
                catch (Exception ex)
                {
                    return BuildSnapshotUnsafe("Failed to load JSON: " + ex.Message, false);
                }
            }
        }

        private object BuildSnapshotUnsafe(string toastMessage, bool toastSuccess = true)
        {
            long now = _timeProvider.GetCurrentUnixTimeSeconds();
            PlayerState state = _engine.State;
            Attributes totalAttrs = _engine.Retainers.GetTotalPlayerAttributes();
            OfficialRankConfig currentRank = _engine.Config.GetOfficialRankOrDefault(state.OfficialRank);
            OfficialRankConfig nextRank = _engine.Config.OrderedOfficialRanks.FirstOrDefault(r => r.RankId > state.OfficialRank);

            int maxRetainerLevel = currentRank?.MaxRetainerLevel ?? 100;

            var levies = new[] { LevyType.Silver, LevyType.Grain, LevyType.Soldiers }.Select(lt => new
            {
                type = lt.ToString(),
                charges = _engine.Levies.GetAvailableCharges(lt),
                maxCharges = _engine.Levies.GetMaxCharges(),
                secondsUntilNext = _engine.Levies.GetSecondsUntilNextCharge(lt),
                uncappedOutput = _engine.Levies.CalculateLevyOutput(lt).ToFormattedString(2),
                effectiveOutput = _engine.Levies.CalculateEffectiveLevyOutput(lt).ToFormattedString(2),
                scalingAttr = lt == LevyType.Silver ? "Politics" : (lt == LevyType.Grain ? "Intelligence" : "Charisma (capped by Grain)")
            }).ToList();

            StarBreakthroughConfig starCfg = _engine.Config.LevelCurves.StarBreakthrough;

            var ownedRetainers = state.Retainers.Values
                .OrderByDescending(r => _engine.Retainers.CalculateRetainerPower(r.Id))
                .Select(r =>
                {
                    RetainerConfig cfg = _engine.Config.Retainers[r.Id];
                    Attributes attrs = _engine.Retainers.CalculateRetainerAttributes(r.Id);
                    BigNumber cost = _engine.Retainers.GetLevelUpCost(r.Id);
                    return new
                    {
                        id = r.Id,
                        name = cfg.Name,
                        title = cfg.Title,
                        specialty = cfg.Specialty,
                        rarity = cfg.Rarity,
                        level = r.Level,
                        maxLevel = _engine.Retainers.GetMaxLevelForRetainer(r.Id),
                        starLevel = r.StarLevel,
                        maxStarLevel = starCfg.MaxStarLevel,
                        shardsOwned = state.GetItemCount(PlayerState.GetShardItemId(r.Id)),
                        nextStarShardCost = _engine.Retainers.GetBreakthroughShardCost(r.Id),
                        canBreakthrough = _engine.Retainers.CanBreakthroughRetainer(r.Id),
                        aptitude = r.Aptitude,
                        aptitudeMultiplier = _engine.Retainers.GetAptitudeMultiplier(r.Aptitude),
                        skillLevel = r.SkillLevel,
                        skillXp = System.Math.Round(r.SkillXp, 1),
                        requiredSkillXp = System.Math.Round(_engine.Retainers.GetRequiredSkillXp(r.SkillLevel), 1),
                        aptitudeXp = System.Math.Round(r.AptitudeXp, 1),
                        requiredAptitudeXp = System.Math.Round(_engine.Retainers.GetRequiredAptitudeXp(r.Aptitude), 1),
                        consortBuffPercent = System.Math.Round(_engine.Retainers.GetConsortBuffPercent(r.Id) * 100.0, 1),
                        force = attrs.Force.ToFormattedString(2),
                        intelligence = attrs.Intelligence.ToFormattedString(2),
                        politics = attrs.Politics.ToFormattedString(2),
                        charisma = attrs.Charisma.ToFormattedString(2),
                        power = attrs.Total.ToFormattedString(2),
                        levelUpCost = cost.ToFormattedString(2),
                        canLevelUp = _engine.Retainers.CanLevelUp(r.Id),
                        inAcademy = _engine.Academy.IsRetainerInTraining(r.Id)
                    };
                }).ToList();

            var lockedRetainers = _engine.Config.Retainers.Values
                .Where(cfg => !state.Retainers.ContainsKey(cfg.Id))
                .Select(cfg => new
                {
                    id = cfg.Id,
                    name = cfg.Name,
                    title = cfg.Title,
                    specialty = cfg.Specialty,
                    rarity = cfg.Rarity,
                    isGachaExclusive = cfg.IsGachaExclusive,
                    baseAptitude = cfg.BaseAptitude,
                    shardsOwned = state.GetItemCount(PlayerState.GetShardItemId(cfg.Id)),
                    unlockShardCost = starCfg.GetUnlockShardCost(cfg.Rarity),
                    canUnlockFromShards = _engine.Retainers.CanUnlockRetainerFromShards(cfg.Id)
                }).ToList();

            CampaignStageConfig currentStageCfg = _engine.Campaign.GetCurrentStageConfig();
            BigNumber reqSoldiers = currentStageCfg != null
                ? _engine.Campaign.EstimateSoldiersRequired(currentStageCfg.StageId)
                : BigNumber.Zero;

            var stages = _engine.Config.OrderedCampaignStages.Select(s => new
            {
                stageId = s.StageId,
                name = s.Name,
                enemyName = s.EnemyName,
                enemyHp = s.EnemyHp.ToFormattedString(2),
                rewardSilver = s.RewardSilver.ToFormattedString(2),
                rewardGrain = s.RewardGrain.ToFormattedString(2),
                rewardPrestige = s.RewardPrestige.ToFormattedString(2),
                rewardGems = s.RewardGems.ToFormattedString(2),
                unlockRetainerId = s.UnlockRetainerId,
                status = s.StageId <= state.HighestClearedStage ? "cleared" : (s.StageId == state.CampaignStage ? "current" : "locked")
            }).ToList();

            var ownedConsorts = state.Consorts.Values
                .OrderBy(c => c.Id, StringComparer.OrdinalIgnoreCase)
                .Select(c =>
                {
                    ConsortConfig cfg = _engine.Config.Consorts[c.Id];
                    double starBonus = c.StarLevel * starCfg.ConsortBuffPercentBonusPerStar;
                    double buff = System.Math.Min(cfg.MaxBuffPercent + starBonus, cfg.BaseBuffPercent + c.Intimacy * cfg.BuffPercentPerIntimacy + starBonus);
                    return new
                    {
                        id = c.Id,
                        name = cfg.Name,
                        title = cfg.Title,
                        rarity = cfg.Rarity,
                        starLevel = c.StarLevel,
                        maxStarLevel = starCfg.MaxStarLevel,
                        shardsOwned = state.GetItemCount(PlayerState.GetShardItemId(c.Id)),
                        nextStarShardCost = _engine.Consorts.GetBreakthroughShardCost(c.Id),
                        canBreakthrough = _engine.Consorts.CanBreakthroughConsort(c.Id),
                        intimacy = c.Intimacy,
                        charm = c.Charm,
                        intimacyXp = System.Math.Round(c.IntimacyXp, 1),
                        intimacyXpPerLevel = _engine.Config.Settings.Consort.IntimacyXpPerLevel,
                        buffPercent = System.Math.Round(buff * 100.0, 1),
                        linkedRetainers = cfg.LinkedRetainerIds.Select(rid =>
                            _engine.Config.Retainers.TryGetValue(rid, out RetainerConfig rc) ? $"{rc.Name} ({rid})" : rid).ToList()
                    };
                }).ToList();

            var lockedConsorts = _engine.Config.Consorts.Values
                .Where(cfg => !state.Consorts.ContainsKey(cfg.Id))
                .Select(cfg => new
                {
                    id = cfg.Id,
                    name = cfg.Name,
                    title = cfg.Title,
                    rarity = cfg.Rarity,
                    isGachaExclusive = cfg.IsGachaExclusive,
                    linkedRetainers = cfg.LinkedRetainerIds,
                    shardsOwned = state.GetItemCount(PlayerState.GetShardItemId(cfg.Id)),
                    unlockShardCost = starCfg.GetUnlockShardCost(cfg.Rarity),
                    canUnlockFromShards = _engine.Consorts.CanUnlockConsortFromShards(cfg.Id)
                }).ToList();

            var activeHeirs = state.ActiveHeirs.Select(h => new
            {
                id = h.Id,
                name = h.Name,
                motherId = h.MotherConsortId,
                motherName = _engine.Config.Consorts.TryGetValue(h.MotherConsortId ?? "", out ConsortConfig mc) ? mc.Name : h.MotherConsortId,
                currentXp = System.Math.Round(h.CurrentNurtureXp, 1),
                requiredXp = System.Math.Round(h.RequiredNurtureXp, 1),
                nurtureCount = h.NurtureCount,
                isReady = _engine.Heirs.IsReadyToNurture(h),
                cooldownRemaining = _engine.Heirs.GetSecondsUntilNextNurture(h.Id)
            }).ToList();

            var adultHeirs = state.AdultHeirs.OrderByDescending(h => h.EndUnixTime).Select(h => new
            {
                id = h.Id,
                name = h.Name,
                motherName = _engine.Config.Consorts.TryGetValue(h.MotherConsortId ?? "", out ConsortConfig mc) ? mc.Name : h.MotherConsortId,
                bonusPerAttr = h.PermanentStatBonus.Force.ToFormattedString(1),
                totalBonus = h.PermanentStatBonus.Total.ToFormattedString(2)
            }).ToList();

            _engine.Academy.EnsureSlotCount();
            var academySlots = state.AcademySlots.Select(slot => new
            {
                slotIndex = slot.SlotIndex,
                isOccupied = slot.IsOccupied,
                retainerId = slot.RetainerId,
                retainerName = slot.IsOccupied && _engine.Config.Retainers.TryGetValue(slot.RetainerId, out RetainerConfig rc) ? rc.Name : null,
                remainingSeconds = slot.IsOccupied ? System.Math.Max(0, slot.EndUnixTime - now) : 0,
                isComplete = slot.IsOccupied && now >= slot.EndUnixTime,
                rewardSkillXp = slot.RewardSkillXp,
                rewardAptitudeXp = slot.RewardAptitudeXp
            }).ToList();

            return new
            {
                toast = toastMessage == null ? null : new { message = toastMessage, success = toastSuccess },
                clock = new
                {
                    unixTime = now,
                    formatted = DateTimeOffset.FromUnixTimeSeconds(now).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
                    offsetLabel = _timeProvider.OffsetSeconds == 0 ? "Live" : "+" + FormatDuration(_timeProvider.OffsetSeconds)
                },
                player = new
                {
                    officialRank = state.OfficialRank,
                    rankTitle = currentRank?.Title ?? ("Rank " + state.OfficialRank),
                    nextRankTitle = nextRank?.Title,
                    prestige = state.Prestige.ToFormattedString(2),
                    nextRankPrestige = nextRank?.RequiredPrestige.ToFormattedString(2),
                    combatPower = _engine.Retainers.GetTotalCombatPower().ToFormattedString(2),
                    force = totalAttrs.Force.ToFormattedString(2),
                    intelligence = totalAttrs.Intelligence.ToFormattedString(2),
                    politics = totalAttrs.Politics.ToFormattedString(2),
                    charisma = totalAttrs.Charisma.ToFormattedString(2),
                    silver = state.Silver.ToFormattedString(2),
                    grain = state.Grain.ToFormattedString(2),
                    soldiers = state.Soldiers.ToFormattedString(2),
                    gems = state.Gems.ToFormattedString(2),
                    heirPermanentBonusTotal = state.PermanentHeirBonuses.Total.ToFormattedString(2)
                },
                levies,
                retainers = new
                {
                    owned = ownedRetainers,
                    locked = lockedRetainers
                },
                campaign = new
                {
                    highestCleared = state.HighestClearedStage,
                    totalStages = _engine.Config.OrderedCampaignStages.Count,
                    current = currentStageCfg == null ? null : new
                    {
                        stageId = currentStageCfg.StageId,
                        name = currentStageCfg.Name,
                        enemyName = currentStageCfg.EnemyName,
                        enemyHp = currentStageCfg.EnemyHp.ToFormattedString(2),
                        requiredSoldiers = reqSoldiers.ToFormattedString(2),
                        canWin = state.Soldiers >= reqSoldiers,
                        rewardSilver = currentStageCfg.RewardSilver.ToFormattedString(2),
                        rewardGrain = currentStageCfg.RewardGrain.ToFormattedString(2),
                        rewardPrestige = currentStageCfg.RewardPrestige.ToFormattedString(2),
                        rewardGems = currentStageCfg.RewardGems.ToFormattedString(2),
                        unlockRetainerId = currentStageCfg.UnlockRetainerId
                    },
                    stages
                },
                consorts = new
                {
                    visitStamina = _engine.Consorts.GetAvailableVisitStamina(),
                    maxVisitStamina = _engine.Config.Settings.Consort.MaxVisitStamina,
                    visitNextSeconds = state.VisitStamina.GetSecondsUntilNextCharge(now, _engine.Config.Settings.Consort.MaxVisitStamina, _engine.Config.Settings.Consort.VisitStaminaRechargeSeconds),
                    summonEnergy = _engine.Consorts.GetAvailableSummonEnergy(),
                    maxSummonEnergy = _engine.Config.Settings.Consort.MaxSummonEnergy,
                    summonNextSeconds = state.SummonEnergy.GetSecondsUntilNextCharge(now, _engine.Config.Settings.Consort.MaxSummonEnergy, _engine.Config.Settings.Consort.SummonEnergyRechargeSeconds),
                    owned = ownedConsorts,
                    locked = lockedConsorts
                },
                heirs = new
                {
                    maxActive = _engine.Config.Settings.Heir.MaxActiveHeirs,
                    active = activeHeirs,
                    adult = adultHeirs
                },
                academy = new
                {
                    durationSeconds = _engine.Config.Settings.Academy.TrainingDurationSeconds,
                    rewardSkillXp = _engine.Config.Settings.Academy.RewardSkillXp,
                    rewardAptitudeXp = _engine.Config.Settings.Academy.RewardAptitudeXp,
                    slots = academySlots
                },
                gacha = new
                {
                    banners = _engine.Config.OrderedGachaBanners.Select(b =>
                    {
                        GachaBannerState bst = _engine.Gacha.GetOrCreateBannerState(b);
                        return new
                        {
                            id = b.Id,
                            name = b.Name,
                            description = b.Description,
                            ticketItemId = b.TicketItemId,
                            ticketDisplayName = b.TicketDisplayName,
                            ownedTickets = state.GetItemCount(b.TicketItemId),
                            gemCostPerPull = b.GemCostPerPull.ToFormattedString(0),
                            tenPullGemCost = b.TenPullGemCost.ToFormattedString(0),
                            tenPullBonusPulls = b.TenPullBonusPulls,
                            urRatePct = System.Math.Round((b.RarityRates.ContainsKey(GachaRarity.UR) ? b.RarityRates[GachaRarity.UR] : 0) * 100.0, 2),
                            effectiveUrRatePct = System.Math.Round(_engine.Gacha.GetCurrentEffectiveUrRate(b.Id) * 100.0, 2),
                            ssrRatePct = System.Math.Round((b.RarityRates.ContainsKey(GachaRarity.SSR) ? b.RarityRates[GachaRarity.SSR] : 0) * 100.0, 2),
                            srRatePct = System.Math.Round((b.RarityRates.ContainsKey(GachaRarity.SR) ? b.RarityRates[GachaRarity.SR] : 0) * 100.0, 2),
                            rareRatePct = System.Math.Round((b.RarityRates.ContainsKey(GachaRarity.Rare) ? b.RarityRates[GachaRarity.Rare] : 0) * 100.0, 2),
                            commonRatePct = System.Math.Round((b.RarityRates.ContainsKey(GachaRarity.Common) ? b.RarityRates[GachaRarity.Common] : 0) * 100.0, 2),
                            pullsSinceLastUR = bst.PullsSinceLastUR,
                            urHardPity = b.Pity?.UrHardPity ?? 0,
                            urSoftPityStart = b.Pity?.UrSoftPityStart ?? 0,
                            pullsSinceLastSSR = bst.PullsSinceLastSSR,
                            ssrHardPity = b.Pity?.SsrHardPity ?? 0,
                            pullsSinceLastSR = bst.PullsSinceLastSR,
                            srGuaranteeInterval = b.Pity?.SrGuaranteeInterval ?? 10,
                            guaranteedFeaturedUR = bst.GuaranteedFeaturedUR,
                            totalPulls = bst.TotalPulls,
                            freePullAvailable = _engine.Gacha.IsDailyFreePullAvailable(b.Id),
                            freePullCooldownSec = _engine.Gacha.GetSecondsUntilFreePull(b.Id)
                        };
                    }).ToList(),
                    lastBatch = _lastGachaBatch
                },
                events = _eventLog.Take(50).ToList()
            };
        }

        private static string FormatDuration(long totalSeconds)
        {
            if (totalSeconds < 60) return $"{totalSeconds}s";
            if (totalSeconds < 3600) return $"{totalSeconds / 60}m {totalSeconds % 60}s";
            long hours = totalSeconds / 3600;
            long mins = (totalSeconds % 3600) / 60;
            if (hours < 24) return mins > 0 ? $"{hours}h {mins}m" : $"{hours}h";
            long days = hours / 24;
            long remHours = hours % 24;
            return remHours > 0 ? $"{days}d {remHours}h" : $"{days}d";
        }
    }
}
