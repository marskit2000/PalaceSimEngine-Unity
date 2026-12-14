using System;
using System.Collections.Generic;
using System.Linq;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;

namespace GameEngine.Core.Managers
{
    public enum GachaPaymentMode
    {
        AutoTicketsFirst,
        TicketsOnly,
        GemsOnly,
        FreePull
    }

    public sealed class GachaPullBatchResult
    {
        public bool Success { get; set; }
        public string BannerId { get; set; }
        public string BannerName { get; set; }
        public int PullCount { get; set; }
        public int BonusPullCount { get; set; }
        public string TicketItemId { get; set; }
        public long TicketsSpent { get; set; }
        public BigNumber GemsSpent { get; set; }
        public bool WasFreePull { get; set; }
        public List<GachaPullItemResult> Results { get; set; } = new List<GachaPullItemResult>();
        public string FailureReason { get; set; }
    }

    /// <summary>
    /// Two-stage data-driven Gacha engine supporting UR (0.5%) / SSR / SR / R rarity tiers,
    /// Soft & Hard Pity, 50/50 Featured UR guarantee, Summon Tickets + Gems payment,
    /// daily free pulls, and duplicate-to-shard conversion (Option B).
    /// </summary>
    public sealed class GachaManager
    {
        private readonly SimulationContext _ctx;
        private readonly RetainerManager _retainers;
        private readonly ConsortManager _consorts;

        public GachaManager(SimulationContext context, RetainerManager retainerManager, ConsortManager consortManager)
        {
            _ctx = context ?? throw new ArgumentNullException(nameof(context));
            _retainers = retainerManager ?? throw new ArgumentNullException(nameof(retainerManager));
            _consorts = consortManager ?? throw new ArgumentNullException(nameof(consortManager));
        }

        public GachaBannerConfig GetBannerConfig(string bannerId)
        {
            if (string.IsNullOrEmpty(bannerId)) return null;
            return _ctx.Config.GachaBanners.TryGetValue(bannerId, out GachaBannerConfig cfg) ? cfg : null;
        }

        public bool IsBannerActive(string bannerId)
        {
            GachaBannerConfig banner = GetBannerConfig(bannerId);
            if (banner == null) return false;
            long now = _ctx.Time.GetCurrentUnixTimeSeconds();
            if (banner.StartUnixTime > 0 && now < banner.StartUnixTime) return false;
            if (banner.EndUnixTime > 0 && now > banner.EndUnixTime) return false;
            return true;
        }

        public GachaBannerState GetOrCreateBannerState(GachaBannerConfig banner)
        {
            string key = string.IsNullOrEmpty(banner.PityGroupId) ? banner.Id : banner.PityGroupId;
            if (!_ctx.State.GachaStates.TryGetValue(key, out GachaBannerState state))
            {
                state = new GachaBannerState { PityGroupId = key };
                _ctx.State.GachaStates[key] = state;
            }
            return state;
        }

        public bool IsDailyFreePullAvailable(string bannerId)
        {
            GachaBannerConfig banner = GetBannerConfig(bannerId);
            if (banner == null || !IsBannerActive(bannerId)) return false;
            if (banner.DailyFreePullCooldownSeconds <= 0) return false;

            GachaBannerState state = GetOrCreateBannerState(banner);
            if (state.LastFreePullUnixTimestamp <= 0) return true;

            long elapsed = _ctx.Time.GetCurrentUnixTimeSeconds() - state.LastFreePullUnixTimestamp;
            return elapsed >= banner.DailyFreePullCooldownSeconds;
        }

        public long GetSecondsUntilFreePull(string bannerId)
        {
            GachaBannerConfig banner = GetBannerConfig(bannerId);
            if (banner == null || banner.DailyFreePullCooldownSeconds <= 0) return 0;

            GachaBannerState state = GetOrCreateBannerState(banner);
            if (state.LastFreePullUnixTimestamp <= 0) return 0;

            long elapsed = _ctx.Time.GetCurrentUnixTimeSeconds() - state.LastFreePullUnixTimestamp;
            return System.Math.Max(0, banner.DailyFreePullCooldownSeconds - elapsed);
        }

        public double GetCurrentEffectiveUrRate(string bannerId)
        {
            GachaBannerConfig banner = GetBannerConfig(bannerId);
            if (banner == null) return 0.0;
            GachaBannerState state = GetOrCreateBannerState(banner);
            return CalculateEffectiveUrRate(banner, state.PullsSinceLastUR + 1);
        }

        public GachaPullBatchResult PullFree(string bannerId)
        {
            return Pull(bannerId, 1, GachaPaymentMode.FreePull);
        }

        public GachaPullBatchResult Pull(string bannerId, int count = 1, GachaPaymentMode paymentMode = GachaPaymentMode.AutoTicketsFirst)
        {
            GachaBannerConfig banner = GetBannerConfig(bannerId);
            if (banner == null)
            {
                return Fail(bannerId, "Unknown Gacha banner: " + bannerId);
            }

            if (!IsBannerActive(bannerId))
            {
                return Fail(bannerId, $"Banner '{banner.Name}' is not currently active.");
            }

            if (count <= 0 || count > 100)
            {
                return Fail(bannerId, "Pull count must be between 1 and 100.");
            }

            GachaBannerState bannerState = GetOrCreateBannerState(banner);
            long ticketsToSpend = 0;
            BigNumber gemsToSpend = BigNumber.Zero;
            bool isFree = false;

            if (!TryComputePayment(banner, bannerState, count, paymentMode, out ticketsToSpend, out gemsToSpend, out isFree, out string payErr))
            {
                return Fail(bannerId, payErr);
            }

            // Deduct payment atomically
            if (isFree)
            {
                bannerState.LastFreePullUnixTimestamp = _ctx.Time.GetCurrentUnixTimeSeconds();
            }
            else
            {
                if (ticketsToSpend > 0 && !_ctx.TrySpendItem(banner.TicketItemId, ticketsToSpend, "GachaPull:" + banner.Id))
                {
                    return Fail(bannerId, "Insufficient Summon Tickets.");
                }
                if (gemsToSpend > BigNumber.Zero && !_ctx.TrySpendCurrency(CurrencyType.Gems, gemsToSpend, "GachaPull:" + banner.Id))
                {
                    // Refund tickets if gem deduction failed unexpectedly
                    if (ticketsToSpend > 0) _ctx.AddItem(banner.TicketItemId, ticketsToSpend, "GachaRefund");
                    return Fail(bannerId, "Insufficient Gems.");
                }
            }

            int bonusPulls = (!isFree && count >= 10 && banner.TenPullBonusPulls > 0)
                ? (count / 10) * banner.TenPullBonusPulls
                : 0;
            int totalRolls = count + bonusPulls;

            var results = new List<GachaPullItemResult>(totalRolls);
            for (int i = 0; i < totalRolls; i++)
            {
                GachaPullItemResult item = ExecuteSingleRoll(banner, bannerState);
                if (i >= count)
                {
                    item.IsBonusPull = true;
                }
                results.Add(item);
            }

            var evt = new GachaPulledEventArgs
            {
                BannerId = banner.Id,
                BannerName = banner.Name,
                PullCount = totalRolls,
                BonusPullCount = bonusPulls,
                TicketItemId = banner.TicketItemId,
                TicketsSpent = ticketsToSpend,
                GemsSpent = gemsToSpend,
                WasFreePull = isFree,
                Results = results
            };
            _ctx.Events.RaiseGachaPulled(evt);

            return new GachaPullBatchResult
            {
                Success = true,
                BannerId = banner.Id,
                BannerName = banner.Name,
                PullCount = totalRolls,
                BonusPullCount = bonusPulls,
                TicketItemId = banner.TicketItemId,
                TicketsSpent = ticketsToSpend,
                GemsSpent = gemsToSpend,
                WasFreePull = isFree,
                Results = results
            };
        }

        private bool TryComputePayment(
            GachaBannerConfig banner,
            GachaBannerState state,
            int count,
            GachaPaymentMode mode,
            out long ticketsToSpend,
            out BigNumber gemsToSpend,
            out bool isFree,
            out string error)
        {
            ticketsToSpend = 0;
            gemsToSpend = BigNumber.Zero;
            isFree = false;
            error = null;

            if (mode == GachaPaymentMode.FreePull)
            {
                if (count != 1)
                {
                    error = "Daily free pull only supports 1 pull at a time.";
                    return false;
                }
                if (!IsDailyFreePullAvailable(banner.Id))
                {
                    error = $"Daily free pull is on cooldown ({GetSecondsUntilFreePull(banner.Id)}s remaining).";
                    return false;
                }
                isFree = true;
                return true;
            }

            int tPerPull = System.Math.Max(1, banner.TicketCostPerPull);
            long ownedTickets = string.IsNullOrEmpty(banner.TicketItemId) ? 0 : _ctx.State.GetItemCount(banner.TicketItemId);

            if (mode == GachaPaymentMode.TicketsOnly)
            {
                long required = (long)count * tPerPull;
                if (ownedTickets < required)
                {
                    error = $"Insufficient {banner.TicketDisplayName ?? "Summon Tickets"} (Need {required}, Have {ownedTickets}).";
                    return false;
                }
                ticketsToSpend = required;
                return true;
            }

            if (mode == GachaPaymentMode.GemsOnly)
            {
                gemsToSpend = ComputeGemCost(banner, count);
                if (_ctx.State.Gems < gemsToSpend)
                {
                    error = $"Insufficient Gems (Need {gemsToSpend.ToFormattedString(0)}, Have {_ctx.State.Gems.ToFormattedString(0)}).";
                    return false;
                }
                return true;
            }

            // AutoTicketsFirst: spend as many complete pulls in Tickets as owned, then cover remainder with Gems
            long pullsCoveredByTickets = System.Math.Min(count, ownedTickets / tPerPull);
            int remainingPulls = count - (int)pullsCoveredByTickets;
            ticketsToSpend = pullsCoveredByTickets * tPerPull;
            gemsToSpend = remainingPulls > 0 ? ComputeGemCost(banner, remainingPulls) : BigNumber.Zero;

            if (_ctx.State.Gems < gemsToSpend)
            {
                error = $"Insufficient Tickets & Gems (Tickets usable: {ticketsToSpend}, Additional Gems needed: {gemsToSpend.ToFormattedString(0)}, Have {_ctx.State.Gems.ToFormattedString(0)}).";
                return false;
            }

            return true;
        }

        public static BigNumber ComputeGemCost(GachaBannerConfig banner, int pullCount)
        {
            if (pullCount <= 0) return BigNumber.Zero;
            int tenPacks = pullCount / 10;
            int singles = pullCount % 10;
            BigNumber tenCost = banner.TenPullGemCost > BigNumber.Zero
                ? banner.TenPullGemCost
                : banner.GemCostPerPull * new BigNumber(10);
            return (tenCost * new BigNumber(tenPacks)) + (banner.GemCostPerPull * new BigNumber(singles));
        }

        private GachaPullItemResult ExecuteSingleRoll(GachaBannerConfig banner, GachaBannerState state)
        {
            state.TotalPulls += 1;
            state.PullsSinceLastSR += 1;
            state.PullsSinceLastSSR += 1;
            state.PullsSinceLastUR += 1;

            // Stage 1: Determine Rarity Tier (with Soft/Hard Pity)
            bool triggeredPity = false;
            GachaRarity rarity = RollRarityTier(banner, state, out triggeredPity);

            if (rarity == GachaRarity.UR)
            {
                state.PullsSinceLastUR = 0;
                state.PullsSinceLastSSR = 0;
                state.PullsSinceLastSR = 0;
            }
            else if (rarity == GachaRarity.SSR)
            {
                state.PullsSinceLastSSR = 0;
                state.PullsSinceLastSR = 0;
            }
            else if (rarity == GachaRarity.SR)
            {
                state.PullsSinceLastSR = 0;
            }

            // Stage 2: Pick Item from Rarity Pool (with 50/50 Featured UR Guarantee)
            bool isFeatured = false;
            GachaPoolEntryConfig entry = RollPoolEntry(banner, state, rarity, out isFeatured);

            // Stage 3: Grant Reward (with Duplicate -> Shards conversion)
            return ApplyPoolReward(banner, entry, triggeredPity, isFeatured);
        }

        private GachaRarity RollRarityTier(GachaBannerConfig banner, GachaBannerState state, out bool triggeredPity)
        {
            triggeredPity = false;
            GachaPityConfig pity = banner.Pity ?? new GachaPityConfig();

            double baseUr = GetRate(banner, GachaRarity.UR);
            double ssrRate = GetRate(banner, GachaRarity.SSR);
            double srRate = GetRate(banner, GachaRarity.SR);
            double rareRate = GetRate(banner, GachaRarity.Rare);

            // Hard Pity for UR
            if (pity.UrHardPity > 0 && state.PullsSinceLastUR >= pity.UrHardPity && HasPoolEntriesForRarity(banner, GachaRarity.UR))
            {
                triggeredPity = true;
                return GachaRarity.UR;
            }

            double effectiveUr = CalculateEffectiveUrRate(banner, state.PullsSinceLastUR);
            double roll = _ctx.Random.NextDouble();

            if (roll < effectiveUr && HasPoolEntriesForRarity(banner, GachaRarity.UR))
            {
                triggeredPity = effectiveUr > baseUr + 1e-9;
                return GachaRarity.UR;
            }

            // Scale remaining non-UR tier probabilities proportionally when soft pity increases UR rate
            double nonUrScale = baseUr < 1.0 ? (1.0 - effectiveUr) / (1.0 - baseUr) : 0.0;
            double scaledSsr = ssrRate * nonUrScale;
            double scaledSr = srRate * nonUrScale;
            double scaledRare = rareRate * nonUrScale;

            // Hard Pity for SSR+
            if (pity.SsrHardPity > 0 && state.PullsSinceLastSSR >= pity.SsrHardPity && HasPoolEntriesForRarity(banner, GachaRarity.SSR))
            {
                triggeredPity = true;
                return GachaRarity.SSR;
            }

            if (roll < effectiveUr + scaledSsr && HasPoolEntriesForRarity(banner, GachaRarity.SSR))
            {
                return GachaRarity.SSR;
            }

            // Guaranteed SR+ every N pulls (e.g. 10-pull guarantee)
            if (pity.SrGuaranteeInterval > 0 && state.PullsSinceLastSR >= pity.SrGuaranteeInterval && HasPoolEntriesForRarity(banner, GachaRarity.SR))
            {
                triggeredPity = true;
                return GachaRarity.SR;
            }

            if (roll < effectiveUr + scaledSsr + scaledSr && HasPoolEntriesForRarity(banner, GachaRarity.SR))
            {
                return GachaRarity.SR;
            }

            if (roll < effectiveUr + scaledSsr + scaledSr + scaledRare && HasPoolEntriesForRarity(banner, GachaRarity.Rare))
            {
                return GachaRarity.Rare;
            }

            return HasPoolEntriesForRarity(banner, GachaRarity.Common) ? GachaRarity.Common : banner.Pool[0].Rarity;
        }

        private static double CalculateEffectiveUrRate(GachaBannerConfig banner, int nextPullNumber)
        {
            double baseUr = GetRate(banner, GachaRarity.UR);
            GachaPityConfig pity = banner.Pity;
            if (pity == null) return baseUr;

            if (pity.UrHardPity > 0 && nextPullNumber >= pity.UrHardPity)
            {
                return 1.0;
            }

            if (pity.UrSoftPityStart > 0 && nextPullNumber >= pity.UrSoftPityStart)
            {
                int steps = nextPullNumber - pity.UrSoftPityStart + 1;
                return System.Math.Min(1.0, baseUr + (steps * pity.UrSoftPityRateIncrement));
            }

            return baseUr;
        }

        private static double GetRate(GachaBannerConfig banner, GachaRarity rarity)
        {
            if (banner.RarityRates != null && banner.RarityRates.TryGetValue(rarity, out double val))
            {
                return System.Math.Max(0.0, val);
            }
            return 0.0;
        }

        private static bool HasPoolEntriesForRarity(GachaBannerConfig banner, GachaRarity rarity)
        {
            for (int i = 0; i < banner.Pool.Count; i++)
            {
                if (banner.Pool[i].Rarity == rarity) return true;
            }
            return false;
        }

        private GachaPoolEntryConfig RollPoolEntry(GachaBannerConfig banner, GachaBannerState state, GachaRarity rarity, out bool isFeatured)
        {
            isFeatured = false;
            List<GachaPoolEntryConfig> candidates = banner.Pool.Where(e => e.Rarity == rarity).ToList();
            if (candidates.Count == 0)
            {
                candidates = banner.Pool.ToList();
            }

            if (rarity == GachaRarity.UR &&
                banner.FeaturedEntryIds != null &&
                banner.FeaturedEntryIds.Count > 0 &&
                banner.Pity != null &&
                banner.Pity.FeaturedRateUpChance > 0)
            {
                var featuredSet = new HashSet<string>(banner.FeaturedEntryIds, StringComparer.OrdinalIgnoreCase);
                List<GachaPoolEntryConfig> featured = candidates.Where(c => featuredSet.Contains(c.Id)).ToList();
                List<GachaPoolEntryConfig> offBanner = candidates.Where(c => !featuredSet.Contains(c.Id)).ToList();

                if (featured.Count > 0)
                {
                    bool winFeatured = state.GuaranteedFeaturedUR || offBanner.Count == 0 || _ctx.Random.NextDouble() < banner.Pity.FeaturedRateUpChance;
                    if (winFeatured)
                    {
                        state.GuaranteedFeaturedUR = false;
                        isFeatured = true;
                        return PickWeighted(featured);
                    }
                    else
                    {
                        state.GuaranteedFeaturedUR = true;
                        isFeatured = false;
                        return PickWeighted(offBanner);
                    }
                }
            }

            GachaPoolEntryConfig picked = PickWeighted(candidates);
            if (banner.FeaturedEntryIds != null && banner.FeaturedEntryIds.Contains(picked.Id, StringComparer.OrdinalIgnoreCase))
            {
                isFeatured = true;
            }
            return picked;
        }

        private GachaPoolEntryConfig PickWeighted(List<GachaPoolEntryConfig> entries)
        {
            double totalWeight = 0.0;
            for (int i = 0; i < entries.Count; i++) totalWeight += entries[i].Weight;

            double roll = _ctx.Random.NextDouble() * totalWeight;
            double acc = 0.0;
            for (int i = 0; i < entries.Count; i++)
            {
                acc += entries[i].Weight;
                if (roll <= acc) return entries[i];
            }
            return entries[entries.Count - 1];
        }

        private GachaPullItemResult ApplyPoolReward(GachaBannerConfig banner, GachaPoolEntryConfig entry, bool triggeredPity, bool isFeatured)
        {
            var result = new GachaPullItemResult
            {
                EntryId = entry.Id,
                Rarity = entry.Rarity,
                RewardType = entry.RewardType,
                TargetId = entry.TargetId,
                TriggeredPity = triggeredPity,
                IsFeatured = isFeatured
            };

            StarBreakthroughConfig starCfg = _ctx.Config.LevelCurves.StarBreakthrough;

            if (entry.RewardType == "Retainer")
            {
                RetainerConfig rCfg = _ctx.Config.Retainers[entry.TargetId];
                result.DisplayName = rCfg.Name;

                if (!_ctx.State.Retainers.ContainsKey(rCfg.Id))
                {
                    _retainers.UnlockRetainer(rCfg.Id, "Gacha:" + banner.Id);
                    result.IsNew = true;
                }
                else
                {
                    int shards = starCfg.GetDuplicateShards(rCfg.Rarity);
                    string shardId = PlayerState.GetShardItemId(rCfg.Id);
                    _ctx.AddItem(shardId, shards, "GachaDuplicate:" + rCfg.Id);
                    result.IsDuplicate = true;
                    result.ShardItemId = shardId;
                    result.ShardsAwarded = shards;
                }
                return result;
            }

            if (entry.RewardType == "Consort")
            {
                ConsortConfig cCfg = _ctx.Config.Consorts[entry.TargetId];
                result.DisplayName = cCfg.Name;

                if (!_ctx.State.Consorts.ContainsKey(cCfg.Id))
                {
                    _consorts.UnlockConsort(cCfg.Id, "Gacha:" + banner.Id);
                    result.IsNew = true;
                }
                else
                {
                    int shards = starCfg.GetDuplicateShards(cCfg.Rarity);
                    string shardId = PlayerState.GetShardItemId(cCfg.Id);
                    _ctx.AddItem(shardId, shards, "GachaDuplicate:" + cCfg.Id);
                    result.IsDuplicate = true;
                    result.ShardItemId = shardId;
                    result.ShardsAwarded = shards;
                }
                return result;
            }

            if (entry.RewardType == "Shards")
            {
                string targetName = _ctx.Config.Retainers.TryGetValue(entry.TargetId, out RetainerConfig rc)
                    ? rc.Name
                    : (_ctx.Config.Consorts.TryGetValue(entry.TargetId, out ConsortConfig cc) ? cc.Name : entry.TargetId);
                long qty = System.Math.Max(1, (long)System.Math.Round(entry.Amount.ToDouble()));
                string shardId = PlayerState.GetShardItemId(entry.TargetId);
                _ctx.AddItem(shardId, qty, "GachaShards:" + entry.TargetId);

                result.DisplayName = targetName + " Shards";
                result.ShardItemId = shardId;
                result.ShardsAwarded = qty;
                return result;
            }

            if (entry.RewardType == "Resource" && Enum.TryParse(entry.CurrencyType, true, out CurrencyType currency))
            {
                _ctx.AddCurrency(currency, entry.Amount, "Gacha:" + banner.Id);
                result.DisplayName = entry.Amount.ToFormattedString(2) + " " + currency;
                result.CurrencyAwarded = currency;
                result.CurrencyAmount = entry.Amount;
                return result;
            }

            result.DisplayName = entry.Id;
            return result;
        }

        private static GachaPullBatchResult Fail(string bannerId, string reason)
        {
            return new GachaPullBatchResult
            {
                Success = false,
                BannerId = bannerId,
                FailureReason = reason
            };
        }
    }
}
