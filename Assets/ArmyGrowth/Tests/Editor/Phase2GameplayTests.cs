using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ArmyGrowth.Tests
{
    public class Phase2GameplayTests
    {
        // ------------------------------------------------------------------ gate maths

        [TestCase(10, GateOp.Add, 10f, 20)]
        [TestCase(10, GateOp.Add, -15f, 0)]
        [TestCase(10, GateOp.Subtract, 4f, 6)]
        [TestCase(3, GateOp.Subtract, 10f, 0)]
        [TestCase(7, GateOp.Multiply, 2f, 14)]
        [TestCase(7, GateOp.Multiply, 3f, 21)]
        [TestCase(7, GateOp.Divide, 2f, 3)]
        [TestCase(8, GateOp.Divide, 2f, 4)]
        [TestCase(8, GateOp.Firepower, 50f, 8)]
        public void GateMath_ApplyCount(int count, GateOp op, float value, int expected)
        {
            Assert.AreEqual(expected, GateMath.ApplyCount(count, op, value));
        }

        [Test]
        public void GateMath_ClampsToMaxArmy()
        {
            Assert.AreEqual(GameConfig.MaxArmy, GateMath.ApplyCount(9000, GateOp.Multiply, 3f));
            Assert.AreEqual(GameConfig.MaxArmy, GateMath.ApplyCount(GameConfig.MaxArmy, GateOp.Add, 1f));
        }

        [Test]
        public void GateMath_Classification()
        {
            Assert.IsTrue(GateMath.IsBeneficial(GateOp.Add, 5));
            Assert.IsFalse(GateMath.IsBeneficial(GateOp.Add, -5));
            Assert.IsFalse(GateMath.IsBeneficial(GateOp.Subtract, 5));
            Assert.IsFalse(GateMath.IsBeneficial(GateOp.Divide, 2));
            Assert.IsTrue(GateMath.IsPowerUp(GateOp.Weapon));
            Assert.IsFalse(GateMath.IsPowerUp(GateOp.Multiply));
        }

        [Test]
        public void GateMath_Labels()
        {
            Assert.AreEqual("+10", GateMath.Label(GateOp.Add, 10, WeaponType.AssaultRifle));
            Assert.AreEqual("-8", GateMath.Label(GateOp.Add, -8, WeaponType.AssaultRifle));
            Assert.AreEqual("-5", GateMath.Label(GateOp.Subtract, 5, WeaponType.AssaultRifle));
            Assert.AreEqual("×2", GateMath.Label(GateOp.Multiply, 2, WeaponType.AssaultRifle));
            Assert.AreEqual("ROCKET\nLAUNCHER", GateMath.Label(GateOp.Weapon, 0, WeaponType.RocketLauncher));
        }

        // ------------------------------------------------------------------ formations

        [Test]
        public void Formations_ProduceOneCentredSlotPerSoldier([Values] FormationType type)
        {
            var slots = new List<Vector3>();
            foreach (int n in new[] { 1, 5, 37, 320 })
            {
                Formations.Compute(type, n, GameConfig.SoldierSpacing, slots);
                Assert.AreEqual(n, slots.Count);
                Vector3 c = Vector3.zero;
                foreach (var s in slots) c += s;
                Assert.Less((c / n).magnitude, 0.01f, $"{type} x{n} not centred");
            }
        }

        [Test]
        public void Formations_SlotsDoNotOverlap([Values] FormationType type)
        {
            var slots = new List<Vector3>();
            Formations.Compute(type, 120, GameConfig.SoldierSpacing, slots);
            float min = float.MaxValue;
            for (int i = 0; i < slots.Count; i++)
            for (int j = i + 1; j < slots.Count; j++)
                min = Mathf.Min(min, (slots[i] - slots[j]).magnitude);
            Assert.Greater(min, GameConfig.SoldierSpacing * 0.45f, $"{type} packs soldiers too tightly");
        }

        // ------------------------------------------------------------------ targeting

        [Test]
        public void TargetList_KeepsNearestSorted()
        {
            var list = new TargetList();
            for (int i = 0; i < 40; i++) list.Offer(new TargetRef(TargetKind.Enemy, i), Vector3.zero, 40 - i);
            Assert.AreEqual(TargetList.Capacity, list.Count);
            for (int i = 1; i < list.Count; i++) Assert.LessOrEqual(list.DistanceAt(i - 1), list.DistanceAt(i));
            Assert.AreEqual(1f, list.DistanceAt(0));
        }

        [Test]
        public void TargetList_PickPrefersNearFew()
        {
            var list = new TargetList();
            for (int i = 0; i < 20; i++) list.Offer(new TargetRef(TargetKind.Enemy, i), Vector3.zero, i);
            var rng = new System.Random(1);
            for (int k = 0; k < 500; k++)
            {
                Assert.IsTrue(list.Pick(rng, out var r, out _));
                Assert.Less(r.Id, 8);
            }
        }

        // ------------------------------------------------------------------ test track

        [Test]
        public void GateGauntlet_CoversEveryGateOpAndWeapon()
        {
            var def = TestTracks.GateGauntlet();
            var ops = new HashSet<GateOp>();
            var weapons = new HashSet<WeaponType> { WeaponType.AssaultRifle };
            float lastZ = 0f;
            foreach (var row in def.GateRows)
            {
                Assert.Greater(row.Z, lastZ, "rows must be in order");
                Assert.Less(row.Z, def.Length);
                lastZ = row.Z;
                foreach (var g in row.Gates)
                {
                    ops.Add(g.Op);
                    if (g.Op == GateOp.Weapon) weapons.Add(g.Weapon);
                    Assert.GreaterOrEqual(g.XMin, -GameConfig.RoadHalfWidth);
                    Assert.LessOrEqual(g.XMax, GameConfig.RoadHalfWidth);
                }
            }
            Assert.AreEqual(System.Enum.GetValues(typeof(GateOp)).Length, ops.Count, "every gate op appears");
            Assert.AreEqual(GameConfig.WeaponCount, weapons.Count, "every weapon appears");
        }
    }
}
