using System;
using System.Globalization;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Seven-day login calendar. Claiming on consecutive calendar days advances the streak; missing a
    /// day restarts at day 1. Day 7 is the big one, and then the cycle repeats. Dates are local
    /// calendar days so the reset happens at the player's midnight.
    /// </summary>
    public static class DailyRewards
    {
        public static readonly int[] Coins = { 100, 150, 250, 350, 500, 750, 1500 };

        public static string Key(DateTime day) => day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>
        /// True once per calendar day. Dates compare as yyyy-MM-dd strings (chronological), so moving the
        /// device clock backwards never re-opens a reward that was already claimed on a later date.
        /// </summary>
        public static bool CanClaim(PlayerProfile p, DateTime today) =>
            string.CompareOrdinal(Key(today), p.dailyLastClaim ?? "") > 0;

        static bool ContinuesStreak(PlayerProfile p, DateTime today) => p.dailyLastClaim == Key(today.AddDays(-1));

        /// <summary>0-based calendar slot to highlight: the one claimable today, or the one claimed today.</summary>
        public static int TodayIndex(PlayerProfile p, DateTime today)
        {
            if (!CanClaim(p, today)) return Mathf.Max(0, p.dailyStreak - 1) % Coins.Length;
            return ContinuesStreak(p, today) ? p.dailyStreak % Coins.Length : 0;
        }

        /// <summary>Slots already claimed in the current streak (shown as done).</summary>
        public static int ClaimedInCycle(PlayerProfile p, DateTime today)
        {
            if (!CanClaim(p, today)) return (p.dailyStreak - 1) % Coins.Length + 1;
            return ContinuesStreak(p, today) ? p.dailyStreak % Coins.Length : 0;
        }

        /// <summary>Claims today's reward (times <paramref name="multiplier"/>). Returns coins added, 0 if already claimed.</summary>
        public static int Claim(PlayerProfile p, DateTime today, int multiplier = 1)
        {
            if (!CanClaim(p, today)) return 0;
            p.dailyStreak = ContinuesStreak(p, today) ? p.dailyStreak + 1 : 1;
            int amount = Coins[(p.dailyStreak - 1) % Coins.Length] * Mathf.Max(1, multiplier);
            p.dailyLastClaim = Key(today);
            p.coins += amount;
            p.coinsEarned += amount;
            return amount;
        }

        public static TimeSpan UntilNext(DateTime now) => now.Date.AddDays(1) - now;
    }

    public sealed class AchievementDef
    {
        public string Title;
        public string Description;
        public int Target;
        public int Reward;
        public Func<PlayerProfile, int> Value;
    }

    /// <summary>Long-term goals with coin rewards, all computed from profile stats (nothing extra to track).</summary>
    public static class Achievements
    {
        static AchievementDef A(string title, string desc, int target, int reward, Func<PlayerProfile, int> value) =>
            new AchievementDef { Title = title, Description = desc, Target = target, Reward = reward, Value = value };

        public static readonly AchievementDef[] All =
        {
            A("First Victory", "Win your first battle", 1, 50, p => p.levelsCompleted),
            A("Sharpshooter", "Defeat 100 enemies", 100, 100, p => p.totalKills),
            A("Exterminator", "Defeat 1,000 enemies", 1000, 400, p => p.totalKills),
            A("Legend of War", "Defeat 10,000 enemies", 10000, 1500, p => p.totalKills),
            A("Centurion", "Command an army of 100", 100, 150, p => p.bestArmy),
            A("Legion", "Command an army of 500", 500, 500, p => p.bestArmy),
            A("Gatekeeper", "Pass through 50 gates", 50, 150, p => p.gatesPassed),
            A("Gate Master", "Pass through 300 gates", 300, 500, p => p.gatesPassed),
            A("Giant Slayer", "Defeat a boss", 1, 200, p => p.bossesDefeated),
            A("Boss Hunter", "Defeat 10 bosses", 10, 1500, p => p.bossesDefeated),
            A("Desert Storm", "Reach the Desert", LevelLibrary.BiomeStart(Biome.Desert), 200, p => p.unlockedLevel),
            A("Urban Warfare", "Reach the City", LevelLibrary.BiomeStart(Biome.City), 300, p => p.unlockedLevel),
            A("Cold Front", "Reach the Snowfield", LevelLibrary.BiomeStart(Biome.Snow), 400, p => p.unlockedLevel),
            A("Into the Wild", "Reach the Jungle", LevelLibrary.BiomeStart(Biome.Jungle), 500, p => p.unlockedLevel),
            A("Heavy Industry", "Reach the Industrial zone", LevelLibrary.BiomeStart(Biome.Industrial), 600, p => p.unlockedLevel),
            A("Supreme Commander", "Defeat The Warlord (level 50)", 1, 3000, p => p.Stars(LevelLibrary.Count) > 0 ? 1 : 0),
            A("Star General", "Earn 100 stars", 100, 1000, p => p.TotalStars),
            A("Full Arsenal", "Own all five weapons", GameConfig.WeaponCount, 800, OwnedWeapons),
            A("Loyal Soldier", "Claim daily rewards 7 days in a row", 7, 500, p => p.dailyStreak),
        };

        static int OwnedWeapons(PlayerProfile p)
        {
            int n = 0;
            foreach (var o in p.weaponOwned) if (o) n++;
            return n;
        }

        public static int Progress(PlayerProfile p, int i) => Mathf.Min(All[i].Value(p), All[i].Target);
        public static bool IsComplete(PlayerProfile p, int i) => All[i].Value(p) >= All[i].Target;
        public static bool IsClaimed(PlayerProfile p, int i) => i < p.achievementsClaimed.Length && p.achievementsClaimed[i];
        public static bool CanClaim(PlayerProfile p, int i) => IsComplete(p, i) && !IsClaimed(p, i);

        public static int Claim(PlayerProfile p, int i)
        {
            p.EnsureSize(LevelCatalog.Count);
            if (!CanClaim(p, i)) return 0;
            p.achievementsClaimed[i] = true;
            p.coins += All[i].Reward;
            p.coinsEarned += All[i].Reward;
            return All[i].Reward;
        }

        public static int ClaimableCount(PlayerProfile p)
        {
            int n = 0;
            for (int i = 0; i < All.Length; i++) if (CanClaim(p, i)) n++;
            return n;
        }
    }
}
