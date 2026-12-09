using NUnit.Framework;

namespace ArmyGrowth.Tests
{
    public class Phase1CoreTests
    {
        [Test]
        public void StateMachine_FollowsGameFlow()
        {
            var sm = new GameStateMachine();
            Assert.AreEqual(GameState.Boot, sm.Current);
            Assert.IsTrue(sm.TrySet(GameState.Splash));
            Assert.IsTrue(sm.TrySet(GameState.Menu));
            Assert.IsTrue(sm.TrySet(GameState.Playing));
            Assert.IsTrue(sm.TrySet(GameState.Paused));
            Assert.IsTrue(sm.TrySet(GameState.Playing));
            Assert.IsTrue(sm.TrySet(GameState.Result));
            Assert.IsTrue(sm.TrySet(GameState.Menu));
        }

        [Test]
        public void StateMachine_RejectsIllegalTransitions()
        {
            var sm = new GameStateMachine();
            Assert.IsFalse(sm.TrySet(GameState.Playing), "Cannot play before boot finishes");
            sm.TrySet(GameState.Menu);
            Assert.IsFalse(sm.TrySet(GameState.Paused), "Cannot pause from the menu");
            Assert.IsFalse(sm.TrySet(GameState.Menu), "Same-state transition is a no-op");
        }

        [Test]
        public void StateMachine_RaisesChangedAndResetsTimer()
        {
            var sm = new GameStateMachine();
            GameState seenFrom = GameState.Result, seenTo = GameState.Result;
            sm.Changed += (f, t) => { seenFrom = f; seenTo = t; };
            sm.Tick(2f);
            sm.TrySet(GameState.Splash);
            Assert.AreEqual(GameState.Boot, seenFrom);
            Assert.AreEqual(GameState.Splash, seenTo);
            Assert.AreEqual(0f, sm.TimeInState);
        }

        [Test]
        public void Weapons_AreAllDefinedAndSane()
        {
            for (int i = 0; i < GameConfig.WeaponCount; i++)
            {
                var w = GameConfig.Weapon((WeaponType)i);
                Assert.IsFalse(string.IsNullOrEmpty(w.Name), $"weapon {i} name");
                Assert.Greater(w.Damage, 0f);
                Assert.Greater(w.FireRate, 0f);
                Assert.Greater(w.Range, 0f);
                Assert.Greater(w.VisualCap, 0);
                Assert.IsTrue(w.Beam || w.ProjectileSpeed > 0f, $"{w.Name} needs a speed or to be a beam");
            }
            Assert.AreEqual(0, GameConfig.Weapon(WeaponType.AssaultRifle).UnlockCost, "starter weapon is free");
        }

        [Test]
        public void Enemies_AreAllDefinedAndSane()
        {
            foreach (EnemyType t in System.Enum.GetValues(typeof(EnemyType)))
            {
                var e = GameConfig.Enemy(t);
                Assert.Greater(e.Hp, 0f);
                Assert.Greater(e.Speed, 0f);
                Assert.GreaterOrEqual(e.ContactKills, 1);
                Assert.That(e.Armour, Is.InRange(0f, 0.95f));
            }
        }

        [Test]
        public void Costs_GrowWithLevel()
        {
            foreach (UpgradeType t in System.Enum.GetValues(typeof(UpgradeType)))
                for (int lvl = 0; lvl < GameConfig.UpgradeMaxLevel - 1; lvl++)
                    Assert.Greater(GameConfig.UpgradeCost(t, lvl + 1), GameConfig.UpgradeCost(t, lvl));

            for (int lvl = 1; lvl < GameConfig.WeaponMaxLevel; lvl++)
                Assert.Greater(GameConfig.WeaponUpgradeCost(WeaponType.Laser, lvl + 1), GameConfig.WeaponUpgradeCost(WeaponType.Laser, lvl));

            Assert.AreEqual(1f, GameConfig.WeaponLevelMultiplier(1));
            Assert.Greater(GameConfig.WeaponLevelMultiplier(5), GameConfig.WeaponLevelMultiplier(4));
        }
    }
}
