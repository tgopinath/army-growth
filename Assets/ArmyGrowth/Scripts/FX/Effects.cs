using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// All particle effects as one struct pool drawn with GPU instancing: muzzle flashes, impact
    /// sparks, explosions (flash, fireball, shockwave ring, debris), enemy and soldier deaths, gate
    /// bursts, sparkles and victory confetti. No ParticleSystem components, no allocations at runtime.
    /// </summary>
    public sealed class Effects
    {
        public const int Capacity = 2400;

        enum Kind : byte { Debris, Spark, Glow, Ring, Confetti }

        struct P
        {
            public Vector3 Pos, Vel, Spin;
            public Quaternion Rot;
            public float Life, MaxLife, Size, EndSize, Gravity;
            public Color Color;
            public Kind Kind;
            public bool Alive;
        }

        readonly P[] ps = new P[Capacity];
        readonly System.Random rng;
        readonly InstancedBatch debris = new InstancedBatch(MeshFactory.Box, Materials.Lit);
        readonly InstancedBatch sparks = new InstancedBatch(MeshFactory.Box, Materials.Additive);
        readonly InstancedBatch glows = new InstancedBatch(MeshFactory.Sphere, Materials.Additive);
        readonly InstancedBatch rings = new InstancedBatch(MeshFactory.Ring, Materials.Transparent);
        int cursor;

        public int Alive { get; private set; }

        /// <summary>Scales particle counts (lower on weak devices; set by the Phase 9 quality tier).</summary>
        public float Density = 1f;

        static readonly Color Fire = new Color(1f, 0.62f, 0.18f);
        static readonly Color FireCore = new Color(1f, 0.92f, 0.6f);
        static readonly Color Smoke = new Color(0.32f, 0.3f, 0.3f);

        public Effects(int seed) { rng = new System.Random(seed); }

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Vector3 Dir(float up) => new Vector3(R(-1f, 1f), R(0.2f, 1f) * up, R(-1f, 1f)).normalized;
        int N(int n) => Mathf.Max(1, Mathf.RoundToInt(n * Density));

        void Emit(Kind kind, Vector3 pos, Vector3 vel, float size, float endSize, float life, Color color, float gravity = 0f)
        {
            ref var p = ref ps[cursor];
            cursor = (cursor + 1) % Capacity;
            p.Alive = true;
            p.Kind = kind;
            p.Pos = pos;
            p.Vel = vel;
            p.Size = size;
            p.EndSize = endSize;
            p.Life = p.MaxLife = Mathf.Max(0.01f, life);
            p.Color = color;
            p.Gravity = gravity;
            p.Rot = Quaternion.Euler(R(0f, 360f), R(0f, 360f), R(0f, 360f));
            p.Spin = new Vector3(R(-400f, 400f), R(-400f, 400f), R(-400f, 400f));
        }

        // ------------------------------------------------------------------ presets

        public void Muzzle(Vector3 p, Color c)
        {
            Emit(Kind.Glow, p, Vector3.zero, 0.22f, 0.05f, 0.05f, new Color(c.r, c.g, c.b, 0.9f));
        }

        public void Impact(Vector3 p, Color c)
        {
            for (int i = 0; i < N(3); i++)
                Emit(Kind.Spark, p, Dir(1f) * R(2f, 5f), 0.08f, 0.02f, R(0.12f, 0.22f), c, 6f);
        }

        public void Explosion(Vector3 p, float radius)
        {
            radius = Mathf.Clamp(radius, 0.6f, 6f);
            var ground = new Vector3(p.x, 0.05f, p.z);
            Emit(Kind.Glow, p + Vector3.up * 0.3f, Vector3.zero, radius * 0.6f, radius * 1.8f, 0.18f, new Color(FireCore.r, FireCore.g, FireCore.b, 1f));
            Emit(Kind.Glow, p + Vector3.up * 0.4f, Vector3.up * 1.5f, radius * 0.9f, radius * 1.4f, 0.35f, new Color(Fire.r, Fire.g, Fire.b, 0.8f));
            Emit(Kind.Ring, ground, Vector3.zero, radius * 0.4f, radius * 2.4f, 0.4f, new Color(1f, 0.85f, 0.6f, 0.7f));
            for (int i = 0; i < N(Mathf.RoundToInt(6 + radius * 4)); i++)
                Emit(Kind.Debris, p + Vector3.up * 0.3f, Dir(1.6f) * R(3f, 8f) * Mathf.Sqrt(radius), R(0.12f, 0.28f), 0.05f, R(0.5f, 0.9f),
                    i % 3 == 0 ? Smoke : Color.Lerp(Fire, FireCore, R(0f, 1f)), 14f);
            for (int i = 0; i < N(4); i++)
                Emit(Kind.Spark, p + Vector3.up * 0.4f, Dir(1.4f) * R(5f, 10f), 0.1f, 0.02f, R(0.2f, 0.35f), FireCore, 8f);
        }

        public void EnemyDeath(Vector3 p, Color body, Color helmet, float scale)
        {
            var c = p + Vector3.up * 0.7f * scale;
            for (int i = 0; i < N(6); i++)
                Emit(Kind.Debris, c, Dir(1.4f) * R(2.5f, 5.5f), R(0.12f, 0.2f) * scale, 0.04f, R(0.45f, 0.7f), i % 2 == 0 ? body : helmet, 16f);
            Emit(Kind.Glow, c, Vector3.zero, 0.5f * scale, 1.1f * scale, 0.12f, new Color(1f, 0.6f, 0.5f, 0.6f));
        }

        public void SoldierDeath(Vector3 p, Color helmet)
        {
            var c = p + Vector3.up * 0.6f;
            for (int i = 0; i < N(4); i++)
                Emit(Kind.Debris, c, Dir(1.2f) * R(2f, 4f), R(0.1f, 0.16f), 0.03f, R(0.35f, 0.55f), i % 2 == 0 ? helmet : Color.white, 14f);
            Emit(Kind.Glow, c, Vector3.zero, 0.35f, 0.8f, 0.1f, new Color(1f, 1f, 1f, 0.5f));
        }

        public void GateBurst(Vector3 p, Color c, float width)
        {
            for (int i = 0; i < N(18); i++)
            {
                var at = p + new Vector3(R(-width * 0.5f, width * 0.5f), R(0.3f, 2.8f), 0f);
                Emit(Kind.Spark, at, new Vector3(R(-1f, 1f), R(1f, 4f), R(2f, 6f)), 0.14f, 0.02f, R(0.35f, 0.6f), c, 2f);
            }
        }

        public void Sparkle(Vector3 p, Color c, int count, float radius = 1.2f)
        {
            for (int i = 0; i < N(count); i++)
            {
                var at = p + new Vector3(R(-radius, radius), R(0.2f, 1.8f), R(-radius, radius));
                Emit(Kind.Spark, at, Vector3.up * R(1.5f, 3.5f), 0.12f, 0.01f, R(0.4f, 0.8f), c, -1f);
            }
        }

        public void Shockwave(Vector3 p, float radius, Color c)
        {
            Emit(Kind.Ring, new Vector3(p.x, 0.06f, p.z), Vector3.zero, radius * 0.3f, radius * 2.2f, 0.45f, c);
        }

        public void Confetti(Vector3 center, int count)
        {
            Color[] palette = { Theme.Gold, Theme.Primary, Theme.Success, Theme.Danger, Color.white, Theme.Cyan };
            for (int i = 0; i < N(count); i++)
            {
                var at = center + new Vector3(R(-4f, 4f), R(4f, 7f), R(-2f, 4f));
                Emit(Kind.Confetti, at, new Vector3(R(-1.5f, 1.5f), R(0f, 2f), R(-1f, 1f)), R(0.12f, 0.2f), 0.12f, R(2.2f, 3.4f), palette[i % palette.Length], 1.6f);
            }
        }

        // ------------------------------------------------------------------ update / draw

        public void Tick(float dt)
        {
            int alive = 0;
            for (int i = 0; i < Capacity; i++)
            {
                ref var p = ref ps[i];
                if (!p.Alive) continue;
                p.Life -= dt;
                if (p.Life <= 0f) { p.Alive = false; continue; }
                p.Vel.y -= p.Gravity * dt;
                if (p.Kind == Kind.Confetti) p.Vel *= 1f - Mathf.Min(1f, dt * 1.2f); // flutter: strong air drag
                p.Pos += p.Vel * dt;
                if (p.Pos.y < 0.05f && p.Kind == Kind.Debris)
                {
                    p.Pos.y = 0.05f;
                    p.Vel = new Vector3(p.Vel.x * 0.5f, -p.Vel.y * 0.3f, p.Vel.z * 0.5f); // bounce and settle
                }
                if (p.Kind == Kind.Debris || p.Kind == Kind.Confetti) p.Rot *= Quaternion.Euler(p.Spin * dt);
                alive++;
            }
            Alive = alive;
        }

        public void Draw()
        {
            for (int i = 0; i < Capacity; i++)
            {
                ref var p = ref ps[i];
                if (!p.Alive) continue;
                float t = 1f - p.Life / p.MaxLife;
                float size = Mathf.Lerp(p.Size, p.EndSize, t);
                var c = p.Color;
                switch (p.Kind)
                {
                    case Kind.Debris:
                        debris.Add(Matrix4x4.TRS(p.Pos, p.Rot, Vector3.one * size), c);
                        break;
                    case Kind.Confetti:
                        debris.Add(Matrix4x4.TRS(p.Pos, p.Rot, new Vector3(size, size * 0.15f, size * 1.4f)), c);
                        break;
                    case Kind.Spark:
                        c.a *= 1f - t;
                        sparks.Add(Matrix4x4.TRS(p.Pos, p.Rot, Vector3.one * size), c);
                        break;
                    case Kind.Glow:
                        c.a *= 1f - t * t;
                        glows.Add(Matrix4x4.TRS(p.Pos, Quaternion.identity, Vector3.one * size), c);
                        break;
                    case Kind.Ring:
                        c.a *= 1f - t;
                        rings.Add(Matrix4x4.TRS(p.Pos, Quaternion.identity, new Vector3(size, 1f, size)), c);
                        break;
                }
            }
            debris.Flush();
            rings.Flush();
            glows.Flush();
            sparks.Flush();
        }

        public void Clear()
        {
            for (int i = 0; i < Capacity; i++) ps[i].Alive = false;
            Alive = 0;
        }
    }
}
