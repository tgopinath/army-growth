using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    public sealed class Obstacle
    {
        public int Id;
        public ObstacleDef Def;
        public Vector3 Pos;
        public float Hp, MaxHp;
        public bool Alive = true;
        public float Flash, Phase;
        public Transform Root, Spinner;
        public TextMesh Label;
        public MeshRenderer[] Renderers;
        public Color[] Colors;

        public ObstacleType Type => Def.Type;
        public float HalfWidth => Type == ObstacleType.Wall ? Def.Width * 0.5f : Type == ObstacleType.Saw ? 0.95f : 0.45f;
        public float HalfDepth => Type == ObstacleType.Wall ? 0.5f : 0.45f;
    }

    /// <summary>
    /// Walls absorb soldiers (one per HP) and can be shot down. Saws sweep sideways and shred anything
    /// they touch. Barrels explode when shot or touched, hurting enemies and soldiers alike.
    /// </summary>
    public sealed class ObstacleSystem
    {
        const float BarrelRadius = 3.5f;
        const float BarrelDamage = 14f;

        public readonly List<Obstacle> All = new List<Obstacle>();

        /// <summary>(position, radius): a barrel exploded. The level applies area damage.</summary>
        public event Action<Vector3, float> BarrelExploded;
        /// <summary>(position, colour): a wall was destroyed.</summary>
        public event Action<Vector3, Color> WallBroken;

        static readonly Color Brick = new Color(0.78f, 0.42f, 0.3f);
        static readonly Color BrickTop = new Color(0.88f, 0.6f, 0.45f);
        static readonly Color Steel = new Color(0.62f, 0.66f, 0.72f);
        static readonly Color Dark = new Color(0.22f, 0.24f, 0.28f);
        static readonly Color BarrelRed = new Color(0.9f, 0.22f, 0.15f);
        static readonly Color Hazard = new Color(1f, 0.82f, 0.1f);

        public ObstacleSystem(IEnumerable<ObstacleDef> defs, Transform parent)
        {
            foreach (var d in defs)
            {
                var o = new Obstacle { Id = All.Count, Def = d, Pos = new Vector3(d.X, 0f, d.Z), Hp = d.Hp, MaxHp = d.Hp };
                Build(o, parent);
                All.Add(o);
            }
        }

        void Build(Obstacle o, Transform parent)
        {
            o.Root = new GameObject($"Obstacle_{o.Id}_{o.Type}").transform;
            o.Root.SetParent(parent, false);
            o.Root.localPosition = o.Pos;
            var rs = new List<MeshRenderer>();
            switch (o.Type)
            {
                case ObstacleType.Wall:
                {
                    float w = o.Def.Width;
                    rs.Add(Shapes.Solid(o.Root, MeshFactory.Box, new Vector3(0f, 0.8f, 0f), new Vector3(w, 1.6f, 1f), Brick));
                    rs.Add(Shapes.Solid(o.Root, MeshFactory.Box, new Vector3(0f, 1.68f, 0f), new Vector3(w + 0.1f, 0.18f, 1.1f), BrickTop));
                    for (int row = 0; row < 3; row++)
                        rs.Add(Shapes.Solid(o.Root, MeshFactory.Box, new Vector3(0f, 0.35f + row * 0.5f, -0.51f), new Vector3(w, 0.05f, 0.02f), BrickTop));
                    o.Label = Shapes.Text(o.Root, "", new Vector3(0f, 0.9f, -0.56f), 0.85f, Color.white);
                    break;
                }
                case ObstacleType.Saw:
                {
                    Shapes.Solid(o.Root, MeshFactory.Box, new Vector3(0f, 0.02f, 0f), new Vector3(o.Def.MoveRange * 2f + 2f, 0.05f, 0.5f), Dark, name: "Rail");
                    o.Spinner = new GameObject("Blade").transform;
                    o.Spinner.SetParent(o.Root, false);
                    o.Spinner.localPosition = new Vector3(0f, 0.95f, 0f);
                    rs.Add(Shapes.Solid(o.Spinner, MeshFactory.Cylinder, Vector3.zero, new Vector3(1.9f, 0.12f, 1.9f), Steel, Quaternion.Euler(90f, 0f, 0f)));
                    for (int k = 0; k < 8; k++)
                    {
                        var rot = Quaternion.Euler(0f, 0f, k * 45f);
                        rs.Add(Shapes.Solid(o.Spinner, MeshFactory.Box, rot * new Vector3(0f, 1f, 0f), new Vector3(0.22f, 0.3f, 0.1f), Steel, rot));
                    }
                    rs.Add(Shapes.Solid(o.Spinner, MeshFactory.Cylinder, Vector3.zero, new Vector3(0.5f, 0.18f, 0.5f), Hazard, Quaternion.Euler(90f, 0f, 0f)));
                    break;
                }
                default: // Barrel
                {
                    rs.Add(Shapes.Solid(o.Root, MeshFactory.Cylinder, new Vector3(0f, 0.55f, 0f), new Vector3(0.8f, 1.1f, 0.8f), BarrelRed));
                    rs.Add(Shapes.Solid(o.Root, MeshFactory.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(0.84f, 0.1f, 0.84f), Hazard));
                    rs.Add(Shapes.Solid(o.Root, MeshFactory.Cylinder, new Vector3(0f, 0.8f, 0f), new Vector3(0.84f, 0.1f, 0.84f), Hazard));
                    break;
                }
            }
            o.Renderers = rs.ToArray();
            o.Colors = new Color[rs.Count];
            for (int i = 0; i < rs.Count; i++) o.Colors[i] = BaseColor(o, i);
            RefreshLabel(o);
        }

        /// <summary>Original colour of renderer i, restored after a hit flash.</summary>
        static Color BaseColor(Obstacle o, int i)
        {
            switch (o.Type)
            {
                case ObstacleType.Wall: return i == 0 ? Brick : BrickTop;
                case ObstacleType.Saw: return i == o.Renderers.Length - 1 ? Hazard : Steel;
                default: return i == 0 ? BarrelRed : Hazard;
            }
        }

        static void RefreshLabel(Obstacle o)
        {
            if (o.Label != null) Shapes.SetText(o.Label, Mathf.CeilToInt(Mathf.Max(0f, o.Hp)).ToString());
        }

        public void Tick(float dt, Army army)
        {
            foreach (var o in All)
            {
                if (!o.Alive) continue;
                if (o.Flash > 0f)
                {
                    o.Flash = Mathf.Max(0f, o.Flash - dt * 6f);
                    for (int i = 0; i < o.Renderers.Length; i++)
                        Materials.SetColor(o.Renderers[i], Color.Lerp(o.Colors[i], Color.white, o.Flash * 0.7f));
                }

                bool near = Mathf.Abs(o.Pos.z - army.Center.z) < army.Radius + 2f;
                switch (o.Type)
                {
                    case ObstacleType.Wall:
                        if (near && army.Count > 0)
                        {
                            float hw = o.HalfWidth + 0.25f, hd = o.HalfDepth + 0.25f;
                            int lost = army.KillInRect(o.Pos.x - hw, o.Pos.x + hw, o.Pos.z - hd, o.Pos.z + hd, Mathf.CeilToInt(o.Hp));
                            if (lost > 0)
                            {
                                o.Hp -= lost;
                                o.Flash = 1f;
                                RefreshLabel(o);
                                if (o.Hp <= 0f) Break(o);
                            }
                        }
                        break;

                    case ObstacleType.Saw:
                    {
                        o.Phase += dt * o.Def.MoveSpeed / Mathf.Max(0.5f, o.Def.MoveRange);
                        o.Pos.x = o.Def.X + Mathf.Sin(o.Phase) * o.Def.MoveRange;
                        o.Pos.x = Mathf.Clamp(o.Pos.x, -GameConfig.RoadHalfWidth + 0.9f, GameConfig.RoadHalfWidth - 0.9f);
                        o.Spinner.localPosition = new Vector3(o.Pos.x - o.Def.X, 0.95f, 0f);
                        o.Spinner.localRotation = Quaternion.Euler(0f, 0f, -Time.time * 720f);
                        if (near && army.Count > 0) army.KillInRadius(o.Pos, 0.95f, 50);
                        break;
                    }

                    case ObstacleType.Barrel:
                        if (near && army.Count > 0 && army.NearestSoldierDistance(o.Pos) < 0.7f) Explode(o);
                        break;
                }
            }
        }

        void Break(Obstacle o)
        {
            o.Alive = false;
            o.Root.gameObject.SetActive(false);
            WallBroken?.Invoke(o.Pos + Vector3.up * 0.8f, Brick);
        }

        void Explode(Obstacle o)
        {
            if (!o.Alive) return;
            o.Alive = false;
            o.Root.gameObject.SetActive(false);
            BarrelExploded?.Invoke(o.Pos + Vector3.up * 0.5f, BarrelRadius);
            // Chain reaction.
            foreach (var other in All)
                if (other.Alive && other.Type == ObstacleType.Barrel && (other.Pos - o.Pos).sqrMagnitude < BarrelRadius * BarrelRadius)
                    Explode(other);
        }

        /// <summary>Damage dealt by every barrel explosion to enemies caught in it.</summary>
        public static float ExplosionDamage => BarrelDamage;

        // ------------------------------------------------------------------ targeting

        public void OfferTargets(TargetList list, Army army, float range)
        {
            float left = army.Center.x - army.Radius - 0.6f, right = army.Center.x + army.Radius + 0.6f;
            foreach (var o in All)
            {
                if (!o.Alive || o.Type == ObstacleType.Saw) continue;
                float dz = o.Pos.z - army.Center.z;
                if (dz < 0.5f || dz > range) continue;
                if (o.Pos.x + o.HalfWidth < left || o.Pos.x - o.HalfWidth > right) continue;
                var aim = new Vector3(Mathf.Clamp(army.Center.x, o.Pos.x - o.HalfWidth + 0.3f, o.Pos.x + o.HalfWidth - 0.3f), 0.8f, o.Pos.z);
                list.Offer(new TargetRef(TargetKind.Obstacle, o.Id), aim, dz);
            }
        }

        public bool TryGetPosition(int id, out Vector3 pos, out float radius)
        {
            pos = default;
            radius = 0f;
            if (id < 0 || id >= All.Count) return false;
            var o = All[id];
            if (!o.Alive || o.Type == ObstacleType.Saw) return false;
            pos = o.Pos + new Vector3(0f, 0.8f, -o.HalfDepth);
            radius = o.HalfWidth;
            return true;
        }

        public void Damage(int id, float damage)
        {
            if (id < 0 || id >= All.Count) return;
            var o = All[id];
            if (!o.Alive || o.Type == ObstacleType.Saw) return;
            o.Hp -= damage;
            o.Flash = 1f;
            RefreshLabel(o);
            if (o.Hp > 0f) return;
            if (o.Type == ObstacleType.Barrel) Explode(o);
            else Break(o);
        }

        public void DamageInRadius(Vector3 p, float radius, float damage)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var o = All[i];
                if (!o.Alive || o.Type == ObstacleType.Saw) continue;
                float dx = Mathf.Max(0f, Mathf.Abs(p.x - o.Pos.x) - o.HalfWidth);
                float dz = Mathf.Max(0f, Mathf.Abs(p.z - o.Pos.z) - o.HalfDepth);
                if (dx * dx + dz * dz <= radius * radius) Damage(i, damage);
            }
        }
    }
}
