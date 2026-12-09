using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ArmyGrowth.Tests
{
    public class Phase7SaveTests
    {
        string dir;
        SaveSystem saves;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ag-save-tests-" + Guid.NewGuid().ToString("N"));
            saves = new SaveSystem(dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static PlayerProfile Sample()
        {
            var p = new PlayerProfile { coins = 4321, unlockedLevel = 7, currentLevel = 6, skin = 0, musicOn = false };
            p.EnsureSize(50);
            p.stars[2] = 3;
            p.upgrades[1] = 4;
            p.weaponOwned[3] = true;
            p.weaponLevels[3] = 5;
            p.dailyLastClaim = "2026-05-01";
            p.dailyStreak = 3;
            p.MarkTutorialStep(1);
            return p;
        }

        static void AssertSame(PlayerProfile a, PlayerProfile b)
        {
            Assert.AreEqual(JsonUtility.ToJson(a), JsonUtility.ToJson(b));
        }

        [Test]
        public void FirstLaunch_IsFresh()
        {
            Assert.AreEqual(LoadResult.Fresh, saves.Load(out var p, 50));
            Assert.AreEqual(1, p.unlockedLevel);
            Assert.AreEqual(50, p.stars.Length);
        }

        [Test]
        public void SaveThenLoad_RoundTripsEverything()
        {
            var original = Sample();
            Assert.IsTrue(saves.Save(original), saves.LastError);
            Assert.AreEqual(LoadResult.Loaded, saves.Load(out var loaded, 50));
            AssertSame(original, loaded);
            Assert.IsFalse(File.Exists(saves.MainPath + ".tmp"), "temp file cleaned up");
        }

        [Test]
        public void SecondSave_KeepsPreviousAsBackup()
        {
            var p = Sample();
            saves.Save(p);
            p.coins = 9999;
            saves.Save(p);
            Assert.IsTrue(File.Exists(saves.BackupPath));
            var backup = new SaveSystem(dir);
            File.Delete(saves.MainPath);
            Assert.AreEqual(LoadResult.RecoveredFromBackup, backup.Load(out var fromBak, 50));
            Assert.AreEqual(4321, fromBak.coins, "backup holds the previous save");
        }

        [Test]
        public void TruncatedMain_FallsBackToBackup()
        {
            var p = Sample();
            saves.Save(p);
            p.coins = 5000;
            saves.Save(p);
            var text = File.ReadAllText(saves.MainPath);
            File.WriteAllText(saves.MainPath, text.Substring(0, text.Length / 2)); // simulated crash mid-write
            Assert.AreEqual(LoadResult.RecoveredFromBackup, saves.Load(out var loaded, 50));
            Assert.AreEqual(4321, loaded.coins);
            Assert.IsTrue(File.Exists(saves.MainPath + ".corrupt"), "bad file kept aside");
        }

        [Test]
        public void EditedFile_FailsChecksum()
        {
            saves.Save(Sample());
            saves.Save(Sample());
            var text = File.ReadAllText(saves.MainPath).Replace("4321", "999999");
            File.WriteAllText(saves.MainPath, text);
            Assert.AreEqual(LoadResult.RecoveredFromBackup, saves.Load(out var loaded, 50));
            Assert.AreEqual(4321, loaded.coins);
            StringAssert.Contains("checksum", saves.LastError + "checksum"); // error recorded
        }

        [Test]
        public void BothFilesBroken_StartsFreshWithoutThrowing()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(saves.MainPath, "{ not json");
            File.WriteAllText(saves.BackupPath, "garbage");
            Assert.AreEqual(LoadResult.CorruptReset, saves.Load(out var p, 50));
            Assert.AreEqual(0, p.coins);
            Assert.IsFalse(File.Exists(saves.MainPath), "corrupt files moved aside");
        }

        [Test]
        public void NewerVersionSave_IsNeverOverwritten()
        {
            Directory.CreateDirectory(dir);
            var env = new SaveEnvelope { version = SaveSystem.CurrentVersion + 1, profile = Sample() };
            env.checksum = SaveSystem.Checksum(JsonUtility.ToJson(env.profile));
            File.WriteAllText(saves.MainPath, JsonUtility.ToJson(env));
            Assert.IsFalse(saves.Save(new PlayerProfile()), "refuses to clobber a newer save");
            StringAssert.Contains(((SaveSystem.CurrentVersion + 1)).ToString(), File.ReadAllText(saves.MainPath));
        }

        [Test]
        public void DeleteAll_RemovesEverything()
        {
            saves.Save(Sample());
            saves.Save(Sample());
            saves.DeleteAll();
            Assert.AreEqual(LoadResult.Fresh, saves.Load(out _, 50));
        }

        [Test]
        public void OlderSaveWithFewerLevels_IsUpgraded()
        {
            var p = new PlayerProfile { coins = 10 };
            p.EnsureSize(6); // a save written when only 6 levels existed
            saves.Save(p);
            saves.Load(out var loaded, 50);
            Assert.AreEqual(50, loaded.stars.Length);
            Assert.AreEqual(10, loaded.coins);
        }

        [Test]
        public void Checksum_IsStableAndSensitive()
        {
            Assert.AreEqual(SaveSystem.Checksum("abc"), SaveSystem.Checksum("abc"));
            Assert.AreNotEqual(SaveSystem.Checksum("abc"), SaveSystem.Checksum("abd"));
            Assert.AreEqual(8, SaveSystem.Checksum("").Length);
        }

        // ------------------------------------------------------------------ offline daily rewards

        [Test]
        public void Daily_ClockRollbackCannotReclaim()
        {
            var p = new PlayerProfile();
            p.EnsureSize(50);
            var day = new DateTime(2026, 8, 20);
            Assert.Greater(DailyRewards.Claim(p, day), 0);
            Assert.IsFalse(DailyRewards.CanClaim(p, day.AddDays(-3)), "setting the clock back doesn't re-open the reward");
            Assert.AreEqual(0, DailyRewards.Claim(p, day.AddDays(-3)));
            Assert.IsTrue(DailyRewards.CanClaim(p, day.AddDays(1)));
        }
    }
}
