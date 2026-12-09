using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// A boss model built from low-poly parts with pivots for animation. Bosses face -z (toward the
    /// army). They are GameObjects because there is only one per level and they need hierarchy.
    /// </summary>
    public sealed class BossRig
    {
        public Transform Root, Body, ArmL, ArmR, LegL, LegR, Turret, Hand;
        public GameObject Shield;
        public float Height, HitRadius;

        readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        readonly List<Color> colors = new List<Color>();
        float lastFlash = -1f;

        static readonly Color Skin = new Color(0.95f, 0.78f, 0.66f);
        static readonly Color Crimson = new Color(0.82f, 0.13f, 0.15f);
        static readonly Color Maroon = new Color(0.52f, 0.1f, 0.12f);
        static readonly Color Gunmetal = new Color(0.34f, 0.36f, 0.42f);
        static readonly Color Dark = new Color(0.16f, 0.16f, 0.19f);
        static readonly Color Gold = new Color(1f, 0.76f, 0.2f);
        static readonly Color Glow = new Color(1f, 0.82f, 0.25f);

        public static BossRig Build(BossType type, Transform parent)
        {
            var rig = new BossRig();
            rig.Root = new GameObject($"Boss_{type}").transform;
            rig.Root.SetParent(parent, false);
            rig.Body = Pivot(rig.Root, Vector3.zero, "Body");
            switch (type)
            {
                case BossType.MechWalker: rig.BuildMech(); break;
                case BossType.SiegeTank: rig.BuildTank(); break;
                case BossType.Warlord: rig.BuildBrute(true); break;
                default: rig.BuildBrute(false); break;
            }
            rig.Shield = rig.Part(rig.Root, MeshFactory.Sphere, new Vector3(0f, rig.Height * 0.5f, 0f),
                Vector3.one * rig.Height * 1.35f, new Color(0.35f, 0.85f, 1f, 0.28f), Materials.Transparent).gameObject;
            rig.renderers.RemoveAt(rig.renderers.Count - 1); // the shield never flashes
            rig.colors.RemoveAt(rig.colors.Count - 1);
            rig.Shield.SetActive(false);
            return rig;
        }

        void BuildBrute(bool warlord)
        {
            float s = warlord ? 1.15f : 1f;
            Body.localScale = Vector3.one * s;
            Height = 7.6f * s;
            HitRadius = 2.3f * s;

            LegL = Pivot(Body, new Vector3(-0.9f, 2.6f, 0f), "LegL");
            LegR = Pivot(Body, new Vector3(0.9f, 2.6f, 0f), "LegR");
            foreach (var leg in new[] { LegL, LegR })
            {
                Part(leg, MeshFactory.Box, new Vector3(0f, -1.3f, 0f), new Vector3(1.1f, 2.6f, 1.2f), Maroon);
                Part(leg, MeshFactory.Box, new Vector3(0f, -2.45f, -0.15f), new Vector3(1.25f, 0.5f, 1.5f), Dark);
            }
            Part(Body, MeshFactory.Box, new Vector3(0f, 3.0f, 0f), new Vector3(2.6f, 1.2f, 1.6f), Maroon);
            Part(Body, MeshFactory.Box, new Vector3(0f, 3.55f, 0f), new Vector3(2.7f, 0.35f, 1.7f), Dark);
            Part(Body, MeshFactory.Box, new Vector3(0f, 4.8f, 0f), new Vector3(3.2f, 2.4f, 1.9f), Skin);
            Part(Body, MeshFactory.Box, new Vector3(0f, 5.0f, -0.95f), new Vector3(2.2f, 1.4f, 0.3f), Crimson);
            Part(Body, MeshFactory.Sphere, new Vector3(0f, 6.6f, 0f), Vector3.one * 1.4f, Skin);
            Part(Body, MeshFactory.Hemisphere, new Vector3(0f, 6.75f, 0f), new Vector3(1.7f, 1.3f, 1.7f), Crimson);
            Part(Body, MeshFactory.Box, new Vector3(-0.3f, 6.6f, -0.68f), new Vector3(0.24f, 0.12f, 0.05f), Dark);
            Part(Body, MeshFactory.Box, new Vector3(0.3f, 6.6f, -0.68f), new Vector3(0.24f, 0.12f, 0.05f), Dark);

            ArmL = Pivot(Body, new Vector3(-1.95f, 5.6f, 0f), "ArmL");
            ArmR = Pivot(Body, new Vector3(1.95f, 5.6f, 0f), "ArmR");
            foreach (var arm in new[] { ArmL, ArmR })
            {
                Part(arm, MeshFactory.Box, new Vector3(0f, -1.3f, 0f), new Vector3(0.95f, 2.6f, 0.95f), Skin);
                Part(arm, MeshFactory.Sphere, new Vector3(0f, -2.8f, 0f), Vector3.one * 1.2f, Skin);
            }
            Part(ArmR, MeshFactory.Cylinder, new Vector3(0f, -3.1f, -1.2f), new Vector3(0.45f, 2.6f, 0.45f), new Color(0.45f, 0.3f, 0.18f), Quaternion.Euler(80f, 0f, 0f));
            Part(ArmR, MeshFactory.Sphere, new Vector3(0f, -3.3f, -2.5f), Vector3.one * 0.9f, Gunmetal);
            Hand = Pivot(ArmR, new Vector3(0f, -2.8f, 0f), "Hand");

            if (warlord)
            {
                for (int i = 0; i < 5; i++)
                {
                    float a = (i - 2) * 0.35f;
                    Part(Body, MeshFactory.Cone, new Vector3(Mathf.Sin(a) * 0.75f, 7.55f, -Mathf.Cos(a) * 0.35f), new Vector3(0.3f, 0.7f, 0.3f), Gold);
                }
                Part(Body, MeshFactory.Box, new Vector3(0f, 4.2f, 1.05f), new Vector3(2.9f, 4.2f, 0.15f), new Color(0.3f, 0.08f, 0.35f));
                Part(Body, MeshFactory.Cylinder, new Vector3(-1.7f, 6.4f, 0f), new Vector3(0.5f, 1.6f, 0.5f), Gunmetal, Quaternion.Euler(90f, 0f, 0f));
                Part(Body, MeshFactory.Cylinder, new Vector3(1.7f, 6.4f, 0f), new Vector3(0.5f, 1.6f, 0.5f), Gunmetal, Quaternion.Euler(90f, 0f, 0f));
            }
        }

        void BuildMech()
        {
            Height = 6.2f;
            HitRadius = 2.2f;
            LegL = Pivot(Body, new Vector3(-1.4f, 3.2f, 0f), "LegL");
            LegR = Pivot(Body, new Vector3(1.4f, 3.2f, 0f), "LegR");
            foreach (var leg in new[] { LegL, LegR })
            {
                Part(leg, MeshFactory.Box, new Vector3(0f, -0.9f, 0f), new Vector3(0.8f, 1.8f, 0.8f), Gunmetal);
                Part(leg, MeshFactory.Box, new Vector3(0f, -2.4f, 0.2f), new Vector3(0.7f, 1.6f, 0.7f), Dark);
                Part(leg, MeshFactory.Box, new Vector3(0f, -3.05f, -0.1f), new Vector3(1.2f, 0.4f, 1.7f), Gunmetal);
            }
            Part(Body, MeshFactory.Box, new Vector3(0f, 4.2f, 0f), new Vector3(3.6f, 2f, 2.8f), Gunmetal);
            Part(Body, MeshFactory.Box, new Vector3(0f, 5.4f, 0f), new Vector3(3f, 0.6f, 2.4f), Crimson);
            Part(Body, MeshFactory.Box, new Vector3(0f, 4.6f, -1.42f), new Vector3(2.2f, 0.5f, 0.1f), Glow);
            Part(Body, MeshFactory.Cylinder, new Vector3(1f, 6.2f, 0.6f), new Vector3(0.08f, 1.2f, 0.08f), Dark);
            ArmL = Pivot(Body, new Vector3(-2.2f, 4.5f, 0f), "ArmL");
            ArmR = Pivot(Body, new Vector3(2.2f, 4.5f, 0f), "ArmR");
            foreach (var arm in new[] { ArmL, ArmR })
            {
                Part(arm, MeshFactory.Box, Vector3.zero, new Vector3(0.9f, 0.9f, 1.2f), Crimson);
                Part(arm, MeshFactory.Cylinder, new Vector3(0f, 0f, -1.4f), new Vector3(0.55f, 2.2f, 0.55f), Dark, Quaternion.Euler(90f, 0f, 0f));
            }
            Hand = Pivot(ArmR, new Vector3(0f, 0f, -2.5f), "Muzzle");
        }

        void BuildTank()
        {
            Height = 3.6f;
            HitRadius = 2.8f;
            Part(Body, MeshFactory.Box, new Vector3(-2.6f, 0.65f, 0f), new Vector3(1.1f, 1.3f, 6f), Dark);
            Part(Body, MeshFactory.Box, new Vector3(2.6f, 0.65f, 0f), new Vector3(1.1f, 1.3f, 6f), Dark);
            for (int i = 0; i < 5; i++)
            for (int side = -1; side <= 1; side += 2)
                Part(Body, MeshFactory.Cylinder, new Vector3(side * 3.17f, 0.6f, -2.4f + i * 1.2f), new Vector3(0.9f, 0.08f, 0.9f), Gunmetal, Quaternion.Euler(0f, 0f, 90f));
            Part(Body, MeshFactory.Box, new Vector3(0f, 1.5f, 0f), new Vector3(4.4f, 1.4f, 5.6f), Maroon);
            Part(Body, MeshFactory.Box, new Vector3(0f, 1.6f, -2.85f), new Vector3(4.2f, 0.25f, 0.12f), Gold);
            Turret = Pivot(Body, new Vector3(0f, 2.2f, 0f), "Turret");
            Part(Turret, MeshFactory.Box, new Vector3(0f, 0.55f, 0f), new Vector3(2.8f, 1.1f, 2.8f), Gunmetal);
            Part(Turret, MeshFactory.Cylinder, new Vector3(0f, 0.6f, -2.6f), new Vector3(0.45f, 3f, 0.45f), Dark, Quaternion.Euler(90f, 0f, 0f));
            Part(Turret, MeshFactory.Box, new Vector3(-1.75f, 0.65f, 0.3f), new Vector3(0.6f, 0.6f, 1.4f), new Color(0.35f, 0.4f, 0.25f));
            Part(Turret, MeshFactory.Box, new Vector3(1.75f, 0.65f, 0.3f), new Vector3(0.6f, 0.6f, 1.4f), new Color(0.35f, 0.4f, 0.25f));
            Hand = Pivot(Turret, new Vector3(0f, 0.6f, -4.1f), "Muzzle");
        }

        static Transform Pivot(Transform parent, Vector3 pos, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        MeshRenderer Part(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Color c, Quaternion? rot = null, Material mat = null)
        {
            var r = Shapes.Solid(parent, mesh, pos, scale, c, rot, mat);
            renderers.Add(r);
            colors.Add(c);
            return r;
        }

        MeshRenderer Part(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Color c, Material mat) =>
            Part(parent, mesh, pos, scale, c, null, mat);

        /// <summary>Whitens every part by <paramref name="amount"/> (0..1). Only touches renderers when it changes.</summary>
        public void SetFlash(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (Mathf.Abs(amount - lastFlash) < 0.02f) return;
            lastFlash = amount;
            for (int i = 0; i < renderers.Count; i++)
                Materials.SetColor(renderers[i], Color.Lerp(colors[i], Color.white, amount * 0.65f));
        }

        public Vector3 HandPosition => Hand != null ? Hand.position : Root.position + Vector3.up * Height;
    }
}
