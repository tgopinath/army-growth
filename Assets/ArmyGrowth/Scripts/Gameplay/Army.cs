using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// The player's crowd. <see cref="Count"/> is the real army size (up to 9999); at most
    /// <see cref="RenderCap"/> (the device quality tier's soldier budget) are simulated and drawn. Hidden reserves refill
    /// visible slots as soldiers fall, so the crowd looks right at any size. No physics bodies:
    /// each soldier eases toward its formation slot.
    /// </summary>
    public sealed class Army
    {
        public struct Soldier
        {
            public Vector3 Pos;
            public float Phase;
            public float Pop;   // 0..1 spawn scale-in
            public float Seed;  // per-soldier variation
        }

        readonly List<Soldier> visible = new List<Soldier>(GameConfig.MaxRenderedSoldiers);
        readonly List<Vector3> offsets = new List<Vector3>(GameConfig.MaxRenderedSoldiers);

        /// <summary>Soldiers simulated and drawn at most (the rest are hidden reserves). Fixed per level.</summary>
        public readonly int RenderCap = Mathf.Clamp(DeviceQuality.SoldierCap, 40, GameConfig.MaxRenderedSoldiers);
        readonly System.Random rng;
        int offsetsFor = -1;
        float fireAccumulator;
        float visualTokens;

        public int Count { get; private set; }
        public int Peak { get; private set; }
        /// <summary>Extra hits the army can absorb before losing soldiers (Health gates).</summary>
        public int Shield;
        public Vector3 Center;
        public float TargetX;
        public float Radius { get; private set; } = 0.5f;
        public bool Running;

        public WeaponType Weapon;
        public int WeaponLevel = 1;
        public float DamageMultiplier = 1f;
        public float FireRateMultiplier = 1f;
        public float SpeedBoostTime;
        public FormationType Formation;
        public HumanoidLook Look;

        /// <summary>Raised for every visible soldier that dies (world position). Used for effects.</summary>
        public event Action<Vector3> SoldierDied;
        /// <summary>Raised when the army fires (muzzle position, weapon). Used for effects and audio.</summary>
        public event Action<Vector3, WeaponType> Fired;

        public int VisibleCount => visible.Count;
        public Vector3 SoldierPosition(int i) => visible[i].Pos;
        public bool IsDefeated => Count <= 0;

        public Army(Vector3 start, int count, FormationType formation, HumanoidLook look, WeaponType weapon, int weaponLevel, int seed)
        {
            rng = new System.Random(seed);
            Center = start;
            TargetX = start.x;
            Formation = formation;
            Look = look;
            Weapon = weapon;
            WeaponLevel = Mathf.Max(1, weaponLevel);
            SetCount(count, start);
            for (int i = 0; i < visible.Count; i++)
            {
                var s = visible[i];
                s.Pop = 1f;
                visible[i] = s;
            }
            SnapToFormation();
        }

        // ------------------------------------------------------------------ size

        public void SetCount(int n, Vector3 spawnAt)
        {
            Count = Mathf.Clamp(n, 0, GameConfig.MaxArmy);
            Peak = Mathf.Max(Peak, Count);
            int want = Mathf.Min(Count, RenderCap);
            while (visible.Count < want)
            {
                visible.Add(new Soldier
                {
                    Pos = spawnAt + new Vector3(Range(-0.6f, 0.6f), 0f, Range(-0.6f, 0.6f)),
                    Phase = Range(0f, Mathf.PI * 2f),
                    Pop = 0f,
                    Seed = Range(0f, 1f)
                });
            }
            while (visible.Count > want) visible.RemoveAt(visible.Count - 1);
        }

        public void Add(int n, Vector3 spawnAt) => SetCount(Count + Mathf.Max(0, n), spawnAt);

        /// <summary>Removes soldiers at random (gate maths). Ignores the shield.</summary>
        public int KillRandom(int n)
        {
            int killed = 0;
            while (killed < n && Count > 0)
            {
                if (visible.Count == 0) { Count--; killed++; continue; }
                KillVisible(rng.Next(visible.Count));
                killed++;
            }
            return killed;
        }

        /// <summary>Kills the n soldiers closest to a point (enemy contact). Shield absorbs first.</summary>
        public int KillNearest(Vector3 p, int n)
        {
            int killed = 0;
            for (int k = 0; k < n && Count > 0; k++)
            {
                if (TryAbsorb()) { killed++; continue; }
                int best = -1;
                float bestD = float.MaxValue;
                for (int i = 0; i < visible.Count; i++)
                {
                    float d = (visible[i].Pos - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best < 0) break;
                KillVisible(best);
                killed++;
            }
            return killed;
        }

        /// <summary>Kills soldiers inside a circle (explosions, stomps). Shield absorbs first.</summary>
        public int KillInRadius(Vector3 p, float radius, int max)
        {
            float r2 = radius * radius;
            int killed = 0;
            for (int i = visible.Count - 1; i >= 0 && killed < max && Count > 0; i--)
            {
                if (i >= visible.Count) continue;
                Vector3 d = visible[i].Pos - p;
                d.y = 0f;
                if (d.sqrMagnitude > r2) continue;
                if (!TryAbsorb()) KillVisible(i);
                killed++;
            }
            return killed;
        }

        /// <summary>Kills soldiers inside an axis-aligned rectangle on the ground (walls, sweeps).</summary>
        public int KillInRect(float xMin, float xMax, float zMin, float zMax, int max)
        {
            int killed = 0;
            for (int i = visible.Count - 1; i >= 0 && killed < max && Count > 0; i--)
            {
                if (i >= visible.Count) continue;
                var p = visible[i].Pos;
                if (p.x < xMin || p.x > xMax || p.z < zMin || p.z > zMax) continue;
                if (!TryAbsorb()) KillVisible(i);
                killed++;
            }
            return killed;
        }

        /// <summary>Ground distance from a point to the closest visible soldier (MaxValue if none).</summary>
        public float NearestSoldierDistance(Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < visible.Count; i++)
            {
                float dx = visible[i].Pos.x - p.x, dz = visible[i].Pos.z - p.z;
                float d = dx * dx + dz * dz;
                if (d < best) best = d;
            }
            return best == float.MaxValue ? best : Mathf.Sqrt(best);
        }

        /// <summary>Position of a random visible soldier (enemy aim point); the centre if none.</summary>
        public Vector3 RandomSoldierPosition(System.Random random)
        {
            if (visible.Count == 0) return Center;
            return visible[random.Next(visible.Count)].Pos;
        }

        bool TryAbsorb()
        {
            if (Shield <= 0) return false;
            Shield--;
            return true;
        }

        void KillVisible(int i)
        {
            var pos = visible[i].Pos;
            Count--;
            // A hidden reserve soldier takes this slot when the army is bigger than what is drawn.
            if (visible.Count > Count)
            {
                visible[i] = visible[visible.Count - 1];
                visible.RemoveAt(visible.Count - 1);
            }
            SoldierDied?.Invoke(pos);
        }

        // ------------------------------------------------------------------ movement

        public void Tick(float dt, float forwardSpeed)
        {
            float limit = GameConfig.RoadHalfWidth - 0.6f;
            TargetX = Mathf.Clamp(TargetX, -limit, limit);
            Center.x = Mathf.Lerp(Center.x, TargetX, 1f - Mathf.Exp(-14f * dt));
            Center.z += forwardSpeed * dt;
            if (SpeedBoostTime > 0f) SpeedBoostTime -= dt;

            EnsureOffsets();
            float follow = 1f - Mathf.Exp(-9f * dt);
            float edge = GameConfig.RoadHalfWidth - 0.3f;
            bool moving = forwardSpeed > 0.1f;
            for (int i = 0; i < visible.Count; i++)
            {
                var s = visible[i];
                Vector3 t = Center + offsets[i];
                t.x = Mathf.Clamp(t.x, -edge, edge);
                s.Pos = Vector3.Lerp(s.Pos, t, follow);
                s.Pos.y = 0f;
                s.Phase += dt * (moving ? 12f * (0.9f + 0.2f * s.Seed) : 2f);
                s.Pop = Mathf.Min(1f, s.Pop + dt * 5f);
                visible[i] = s;
            }
        }

        void SnapToFormation()
        {
            EnsureOffsets();
            for (int i = 0; i < visible.Count; i++)
            {
                var s = visible[i];
                s.Pos = Center + offsets[i];
                visible[i] = s;
            }
        }

        void EnsureOffsets()
        {
            if (offsetsFor == visible.Count) return;
            Formations.Compute(Formation, visible.Count, GameConfig.SoldierSpacing, offsets);
            offsetsFor = visible.Count;
            float r = 0f;
            for (int i = 0; i < offsets.Count; i++) r = Mathf.Max(r, offsets[i].magnitude);
            Radius = r + 0.45f;
        }

        public void SetFormation(FormationType f)
        {
            Formation = f;
            offsetsFor = -1;
        }

        // ------------------------------------------------------------------ combat

        /// <summary>
        /// Converts "every soldier fires at its rate" into a manageable number of visible projectiles.
        /// Damage is conserved: when shots exceed the weapon's visual cap, each projectile carries more.
        /// </summary>
        public void Fire(float dt, TargetList targets, ProjectileSystem projectiles)
        {
            if (Count <= 0) return;
            var w = GameConfig.Weapon(Weapon);
            float shotsPerSecond = Count * w.FireRate * FireRateMultiplier;

            if (targets.Count == 0)
            {
                // Keep a little readiness so the first volley is instant, but don't bank firepower.
                fireAccumulator = Mathf.Min(fireAccumulator + shotsPerSecond * dt, Mathf.Max(1f, shotsPerSecond * 0.15f));
                return;
            }

            fireAccumulator += shotsPerSecond * dt;
            visualTokens = Mathf.Min(visualTokens + w.VisualCap * dt, Mathf.Max(2f, w.VisualCap * 0.2f));
            int shots = (int)fireAccumulator;
            int shown = Mathf.Min(shots, (int)visualTokens);
            if (shown <= 0 || visible.Count == 0) return;

            fireAccumulator -= shots;
            visualTokens -= shown;
            float damageEach = w.Damage * GameConfig.WeaponLevelMultiplier(WeaponLevel) * DamageMultiplier * shots / shown;

            for (int k = 0; k < shown; k++)
            {
                if (!targets.Pick(rng, out var target, out var targetPos)) break;
                var shooter = visible[rng.Next(visible.Count)];
                var muzzle = shooter.Pos + new Vector3(0.08f, 0.88f, 0.75f);
                projectiles.FirePlayer(Weapon, muzzle, target, targetPos, damageEach, targets, rng);
                Fired?.Invoke(muzzle, Weapon);
            }
        }

        // ------------------------------------------------------------------ drawing

        public void Draw(HumanoidRenderer renderer, float celebrate = 0f)
        {
            float run = Running ? 1f : 0f;
            for (int i = 0; i < visible.Count; i++)
            {
                var s = visible[i];
                float pop = s.Pop < 1f ? Mathf.SmoothStep(0f, 1f, s.Pop) * (1f + 0.25f * Mathf.Sin(s.Pop * Mathf.PI)) : 1f;
                float hop = celebrate > 0f ? Mathf.Abs(Mathf.Sin(celebrate * 7f + s.Seed * 6f)) * 0.5f : 0f;
                renderer.Draw(s.Pos, 0f, pop, s.Phase, run, Look, 0f, hop);
            }
        }

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}
