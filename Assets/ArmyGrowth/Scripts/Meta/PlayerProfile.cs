using System;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>Outcome of one attempt, computed by <see cref="Scoring"/>.</summary>
    public struct LevelResult
    {
        public int Level;
        public bool Won;
        public int Multiplier;   // victory-runway multiplier (1 if not reached / defeat)
        public int Stars;        // 0 on defeat, 1..3 on victory
        public int Coins;
        public int Kills;
        public int ArmyLeft;
        public int PeakArmy;
        public float Progress;   // 0..1 distance reached
        public float Seconds;
        public bool BossLevel;
        public bool NewBest;     // more stars than before
        public int Gates;        // gates passed this attempt
        /// <summary>1..10 for a season level (stars and unlocks then go to the season, not the campaign).</summary>
        public int SeasonLevel;
        public string SeasonId;

        /// <summary>"LEVEL 12" or "SEASON 3" for result headings.</summary>
        public string Label => SeasonLevel > 0 ? $"SEASON {SeasonLevel}" : $"LEVEL {Level}";
    }

    /// <summary>Pure reward rules (unit tested).</summary>
    public static class Scoring
    {
        public static int Stars(bool won, int armyLeft, int peak)
        {
            if (!won) return 0;
            float kept = peak > 0 ? armyLeft / (float)peak : 0f;
            return kept >= 0.75f ? 3 : kept >= 0.4f ? 2 : 1;
        }

        public static int Coins(int level, bool won, bool boss, float killCoins)
        {
            if (!won) return Mathf.FloorToInt(killCoins * 0.5f);
            int baseCoins = 20 + 5 * level;
            int bossBonus = boss ? 60 + 8 * level : 0;
            return baseCoins + bossBonus + Mathf.RoundToInt(killCoins);
        }

        /// <summary>Victory coins x runway multiplier x income upgrade.</summary>
        public static int TotalCoins(int level, bool won, bool boss, float killCoins, int multiplier, float income) =>
            Mathf.RoundToInt(Coins(level, won, boss, killCoins) * (won ? Mathf.Max(1, multiplier) : 1) * Mathf.Max(1f, income));

        public static LevelResult Compute(LevelRunner runner, bool won)
        {
            var a = runner.Army;
            // Soldiers who stayed behind on the runway still count as survivors for the star rating.
            int survivors = a.Count + runner.RunwayGuards;
            return new LevelResult
            {
                Level = runner.Def.Number,
                Won = won,
                Multiplier = won ? runner.RunwayMultiplier : 1,
                Stars = Stars(won, survivors, a.Peak),
                Coins = Mathf.RoundToInt(TotalCoins(runner.Def.Number, won, runner.Def.HasBoss, runner.KillCoins, runner.RunwayMultiplier, runner.Loadout.IncomeMultiplier)
                    * Mathf.Max(0f, runner.Def.CoinMultiplier)),
                Gates = runner.Gates.Passed,
                SeasonLevel = runner.Def.SeasonLevel,
                SeasonId = runner.Def.SeasonId,
                Kills = runner.Kills,
                ArmyLeft = survivors,
                PeakArmy = a.Peak,
                Progress = won ? 1f : runner.Progress,
                Seconds = runner.Elapsed,
                BossLevel = runner.Def.HasBoss
            };
        }
    }

    /// <summary>
    /// Player progress. Serializable so the Phase 7 save system can persist it as-is.
    /// All mutation goes through methods so rules (unlocking, best stars) live in one place.
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        public int coins;
        public int unlockedLevel = 1;
        public int currentLevel = 1;
        public int[] stars = new int[0];
        /// <summary>Bit flags of completed onboarding steps (see TutorialOverlay.Step).</summary>
        public int tutorialSteps;
        public int totalKills;
        public int levelsCompleted;
        public int bestArmy;

        // Shop / progression (Phase 5)
        public int[] upgrades = new int[4];
        public int[] weaponLevels = { 1, 1, 1, 1, 1 };
        public bool[] weaponOwned = { true, false, false, false, false };
        public int equippedWeapon;
        public int skin;
        public bool[] skinsOwned = { true };
        public int formation;
        public int[] championLevels = new int[0];   // 0 = not announced yet, 1..3 card level
        public int champion = -1;                   // equipped champion, -1 for none
        public bool[] formationsOwned = { true, false, false, false };

        // Daily rewards and stats
        public string dailyLastClaim = "";
        public int dailyStreak;
        public int bossesDefeated;
        public int gatesPassed;
        public int coinsEarned;
        public int totalPlays;
        public bool[] achievementsClaimed = new bool[0];

        // Seasons (see Seasons.cs): current pass, last month's claim window, missions, finished seasons
        public SeasonState season = new SeasonState();
        public SeasonState prevSeason = new SeasonState();
        public SeasonMissions missions = new SeasonMissions();
        public SeasonRecord[] seasonHistory = new SeasonRecord[0];

        // Arena (raids, ranked league, city clash; see Online/)
        public ArenaState arena = new ArenaState();

        // Monetisation
        public bool removeAds;
        public string[] purchases = new string[0];

        public bool HasPurchase(string productId) => purchases != null && Array.IndexOf(purchases, productId) >= 0;

        // Settings
        public bool soundOn = true;
        public bool musicOn = true;
        public bool vibrationOn = true;
        /// <summary>Graphics quality: 0 Auto, 1 Low, 2 Medium, 3 High.</summary>
        public int graphics;

        public const int AllTutorialSteps = 1 | 2 | 4;
        public bool TutorialDone => (tutorialSteps & AllTutorialSteps) == AllTutorialSteps;
        public bool HasTutorialStep(int step) => (tutorialSteps & step) != 0;
        public void MarkTutorialStep(int step) => tutorialSteps |= step;

        public int Stars(int level) => level >= 1 && level <= stars.Length ? stars[level - 1] : 0;
        public bool IsUnlocked(int level) => level >= 1 && level <= unlockedLevel;

        public int TotalStars
        {
            get
            {
                int s = 0;
                foreach (var v in stars) s += v;
                return s;
            }
        }

        /// <summary>Records a finished attempt. Returns the result with NewBest filled in.</summary>
        public LevelResult Apply(LevelResult r, int levelCount)
        {
            EnsureSize(levelCount);
            coins += Mathf.Max(0, r.Coins);
            coinsEarned += Mathf.Max(0, r.Coins);
            totalPlays++;
            totalKills += r.Kills;
            bestArmy = Mathf.Max(bestArmy, r.PeakArmy);
            if (!r.Won) return r;

            levelsCompleted++;
            if (r.BossLevel) bossesDefeated++;
            // Season levels keep their stars in the season (Seasons.RecordResult); campaign unlocks are untouched.
            if (r.SeasonLevel > 0) return r;
            int i = r.Level - 1;
            if (i >= 0 && i < stars.Length && r.Stars > stars[i])
            {
                stars[i] = r.Stars;
                r.NewBest = true;
            }
            unlockedLevel = Mathf.Clamp(Mathf.Max(unlockedLevel, r.Level + 1), 1, levelCount);
            currentLevel = Mathf.Min(r.Level + 1, levelCount);
            return r;
        }

        public void EnsureSize(int levelCount)
        {
            if (stars == null) stars = new int[0];
            if (stars.Length < levelCount) Array.Resize(ref stars, levelCount);
            Grow(ref upgrades, 4, 0);
            Grow(ref weaponLevels, GameConfig.WeaponCount, 1);
            Grow(ref weaponOwned, GameConfig.WeaponCount, false);
            weaponOwned[0] = true;
            Grow(ref skinsOwned, Progression.Skins.Length, false);
            skinsOwned[0] = true;
            Grow(ref formationsOwned, Progression.Formations.Length, false);
            formationsOwned[0] = true;
            Grow(ref achievementsClaimed, Achievements.All.Length, false);
            if (dailyLastClaim == null) dailyLastClaim = "";
            if (purchases == null) purchases = new string[0];
            Seasons.Ensure(this);
            if (arena == null) arena = new ArenaState();
            arena.Ensure();
            equippedWeapon = Mathf.Clamp(equippedWeapon, 0, GameConfig.WeaponCount - 1);
            if (!weaponOwned[equippedWeapon]) equippedWeapon = 0;
            skin = Mathf.Clamp(skin, 0, skinsOwned.Length - 1);
            if (!skinsOwned[skin]) skin = 0;
            EnsureChampions();
            if (champion < -1 || champion >= Champions.Count || (champion >= 0 && !Champions.IsEarned(this, champion))) champion = -1;
            formation = Mathf.Clamp(formation, 0, formationsOwned.Length - 1);
            if (!formationsOwned[formation]) formation = 0;
            unlockedLevel = Mathf.Clamp(unlockedLevel, 1, Mathf.Max(1, levelCount));
            currentLevel = Mathf.Clamp(currentLevel, 1, unlockedLevel);
        }

        public void EnsureChampions() => Grow(ref championLevels, Champions.Count, 0);

        /// <summary>Grows an array to at least <paramref name="size"/>, filling new slots with <paramref name="fill"/>.</summary>
        static void Grow<T>(ref T[] array, int size, T fill)
        {
            if (array == null) array = new T[0];
            if (array.Length >= size) return;
            int old = array.Length;
            Array.Resize(ref array, size);
            for (int i = old; i < size; i++) array[i] = fill;
        }
    }
}
