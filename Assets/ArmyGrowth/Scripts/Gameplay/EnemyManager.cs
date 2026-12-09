using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>Callbacks from enemies to the level (implemented by LevelRunner, faked in tests).</summary>
    public interface IEnemyHost
    {
        /// <summary>A ranged enemy shoots at a point near the army.</summary>
        void EnemyFire(Vector3 from, Vector3 to);
        /// <summary>An enemy died. <paramref name="rewarded"/> is false when it was skipped (left behind).</summary>
        void EnemyKilled(EnemyType type, Vector3 pos, bool rewarded);
    }

    public struct Enemy
    {
        public bool Alive;
        public bool Active;      // has noticed the army
        public bool Minion;      // summoned by a boss
        public EnemyType Type;
        public Vector3 Pos;
        public float Hp, MaxHp;
        public float Phase, Flash, FireTimer, Yaw;
        public Vector2 Slot;     // preferred attack point around the army, -1..1
        public int Serial;
    }

    /// <summary>
    /// All enemies as a struct pool. Steering is "run at your slot around the army"; contact is a
    /// distance check against the nearest soldier, and costs the army ContactKills soldiers.
    /// No physics, no per-enemy GameObjects.
    /// </summary>
    public sealed class EnemyManager
    {
        public const int Capacity = 900;
        const float LeftBehind = 14f;

        public readonly Enemy[] Enemies = new Enemy[Capacity];
        public int AliveCount { get; private set; }
        public int MinionsAlive { get; private set; }

        readonly IEnemyHost host;
        readonly System.Random rng;
        readonly float hpMultiplier;
        readonly HumanoidLook[] looks = new HumanoidLook[4];
        int highWater;
        int serialCounter;

        public EnemyManager(IEnemyHost host, int seed, float hpMultiplier)
        {
            this.host = host;
            this.hpMultiplier = hpMultiplier;
            rng = new System.Random(seed);
            for (int i = 0; i < looks.Length; i++)
            {
                var s = GameConfig.Enemy((EnemyType)i);
                looks[i] = HumanoidLook.Make(s.Helmet, s.Body, s.Legs, s.Accent);
            }
            looks[(int)EnemyType.Armoured].ShoulderPlates = true;
            looks[(int)EnemyType.Heavy].Backpack = true;
        }

        // ------------------------------------------------------------------ spawning

        public int Spawn(EnemyType type, Vector3 pos, bool active, bool minion = false)
        {
            int slot = -1;
            for (int i = 0; i < Capacity; i++)
                if (!Enemies[i].Alive) { slot = i; break; }
            if (slot < 0) return -1;

            var s = GameConfig.Enemy(type);
            float hp = s.Hp * hpMultiplier;
            Enemies[slot] = new Enemy
            {
                Alive = true,
                Active = active,
                Minion = minion,
                Type = type,
                Pos = new Vector3(pos.x, 0f, pos.z),
                Hp = hp,
                MaxHp = hp,
                Phase = Range(0f, 6.28f),
                FireTimer = s.FireInterval * Range(0.5f, 1.2f),
                Yaw = 180f,
                Slot = new Vector2(Range(-1f, 1f), Range(-1f, 1f)),
                Serial = ++serialCounter
            };
            highWater = Mathf.Max(highWater, slot + 1);
            AliveCount++;
            if (minion) MinionsAlive++;
            return slot;
        }

        /// <summary>Spawns a wave as a sunflower-packed blob, heavies in the middle.</summary>
        public void SpawnWave(WaveDef w, bool active)
        {
            int total = w.Total, i = 0;
            void Place(EnemyType t, int n)
            {
                for (int k = 0; k < n; k++, i++)
                {
                    float r = w.Spread * 0.6f * Mathf.Sqrt(i + 0.5f);
                    float a = i * 2.39996f;
                    var p = new Vector3(w.X + Mathf.Cos(a) * r, 0f, w.Z + Mathf.Sin(a) * r * 0.8f);
                    p.x = Mathf.Clamp(p.x, -GameConfig.RoadHalfWidth + 0.4f, GameConfig.RoadHalfWidth - 0.4f);
                    Spawn(t, p, active);
                }
            }
            if (total <= 0) return;
            Place(EnemyType.Heavy, w.Heavy);
            Place(EnemyType.Armoured, w.Armoured);
            Place(EnemyType.Basic, w.Basic);
            Place(EnemyType.Fast, w.Fast);
        }

        // ------------------------------------------------------------------ simulation

        public void Tick(float dt, Army army)
        {
            for (int i = 0; i < highWater; i++)
            {
                ref var e = ref Enemies[i];
                if (!e.Alive) continue;
                var s = GameConfig.Enemy(e.Type);
                if (e.Flash > 0f) e.Flash = Mathf.Max(0f, e.Flash - dt * 6f);

                if (!e.Active)
                {
                    if (e.Pos.z - army.Center.z < GameConfig.AggroRange) e.Active = true;
                    e.Phase += dt * 2f;
                    continue;
                }

                if (e.Pos.z < army.Center.z - LeftBehind)
                {
                    Remove(i, false);
                    continue;
                }

                if (army.Count <= 0) { e.Phase += dt * 2f; continue; }

                var target = army.Center + new Vector3(e.Slot.x * army.Radius * 0.8f, 0f, e.Slot.y * army.Radius * 0.6f);
                var d = target - e.Pos;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > 0.01f)
                {
                    e.Pos += d / dist * Mathf.Min(s.Speed * dt, dist);
                    e.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                }
                e.Phase += dt * 11f * (s.Speed / 3.2f);

                if (s.Ranged)
                {
                    e.FireTimer -= dt;
                    float toArmy = Vector3.Distance(e.Pos, army.Center);
                    if (e.FireTimer <= 0f && toArmy < 22f && toArmy > 4f)
                    {
                        e.FireTimer = s.FireInterval * Range(0.8f, 1.2f);
                        host.EnemyFire(e.Pos + new Vector3(0f, 1.2f * s.Scale, 0.3f), army.RandomSoldierPosition(rng));
                    }
                }

                // Contact: only check enemies inside the army's bounding box.
                float reach = army.Radius + 1f;
                if (Mathf.Abs(e.Pos.z - army.Center.z) < reach && Mathf.Abs(e.Pos.x - army.Center.x) < reach &&
                    army.NearestSoldierDistance(e.Pos) < 0.45f * s.Scale + 0.3f)
                {
                    army.KillNearest(e.Pos, s.ContactKills);
                    Remove(i, true);
                }
            }
        }

        // ------------------------------------------------------------------ damage

        public bool IsAlive(int id, int serial) =>
            id >= 0 && id < Capacity && Enemies[id].Alive && Enemies[id].Serial == serial;

        public bool TryGetPosition(int id, int serial, out Vector3 pos, out float radius)
        {
            if (!IsAlive(id, serial)) { pos = default; radius = 0f; return false; }
            float scale = GameConfig.Enemy(Enemies[id].Type).Scale;
            pos = Enemies[id].Pos + new Vector3(0f, 0.9f * scale, 0f);
            radius = 0.45f * scale;
            return true;
        }

        /// <summary>Applies damage after armour. Returns true if this killed the enemy.</summary>
        public bool Damage(int id, int serial, float damage, float armourPierce)
        {
            if (!IsAlive(id, serial)) return false;
            ref var e = ref Enemies[id];
            e.Active = true;
            e.Hp -= GameConfig.ArmouredDamage(damage, GameConfig.Enemy(e.Type).Armour, armourPierce);
            e.Flash = 1f;
            if (e.Hp > 0f) return false;
            Remove(id, true);
            return true;
        }

        public void DamageInRadius(Vector3 p, float radius, float damage, float armourPierce)
        {
            float r2 = radius * radius;
            for (int i = 0; i < highWater; i++)
            {
                if (!Enemies[i].Alive) continue;
                float dx = Enemies[i].Pos.x - p.x, dz = Enemies[i].Pos.z - p.z;
                if (dx * dx + dz * dz <= r2) Damage(i, Enemies[i].Serial, damage, armourPierce);
            }
        }

        /// <summary>Piercing beam: damages up to <paramref name="pierce"/> enemies nearest the start along the segment.</summary>
        public int DamageLine(Vector3 from, Vector3 to, float damage, int pierce, float armourPierce)
        {
            Vector2 a = new Vector2(from.x, from.z), b = new Vector2(to.x, to.z);
            Vector2 ab = b - a;
            float len2 = Mathf.Max(ab.sqrMagnitude, 0.0001f);
            int hits = 0;
            pierce = Mathf.Min(pierce, beamHits.Length);
            // Repeatedly take the nearest not-yet-hit enemy along the beam (pierce is small).
            for (int h = 0; h < pierce; h++)
            {
                int best = -1;
                float bestT = float.MaxValue;
                for (int i = 0; i < highWater; i++)
                {
                    ref var e = ref Enemies[i];
                    if (!e.Alive || AlreadyHit(i, hits)) continue;
                    Vector2 p = new Vector2(e.Pos.x, e.Pos.z);
                    float t = Vector2.Dot(p - a, ab) / len2;
                    if (t < 0f || t > 1f || t >= bestT) continue;
                    float r = 0.5f * GameConfig.Enemy(e.Type).Scale + 0.2f;
                    if ((a + ab * t - p).sqrMagnitude > r * r) continue;
                    bestT = t;
                    best = i;
                }
                if (best < 0) break;
                beamHits[hits++] = best;
                Damage(best, Enemies[best].Serial, damage, armourPierce);
            }
            return hits;
        }

        readonly int[] beamHits = new int[8];

        bool AlreadyHit(int id, int hits)
        {
            for (int k = 0; k < hits; k++)
                if (beamHits[k] == id) return true;
            return false;
        }

        /// <summary>Kills everything in a radius without reward (revive clear).</summary>
        public void ClearRadius(Vector3 p, float radius)
        {
            float r2 = radius * radius;
            for (int i = 0; i < highWater; i++)
            {
                if (!Enemies[i].Alive) continue;
                float dx = Enemies[i].Pos.x - p.x, dz = Enemies[i].Pos.z - p.z;
                if (dx * dx + dz * dz <= r2) Remove(i, false);
            }
        }

        void Remove(int i, bool rewarded)
        {
            ref var e = ref Enemies[i];
            if (!e.Alive) return;
            e.Alive = false;
            AliveCount--;
            if (e.Minion) MinionsAlive--;
            host.EnemyKilled(e.Type, e.Pos, rewarded);
        }

        // ------------------------------------------------------------------ targeting / drawing

        public void OfferTargets(TargetList list, Vector3 from, float range)
        {
            float r2 = range * range;
            for (int i = 0; i < highWater; i++)
            {
                ref var e = ref Enemies[i];
                if (!e.Alive) continue;
                float dz = e.Pos.z - from.z;
                if (dz < -1.5f || dz > range) continue;
                float dx = e.Pos.x - from.x;
                float d2 = dx * dx + dz * dz;
                if (d2 > r2) continue;
                float scale = GameConfig.Enemy(e.Type).Scale;
                list.Offer(new TargetRef(TargetKind.Enemy, i, e.Serial), e.Pos + new Vector3(0f, 0.9f * scale, 0f), Mathf.Sqrt(d2));
            }
        }

        /// <summary>True if any enemy is still alive at or ahead of z - margin (final horde check).</summary>
        public bool AnyAliveNear(float z, float margin)
        {
            for (int i = 0; i < highWater; i++)
                if (Enemies[i].Alive && Enemies[i].Pos.z > z - margin) return true;
            return false;
        }

        public void Draw(HumanoidRenderer renderer)
        {
            for (int i = 0; i < highWater; i++)
            {
                ref var e = ref Enemies[i];
                if (!e.Alive) continue;
                float scale = GameConfig.Enemy(e.Type).Scale;
                renderer.Draw(e.Pos, e.Yaw, scale, e.Phase, e.Active ? 1f : 0.15f, looks[(int)e.Type], e.Flash);
            }
        }

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}
