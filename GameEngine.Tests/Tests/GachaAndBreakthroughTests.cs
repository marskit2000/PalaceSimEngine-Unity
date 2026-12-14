using System.Collections.Generic;
using System.Linq;
using GameEngine.Core;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Managers;
using GameEngine.Core.Math;
using GameEngine.Core.Random;
using GameEngine.Core.State;
using GameEngine.Core.Time;
using Xunit;

namespace GameEngine.Tests.Tests
{
    public class GachaAndBreakthroughTests
    {
        private sealed class FixedRandomProvider : IRandomProvider
        {
            private readonly Queue<double> _doubles;
            private readonly double _fallback;

            public FixedRandomProvider(IEnumerable<double> values, double fallback = 0.99)
            {
                _doubles = new Queue<double>(values);
                _fallback = fallback;
            }

            public double NextDouble() => _doubles.Count > 0 ? _doubles.Dequeue() : _fallback;
            public int NextInt(int minInclusive, int maxExclusive) => minInclusive;
        }

        [Fact]
        public void Gacha_TwoDedicatedPools_OnlyDropCharactersAcrossAllFiveRarities()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out _, seed: 101);

            GachaBannerConfig retBanner = engine.Gacha.GetBannerConfig("banner_retainer_summon");
            GachaBannerConfig conBanner = engine.Gacha.GetBannerConfig("banner_consort_summon");
            Assert.NotNull(retBanner);
            Assert.NotNull(conBanner);

            // Verify exact 5-tier rates (55 / 28 / 14 / 2.5 / 0.5)
            Assert.Equal(0.55, retBanner.RarityRates[GachaRarity.Common], 6);
            Assert.Equal(0.28, retBanner.RarityRates[GachaRarity.Rare], 6);
            Assert.Equal(0.14, retBanner.RarityRates[GachaRarity.SR], 6);
            Assert.Equal(0.025, retBanner.RarityRates[GachaRarity.SSR], 6);
            Assert.Equal(0.005, retBanner.RarityRates[GachaRarity.UR], 6);

            // Separate tickets: 10 retainer tickets & 10 consort tickets
            Assert.Equal("item_retainer_ticket", retBanner.TicketItemId);
            Assert.Equal("item_consort_ticket", conBanner.TicketItemId);
            Assert.Equal(10, engine.State.GetItemCount("item_retainer_ticket"));
            Assert.Equal(10, engine.State.GetItemCount("item_consort_ticket"));

            engine.State.SetItemCount(retBanner.TicketItemId, 60);
            engine.State.SetItemCount(conBanner.TicketItemId, 60);

            var retRes = engine.Gacha.Pull(retBanner.Id, 60, GachaPaymentMode.TicketsOnly);
            Assert.True(retRes.Success);
            Assert.All(retRes.Results, r => Assert.Equal("Retainer", r.RewardType));
            Assert.Contains(retRes.Results, r => r.Rarity == GachaRarity.Common);
            Assert.Contains(retRes.Results, r => r.Rarity == GachaRarity.Rare);
            Assert.Contains(retRes.Results, r => r.Rarity == GachaRarity.SR);
            Assert.Contains(retRes.Results, r => r.Rarity == GachaRarity.SSR);

            var conRes = engine.Gacha.Pull(conBanner.Id, 60, GachaPaymentMode.TicketsOnly);
            Assert.True(conRes.Success);
            Assert.All(conRes.Results, r => Assert.Equal("Consort", r.RewardType));
            Assert.Contains(conRes.Results, r => r.Rarity == GachaRarity.Common);
            Assert.Contains(conRes.Results, r => r.Rarity == GachaRarity.Rare);
            Assert.Contains(conRes.Results, r => r.Rarity == GachaRarity.SR);
            Assert.Contains(conRes.Results, r => r.Rarity == GachaRarity.SSR);
            Assert.True(engine.State.Consorts.Count > 1, "Consort Gacha should unlock new Consorts.");
        }

        [Fact]
        public void Gacha_HardPityGuaranteesUrAt150_AndResetsCounters()
        {
            var time = new SimulatedTimeProvider(TestHelpers.BaseUnixTime);
            // Always roll 0.999 so only pity triggers UR/SSR/SR (Common otherwise)
            var rng = new FixedRandomProvider(Enumerable.Empty<double>(), fallback: 0.999);
            GameConfigDatabase config = ConfigLoader.LoadFromDirectory(TestHelpers.ResolveDataDirectory());
            var engine = new SimulationEngine(config, null, time, rng);

            GachaBannerConfig banner = engine.Gacha.GetBannerConfig("banner_retainer_summon");
            engine.State.SetItemCount(banner.TicketItemId, 150);

            int commonCount = 0;
            int srCount = 0;
            int ssrCount = 0;
            int urCount = 0;
            int urPullIndex = -1;

            for (int i = 1; i <= 150; i++)
            {
                var res = engine.Gacha.Pull(banner.Id, 1, GachaPaymentMode.TicketsOnly);
                Assert.True(res.Success);
                var item = res.Results[0];

                if (item.Rarity == GachaRarity.Common) commonCount++;
                if (item.Rarity == GachaRarity.SR) srCount++;
                if (item.Rarity == GachaRarity.SSR) ssrCount++;
                if (item.Rarity == GachaRarity.UR)
                {
                    urCount++;
                    urPullIndex = i;
                    Assert.True(item.TriggeredPity);
                }
            }

            Assert.Equal(1, urCount);
            Assert.Equal(150, urPullIndex);
            Assert.Equal(2, ssrCount);
            Assert.Equal(12, srCount);
            Assert.Equal(135, commonCount);

            GachaBannerState st = engine.Gacha.GetOrCreateBannerState(banner);
            Assert.Equal(0, st.PullsSinceLastUR);
            Assert.Equal(0, st.PullsSinceLastSSR);
            Assert.Equal(0, st.PullsSinceLastSR);
        }

        [Fact]
        public void Gacha_FeaturedUrFiftyFiftyMiss_GuaranteesNextFeaturedUr()
        {
            var time = new SimulatedTimeProvider(TestHelpers.BaseUnixTime);
            // Pull 1: 0.001 (UR), 0.90 (miss 50/50 -> off-banner UR consort_ur_02), 0.1 (weight pick)
            // Pull 2: 0.001 (UR), guaranteed featured -> consort_ur_01, 0.1 (weight pick)
            var rng = new FixedRandomProvider(new[] { 0.001, 0.90, 0.1, 0.001, 0.1 });
            GameConfigDatabase config = ConfigLoader.LoadFromDirectory(TestHelpers.ResolveDataDirectory());
            var engine = new SimulationEngine(config, null, time, rng);

            GachaBannerConfig banner = engine.Gacha.GetBannerConfig("banner_consort_summon");
            engine.State.SetItemCount(banner.TicketItemId, 5);

            var first = engine.Gacha.Pull(banner.Id, 1, GachaPaymentMode.TicketsOnly);
            Assert.True(first.Success);
            Assert.Equal(GachaRarity.UR, first.Results[0].Rarity);
            Assert.False(first.Results[0].IsFeatured);
            Assert.Equal("consort_ur_02", first.Results[0].TargetId);

            GachaBannerState st = engine.Gacha.GetOrCreateBannerState(banner);
            Assert.True(st.GuaranteedFeaturedUR);

            var second = engine.Gacha.Pull(banner.Id, 1, GachaPaymentMode.TicketsOnly);
            Assert.True(second.Success);
            Assert.Equal(GachaRarity.UR, second.Results[0].Rarity);
            Assert.True(second.Results[0].IsFeatured);
            Assert.Equal("consort_ur_01", second.Results[0].TargetId);
            Assert.False(st.GuaranteedFeaturedUR);
        }

        [Fact]
        public void Gacha_PaymentModes_SpendsSeparateTicketsThenGems_AndDailyFreePullCooldown()
        {
            SimulationEngine engine = TestHelpers.CreateTestEngine(out SimulatedTimeProvider time, seed: 99);
            GachaBannerConfig retBanner = engine.Gacha.GetBannerConfig("banner_retainer_summon");
            GachaBannerConfig conBanner = engine.Gacha.GetBannerConfig("banner_consort_summon");

            // Daily free pulls work independently per banner
            Assert.True(engine.Gacha.IsDailyFreePullAvailable(retBanner.Id));
            Assert.True(engine.Gacha.IsDailyFreePullAvailable(conBanner.Id));
            Assert.True(engine.Gacha.PullFree(retBanner.Id).Success);
            Assert.False(engine.Gacha.IsDailyFreePullAvailable(retBanner.Id));
            Assert.True(engine.Gacha.IsDailyFreePullAvailable(conBanner.Id));

            time.AdvanceHours(24);
            Assert.True(engine.Gacha.IsDailyFreePullAvailable(retBanner.Id));

            // Hybrid payment on Retainer banner spends only retainer tickets (leaving consort tickets untouched)
            engine.State.SetItemCount(retBanner.TicketItemId, 3);
            engine.State.SetItemCount(conBanner.TicketItemId, 10);
            engine.State.Gems = new BigNumber(800);

            var hybrid = engine.Gacha.Pull(retBanner.Id, 10, GachaPaymentMode.AutoTicketsFirst);
            Assert.True(hybrid.Success);
            Assert.Equal(11, hybrid.PullCount);
            Assert.Equal(1, hybrid.BonusPullCount);
            Assert.Equal(11, hybrid.Results.Count);
            Assert.False(hybrid.Results[9].IsBonusPull);
            Assert.True(hybrid.Results[10].IsBonusPull);
            Assert.Equal(3, hybrid.TicketsSpent);
            Assert.Equal(new BigNumber(700), hybrid.GemsSpent);
            Assert.Equal(0, engine.State.GetItemCount(retBanner.TicketItemId));
            Assert.Equal(10, engine.State.GetItemCount(conBanner.TicketItemId));
            Assert.Equal(new BigNumber(100), engine.State.Gems);

            // Pure 10-pull in Gems uses discounted tenPullGemCost (900) and awards 10+1 = 11 results
            engine.State.Gems = new BigNumber(900);
            var gem10 = engine.Gacha.Pull(conBanner.Id, 10, GachaPaymentMode.GemsOnly);
            Assert.True(gem10.Success);
            Assert.Equal(11, gem10.Results.Count);
            Assert.Equal(1, gem10.BonusPullCount);
            Assert.Equal(0, gem10.TicketsSpent);
            Assert.Equal(new BigNumber(900), gem10.GemsSpent);
            Assert.Equal(BigNumber.Zero, engine.State.Gems);
        }

        [Fact]
        public void Gacha_DuplicatesConvertToShards_AndEnableStarBreakthroughAndShardRecruit()
        {
            var time = new SimulatedTimeProvider(TestHelpers.BaseUnixTime);
            // Pull 1: 0.001 (UR), 0.1 (win 50/50 featured -> retainer_ur_01), 0.1 (weight) -> NEW
            // Pull 2: 0.001 (UR), 0.1 (win 50/50 featured -> retainer_ur_01), 0.1 (weight) -> DUPE +50 shards
            var rng = new FixedRandomProvider(new[] { 0.001, 0.1, 0.1, 0.001, 0.1, 0.1 });
            GameConfigDatabase config = ConfigLoader.LoadFromDirectory(TestHelpers.ResolveDataDirectory());
            var engine = new SimulationEngine(config, null, time, rng);

            GachaBannerConfig retBanner = engine.Gacha.GetBannerConfig("banner_retainer_summon");
            engine.State.SetItemCount(retBanner.TicketItemId, 5);

            var first = engine.Gacha.Pull(retBanner.Id, 1, GachaPaymentMode.TicketsOnly);
            Assert.True(first.Success);
            Assert.True(first.Results[0].IsNew);
            Assert.Equal("retainer_ur_01", first.Results[0].TargetId);

            var second = engine.Gacha.Pull(retBanner.Id, 1, GachaPaymentMode.TicketsOnly);
            Assert.True(second.Success);
            Assert.True(second.Results[0].IsDuplicate);
            Assert.Equal(50, second.Results[0].ShardsAwarded);
            Assert.Equal(50, engine.State.GetItemCount(PlayerState.GetShardItemId("retainer_ur_01")));

            // Star Breakthrough on retainer_ur_01
            int aptBefore = engine.State.Retainers["retainer_ur_01"].Aptitude;
            int maxLvBefore = engine.Retainers.GetMaxLevelForRetainer("retainer_ur_01");
            BigNumber powerBefore = engine.Retainers.GetTotalCombatPower();

            Assert.True(engine.Retainers.BreakthroughRetainer("retainer_ur_01"));
            Assert.Equal(1, engine.State.Retainers["retainer_ur_01"].StarLevel);
            Assert.Equal(30, engine.State.GetItemCount(PlayerState.GetShardItemId("retainer_ur_01")));
            Assert.True(engine.State.Retainers["retainer_ur_01"].Aptitude > aptBefore);
            Assert.True(engine.Retainers.GetMaxLevelForRetainer("retainer_ur_01") > maxLvBefore);
            Assert.True(engine.Retainers.GetTotalCombatPower() > powerBefore);

            // Consort Shard Recruit + Consort Star Breakthrough
            string cShardId = PlayerState.GetShardItemId("consort_ur_01");
            engine.State.SetItemCount(cShardId, 120);
            Assert.True(engine.Consorts.UnlockConsortFromShards("consort_ur_01"));
            double buffBefore = engine.Retainers.GetConsortBuffPercent("retainer_ur_01");
            Assert.True(engine.Consorts.BreakthroughConsort("consort_ur_01"));
            Assert.Equal(1, engine.State.Consorts["consort_ur_01"].StarLevel);
            Assert.True(engine.Retainers.GetConsortBuffPercent("retainer_ur_01") > buffBefore);

            // Save & Load round-trip
            string json = engine.SaveToJson();
            SimulationEngine reloaded = TestHelpers.CreateTestEngine(out _, startUnixTime: time.GetCurrentUnixTimeSeconds());
            reloaded.LoadFromJson(json, processOfflineProgress: false);

            Assert.Equal(1, reloaded.State.Retainers["retainer_ur_01"].StarLevel);
            Assert.Equal(1, reloaded.State.Consorts["consort_ur_01"].StarLevel);
            Assert.Equal(30, reloaded.State.GetItemCount(PlayerState.GetShardItemId("retainer_ur_01")));
        }
    }
}
