using System;
using System.Collections.Generic;

namespace ArmyGrowth
{
    /// <summary>
    /// The Arena part of the saved profile: the player's base, city, cached trophies and the local
    /// bookkeeping for league rewards and defense consolation (each paid once). Online data is the
    /// source of truth for trophies; this cache keeps the menu chip right while offline.
    /// </summary>
    [Serializable]
    public sealed class ArenaState
    {
        /// <summary>Layout being edited (always valid once saved from the editor).</summary>
        public string baseLayout = "";
        /// <summary>Layout last published online, and its version (0 = never published).</summary>
        public string publishedLayout = "";
        public int baseVersion;
        public string city = "";
        /// <summary>Week the city was last changed (one change per UTC week).</summary>
        public long cityWeek = -1;
        /// <summary>Trophies in <see cref="leagueSeason"/> (UTC month) as last seen.</summary>
        public int trophies;
        public string leagueSeason = "";
        /// <summary>Month ids whose end-of-month league reward was paid.</summary>
        public string[] leagueClaimed = new string[0];
        /// <summary>The last month that ended while you had a league result, and its final trophies (reward waiting until claimed).</summary>
        public string rewardSeason = "";
        public int rewardTrophies;
        /// <summary>Defense raid ids already settled (trophies applied and consolation paid). Newest 120.</summary>
        public string[] defensesSettled = new string[0];
        /// <summary>Bases already raided ("uid_version"): each base version can be raided once. Newest 200.</summary>
        public string[] raided = new string[0];
        public int raidsWon, raidsLost, defensesHeld, defensesLost;
        public int bestTrophies;
        public long trophyWeek = -1;
        public int weekTrophies;

        public void Ensure()
        {
            if (string.IsNullOrEmpty(baseLayout) || !BaseRules.IsValid(baseLayout)) baseLayout = BaseRules.Starter;
            if (publishedLayout == null) publishedLayout = "";
            if (city == null || (city.Length > 0 && !Cities.IsValid(city))) city = "";
            if (leagueSeason == null) leagueSeason = "";
            if (rewardSeason == null) rewardSeason = "";
            if (leagueClaimed == null) leagueClaimed = new string[0];
            if (defensesSettled == null) defensesSettled = new string[0];
            if (raided == null) raided = new string[0];
            trophies = Math.Max(0, trophies);
        }

        public bool IsSettled(string raidId) => Array.IndexOf(defensesSettled, raidId) >= 0;
        public void MarkSettled(string raidId) => defensesSettled = Push(defensesSettled, raidId, 120);

        public bool HasRaided(string key) => Array.IndexOf(raided, key) >= 0;
        public void MarkRaided(string key) => raided = Push(raided, key, 200);

        public bool LeagueClaimed(string season) => Array.IndexOf(leagueClaimed, season) >= 0;

        static string[] Push(string[] a, string v, int cap)
        {
            if (Array.IndexOf(a, v) >= 0) return a;
            var l = new List<string>(a) { v };
            if (l.Count > cap) l.RemoveRange(0, l.Count - cap);
            return l.ToArray();
        }

        /// <summary>
        /// Rolls the cached trophies into <paramref name="season"/>: a new month applies the monthly reset.
        /// Returns the month that just ended (its league reward then waits in rewardSeason), or "" when nothing changed.
        /// </summary>
        public string RollTo(string season, out int endedTrophies)
        {
            endedTrophies = trophies;
            if (leagueSeason == season) return "";
            string ended = leagueSeason;
            if (!string.IsNullOrEmpty(leagueSeason) && string.CompareOrdinal(season, leagueSeason) < 0) return ""; // clock went back
            if (!string.IsNullOrEmpty(leagueSeason))
            {
                // One month later: the usual reset. A longer break starts no higher than the reset floor
                // (the database only carries trophies over from the month just before).
                trophies = League.PreviousSeasonId(season) == leagueSeason
                    ? League.MonthlyReset(trophies)
                    : Math.Min(League.ResetFloor, League.MonthlyReset(trophies));
            }
            if (!string.IsNullOrEmpty(ended)) { rewardSeason = ended; rewardTrophies = endedTrophies; }
            leagueSeason = season;
            return ended;
        }

        public void AddWeek(long week, int gained)
        {
            if (trophyWeek != week) { trophyWeek = week; weekTrophies = 0; }
            weekTrophies += Math.Max(0, gained);
        }

        public int WeekTrophies(long week) => trophyWeek == week ? weekTrophies : 0;
    }

    public struct LeagueGrant
    {
        public bool Ok;
        public int Coins;
        public int Skin;
        public string Text;
    }

    /// <summary>End-of-month league rewards: paid once per month for the league the month ended in.</summary>
    public static class LeagueRewards
    {
        /// <summary>The ended month whose reward is waiting ("" if none).</summary>
        public static string Pending(PlayerProfile p, string currentSeason)
        {
            var a = p.arena;
            if (string.IsNullOrEmpty(a.rewardSeason) || a.rewardSeason == currentSeason) return "";
            return a.LeagueClaimed(a.rewardSeason) ? "" : a.rewardSeason;
        }

        public static LeagueGrant Claim(PlayerProfile p, string season, int trophies)
        {
            if (string.IsNullOrEmpty(season) || p.arena.LeagueClaimed(season)) return new LeagueGrant();
            var tier = League.TierFor(trophies);
            var g = new LeagueGrant { Ok = true, Coins = tier.RewardCoins, Skin = -1 };
            p.EnsureSize(LevelCatalog.Count);
            if (tier.RewardSkin >= 0 && tier.RewardSkin < p.skinsOwned.Length)
            {
                if (!p.skinsOwned[tier.RewardSkin]) { p.skinsOwned[tier.RewardSkin] = true; g.Skin = tier.RewardSkin; }
                else g.Coins += Progression.Skins[tier.RewardSkin].Cost / 2;
            }
            p.coins += g.Coins;
            p.coinsEarned += g.Coins;
            var l = new List<string>(p.arena.leagueClaimed) { season };
            p.arena.leagueClaimed = l.ToArray();
            g.Text = $"{tier.Name} league reward: +{UIKit.FormatNumber(g.Coins)} coins" + (g.Skin >= 0 ? $" + {Progression.Skins[g.Skin].Name} skin" : "");
            return g;
        }
    }
}
