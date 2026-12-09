using System;
using NUnit.Framework;
using ArmyGrowth.EditorTools;
using UnityEngine;

namespace ArmyGrowth.Tests
{
    public class Phase10ReleaseTests
    {
        sealed class AlwaysReadyAds : IAdsService
        {
            public int Shown;
            public bool IsRewardedReady => true;
            public bool IsInterstitialReady => true;
            public void ShowRewarded(string placement, Action<bool> done) { Shown++; done(true); }
            public void ShowInterstitial(string placement, Action done) { Shown++; done(); }
        }

        sealed class NullStore : IStoreService
        {
            public bool IsReady => true;
            public string PriceOf(string id) => "$1";
            public void Purchase(string id, Action<bool, string> done) => done(true, id);
            public void Restore(Action<string[]> done) => done(new string[0]);
        }

        static PlayerProfile Profile()
        {
            var p = new PlayerProfile();
            p.EnsureSize(50);
            return p;
        }

        [Test]
        public void ShippingBuild_HasAdsTurnedOff()
        {
            Assert.IsFalse(GameConfig.AdsEnabled, "ads must stay off until the owner explicitly enables them");
        }

        [Test]
        public void AdsOff_NothingAdRelatedIsEverShown()
        {
            var ads = new AlwaysReadyAds();
            var p = Profile();
            var m = new MonetizationService(ads, new NullStore(), () => p, null, adsEnabled: false);
            Assert.IsFalse(m.RewardedReady);
            int rewarded = 0, failed = 0, continued = 0;
            m.Rewarded("x", () => rewarded++, () => failed++);
            for (int level = 1; level <= 50; level++) m.BetweenLevels(level, () => continued++);
            Assert.AreEqual(0, ads.Shown, "no ad of any kind is displayed");
            Assert.AreEqual(0, rewarded);
            Assert.AreEqual(1, failed);
            Assert.AreEqual(50, continued, "the game always moves on");
        }

        [Test]
        public void AdsOff_PurchasesStillWork()
        {
            var p = Profile();
            var m = new MonetizationService(new AlwaysReadyAds(), new NullStore(), () => p, null, adsEnabled: false);
            m.Buy(Products.SkinNeon, ok => Assert.IsTrue(ok));
            Assert.IsTrue(p.skinsOwned[Progression.SkinIndexFor(Products.SkinNeon)]);
        }

        [Test]
        public void ReviveCost_GrowsWithLevel_AndIsAffordable()
        {
            Assert.Greater(GameConfig.ReviveCost(1), 0);
            Assert.Greater(GameConfig.ReviveCost(30), GameConfig.ReviveCost(5));
            for (int n = 1; n <= 50; n++)
                Assert.Less(GameConfig.ReviveCost(n), Scoring.Coins(n, true, false, 0f), $"level {n}: a revive costs less than a win pays");
        }

        [Test]
        public void Version_IsRelease()
        {
            Assert.AreEqual("1.0.0", GameConfig.Version);
        }

        [Test]
        public void Icon_FullIsOpaqueAndColourful()
        {
            const int n = 96;
            var px = IconArt.Render(n, IconArt.Layer.Full);
            Assert.AreEqual(n * n, px.Length);
            int gold = 0, blue = 0;
            foreach (var c in px)
            {
                Assert.AreEqual(255, c.a, "store icons must be fully opaque");
                if (c.r > 200 && c.g > 150 && c.b < 120) gold++;
                if (c.b > 150 && c.r < 120) blue++;
            }
            Assert.Greater(gold, n * n / 30, "the gold star is visible");
            Assert.Greater(blue, n * n / 3, "the blue background dominates");
        }

        [Test]
        public void Icon_AdaptiveForegroundStaysInSafeZone()
        {
            const int n = 108;
            var fg = IconArt.Render(n, IconArt.Layer.Foreground);
            int drawn = 0;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                byte a = fg[y * n + x].a;
                if (a > 0) drawn++;
                if (Mathf.Sqrt(dx * dx + dy * dy) > n * 0.45f) Assert.AreEqual(0, a, $"pixel {x},{y} is outside the safe zone");
            }
            Assert.Greater(drawn, n * n / 10, "the foreground has art");
            foreach (var c in IconArt.Render(n, IconArt.Layer.Background)) Assert.AreEqual(255, c.a, "adaptive background is opaque");
        }
    }
}
