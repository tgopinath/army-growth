using System;
using NUnit.Framework;
using UnityEngine;

namespace ArmyGrowth.Tests
{
    public class Phase5ProgressionTests
    {
        // ------------------------------------------------------------------ level library

        static int Enemies(LevelDef d)
        {
            int n = 0;
            foreach (var w in d.Waves) n += w.Total;
            if (d.FinalHorde != null) n += d.FinalHorde.Total;
            return n;
        }

        [Test]
        public void Library_Has50Levels_WithBiomesInOrder()
        {
            Assert.AreEqual(50, LevelLibrary.Count);
            Assert.AreEqual(50, LevelCatalog.Count);
            var last = Biome.MilitaryBase;
            for (int n = 1; n <= 50; n++)
            {
                var b = LevelLibrary.BiomeFor(n);
                Assert.GreaterOrEqual((int)b, (int)last, $"level {n} goes back a biome");
                last = b;
            }
            Assert.AreEqual(Biome.MilitaryBase, LevelLibrary.BiomeFor(1));
            Assert.AreEqual(Biome.Industrial, LevelLibrary.BiomeFor(50));
            foreach (Biome b in Enum.GetValues(typeof(Biome)))
                Assert.AreEqual(b, LevelLibrary.BiomeFor(LevelLibrary.BiomeStart(b)), $"{b} start");
        }

        [Test]
        public void Library_BossEveryFifthLevel_WarlordLast()
        {
            for (int n = 1; n <= 50; n++)
            {
                var d = LevelLibrary.Generate(n);
                Assert.AreEqual(n % 5 == 0, d.HasBoss, $"level {n}");
                Assert.AreEqual(!d.HasBoss, d.FinalHorde != null, $"level {n} needs exactly one ending");
                if (d.HasBoss) Assert.Greater(d.Boss.Hp, 0f);
            }
            Assert.AreEqual(BossType.Warlord, LevelLibrary.Generate(50).Boss.Type);
            Assert.AreEqual(BossType.Brute, LevelLibrary.Generate(5).Boss.Type);
            Assert.AreEqual(BossType.MechWalker, LevelLibrary.Generate(10).Boss.Type);
            Assert.AreEqual(BossType.SiegeTank, LevelLibrary.Generate(15).Boss.Type);
        }

        [Test]
        public void Library_IsDeterministic()
        {
            for (int n = 1; n <= 50; n += 7)
            {
                var a = LevelLibrary.Generate(n);
                var b = LevelLibrary.Generate(n);
                Assert.AreEqual(a.Length, b.Length);
                Assert.AreEqual(a.GateRows.Count, b.GateRows.Count);
                Assert.AreEqual(Enemies(a), Enemies(b));
                Assert.AreEqual(a.GateRows[0].Gates[0].Value, b.GateRows[0].Gates[0].Value);
            }
        }

        [Test]
        public void Library_EveryLevelIsWellFormed([NUnit.Framework.Range(1, 50)] int n)
        {
            var d = LevelLibrary.Generate(n);
            Assert.AreEqual(n, d.Number);
            Assert.IsFalse(string.IsNullOrEmpty(d.Name));
            Assert.GreaterOrEqual(d.GateRows.Count, 3, "enough gates to grow the army");
            Assert.Greater(Enemies(d) + (d.HasBoss ? 1 : 0), 0);
            Assert.GreaterOrEqual(d.RunwayStep, 2);
            float hw = GameConfig.RoadHalfWidth;
            foreach (var row in d.GateRows)
            {
                Assert.That(row.Z, Is.InRange(10f, d.Length));
                foreach (var g in row.Gates)
                {
                    Assert.GreaterOrEqual(g.XMin, -hw);
                    Assert.LessOrEqual(g.XMax, hw);
                    if (g.Op == GateOp.Weapon) Assert.LessOrEqual(GameConfig.Weapon(g.Weapon).GateFromLevel, n, "weapon offered too early");
                }
            }
            foreach (var w in d.Waves)
            {
                Assert.Less(w.Z, d.Length);
                if (n < 4) Assert.AreEqual(0, w.Fast);
                if (n < 7) Assert.AreEqual(0, w.Heavy);
                if (n < 12) Assert.AreEqual(0, w.Armoured);
            }
            foreach (var o in d.Obstacles)
            {
                Assert.LessOrEqual(Mathf.Abs(o.X), hw);
                Assert.Less(o.Z, d.Length);
            }
        }

        [Test]
        public void Library_GetsHarder()
        {
            int early = 0, late = 0;
            for (int n = 1; n <= 10; n++) early += Enemies(LevelLibrary.Generate(n));
            for (int n = 41; n <= 50; n++) late += Enemies(LevelLibrary.Generate(n));
            Assert.Greater(late, early * 2, "late levels field far more enemies");
            Assert.Greater(LevelLibrary.Generate(50).Boss.Hp, LevelLibrary.Generate(5).Boss.Hp);
            Assert.Greater(LevelLibrary.Generate(49).Length, LevelLibrary.Generate(1).Length);
        }

        // ------------------------------------------------------------------ runway / scoring

        [Test]
        public void Runway_ReachAndCosts()
        {
            var d = new LevelDef { RunwayStep = 2 };
            Assert.AreEqual(1, Runway.Reach(d, 2, out int spent0));
            Assert.AreEqual(0, spent0);
            Assert.AreEqual(3, Runway.Reach(d, 10, out int spent));
            Assert.AreEqual(6, spent, "paid 2 + 4");
            Assert.AreEqual(6, Runway.Reach(d, 1000, out _), "max multiplier");
        }

        [Test]
        public void TotalCoins_AppliesMultiplierAndIncome()
        {
            int baseWin = Scoring.Coins(3, true, false, 0f);
            Assert.AreEqual(baseWin * 4, Scoring.TotalCoins(3, true, false, 0f, 4, 1f));
            Assert.AreEqual(Mathf.RoundToInt(baseWin * 2 * 1.5f), Scoring.TotalCoins(3, true, false, 0f, 2, 1.5f));
            Assert.AreEqual(Scoring.Coins(3, false, false, 10f), Scoring.TotalCoins(3, false, false, 10f, 6, 1f), "no multiplier on a loss");
        }

        // ------------------------------------------------------------------ shop

        static PlayerProfile Rich(int coins = 100000)
        {
            var p = new PlayerProfile { coins = coins };
            p.EnsureSize(50);
            return p;
        }

        [Test]
        public void Upgrades_CostCoinsAndChangeLoadout()
        {
            var p = Rich();
            int price = Progression.UpgradePrice(p, UpgradeType.StartSoldiers);
            Assert.IsTrue(Progression.BuyUpgrade(p, UpgradeType.StartSoldiers));
            Assert.AreEqual(100000 - price, p.coins);
            Assert.IsTrue(Progression.BuyUpgrade(p, UpgradeType.Firepower));
            var l = Progression.LoadoutFor(p);
            Assert.AreEqual(GameConfig.StartSoldiers + 1, l.StartSoldiers);
            Assert.Greater(l.DamageMultiplier, 1f);
            Assert.AreEqual(1f, l.FireRateMultiplier);
        }

        [Test]
        public void Upgrades_FailWhenPoorOrMaxed()
        {
            var poor = Rich(0);
            Assert.IsFalse(Progression.BuyUpgrade(poor, UpgradeType.Income));
            Assert.AreEqual(0, poor.upgrades[(int)UpgradeType.Income]);

            var p = Rich(int.MaxValue / 2);
            for (int i = 0; i < GameConfig.UpgradeMaxLevel; i++) Assert.IsTrue(Progression.BuyUpgrade(p, UpgradeType.Income));
            int coins = p.coins;
            Assert.IsFalse(Progression.BuyUpgrade(p, UpgradeType.Income));
            Assert.AreEqual(coins, p.coins);
        }

        [Test]
        public void Weapons_BuyEquipUpgrade()
        {
            var p = Rich();
            Assert.IsFalse(Progression.EquipWeapon(p, WeaponType.Laser), "can't equip what you don't own");
            Assert.IsFalse(Progression.UpgradeWeapon(p, WeaponType.Laser));
            Assert.IsTrue(Progression.BuyWeapon(p, WeaponType.Laser));
            Assert.AreEqual((int)WeaponType.Laser, p.equippedWeapon, "buying equips");
            Assert.IsFalse(Progression.BuyWeapon(p, WeaponType.Laser), "no double purchase");
            Assert.IsTrue(Progression.UpgradeWeapon(p, WeaponType.Laser));
            var l = Progression.LoadoutFor(p);
            Assert.AreEqual(WeaponType.Laser, l.Weapon);
            Assert.AreEqual(2, l.WeaponLevel);
            Assert.IsTrue(Progression.EquipWeapon(p, WeaponType.AssaultRifle));
        }

        [Test]
        public void SkinsAndFormations_BuyThenEquip()
        {
            var p = Rich();
            Assert.IsFalse(Progression.EquipSkin(p, 3));
            Assert.IsTrue(Progression.BuySkin(p, 3));
            Assert.AreEqual(3, p.skin);
            Assert.IsTrue(Progression.EquipSkin(p, 0));
            Assert.IsTrue(Progression.BuyFormation(p, 2));
            Assert.AreEqual(Progression.Formations[2].Type, Progression.LoadoutFor(p).Formation);
            Assert.IsFalse(Progression.BuySkin(p, 99));
        }

        [Test]
        public void Profile_UpgradesOldSaveArrays()
        {
            var p = new PlayerProfile { upgrades = null, weaponOwned = new bool[1], skinsOwned = null, achievementsClaimed = null, equippedWeapon = 4 };
            p.EnsureSize(50);
            Assert.AreEqual(4, p.upgrades.Length);
            Assert.AreEqual(GameConfig.WeaponCount, p.weaponOwned.Length);
            Assert.IsTrue(p.weaponOwned[0]);
            Assert.AreEqual(0, p.equippedWeapon, "unowned equipped weapon falls back to the rifle");
            Assert.AreEqual(Progression.Skins.Length, p.skinsOwned.Length);
            Assert.AreEqual(Achievements.All.Length, p.achievementsClaimed.Length);
            Assert.AreEqual(1, p.weaponLevels[1]);
        }

        // ------------------------------------------------------------------ daily rewards

        [Test]
        public void Daily_StreakAdvancesAndResets()
        {
            var p = Rich(0);
            var d1 = new DateTime(2026, 3, 1, 10, 0, 0);
            Assert.AreEqual(100, DailyRewards.Claim(p, d1));
            Assert.AreEqual(0, DailyRewards.Claim(p, d1.AddHours(5)), "once per day");
            Assert.IsFalse(DailyRewards.CanClaim(p, d1));
            Assert.AreEqual(150, DailyRewards.Claim(p, d1.AddDays(1)));
            Assert.AreEqual(2, p.dailyStreak);
            Assert.AreEqual(100, DailyRewards.Claim(p, d1.AddDays(3)), "missed a day: back to day 1");
            Assert.AreEqual(1, p.dailyStreak);
            Assert.AreEqual(100 + 150 + 100, p.coins);
        }

        [Test]
        public void Daily_CycleWrapsAfterSevenDays()
        {
            var p = Rich(0);
            var day = new DateTime(2026, 5, 10);
            int total = 0;
            for (int i = 0; i < 8; i++) total += DailyRewards.Claim(p, day.AddDays(i));
            int week = 0;
            foreach (var c in DailyRewards.Coins) week += c;
            Assert.AreEqual(week + DailyRewards.Coins[0], total);
            Assert.AreEqual(1, DailyRewards.TodayIndex(p, day.AddDays(8)), "day 9 is slot 2 of the new cycle");
        }

        [Test]
        public void Daily_CalendarIndexes()
        {
            var p = Rich(0);
            var day = new DateTime(2026, 7, 1);
            Assert.AreEqual(0, DailyRewards.TodayIndex(p, day));
            Assert.AreEqual(0, DailyRewards.ClaimedInCycle(p, day));
            DailyRewards.Claim(p, day);
            Assert.AreEqual(0, DailyRewards.TodayIndex(p, day), "highlights the slot claimed today");
            Assert.AreEqual(1, DailyRewards.ClaimedInCycle(p, day));
            Assert.AreEqual(1, DailyRewards.TodayIndex(p, day.AddDays(1)));
        }

        // ------------------------------------------------------------------ achievements

        [Test]
        public void Achievements_ClaimOnceWhenComplete()
        {
            var p = Rich(0);
            int first = 0; // "First Victory"
            Assert.IsFalse(Achievements.CanClaim(p, first));
            Assert.AreEqual(0, Achievements.Claim(p, first));
            p.levelsCompleted = 1;
            Assert.AreEqual(1, Achievements.ClaimableCount(p));
            int reward = Achievements.Claim(p, first);
            Assert.Greater(reward, 0);
            Assert.AreEqual(reward, p.coins);
            Assert.AreEqual(0, Achievements.Claim(p, first), "no double claim");
            Assert.AreEqual(0, Achievements.ClaimableCount(p));
        }

        [Test]
        public void Achievements_AreAllReachable()
        {
            foreach (var a in Achievements.All)
            {
                Assert.Greater(a.Target, 0, a.Title);
                Assert.Greater(a.Reward, 0, a.Title);
                Assert.IsNotNull(a.Value, a.Title);
            }
            Assert.LessOrEqual(Achievements.All[14].Target, LevelLibrary.Count, "biome achievements reference real levels");
        }
    }
}
