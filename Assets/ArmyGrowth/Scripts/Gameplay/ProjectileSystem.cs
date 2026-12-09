using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Player projectiles as a fixed struct pool (no GameObjects, no allocations while playing).
    /// Bullets steer toward a target handle and hit by distance, never by physics.
    /// Shotgun = fan of pellets over several targets; rockets = splash; laser = instant piercing beam.
    /// Hostile projectiles (enemy and boss fire) fly a fixed arc to a ground point and explode there,
    /// so the player can always dodge what is telegraphed.
    /// </summary>
    public sealed class ProjectileSystem
    {
        const int Capacity = 512;
        const int BeamCapacity = 32;

        struct Shot
        {
            public bool Alive;
            public Vector3 Pos, Dir, LastTargetPos;
            public TargetRef Target;
            public float Speed, Damage, Life, Splash, ArmourPierce, TurnRate, Length, Width;
            public bool Rocket;
            public Color Color;
        }

        struct Beam
        {
            public Vector3 A, B;
            public float Life, Width;
            public Color Color;
        }

        struct Hostile
        {
            public bool Alive;
            public Vector3 Start, End, Pos;
            public float T, Duration, Arc, Radius, Size;
            public int Kills;
            public Color Color;
        }

        const int HostileCapacity = 96;
        readonly Hostile[] hostiles = new Hostile[HostileCapacity];
        readonly InstancedBatch hostileCores = new InstancedBatch(MeshFactory.Sphere, Materials.Lit);
        int hostileCursor;

        readonly Shot[] shots = new Shot[Capacity];
        readonly Beam[] beams = new Beam[BeamCapacity];
        readonly ICombatWorld world;
        readonly InstancedBatch trails = new InstancedBatch(MeshFactory.Box, Materials.Additive);
        readonly InstancedBatch glows = new InstancedBatch(MeshFactory.Sphere, Materials.Additive);
        int cursor, beamCursor;

        public int ActiveCount { get; private set; }

        /// <summary>Raised on every impact: (position, weapon splash radius or 0). Used for effects.</summary>
        public event System.Action<Vector3, float, Color> Impact;

        public ProjectileSystem(ICombatWorld world) { this.world = world; }

        public void FirePlayer(WeaponType type, Vector3 from, TargetRef target, Vector3 targetPos, float damage,
            TargetList targets, System.Random rng)
        {
            var w = GameConfig.Weapon(type);

            if (w.Beam)
            {
                Vector3 dir = targetPos - from;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                Vector3 end = from + dir.normalized * Mathf.Max(dir.magnitude + 2f, w.Range * 0.6f);
                // Beams pierce through enemies; anything else they aim at (wall, barrel, boss, gate) takes one hit.
                if (target.Kind == TargetKind.Enemy) world.DamageLine(from, end, damage, Mathf.Max(1, w.Pierce), w.ArmourPierce);
                else world.Damage(target, damage, w.ArmourPierce, targetPos);
                AddBeam(from, end, w.Color, w.TrailWidth);
                return;
            }

            int pellets = Mathf.Max(1, w.Pellets);
            float perPellet = damage / pellets;
            for (int p = 0; p < pellets; p++)
            {
                TargetRef t = target;
                Vector3 tp = targetPos;
                if (p > 0 && targets.Pick(rng, out var alt, out var altPos)) { t = alt; tp = altPos; }

                Vector3 dir = tp - from;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
                dir.Normalize();
                if (w.Spread > 0f)
                {
                    float yaw = ((float)rng.NextDouble() - 0.5f) * w.Spread;
                    dir = Quaternion.Euler(0f, yaw, 0f) * dir;
                }

                Spawn(new Shot
                {
                    Alive = true,
                    Pos = from,
                    Dir = dir,
                    LastTargetPos = tp,
                    Target = t,
                    Speed = w.ProjectileSpeed,
                    Damage = perPellet,
                    Life = w.Range / Mathf.Max(1f, w.ProjectileSpeed) * 1.8f + 0.3f,
                    Splash = w.SplashRadius,
                    ArmourPierce = w.ArmourPierce,
                    TurnRate = w.SplashRadius > 0f ? 6f : 18f,
                    Length = w.TrailLength,
                    Width = w.TrailWidth,
                    Rocket = w.SplashRadius > 0f,
                    Color = w.Color
                });
            }
        }

        /// <summary>Enemy/boss shot: flies from <paramref name="from"/> to ground point <paramref name="to"/> in
        /// <paramref name="duration"/> seconds with an arc of <paramref name="arc"/> metres, then hits the area.</summary>
        public void FireHostile(Vector3 from, Vector3 to, float duration, float arc, float radius, int kills, Color color, float size)
        {
            to.y = 0.2f;
            hostiles[hostileCursor] = new Hostile
            {
                Alive = true, Start = from, End = to, Pos = from, T = 0f, Duration = Mathf.Max(0.1f, duration),
                Arc = arc, Radius = radius, Kills = kills, Color = color, Size = size
            };
            hostileCursor = (hostileCursor + 1) % HostileCapacity;
        }

        public int HostileCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < HostileCapacity; i++) if (hostiles[i].Alive) n++;
                return n;
            }
        }

        void Spawn(in Shot s)
        {
            for (int n = 0; n < Capacity; n++)
            {
                int i = (cursor + n) % Capacity;
                if (shots[i].Alive) continue;
                shots[i] = s;
                cursor = (i + 1) % Capacity;
                return;
            }
            // Pool full: overwrite the oldest slot rather than drop damage.
            shots[cursor] = s;
            cursor = (cursor + 1) % Capacity;
        }

        void AddBeam(Vector3 a, Vector3 b, Color c, float width)
        {
            beams[beamCursor] = new Beam { A = a, B = b, Life = 0.09f, Width = width, Color = c };
            beamCursor = (beamCursor + 1) % BeamCapacity;
        }

        public void Tick(float dt)
        {
            int active = 0;
            for (int i = 0; i < Capacity; i++)
            {
                ref var s = ref shots[i];
                if (!s.Alive) continue;
                s.Life -= dt;
                if (s.Life <= 0f) { s.Alive = false; continue; }

                Vector3 tp;
                float tr;
                if (s.Target.IsValid && world.TryGetTarget(s.Target, out tp, out tr)) s.LastTargetPos = tp;
                else
                {
                    s.Target = TargetRef.None;
                    tp = s.LastTargetPos;
                    tr = 0.25f;
                }

                Vector3 to = tp - s.Pos;
                float dist = to.magnitude;
                float step = s.Speed * dt;
                if (dist <= step + tr)
                {
                    Hit(ref s, s.Target.IsValid ? s.Pos + to * Mathf.Clamp01((dist - tr * 0.5f) / Mathf.Max(dist, 0.001f)) : tp);
                    continue;
                }

                Vector3 want = to / dist;
                s.Dir = Vector3.Slerp(s.Dir, want, Mathf.Clamp01(s.TurnRate * dt));
                if (s.Dir.sqrMagnitude < 0.0001f) s.Dir = want;
                s.Dir.Normalize();
                s.Pos += s.Dir * step;
                active++;
            }
            ActiveCount = active;

            for (int i = 0; i < BeamCapacity; i++)
                if (beams[i].Life > 0f) beams[i].Life -= dt;

            for (int i = 0; i < HostileCapacity; i++)
            {
                ref var h = ref hostiles[i];
                if (!h.Alive) continue;
                h.T += dt / h.Duration;
                if (h.T >= 1f)
                {
                    h.Alive = false;
                    world.HostileImpact(h.End, h.Radius, h.Kills);
                    Impact?.Invoke(h.End, h.Radius, h.Color);
                    continue;
                }
                h.Pos = Vector3.Lerp(h.Start, h.End, h.T) + Vector3.up * (h.Arc * 4f * h.T * (1f - h.T));
            }
        }

        void Hit(ref Shot s, Vector3 at)
        {
            s.Alive = false;
            if (s.Splash > 0f) world.Splash(at, s.Splash, s.Damage, s.ArmourPierce);
            else if (s.Target.IsValid) world.Damage(s.Target, s.Damage, s.ArmourPierce, at);
            else return; // missed after the target died; bullet just fades
            Impact?.Invoke(at, s.Splash, s.Color);
        }

        public void Draw()
        {
            for (int i = 0; i < Capacity; i++)
            {
                ref var s = ref shots[i];
                if (!s.Alive) continue;
                var rot = Quaternion.LookRotation(s.Dir);
                trails.Add(Matrix4x4.TRS(s.Pos - s.Dir * (s.Length * 0.5f), rot, new Vector3(s.Width, s.Width, s.Length)), s.Color);
                if (s.Rocket) glows.Add(Matrix4x4.TRS(s.Pos, Quaternion.identity, Vector3.one * 0.32f), new Color(1f, 0.85f, 0.5f, 1f));
            }

            for (int i = 0; i < BeamCapacity; i++)
            {
                var b = beams[i];
                if (b.Life <= 0f) continue;
                Vector3 d = b.B - b.A;
                float len = d.magnitude;
                if (len < 0.01f) continue;
                float a = Mathf.Clamp01(b.Life / 0.09f);
                var rot = Quaternion.LookRotation(d / len);
                var mid = (b.A + b.B) * 0.5f;
                trails.Add(Matrix4x4.TRS(mid, rot, new Vector3(b.Width * 2.2f, b.Width * 2.2f, len)), new Color(b.Color.r, b.Color.g, b.Color.b, 0.35f * a));
                trails.Add(Matrix4x4.TRS(mid, rot, new Vector3(b.Width * 0.6f, b.Width * 0.6f, len)), new Color(1f, 1f, 1f, a));
            }

            for (int i = 0; i < HostileCapacity; i++)
            {
                ref var h = ref hostiles[i];
                if (!h.Alive) continue;
                hostileCores.Add(Matrix4x4.TRS(h.Pos, Quaternion.identity, Vector3.one * h.Size), new Color(0.25f, 0.08f, 0.08f));
                glows.Add(Matrix4x4.TRS(h.Pos, Quaternion.identity, Vector3.one * (h.Size * 1.7f)), new Color(h.Color.r, h.Color.g, h.Color.b, 0.55f));
            }

            hostileCores.Flush();
            trails.Flush();
            glows.Flush();
        }

        public void Clear()
        {
            for (int i = 0; i < Capacity; i++) shots[i].Alive = false;
            for (int i = 0; i < BeamCapacity; i++) beams[i].Life = 0f;
            for (int i = 0; i < HostileCapacity; i++) hostiles[i].Alive = false;
            ActiveCount = 0;
        }
    }
}
