using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    // ======================================================================
    // Contracts. A real ad network (AdMob / LevelPlay) or store (Google Play Billing / Unity IAP) is
    // added by writing one class per interface; nothing else in the game changes. See Docs/MONETIZATION.md.
    // ======================================================================

    public interface IAdsService
    {
        bool IsRewardedReady { get; }
        bool IsInterstitialReady { get; }
        /// <summary>Shows a rewarded video; <paramref name="done"/> gets true only if it was watched to the end.</summary>
        void ShowRewarded(string placement, Action<bool> done);
        void ShowInterstitial(string placement, Action done);
    }

    public interface IStoreService
    {
        bool IsReady { get; }
        /// <summary>Localised price string from the store (e.g. "$2.99").</summary>
        string PriceOf(string productId);
        /// <summary>Starts a purchase; <paramref name="done"/> gets (success, productId).</summary>
        void Purchase(string productId, Action<bool, string> done);
        /// <summary>Re-grants non-consumables bought before (reinstall, new device).</summary>
        void Restore(Action<string[]> done);
    }

    public static class Products
    {
        public const string RemoveAds = "armygrowth.remove_ads";
        public const string SkinGold = "armygrowth.skin_gold_elite";
        public const string SkinNeon = "armygrowth.skin_neon_cyber";

        public static readonly string[] All = { RemoveAds, SkinGold, SkinNeon };

        public static string Title(string id)
        {
            switch (id)
            {
                case RemoveAds: return "Remove Ads";
                case SkinGold: return "Gold Elite skin";
                case SkinNeon: return "Neon Cyber skin";
                default: return id;
            }
        }
    }

    public static class Placements
    {
        public const string VictoryTriple = "victory_x3";
        public const string Revive = "revive";
        public const string DailyDouble = "daily_x2";
        public const string BetweenLevels = "between_levels";
    }

    /// <summary>
    /// When an interstitial may interrupt the player (pure, unit tested). Never in the first levels,
    /// at most every other level, at least 90 s apart and never right after a rewarded video.
    /// Never after Remove Ads.
    /// </summary>
    public static class AdPolicy
    {
        public const int FirstLevelWithAds = 4;
        public const int LevelsBetween = 2;
        public const float MinSecondsBetween = 90f;

        public static bool ShouldShowInterstitial(bool removeAds, int levelJustPlayed, int levelsSinceLastAd, float secondsSinceLastAd)
        {
            if (removeAds) return false;
            if (levelJustPlayed < FirstLevelWithAds) return false;
            if (levelsSinceLastAd < LevelsBetween) return false;
            return secondsSinceLastAd >= MinSecondsBetween;
        }
    }

    // ======================================================================
    // Game-facing service: placements, pacing, grants. Uses whatever IAdsService / IStoreService is plugged in.
    // ======================================================================
    public sealed class MonetizationService
    {
        readonly IAdsService ads;
        readonly IStoreService store;
        /// <summary>False = advertising disabled: nothing ad-related is ever shown or offered.</summary>
        public readonly bool AdsEnabled;
        readonly Func<PlayerProfile> profile;
        readonly Action changed;
        int levelsSinceAd;
        float lastAdTime = -999f;

        public MonetizationService(IAdsService ads, IStoreService store, Func<PlayerProfile> profile, Action changed, bool adsEnabled = true)
        {
            AdsEnabled = adsEnabled;
            this.ads = ads;
            this.store = store;
            this.profile = profile;
            this.changed = changed;
        }

        public bool RewardedReady => AdsEnabled && ads.IsRewardedReady;
        public bool StoreReady => store.IsReady;
        public string PriceOf(string id) => store.PriceOf(id);
        public bool Owns(string id) => profile().HasPurchase(id);

        /// <summary>Plays a rewarded ad; <paramref name="reward"/> runs only if it was completed.</summary>
        public void Rewarded(string placement, Action reward, Action failed = null)
        {
            if (!RewardedReady) { failed?.Invoke(); return; }
            ads.ShowRewarded(placement, ok =>
            {
                lastAdTime = Time.realtimeSinceStartup;
                levelsSinceAd = 0;
                if (ok) reward?.Invoke();
                else failed?.Invoke();
            });
        }

        /// <summary>Call when leaving a finished level; shows an interstitial if the policy allows, then continues.</summary>
        public void BetweenLevels(int levelJustPlayed, Action then)
        {
            if (!AdsEnabled) { then?.Invoke(); return; }
            levelsSinceAd++;
            var p = profile();
            float since = Time.realtimeSinceStartup - lastAdTime;
            if (ads.IsInterstitialReady && AdPolicy.ShouldShowInterstitial(p.removeAds, levelJustPlayed, levelsSinceAd, since))
            {
                ads.ShowInterstitial(Placements.BetweenLevels, () =>
                {
                    lastAdTime = Time.realtimeSinceStartup;
                    levelsSinceAd = 0;
                    then?.Invoke();
                });
            }
            else then?.Invoke();
        }

        public void Buy(string productId, Action<bool> done)
        {
            if (!store.IsReady) { done?.Invoke(false); return; }
            store.Purchase(productId, (ok, id) =>
            {
                if (ok) Grant(id);
                done?.Invoke(ok);
            });
        }

        public void Restore(Action<int> done)
        {
            store.Restore(ids =>
            {
                int n = 0;
                foreach (var id in ids)
                    if (!profile().HasPurchase(id)) { Grant(id); n++; }
                done?.Invoke(n);
            });
        }

        /// <summary>Applies a purchase to the profile (idempotent).</summary>
        public void Grant(string productId)
        {
            Entitlements.Grant(profile(), productId);
            changed?.Invoke();
        }
    }

    /// <summary>What each product unlocks (pure, unit tested).</summary>
    public static class Entitlements
    {
        public static void Grant(PlayerProfile p, string productId)
        {
            p.EnsureSize(LevelCatalog.Count);
            if (!p.HasPurchase(productId))
            {
                var list = new List<string>(p.purchases ?? new string[0]) { productId };
                p.purchases = list.ToArray();
            }
            switch (productId)
            {
                case Products.RemoveAds:
                    p.removeAds = true;
                    break;
                case Products.SkinGold:
                case Products.SkinNeon:
                    int i = Progression.SkinIndexFor(productId);
                    if (i >= 0) { p.skinsOwned[i] = true; p.skin = i; }
                    break;
            }
        }
    }

    // ======================================================================
    // Test implementations: fully working, clearly labelled, never charge or contact a network.
    // ======================================================================

    /// <summary>Shows a labelled in-game "test ad" with a countdown instead of a real network ad.</summary>
    public sealed class TestAdsService : IAdsService
    {
        readonly Func<AdOverlay> overlay;
        public bool Available = true; // -ag-noads simulates "no fill" (e.g. offline)

        public TestAdsService(Func<AdOverlay> overlay) { this.overlay = overlay; }

        public bool IsRewardedReady => Available;
        public bool IsInterstitialReady => Available;
        public void ShowRewarded(string placement, Action<bool> done) => overlay().Play(true, placement, done);
        public void ShowInterstitial(string placement, Action done) => overlay().Play(false, placement, _ => done?.Invoke());
    }

    /// <summary>
    /// Confirms each "purchase" in a dialog that states no money is charged, and keeps its own ledger
    /// file so Restore Purchases works even after Reset Progress (like a real store account).
    /// </summary>
    public sealed class TestStoreService : IStoreService
    {
        [Serializable]
        sealed class Ledger { public string[] owned = new string[0]; }

        readonly string ledgerPath;
        readonly Func<UIRoot> ui;
        Ledger ledger;

        public TestStoreService(string ledgerPath, Func<UIRoot> ui)
        {
            this.ledgerPath = ledgerPath;
            this.ui = ui;
            try { ledger = System.IO.File.Exists(ledgerPath) ? JsonUtility.FromJson<Ledger>(System.IO.File.ReadAllText(ledgerPath)) : new Ledger(); }
            catch { ledger = new Ledger(); }
            if (ledger == null || ledger.owned == null) ledger = new Ledger();
        }

        public bool IsReady => true;

        public string PriceOf(string id) => id == Products.RemoveAds ? "$2.99" : "$1.99";

        public void Purchase(string productId, Action<bool, string> done)
        {
            ui().Dialog.Open("Test purchase",
                $"{Products.Title(productId)} for {PriceOf(productId)}.\nThis is a test store: no money is charged.",
                "BUY", Theme.Success, () =>
                {
                    Record(productId);
                    done?.Invoke(true, productId);
                }, "CANCEL", () => done?.Invoke(false, productId));
        }

        public void Restore(Action<string[]> done) => done?.Invoke((string[])ledger.owned.Clone());

        void Record(string id)
        {
            if (Array.IndexOf(ledger.owned, id) >= 0) return;
            var list = new List<string>(ledger.owned) { id };
            ledger.owned = list.ToArray();
            try { System.IO.File.WriteAllText(ledgerPath, JsonUtility.ToJson(ledger)); }
            catch (Exception e) { Debug.LogWarning("[ArmyGrowth] test store ledger: " + e.Message); }
        }
    }
}
