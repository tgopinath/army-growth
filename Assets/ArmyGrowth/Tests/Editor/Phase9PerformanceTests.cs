using NUnit.Framework;
using UnityEngine;

namespace ArmyGrowth.Tests
{
    public class Phase9PerformanceTests
    {
        [TearDown]
        public void TearDown() => DeviceQuality.Override(QualityTier.High);

        [TestCase(2048, 8, 2048, true, QualityTier.Low)]    // low memory
        [TestCase(6000, 4, 2048, true, QualityTier.Low)]    // few cores
        [TestCase(6000, 8, 512, true, QualityTier.Low)]     // weak GPU
        [TestCase(4096, 8, 2048, true, QualityTier.Medium)]
        [TestCase(8192, 8, 4096, true, QualityTier.High)]
        [TestCase(2048, 2, 256, false, QualityTier.High)]   // desktop/editor always high
        public void Classify(int mem, int cores, int gpu, bool mobile, QualityTier expected)
        {
            Assert.AreEqual(expected, DeviceQuality.Classify(mem, cores, gpu, mobile));
        }

        [Test]
        public void TierBudgetsAreOrdered()
        {
            DeviceQuality.Override(QualityTier.Low);
            int lowCap = DeviceQuality.SoldierCap; float lowFx = DeviceQuality.FxDensity, lowDist = DeviceQuality.SceneryDistance;
            DeviceQuality.Override(QualityTier.Medium);
            int midCap = DeviceQuality.SoldierCap;
            DeviceQuality.Override(QualityTier.High);
            Assert.Less(lowCap, midCap);
            Assert.Less(midCap, DeviceQuality.SoldierCap);
            Assert.AreEqual(GameConfig.MaxRenderedSoldiers, DeviceQuality.SoldierCap);
            Assert.Less(lowFx, DeviceQuality.FxDensity);
            Assert.Less(lowDist, DeviceQuality.SceneryDistance);
        }

        [Test]
        public void LowTier_DrawsFewerSoldiers_ButKeepsTheRealCount()
        {
            DeviceQuality.Override(QualityTier.Low);
            var army = new Army(Vector3.zero, 500, FormationType.Blob, HumanoidLook.PlayerDefault, WeaponType.AssaultRifle, 1, 1);
            Assert.AreEqual(500, army.Count, "gameplay count is unaffected");
            Assert.AreEqual(160, army.VisibleCount);
            army.KillRandom(400);
            Assert.AreEqual(100, army.Count);
            Assert.AreEqual(100, army.VisibleCount);
        }

        [Test]
        public void Labels()
        {
            Assert.AreEqual("LOW", DeviceQuality.Label(1));
            Assert.AreEqual("HIGH", DeviceQuality.Label(3));
            StringAssert.StartsWith("AUTO", DeviceQuality.Label(0));
        }

        [Test]
        public void ProfileGraphicsSettingPersists()
        {
            var p = new PlayerProfile { graphics = 2 };
            var copy = JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(p));
            Assert.AreEqual(2, copy.graphics);
        }

        [Test]
        public void HeavySimulationStep_StaysWithinBudget()
        {
            // 320 soldiers vs 300 enemies in contact range for 300 frames: the CPU-heavy path.
            var host = new NullHost();
            var em = new EnemyManager(host, 1, 1f);
            var army = new Army(Vector3.zero, 2000, FormationType.Blob, HumanoidLook.PlayerDefault, WeaponType.AssaultRifle, 1, 1);
            var targets = new TargetList();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int frame = 0; frame < 300; frame++)
            {
                if (em.AliveCount < 300) em.SpawnWave(new WaveDef(army.Center.z + 12f, 0f, 300 - em.AliveCount), true);
                army.Tick(1f / 60f, GameConfig.ArmySpeed);
                em.Tick(1f / 60f, army);
                targets.Clear();
                em.OfferTargets(targets, army.Center, 22f);
            }
            double perFrame = sw.Elapsed.TotalMilliseconds / 300.0;
            Debug.Log($"[Perf test] simulation {perFrame:0.000} ms/frame");
            Assert.Less(perFrame, 4.0, "simulation must leave most of a 16.7 ms frame for rendering on phones");
        }

        sealed class NullHost : IEnemyHost
        {
            public void EnemyFire(Vector3 from, Vector3 to) { }
            public void EnemyKilled(EnemyType type, Vector3 pos, bool rewarded) { }
        }
    }
}
