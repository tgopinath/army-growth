using System;
using NUnit.Framework;

namespace ArmyGrowth.Tests
{
    public class Phase8MonetizationTests
    {
        sealed class FakeAds : IAdsService
        {
            public bool Ready = true, Complete = true;
            public int Rewarded, Interstitials;
            public bool IsRewardedReady => Ready;
            public bool IsInterstitialReady => Ready;
            public void ShowRewarded(string placement, Action<bool> done) { Rewarded++; done(Complete); }
            public void ShowInterstitial(string placement, Action done) { Interstitials++; done(); }
        }

        sealed class FakeStore : IStoreService
        {
            public bool Approve = true;
            public string[] Owned = new string[0];
            public bool IsReady => true;
            public string PriceOf(string id) => "$1.00";
            public void Purchase(string id, Action<bool, string> done) => done(Approve, id);
            public void Restore(Action<string[]> done) => done(Owned);
        }

        PlayerProfile profile;
        int changes;

        MonetizationService Make(FakeAds ads, FakeStore store)
        {
            profile = new PlayerProfile();
            profile.EnsureSize(50);
            changes = 0;
            return new MonetizationService(ads, store, () => profile, () => changes++);
        }

        // ------------------------------------------------------------------ pacing

        [TestCase(false, 3, 5, 500f, false)]   // too early in the game
        [TestCase(false, 4, 1, 500f, false)]   // only one level since the last ad
        [TestCase(false, 4, 2, 30f, false)]    // too soon in time
        [TestCase(false, 4, 2, 90f, true)]
        [TestCase(true, 20, 9, 9999f, false)]  // Remove Ads
        public void InterstitialPolicy(bool removeAds, int level, int levelsSince, float seconds, bool expected)
        {
            Assert.AreEqual(expected, AdPolicy.ShouldShowInterstitial(removeAds, level, levelsSince, seconds));
        }

        [Test]
        public void BetweenLevels_ShowsAtMostEveryOtherLevel_AndAlwaysContinues()
        {
            var ads = new FakeAds();
            var m = Make(ads, new FakeStore());
            int continued = 0;
            m.BetweenLevels(5, () => continued++); // 1 level since start → no ad
            Assert.AreEqual(0, ads.Interstitials);
            m.BetweenLevels(6, () => continued++); // 2 levels, long since start → ad
            Assert.AreEqual(1, ads.Interstitials);
            m.BetweenLevels(7, () => continued++);
            m.BetweenLevels(8, () => continued++); // 2 levels but seconds since the ad are tiny → no ad
            Assert.AreEqual(1, ads.Interstitials);
            Assert.AreEqual(4, continued, "the game always continues, ad or not");
        }

        [Test]
        public void RemoveAds_StopsInterstitials()
        {
            var ads = new FakeAds();
            var m = Make(ads, new FakeStore());
            m.Buy(Products.RemoveAds, ok => Assert.IsTrue(ok));
            for (int i = 10; i < 20; i++) m.BetweenLevels(i, null);
            Assert.AreEqual(0, ads.Interstitials);
        }

        // ------------------------------------------------------------------ rewarded

        [Test]
        public void Rewarded_GrantsOnlyWhenCompleted()
        {
            var ads = new FakeAds();
            var m = Make(ads, new FakeStore());
            int rewards = 0, fails = 0;
            m.Rewarded("x", () => rewards++, () => fails++);
            ads.Complete = false;
            m.Rewarded("x", () => rewards++, () => fails++);
            ads.Ready = false;
            m.Rewarded("x", () => rewards++, () => fails++);
            Assert.AreEqual(1, rewards);
            Assert.AreEqual(2, fails);
            Assert.AreEqual(2, ads.Rewarded, "no ad is shown when none is ready");
        }

        [Test]
        public void Daily_DoubleClaimPaysTwice()
        {
            var p = new PlayerProfile();
            p.EnsureSize(50);
            Assert.AreEqual(DailyRewards.Coins[0] * 2, DailyRewards.Claim(p, new DateTime(2026, 9, 1), 2));
        }

        // ------------------------------------------------------------------ purchases

        [Test]
        public void Purchases_GrantEntitlements()
        {
            var m = Make(new FakeAds(), new FakeStore());
            m.Buy(Products.SkinGold, ok => Assert.IsTrue(ok));
            int gold = Progression.SkinIndexFor(Products.SkinGold);
            Assert.GreaterOrEqual(gold, 0);
            Assert.IsTrue(profile.skinsOwned[gold]);
            Assert.AreEqual(gold, profile.skin, "a bought skin is equipped");
            Assert.IsTrue(profile.HasPurchase(Products.SkinGold));
            Assert.IsFalse(profile.removeAds);
            Assert.AreEqual(1, changes);
        }

        [Test]
        public void DeclinedPurchase_GrantsNothing()
        {
            var store = new FakeStore { Approve = false };
            var m = Make(new FakeAds(), store);
            m.Buy(Products.RemoveAds, ok => Assert.IsFalse(ok));
            Assert.IsFalse(profile.removeAds);
            Assert.AreEqual(0, profile.purchases.Length);
        }

        [Test]
        public void Grant_IsIdempotent()
        {
            var p = new PlayerProfile();
            p.EnsureSize(50);
            Entitlements.Grant(p, Products.RemoveAds);
            Entitlements.Grant(p, Products.RemoveAds);
            Assert.AreEqual(1, p.purchases.Length);
            Assert.IsTrue(p.removeAds);
        }

        [Test]
        public void Restore_RegrantsMissingOnly()
        {
            var store = new FakeStore { Owned = new[] { Products.RemoveAds, Products.SkinNeon } };
            var m = Make(new FakeAds(), store);
            Entitlements.Grant(profile, Products.RemoveAds);
            int restored = -1;
            m.Restore(n => restored = n);
            Assert.AreEqual(1, restored);
            Assert.IsTrue(profile.skinsOwned[Progression.SkinIndexFor(Products.SkinNeon)]);
        }

        [Test]
        public void PremiumSkins_CannotBeBoughtWithCoins()
        {
            var p = new PlayerProfile { coins = 1_000_000 };
            p.EnsureSize(50);
            for (int i = 0; i < Progression.Skins.Length; i++)
                if (Progression.Skins[i].Premium) Assert.IsFalse(Progression.BuySkin(p, i));
            Assert.AreEqual(1_000_000, p.coins);
        }

        [Test]
        public void EveryProductHasATitleAndUnlock()
        {
            foreach (var id in Products.All)
            {
                Assert.AreNotEqual(id, Products.Title(id));
                var p = new PlayerProfile();
                p.EnsureSize(50);
                Entitlements.Grant(p, id);
                Assert.IsTrue(p.HasPurchase(id));
            }
        }
    }
}
