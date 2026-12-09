using NUnit.Framework;
using UnityEngine;

namespace ArmyGrowth.Tests
{
    public class Phase4UiTests
    {
        // ------------------------------------------------------------------ scoring

        [TestCase(true, 10, 10, 3)]
        [TestCase(true, 8, 10, 3)]
        [TestCase(true, 7, 10, 2)]
        [TestCase(true, 4, 10, 2)]
        [TestCase(true, 3, 10, 1)]
        [TestCase(false, 10, 10, 0)]
        public void Stars_FromArmyKept(bool won, int left, int peak, int expected)
        {
            Assert.AreEqual(expected, Scoring.Stars(won, left, peak));
        }

        [Test]
        public void Coins_WinPaysMoreThanLoss_AndBossesPayExtra()
        {
            int win = Scoring.Coins(5, true, false, 10f);
            int loss = Scoring.Coins(5, false, false, 10f);
            int boss = Scoring.Coins(5, true, true, 10f);
            Assert.Greater(win, loss);
            Assert.Greater(boss, win);
            Assert.AreEqual(5, loss, "a loss keeps half the kill coins");
            Assert.Greater(Scoring.Coins(20, true, false, 0f), Scoring.Coins(2, true, false, 0f), "later levels pay more");
        }

        // ------------------------------------------------------------------ profile

        static LevelResult Win(int level, int stars, int coins = 50) =>
            new LevelResult { Level = level, Won = true, Stars = stars, Coins = coins, Kills = 3, PeakArmy = 40 };

        [Test]
        public void Profile_WinUnlocksNextAndPays()
        {
            var p = new PlayerProfile();
            p.EnsureSize(6);
            var r = p.Apply(Win(1, 2), 6);
            Assert.AreEqual(2, p.unlockedLevel);
            Assert.AreEqual(2, p.currentLevel);
            Assert.AreEqual(50, p.coins);
            Assert.AreEqual(2, p.Stars(1));
            Assert.IsTrue(r.NewBest);
            Assert.AreEqual(40, p.bestArmy);
        }

        [Test]
        public void Profile_KeepsBestStars()
        {
            var p = new PlayerProfile();
            p.Apply(Win(1, 3), 6);
            var r = p.Apply(Win(1, 1), 6);
            Assert.AreEqual(3, p.Stars(1));
            Assert.IsFalse(r.NewBest);
            Assert.AreEqual(3, p.TotalStars);
        }

        [Test]
        public void Profile_LossDoesNotUnlock()
        {
            var p = new PlayerProfile();
            p.Apply(new LevelResult { Level = 1, Won = false, Coins = 4 }, 6);
            Assert.AreEqual(1, p.unlockedLevel);
            Assert.AreEqual(4, p.coins);
            Assert.AreEqual(0, p.levelsCompleted);
        }

        [Test]
        public void Profile_ClampsAtLastLevel()
        {
            var p = new PlayerProfile { unlockedLevel = 6, currentLevel = 6 };
            p.Apply(Win(6, 3), 6);
            Assert.AreEqual(6, p.unlockedLevel);
            Assert.AreEqual(6, p.currentLevel);
            Assert.IsFalse(p.IsUnlocked(7));
            Assert.IsFalse(p.IsUnlocked(0));
        }

        [Test]
        public void Profile_SurvivesJsonRoundTrip()
        {
            var p = new PlayerProfile { coins = 123, unlockedLevel = 3 };
            p.Apply(Win(1, 3), 6);
            p.MarkTutorialStep(2);
            var copy = JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(p));
            Assert.AreEqual(p.coins, copy.coins);
            Assert.AreEqual(p.unlockedLevel, copy.unlockedLevel);
            Assert.AreEqual(3, copy.Stars(1));
            Assert.IsTrue(copy.HasTutorialStep(2));
        }

        [Test]
        public void Tutorial_DoneOnlyWhenAllStepsComplete()
        {
            var p = new PlayerProfile();
            Assert.IsFalse(p.TutorialDone);
            p.MarkTutorialStep((int)TutorialOverlay.Step.Steer);
            p.MarkTutorialStep((int)TutorialOverlay.Step.Gates);
            Assert.IsFalse(p.TutorialDone);
            p.MarkTutorialStep((int)TutorialOverlay.Step.Combat);
            Assert.IsTrue(p.TutorialDone);
        }

        // ------------------------------------------------------------------ catalog / formatting / theme

        [Test]
        public void Catalog_NumbersAndNames()
        {
            Assert.GreaterOrEqual(LevelCatalog.Count, 1);
            for (int n = 1; n <= LevelCatalog.Count; n++)
            {
                Assert.AreEqual(n, LevelCatalog.Create(n).Number);
                Assert.IsFalse(string.IsNullOrEmpty(LevelCatalog.Info(n).Name));
            }
            Assert.AreEqual(LevelCatalog.Count, LevelCatalog.Create(999).Number, "clamps out-of-range numbers");
        }

        [TestCase(0, "0")]
        [TestCase(950, "950")]
        [TestCase(12500, "12.5K")]
        [TestCase(2_300_000, "2.3M")]
        public void FormatNumber(int n, string expected)
        {
            Assert.AreEqual(expected, UIKit.FormatNumber(n).Replace(",", "").Replace(" ", ""));
        }

        [Test]
        public void Theme_GeneratesSprites()
        {
            Theme.Init();
            Assert.IsNotNull(Theme.Rounded);
            Assert.Greater(Theme.Rounded.border.x, 0f, "rounded panel is 9-sliced");
            Assert.IsNotNull(Theme.Star);
            Assert.IsNotNull(Theme.Circle);
            Assert.IsNotNull(Theme.Ring);
        }
    }
}
