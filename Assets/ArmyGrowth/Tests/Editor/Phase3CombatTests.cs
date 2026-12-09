using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ArmyGrowth.Tests
{
    public class Phase3CombatTests
    {
        sealed class FakeHost : IEnemyHost
        {
            public int Shots, RewardedKills, SkippedKills;
            public void EnemyFire(Vector3 from, Vector3 to) => Shots++;
            public void EnemyKilled(EnemyType type, Vector3 pos, bool rewarded)
            {
                if (rewarded) RewardedKills++;
                else SkippedKills++;
            }
        }

        static Army MakeArmy(int count, float z = 0f) =>
            new Army(new Vector3(0f, 0f, z), count, FormationType.Blob, HumanoidLook.PlayerDefault, WeaponType.AssaultRifle, 1, 1);

        static void Run(EnemyManager em, Army army, float seconds, float dt = 0.02f)
        {
            for (float t = 0f; t < seconds; t += dt)
            {
                army.Tick(dt, 0f);
                em.Tick(dt, army);
            }
        }

        // ------------------------------------------------------------------ damage rules

        [Test]
        public void ArmouredDamage_Formula()
        {
            Assert.AreEqual(10f, GameConfig.ArmouredDamage(10f, 0f, 0f), 1e-4);
            Assert.AreEqual(4f, GameConfig.ArmouredDamage(10f, 0.6f, 0f), 1e-4);
            Assert.AreEqual(10f, GameConfig.ArmouredDamage(10f, 0.6f, 1f), 1e-4, "full pierce ignores armour");
            Assert.AreEqual(7f, GameConfig.ArmouredDamage(10f, 0.6f, 0.5f), 1e-4);
        }

        [Test]
        public void Enemy_DiesWhenHpReachesZero_AndSlotSerialChanges()
        {
            var host = new FakeHost();
            var em = new EnemyManager(host, 1, 1f);
            int id = em.Spawn(EnemyType.Basic, new Vector3(0f, 0f, 10f), true);
            int serial = em.Enemies[id].Serial;
            float hp = GameConfig.Enemy(EnemyType.Basic).Hp;

            Assert.IsFalse(em.Damage(id, serial, hp * 0.5f, 0f));
            Assert.IsTrue(em.Damage(id, serial, hp, 0f));
            Assert.AreEqual(0, em.AliveCount);
            Assert.AreEqual(1, host.RewardedKills);

            int id2 = em.Spawn(EnemyType.Basic, Vector3.zero, true);
            Assert.AreEqual(id, id2, "slot is reused");
            Assert.IsFalse(em.IsAlive(id, serial), "old handle no longer valid");
            Assert.IsFalse(em.Damage(id, serial, 999f, 0f), "stale bullets can't hit the new enemy");
        }

        [Test]
        public void Armour_RocketsBeatRiflesAgainstArmoured()
        {
            var host = new FakeHost();
            var em = new EnemyManager(host, 1, 1f);
            int a = em.Spawn(EnemyType.Armoured, Vector3.zero, true);
            int b = em.Spawn(EnemyType.Armoured, Vector3.zero, true);
            em.Damage(a, em.Enemies[a].Serial, 1f, GameConfig.Weapon(WeaponType.AssaultRifle).ArmourPierce);
            em.Damage(b, em.Enemies[b].Serial, 1f, GameConfig.Weapon(WeaponType.RocketLauncher).ArmourPierce);
            Assert.Greater(em.Enemies[a].Hp, em.Enemies[b].Hp);
        }

        [Test]
        public void HpScalesWithLevel()
        {
            var em = new EnemyManager(new FakeHost(), 1, GameConfig.EnemyHpMultiplier(40));
            int id = em.Spawn(EnemyType.Basic, Vector3.zero, true);
            Assert.Greater(em.Enemies[id].MaxHp, GameConfig.Enemy(EnemyType.Basic).Hp);
        }

        // ------------------------------------------------------------------ AI and contact

        [Test]
        public void Enemy_WakesInAggroRange_RunsIn_AndTradesOnContact()
        {
            var host = new FakeHost();
            var em = new EnemyManager(host, 1, 1f);
            var army = MakeArmy(20);
            int id = em.Spawn(EnemyType.Basic, new Vector3(0f, 0f, 8f), false);

            Run(em, army, 3f);

            Assert.IsFalse(em.IsAlive(id, 1), "enemy is consumed on contact");
            Assert.AreEqual(19, army.Count, "basic enemy costs one soldier");
            Assert.AreEqual(1, host.RewardedKills);
        }

        [Test]
        public void Heavy_CostsThreeSoldiers()
        {
            var em = new EnemyManager(new FakeHost(), 1, 1f);
            var army = MakeArmy(30);
            em.Spawn(EnemyType.Heavy, new Vector3(0f, 0f, 3f), true);
            Run(em, army, 4f);
            Assert.AreEqual(30 - GameConfig.Enemy(EnemyType.Heavy).ContactKills, army.Count);
        }

        [Test]
        public void SleepingEnemyBeyondAggroStaysPut()
        {
            var em = new EnemyManager(new FakeHost(), 1, 1f);
            var army = MakeArmy(10);
            int id = em.Spawn(EnemyType.Fast, new Vector3(0f, 0f, GameConfig.AggroRange + 10f), false);
            var start = em.Enemies[id].Pos;
            Run(em, army, 1f);
            Assert.IsFalse(em.Enemies[id].Active);
            Assert.AreEqual(start, em.Enemies[id].Pos);
        }

        [Test]
        public void EnemiesLeftBehindDespawnWithoutReward()
        {
            var host = new FakeHost();
            var em = new EnemyManager(host, 1, 1f);
            var army = MakeArmy(10, 40f);
            em.Spawn(EnemyType.Basic, new Vector3(4.5f, 0f, 0f), false);
            Run(em, army, 0.1f);
            Assert.AreEqual(0, em.AliveCount);
            Assert.AreEqual(0, host.RewardedKills);
            Assert.AreEqual(1, host.SkippedKills);
        }

        [Test]
        public void HeavyShootsFromRange()
        {
            var host = new FakeHost();
            var em = new EnemyManager(host, 1, 1f);
            var army = MakeArmy(10);
            em.Spawn(EnemyType.Heavy, new Vector3(0f, 0f, 18f), true);
            Run(em, army, 4f); // first shot within 1.25-3 s; heavy is still > 4 m away at 4 s
            Assert.Greater(host.Shots, 0);
        }

        [Test]
        public void Shield_AbsorbsHitsBeforeSoldiersDie()
        {
            var army = MakeArmy(10);
            army.Shield = 4;
            int hits = army.KillInRadius(army.Center, 50f, 6);
            Assert.AreEqual(6, hits);
            Assert.AreEqual(0, army.Shield);
            Assert.AreEqual(8, army.Count);
        }

        [Test]
        public void Laser_PiercesUpToItsLimit()
        {
            var em = new EnemyManager(new FakeHost(), 1, 1f);
            for (int i = 0; i < 6; i++) em.Spawn(EnemyType.Basic, new Vector3(0f, 0f, 5f + i * 1.5f), true);
            int hits = em.DamageLine(new Vector3(0f, 1f, 0f), new Vector3(0f, 1f, 30f), 0.5f, 4, 0f);
            Assert.AreEqual(4, hits);
        }

        [Test]
        public void SpawnWave_PlacesEveryEnemyOnTheRoad()
        {
            var em = new EnemyManager(new FakeHost(), 1, 1f);
            var w = new WaveDef(50f, 4f, 20, 10, 3, 5);
            em.SpawnWave(w, false);
            Assert.AreEqual(w.Total, em.AliveCount);
            foreach (var e in em.Enemies)
                if (e.Alive) Assert.LessOrEqual(Mathf.Abs(e.Pos.x), GameConfig.RoadHalfWidth);
        }

        // ------------------------------------------------------------------ telegraphs and bosses

        [Test]
        public void Telegraph_FiresOnceAfterDuration()
        {
            var t = new Telegraphs();
            int fired = 0;
            t.Circle(Vector3.zero, 2f, 1f, () => fired++);
            t.Tick(0.5f);
            Assert.AreEqual(0, fired);
            t.Tick(0.6f);
            Assert.AreEqual(1, fired);
            t.Tick(1f);
            Assert.AreEqual(1, fired);
            Assert.AreEqual(0, t.Count);
        }

        [Test]
        public void Telegraph_CallbackMayQueueAnother()
        {
            var t = new Telegraphs();
            int fired = 0;
            t.Rect(Vector3.zero, Vector2.one, 0.1f, () => { fired++; t.Circle(Vector3.zero, 1f, 0.1f, () => fired++); });
            t.Tick(0.2f);
            t.Tick(0.2f);
            Assert.AreEqual(2, fired);
        }

        [Test]
        public void BossPatterns_AreVaried([Values] BossType type)
        {
            var p = Boss.Pattern(type);
            Assert.GreaterOrEqual(p.Length, 4);
            Assert.GreaterOrEqual(new HashSet<Boss.Attack>(p).Count, 3, "at least three distinct attacks");
            Assert.IsFalse(string.IsNullOrEmpty(GameConfig.BossName(type)));
        }

        [Test]
        public void Warlord_UsesEveryOtherBossesAttacks()
        {
            var warlord = new HashSet<Boss.Attack>(Boss.Pattern(BossType.Warlord));
            foreach (var t in new[] { BossType.Brute, BossType.MechWalker, BossType.SiegeTank })
                foreach (var a in Boss.Pattern(t))
                    Assert.IsTrue(warlord.Contains(a), $"Warlord missing {a}");
        }

        // ------------------------------------------------------------------ tracks

        [Test]
        public void CombatRange_HasEveryEnemyAndObstacle()
        {
            var d = TestTracks.CombatRange();
            int basic = 0, fast = 0, heavy = 0, armoured = 0;
            foreach (var w in d.Waves) { basic += w.Basic; fast += w.Fast; heavy += w.Heavy; armoured += w.Armoured; }
            Assert.Greater(basic, 0); Assert.Greater(fast, 0); Assert.Greater(heavy, 0); Assert.Greater(armoured, 0);
            var types = new HashSet<ObstacleType>();
            foreach (var o in d.Obstacles) types.Add(o.Type);
            Assert.AreEqual(3, types.Count);
            Assert.Greater(d.Recruits.Count, 0);
            Assert.IsNotNull(d.FinalHorde);
            Assert.Less(d.FinalHorde.Z, d.Length);
        }

        [Test]
        public void TestTracks_IncludeEveryBoss()
        {
            var bosses = new HashSet<BossType>();
            foreach (var make in TestTracks.All)
            {
                var d = make();
                if (d.HasBoss) bosses.Add(d.Boss.Type);
            }
            Assert.AreEqual(System.Enum.GetValues(typeof(BossType)).Length, bosses.Count);
        }
    }
}
