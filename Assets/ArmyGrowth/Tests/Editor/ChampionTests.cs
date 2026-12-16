using NUnit.Framework;

namespace ArmyGrowth.Tests
{
    public class ChampionTests
    {
        static PlayerProfile Fresh()
        {
            var p = new PlayerProfile();
            p.EnsureSize(LevelCatalog.Count);
            return p;
        }

        [Test]
        public void Champions_AreEarnedByMilestones_NotBought()
        {
            var p = Fresh();
            Assert.AreEqual(0, Champions.Level(p, 0));
            Assert.IsFalse(Champions.Equip(p, 0), "can't lead with a champion you haven't earned");
            p.levelsCompleted = 5;
            Assert.AreEqual(1, Champions.Level(p, 0));
            CollectionAssert.AreEqual(new[] { 0 }, Champions.NewlyEarned(p));
            Assert.IsEmpty(Champions.NewlyEarned(p), "announced only once");
        }

        [Test]
        public void EquippedChampion_BoostsTheLoadout()
        {
            var p = Fresh();
            var before = Progression.LoadoutFor(p);
            p.levelsCompleted = 5;
            Assert.IsTrue(Champions.Equip(p, 0));
            Assert.AreEqual(before.StartSoldiers + 3, Progression.LoadoutFor(p).StartSoldiers);
            p.bossesDefeated = 3;
            Champions.Equip(p, 1);
            Assert.AreEqual(before.DamageMultiplier * 1.10f, Progression.LoadoutFor(p).DamageMultiplier, 1e-4f);
            Assert.AreEqual(before.StartSoldiers, Progression.LoadoutFor(p).StartSoldiers);
            Champions.Equip(p, -1);
            Assert.AreEqual(before.DamageMultiplier, Progression.LoadoutFor(p).DamageMultiplier, 1e-4f);
        }

        [Test]
        public void Upgrades_CostCoins_AndStopAtMax()
        {
            var p = Fresh();
            p.totalKills = 2000;
            Assert.AreEqual(600, Champions.UpgradeCost(p, 2));
            Assert.IsFalse(Champions.Upgrade(p, 2), "not enough coins");
            p.coins = 5000;
            Assert.IsTrue(Champions.Upgrade(p, 2));
            Assert.AreEqual(2, Champions.Level(p, 2));
            Assert.AreEqual(4400, p.coins);
            Assert.IsTrue(Champions.Upgrade(p, 2));
            Assert.AreEqual(Champions.MaxLevel, Champions.Level(p, 2));
            Assert.AreEqual(-1, Champions.UpgradeCost(p, 2));
            Assert.IsFalse(Champions.Upgrade(p, 2));
        }

        [Test]
        public void OldSaves_LoadWithNoChampion()
        {
            var p = UnityEngine.JsonUtility.FromJson<PlayerProfile>("{\"coins\":10,\"champion\":3}");
            p.EnsureSize(LevelCatalog.Count);
            Assert.AreEqual(-1, p.champion, "an unearned champion is dropped");
            Assert.AreEqual(Champions.Count, p.championLevels.Length);
        }
    }
}
