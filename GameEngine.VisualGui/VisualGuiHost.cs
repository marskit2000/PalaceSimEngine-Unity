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

namespace GameEngine.VisualGui
{
    public sealed class HybridTimeProvider : ITimeProvider
    {
        private long _offsetSeconds;
        public long OffsetSeconds => _offsetSeconds;

        public long GetCurrentUnixTimeSeconds() => DateTimeOffset.UtcNow.ToUnixTimeSeconds() + _offsetSeconds;

        public void AdvanceSeconds(long seconds)
        {
            if (seconds > 0) _offsetSeconds += seconds;
        }

        public void ResetOffset() => _offsetSeconds = 0;
    }

    public sealed class ChronicleItem
    {
        public int Id { get; set; }
        public string TimeLabel { get; set; }
        public string EventName { get; set; }
        public string Message { get; set; }
        public string Kind { get; set; }
    }

    public sealed class VisualGuiHost
    {
        private readonly object _sync = new object();
        private readonly string _dataDirectory;
        private readonly HybridTimeProvider _timeProvider;
        private readonly List<ChronicleItem> _chronicle = new List<ChronicleItem>();
        private int _nextId = 1;
        private SimulationEngine _engine;

        public VisualGuiHost()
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
                _chronicle.Clear();
                _nextId = 1;

                GameConfigDatabase config = ConfigLoader.LoadFromDirectory(_dataDirectory);
                _engine = new SimulationEngine(config, null, _timeProvider, new SystemRandomProvider());
                WireEvents(_engine);
                AddChronicle("Court", "Assumed office at the Imperial Estate.", "highlight");
                return BuildSnapshotUnsafe("A new imperial tenure begins!", true);
            }
        }

        private void WireEvents(SimulationEngine engine)
        {
            engine.Events.OnCurrencyChanged += e =>
            {
                string sign = e.Delta >= BigNumber.Zero ? "+" : "";
                AddChronicle("Treasury", $"{e.Currency} {sign}{e.Delta.ToFormattedString(2)} ({e.Reason})", "currency");
            };
            engine.Events.OnOfficialRankChanged += e =>
                AddChronicle("Promotion", $"Promoted to {e.NewTitle}!", "highlight");
            engine.Events.OnLevyCollected += e =>
                AddChronicle("Levy", $"Collected {e.AmountCollected.ToFormattedString(2)} {e.LevyType}" + (e.GrainConsumed > BigNumber.Zero ? $" (-{e.GrainConsumed.ToFormattedString(2)} Grain)" : ""), "action");
            engine.Events.OnRetainerUnlocked += e =>
                AddChronicle("Recruitment", $"Recruited {GetRetainerName(e.RetainerId)}!", "highlight");
            engine.Events.OnRetainerLeveledUp += e =>
                AddChronicle("Retainer", $"{GetRetainerName(e.RetainerId)} reached Lv.{e.NewLevel} (Power: {e.NewCombatPower.ToFormattedString(2)})", "action");
            engine.Events.OnRetainerTrainingGained += e =>
                AddChronicle("Academy", $"{GetRetainerName(e.RetainerId)} gained +{e.SkillXpGained:F0} SkillXP, +{e.AptitudeXpGained:F0} AptXP", "action");
            engine.Events.OnCampaignStageCompleted += e =>
                AddChronicle("Victory", $"Conquered Stage {e.StageId}: {e.StageName}! Lost {e.SoldiersLost.ToFormattedString(2)} Soldiers.", "highlight");
            engine.Events.OnCampaignStageFailed += e =>
                AddChronicle("Defeat", $"Repelled at Stage {e.StageId}: {e.StageName}. Required {e.RequiredSoldiers.ToFormattedString(2)} Soldiers.", "warn");
            engine.Events.OnConsortUnlocked += e =>
                AddChronicle("Pavilion", $"{GetConsortName(e.ConsortId)} joined your court!", "highlight");
            engine.Events.OnConsortUpdated += e =>
            {
                if (!e.NewlyUnlocked)
                {
                    AddChronicle("Pavilion", $"{GetConsortName(e.ConsortId)}: Intimacy {e.Intimacy} (+{e.IntimacyDelta}), Charm {e.Charm} (+{e.CharmDelta}).", "action");
                }
            };
            engine.Events.OnVisitCompleted += e =>
                AddChronicle("Visit", $"{e.Description} — {e.RewardSummary}", "action");
            engine.Events.OnHeirBorn += e =>
                AddChronicle("Nursery", $"{e.Name} was born to {GetConsortName(e.MotherConsortId)}!", "highlight");
            engine.Events.OnHeirNurtured += e =>
                AddChronicle("Nursery", $"Nurtured {e.HeirId}: {e.CurrentXp:F0}/{e.RequiredXp:F0} XP" + (e.ReachedAdulthood ? " [GRADUATED!]" : ""), "action");
            engine.Events.OnHeirGraduated += e =>
                AddChronicle("Nursery", $"{e.Name} came of age! +{e.PermanentBonus.Force.ToFormattedString(1)} to all attributes.", "highlight");
            engine.Events.OnAcademySlotStarted += e =>
                AddChronicle("Academy", $"{GetRetainerName(e.RetainerId)} entered Study Hall #{e.SlotIndex + 1}.", "action");
            engine.Events.OnAcademySlotCompleted += e =>
                AddChronicle("Academy", $"{GetRetainerName(e.RetainerId)} graduated Study Hall #{e.SlotIndex + 1}.", "highlight");
            engine.Events.OnOfflineProgressProcessed += r =>
                AddChronicle("Offline", $"Away {FormatDuration(r.DeltaTimeSeconds)}: +{r.AccruedSilver.ToFormattedString(2)} Silver, +{r.AccruedGrain.ToFormattedString(2)} Grain, +{r.AccruedSoldiers.ToFormattedString(2)} Soldiers.", "highlight");
            engine.Events.OnGachaPulled += e =>
            {
                int ur = e.Results.Count(x => x.Rarity == GachaRarity.UR);
                int ssr = e.Results.Count(x => x.Rarity == GachaRarity.SSR);
                string cost = e.WasFreePull ? "FREE" : $"{e.TicketsSpent} Tickets, {e.GemsSpent.ToFormattedString(0)} Gems";
                AddChronicle("Gacha", $"Summoned {e.PullCount}x on {e.BannerName} ({cost}) -> UR:{ur}, SSR:{ssr}", ur > 0 || ssr > 0 ? "highlight" : "action");
            };
            engine.Events.OnRetainerBreakthrough += e =>
                AddChronicle("Breakthrough", $"{GetRetainerName(e.CharacterId)} ascended to ★{e.NewStarLevel} (-{e.ShardsSpent} shards)!", "highlight");
            engine.Events.OnConsortBreakthrough += e =>
                AddChronicle("Breakthrough", $"{GetConsortName(e.CharacterId)} ascended to ★{e.NewStarLevel} (-{e.ShardsSpent} shards)!", "highlight");
        }

        private string GetRetainerName(string id)
        {
            return _engine.Config.Retainers.TryGetValue(id ?? "", out RetainerConfig cfg) ? cfg.Name : id;
        }

        private string GetConsortName(string id)
        {
            return _engine.Config.Consorts.TryGetValue(id ?? "", out ConsortConfig cfg) ? cfg.Name : id;
        }

        private void AddChronicle(string eventName, string message, string kind)
        {
            long now = _timeProvider.GetCurrentUnixTimeSeconds();
            string timeLabel = DateTimeOffset.FromUnixTimeSeconds(now).ToLocalTime().ToString("HH:mm:ss");
            _chronicle.Insert(0, new ChronicleItem
            {
                Id = _nextId++,
                TimeLabel = timeLabel,
                EventName = eventName,
                Message = message,
                Kind = kind
            });
            if (_chronicle.Count > 60) _chronicle.RemoveAt(_chronicle.Count - 1);
        }

        public object GetSnapshot()
        {
            lock (_sync)
            {
                _engine.SyncAllTimers();
                return BuildSnapshotUnsafe(null, true);
            }
        }

        public object CollectLevy(string levyTypeStr)
        {
            lock (_sync)
            {
                if (!Enum.TryParse(levyTypeStr, true, out LevyType levyType))
                {
                    return BuildSnapshotUnsafe("Unknown levy type.", false);
                }

                LevyResult res = _engine.Levies.CollectLevy(levyType);
                var pops = new List<string>();
                if (res.Success) pops.Add($"+{res.AmountCollected.ToFormattedString(2)} {levyType}");
                string msg = res.Success ? $"Collected {res.AmountCollected.ToFormattedString(2)} {levyType}." : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success, floatingPopups: pops);
            }
        }

        public object CollectAllLevies()
        {
            lock (_sync)
            {
                var results = _engine.Levies.CollectAllAvailableLevies();
                var pops = new List<string>();
                BigNumber s = BigNumber.Zero, g = BigNumber.Zero, m = BigNumber.Zero;
                foreach (LevyResult r in results)
                {
                    if (r.LevyType == LevyType.Silver) s += r.AmountCollected;
                    else if (r.LevyType == LevyType.Grain) g += r.AmountCollected;
                    else if (r.LevyType == LevyType.Soldiers) m += r.AmountCollected;
                }
                if (s > BigNumber.Zero) pops.Add($"+{s.ToFormattedString(2)} Silver");
                if (g > BigNumber.Zero) pops.Add($"+{g.ToFormattedString(2)} Grain");
                if (m > BigNumber.Zero) pops.Add($"+{m.ToFormattedString(2)} Soldiers");

                string msg = results.Count > 0 ? $"Collected {results.Count} court levies!" : "No levy charges ready yet.";
                return BuildSnapshotUnsafe(msg, results.Count > 0, floatingPopups: pops);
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

                var pops = new List<string>();
                if (done > 0) pops.Add($"{GetRetainerName(retainerId)} +{done} Lv!");
                string msg = done > 0
                    ? $"Promoted {GetRetainerName(retainerId)} by +{done} level(s)."
                    : $"Cannot upgrade {GetRetainerName(retainerId)} (need Silver or higher Official Rank).";
                return BuildSnapshotUnsafe(msg, done > 0, floatingPopups: pops);
            }
        }

        public object ChallengeCampaignStage()
        {
            lock (_sync)
            {
                CampaignBattleResult res = _engine.Campaign.ChallengeCurrentStage();
                var pops = new List<string>();
                if (res.Victory)
                {
                    pops.Add($"STAGE {res.StageId} CLEARED!");
                    if (res.RewardSilver > BigNumber.Zero) pops.Add($"+{res.RewardSilver.ToFormattedString(2)} Silver");
                    if (res.RewardPrestige > BigNumber.Zero) pops.Add($"+{res.RewardPrestige.ToFormattedString(2)} Prestige");
                    if (!string.IsNullOrEmpty(res.UnlockedRetainerId)) pops.Add($"UNLOCKED {GetRetainerName(res.UnlockedRetainerId)}!");
                }
                else
                {
                    pops.Add("INSUFFICIENT SOLDIERS!");
                }

                object battleOutcome = new
                {
                    victory = res.Victory,
                    stageId = res.StageId,
                    stageName = res.StageName,
                    enemyHp = res.EnemyHp.ToFormattedString(2),
                    playerForce = res.PlayerTotalForce.ToFormattedString(2),
                    requiredSoldiers = res.RequiredSoldiers.ToFormattedString(2),
                    soldiersLost = res.SoldiersLost.ToFormattedString(2),
                    rewardSilver = res.RewardSilver.ToFormattedString(2),
                    rewardGrain = res.RewardGrain.ToFormattedString(2),
                    rewardPrestige = res.RewardPrestige.ToFormattedString(2),
                    rewardGems = res.RewardGems.ToFormattedString(2),
                    unlockedRetainerName = string.IsNullOrEmpty(res.UnlockedRetainerId) ? null : GetRetainerName(res.UnlockedRetainerId),
                    failureReason = res.FailureReason
                };

                string msg = res.Victory
                    ? $"Victory at Stage {res.StageId}: {res.StageName}!"
                    : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Victory, floatingPopups: pops, battleOutcome: battleOutcome);
            }
        }

        public object PerformVisit()
        {
            lock (_sync)
            {
                VisitResult res = _engine.Consorts.PerformVisit();
                var pops = new List<string>();
                if (res.Success)
                {
                    if (res.ConsortUnlocked) pops.Add($"NEW CONSORT: {GetConsortName(res.ConsortId)}!");
                    else if (res.ShardsGained > 0) pops.Add($"+{res.ShardsGained} {GetConsortName(res.ConsortId)} Shards");
                    else if (res.IntimacyGained > 0 || res.CharmGained > 0) pops.Add($"+{res.IntimacyGained} Intimacy / +{res.CharmGained} Charm");
                    else if (res.CurrencyAwarded.HasValue) pops.Add($"+{res.CurrencyAmount.ToFormattedString(2)} {res.CurrencyAwarded.Value}");
                }

                object encounter = !res.Success ? null : new
                {
                    kind = "visit",
                    title = res.Description,
                    consortId = res.ConsortId,
                    consortName = string.IsNullOrEmpty(res.ConsortId) ? null : GetConsortName(res.ConsortId),
                    consortUnlocked = res.ConsortUnlocked,
                    intimacyGained = res.IntimacyGained,
                    charmGained = res.CharmGained,
                    shardsGained = res.ShardsGained,
                    currency = res.CurrencyAwarded?.ToString(),
                    currencyAmount = res.CurrencyAwarded.HasValue ? res.CurrencyAmount.ToFormattedString(2) : null
                };

                string msg = res.Success ? res.Description : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success, floatingPopups: pops, encounter: encounter);
            }
        }

        public object RandomSummon()
        {
            lock (_sync)
            {
                SummonResult res = _engine.Consorts.RandomSummon();
                var pops = new List<string>();
                if (res.Success)
                {
                    string cName = GetConsortName(res.ConsortId);
                    AddChronicle("Summon", $"Summoned {cName} (+{res.IntimacyXpGained:F0} Intimacy XP)" + (res.HeirBorn ? $" — {res.NewbornHeir.Name} born!" : "."), res.HeirBorn ? "highlight" : "action");
                    pops.Add($"+{res.IntimacyXpGained:F0} Intimacy XP");
                    if (res.HeirBorn) pops.Add($"HEIR BORN: {res.NewbornHeir.Name}!");
                }

                object encounter = !res.Success ? null : new
                {
                    kind = "summon",
                    title = $"Private Audience with {GetConsortName(res.ConsortId)}",
                    consortId = res.ConsortId,
                    consortName = GetConsortName(res.ConsortId),
                    intimacyXpGained = System.Math.Round(res.IntimacyXpGained, 1),
                    intimacyLevelsGained = res.IntimacyLevelsGained,
                    heirBorn = res.HeirBorn,
                    heirName = res.NewbornHeir?.Name
                };

                string msg = res.Success
                    ? $"Summoned {GetConsortName(res.ConsortId)} (+{res.IntimacyXpGained:F0} XP)" + (res.HeirBorn ? $" — {res.NewbornHeir.Name} born!" : "")
                    : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success, floatingPopups: pops, encounter: encounter);
            }
        }

        public object NurtureHeir(string heirId)
        {
            lock (_sync)
            {
                NurtureResult res = _engine.Heirs.NurtureHeir(heirId);
                var pops = new List<string>();
                if (res.Success)
                {
                    pops.Add(res.ReachedAdulthood ? $"HEIR GRADUATED! +{res.PermanentBonusGranted.Total.ToFormattedString(1)} Power" : $"+{res.XpGained:F0} Growth XP");
                }
                string msg = res.Success
                    ? (res.ReachedAdulthood ? $"{heirId} reached adulthood!" : $"Nurtured {heirId} (+{res.XpGained:F0} XP).")
                    : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success, floatingPopups: pops);
            }
        }

        public object NurtureAllReadyHeirs()
        {
            lock (_sync)
            {
                var results = _engine.Heirs.NurtureAllReadyHeirs();
                var pops = new List<string>();
                int grads = results.Count(r => r.ReachedAdulthood);
                if (results.Count > 0) pops.Add($"Nurtured {results.Count} Heir(s)");
                if (grads > 0) pops.Add($"{grads} Heir(s) Graduated!");
                string msg = results.Count > 0 ? $"Nurtured {results.Count} heir(s)." : "No heirs ready to nurture.";
                return BuildSnapshotUnsafe(msg, results.Count > 0, floatingPopups: pops);
            }
        }

        public object AssignAcademy(int slotIndex, string retainerId)
        {
            lock (_sync)
            {
                bool ok = _engine.Academy.AssignRetainer(slotIndex, retainerId);
                string msg = ok
                    ? $"Assigned {GetRetainerName(retainerId)} to Study Hall #{slotIndex + 1}."
                    : "Unable to assign retainer to that slot.";
                return BuildSnapshotUnsafe(msg, ok);
            }
        }

        public object CollectAcademy()
        {
            lock (_sync)
            {
                var done = _engine.Academy.ProcessCompletedTimers();
                var pops = new List<string>();
                if (done.Count > 0) pops.Add($"{done.Count} Training Complete!");
                string msg = done.Count > 0 ? $"Completed {done.Count} Academy session(s)!" : "No completed training sessions yet.";
                return BuildSnapshotUnsafe(msg, done.Count > 0, floatingPopups: pops);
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
                var pops = new List<string>();
                object reveal = null;

                if (res.Success)
                {
                    int urCount = res.Results.Count(x => x.Rarity == GachaRarity.UR);
                    int ssrCount = res.Results.Count(x => x.Rarity == GachaRarity.SSR);
                    if (urCount > 0) pops.Add($"🌟 MYTHIC UR x{urCount}!!");
                    else if (ssrCount > 0) pops.Add($"✨ SSR x{ssrCount}!");
                    else pops.Add($"Summoned {res.PullCount}x!");

                    reveal = new
                    {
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

                string msg = res.Success ? $"Summoned {res.PullCount}x on {res.BannerName}!" : res.FailureReason;
                return BuildSnapshotUnsafe(msg, res.Success, floatingPopups: pops, gachaReveal: reveal);
            }
        }

        public object BreakthroughRetainer(string retainerId)
        {
            lock (_sync)
            {
                bool ok = _engine.Retainers.BreakthroughRetainer(retainerId);
                var pops = ok ? new List<string> { $"★ {GetRetainerName(retainerId)} BREAKTHROUGH!" } : null;
                return BuildSnapshotUnsafe(ok ? $"{GetRetainerName(retainerId)} ascended a Star!" : "Not enough shards or already max Star.", ok, floatingPopups: pops);
            }
        }

        public object UnlockRetainerFromShards(string retainerId)
        {
            lock (_sync)
            {
                bool ok = _engine.Retainers.UnlockRetainerFromShards(retainerId);
                var pops = ok ? new List<string> { $"🎉 RECRUITED {GetRetainerName(retainerId)}!" } : null;
                return BuildSnapshotUnsafe(ok ? $"Recruited {GetRetainerName(retainerId)} from shards!" : "Insufficient shards.", ok, floatingPopups: pops);
            }
        }

        public object BreakthroughConsort(string consortId)
        {
            lock (_sync)
            {
                bool ok = _engine.Consorts.BreakthroughConsort(consortId);
                var pops = ok ? new List<string> { $"★ {GetConsortName(consortId)} BREAKTHROUGH!" } : null;
                return BuildSnapshotUnsafe(ok ? $"{GetConsortName(consortId)} ascended a Star!" : "Not enough shards or already max Star.", ok, floatingPopups: pops);
            }
        }

        public object UnlockConsortFromShards(string consortId)
        {
            lock (_sync)
            {
                bool ok = _engine.Consorts.UnlockConsortFromShards(consortId);
                var pops = ok ? new List<string> { $"🌸 WELCOMED {GetConsortName(consortId)}!" } : null;
                return BuildSnapshotUnsafe(ok ? $"Welcomed {GetConsortName(consortId)} from shards!" : "Insufficient shards.", ok, floatingPopups: pops);
            }
        }

        public object AdvanceTime(long seconds, bool simulateOfflineReload)
        {
            lock (_sync)
            {
                if (seconds <= 0) return BuildSnapshotUnsafe("Invalid time jump.", false);
                var pops = new List<string>();

                if (simulateOfflineReload)
                {
                    string saved = _engine.SaveToJson();
                    _timeProvider.AdvanceSeconds(seconds);
                    OfflineProgressReport report = _engine.LoadFromJson(saved, processOfflineProgress: true);
                    if (report.AccruedSilver > BigNumber.Zero) pops.Add($"+{report.AccruedSilver.ToFormattedString(2)} Silver");
                    if (report.AccruedGrain > BigNumber.Zero) pops.Add($"+{report.AccruedGrain.ToFormattedString(2)} Grain");
                    if (report.AccruedSoldiers > BigNumber.Zero) pops.Add($"+{report.AccruedSoldiers.ToFormattedString(2)} Soldiers");

                    object offlineModal = new
                    {
                        duration = FormatDuration(report.DeltaTimeSeconds),
                        silver = report.AccruedSilver.ToFormattedString(2),
                        grain = report.AccruedGrain.ToFormattedString(2),
                        soldiers = report.AccruedSoldiers.ToFormattedString(2),
                        academyDone = report.CompletedAcademySessions.Count,
                        readyHeirs = report.ReadyHeirsCount
                    };

                    return BuildSnapshotUnsafe($"Returned after {FormatDuration(seconds)} offline!", true, floatingPopups: pops, offlineReport: offlineModal);
                }

                _timeProvider.AdvanceSeconds(seconds);
                _engine.SyncAllTimers();
                AddChronicle("Time", $"Fast-forwarded {FormatDuration(seconds)}.", "info");
                pops.Add($"+{FormatDuration(seconds)}");
                return BuildSnapshotUnsafe($"Advanced time by {FormatDuration(seconds)}.", true, floatingPopups: pops);
            }
        }

        public string ExportSaveJson()
        {
            lock (_sync) return _engine.SaveToJson();
        }

        public object ImportSaveJson(string json, bool processOffline)
        {
            lock (_sync)
            {
                try
                {
                    _engine.LoadFromJson(json, processOfflineProgress: processOffline);
                    AddChronicle("Archive", "Restored imperial ledger from JSON.", "highlight");
                    return BuildSnapshotUnsafe("Loaded PlayerState from JSON!", true);
                }
                catch (Exception ex)
                {
                    return BuildSnapshotUnsafe("Failed to load JSON: " + ex.Message, false);
                }
            }
        }

        private object BuildSnapshotUnsafe(
            string toastMessage,
            bool toastSuccess,
            List<string> floatingPopups = null,
            object battleOutcome = null,
            object encounter = null,
            object offlineReport = null,
            object gachaReveal = null)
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
                scalingAttr = lt == LevyType.Silver ? "Politics" : (lt == LevyType.Grain ? "Intelligence" : "Charisma (uses Grain)")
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
                        linkedRetainers = cfg.LinkedRetainerIds.Select(GetRetainerName).ToList()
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
                    linkedRetainers = cfg.LinkedRetainerIds.Select(GetRetainerName).ToList(),
                    shardsOwned = state.GetItemCount(PlayerState.GetShardItemId(cfg.Id)),
                    unlockShardCost = starCfg.GetUnlockShardCost(cfg.Rarity),
                    canUnlockFromShards = _engine.Consorts.CanUnlockConsortFromShards(cfg.Id)
                }).ToList();

            var activeHeirs = state.ActiveHeirs.Select(h => new
            {
                id = h.Id,
                name = h.Name,
                motherId = h.MotherConsortId,
                motherName = GetConsortName(h.MotherConsortId),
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
                motherId = h.MotherConsortId,
                motherName = GetConsortName(h.MotherConsortId),
                bonusPerAttr = h.PermanentStatBonus.Force.ToFormattedString(1),
                totalBonus = h.PermanentStatBonus.Total.ToFormattedString(2)
            }).ToList();

            _engine.Academy.EnsureSlotCount();
            var academySlots = state.AcademySlots.Select(slot => new
            {
                slotIndex = slot.SlotIndex,
                isOccupied = slot.IsOccupied,
                retainerId = slot.RetainerId,
                retainerName = slot.IsOccupied ? GetRetainerName(slot.RetainerId) : null,
                remainingSeconds = slot.IsOccupied ? System.Math.Max(0, slot.EndUnixTime - now) : 0,
                isComplete = slot.IsOccupied && now >= slot.EndUnixTime,
                rewardSkillXp = slot.RewardSkillXp,
                rewardAptitudeXp = slot.RewardAptitudeXp
            }).ToList();

            int totalLevyCharges = levies.Sum(l => l.charges);
            int upgradeableRetainers = ownedRetainers.Count(r => r.canLevelUp);
            int consortActions = _engine.Consorts.GetAvailableVisitStamina() + _engine.Consorts.GetAvailableSummonEnergy();
            int readyHeirsCount = activeHeirs.Count(h => h.isReady);
            int academyReadyOrEmpty = academySlots.Count(s => !s.isOccupied || s.isComplete);
            bool canWinStage = currentStageCfg != null && state.Soldiers >= reqSoldiers;

            var gachaBanners = _engine.Config.OrderedGachaBanners.Select(b =>
            {
                GachaBannerState bst = _engine.Gacha.GetOrCreateBannerState(b);
                var featuredTargets = (b.FeaturedEntryIds ?? new List<string>())
                    .Select(fid => b.Pool.FirstOrDefault(pe => string.Equals(pe.Id, fid, StringComparison.OrdinalIgnoreCase)))
                    .Where(pe => pe != null)
                    .Select(pe => new
                    {
                        rewardType = pe.RewardType,
                        targetId = pe.TargetId,
                        name = pe.RewardType == "Retainer" ? GetRetainerName(pe.TargetId) : GetConsortName(pe.TargetId)
                    }).ToList();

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
                    guaranteedFeaturedUR = bst.GuaranteedFeaturedUR,
                    totalPulls = bst.TotalPulls,
                    freePullAvailable = _engine.Gacha.IsDailyFreePullAvailable(b.Id),
                    freePullCooldownSec = _engine.Gacha.GetSecondsUntilFreePull(b.Id),
                    featured = featuredTargets
                };
            }).ToList();

            int gachaReadyCount = gachaBanners.Count(b => b.freePullAvailable) + (int)gachaBanners.Sum(b => b.ownedTickets);

            return new
            {
                toast = toastMessage == null ? null : new { message = toastMessage, success = toastSuccess },
                floatingPopups = floatingPopups ?? new List<string>(),
                battleOutcome,
                encounter,
                offlineReport,
                gachaReveal,
                badges = new
                {
                    levies = totalLevyCharges,
                    retainers = upgradeableRetainers,
                    campaign = canWinStage ? 1 : 0,
                    consorts = consortActions,
                    heirs = readyHeirsCount,
                    academy = academyReadyOrEmpty,
                    gacha = gachaReadyCount
                },
                clock = new
                {
                    unixTime = now,
                    formatted = DateTimeOffset.FromUnixTimeSeconds(now).ToLocalTime().ToString("MMM dd · HH:mm:ss"),
                    offsetLabel = _timeProvider.OffsetSeconds == 0 ? "Live" : "+" + FormatDuration(_timeProvider.OffsetSeconds)
                },
                player = new
                {
                    officialRank = state.OfficialRank,
                    rankTitle = currentRank?.Title ?? ("Rank " + state.OfficialRank),
                    nextRankTitle = nextRank?.Title,
                    prestige = state.Prestige.ToFormattedString(2),
                    nextRankPrestige = nextRank?.RequiredPrestige.ToFormattedString(2),
                    prestigeProgressPct = nextRank != null && nextRank.RequiredPrestige > BigNumber.Zero
                        ? System.Math.Min(100.0, (state.Prestige / nextRank.RequiredPrestige).ToDouble() * 100.0)
                        : 100.0,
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
                retainers = new { owned = ownedRetainers, locked = lockedRetainers },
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
                        canWin = canWinStage,
                        rewardSilver = currentStageCfg.RewardSilver.ToFormattedString(2),
                        rewardGrain = currentStageCfg.RewardGrain.ToFormattedString(2),
                        rewardPrestige = currentStageCfg.RewardPrestige.ToFormattedString(2),
                        rewardGems = currentStageCfg.RewardGems.ToFormattedString(2),
                        unlockRetainerId = currentStageCfg.UnlockRetainerId,
                        unlockRetainerName = string.IsNullOrEmpty(currentStageCfg.UnlockRetainerId) ? null : GetRetainerName(currentStageCfg.UnlockRetainerId)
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
                    banners = gachaBanners
                },
                events = _chronicle.Take(40).ToList()
            };
        }

        private static string FormatDuration(long totalSeconds)
        {
            if (totalSeconds < 60) return $"{totalSeconds}s";
            if (totalSeconds < 3600) return $"{totalSeconds / 60}m";
            long hours = totalSeconds / 3600;
            long mins = (totalSeconds % 3600) / 60;
            if (hours < 24) return mins > 0 ? $"{hours}h {mins}m" : $"{hours}h";
            long days = hours / 24;
            long remHours = hours % 24;
            return remHours > 0 ? $"{days}d {remHours}h" : $"{days}d";
        }
    }
}
