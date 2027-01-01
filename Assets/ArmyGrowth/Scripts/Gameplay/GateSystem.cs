using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    public sealed class Gate
    {
        public int Id;
        public GateDef Def;
        public float Value;
        public float Z;
        public Transform Root;
        public TextMesh Label;
        public MeshRenderer Panel;
        public MeshRenderer TopBar;
        public bool Used;
        public float Bump;   // hit wobble
        public float Vanish; // >0 while shrinking away after being passed

        public float CenterX => (Def.XMin + Def.XMax) * 0.5f;
        public float Width => Def.XMax - Def.XMin;
        public bool Beneficial => GateMath.IsBeneficial(Def.Op, Value);
    }

    public sealed class GateRow
    {
        public float Z;
        public bool Done;
        public readonly List<Gate> Gates = new List<Gate>();
    }

    /// <summary>Builds gate rows, detects which gate the army passes and applies its effect.</summary>
    public sealed class GateSystem
    {
        static readonly Color GoodGlass = new Color(0.15f, 0.58f, 1f, 0.42f);
        static readonly Color BadGlass = new Color(1f, 0.22f, 0.25f, 0.42f);
        static readonly Color PowerGlass = new Color(1f, 0.72f, 0.12f, 0.42f);
        static readonly Color GoodFrame = new Color(0.2f, 0.62f, 1f);
        static readonly Color BadFrame = new Color(0.95f, 0.25f, 0.28f);
        static readonly Color PowerFrame = new Color(1f, 0.74f, 0.15f);

        public readonly List<GateRow> Rows = new List<GateRow>();
        public readonly List<Gate> All = new List<Gate>();
        public int Passed { get; private set; }

        /// <summary>Raised when the army passes a gate: (gate, soldier delta, world position of the gate).</summary>
        public event Action<Gate, int, Vector3> Applied;

        public GateSystem(IEnumerable<GateRowDef> defs, Transform parent)
        {
            foreach (var rd in defs)
            {
                var row = new GateRow { Z = rd.Z };
                foreach (var gd in rd.Gates)
                {
                    var g = new Gate { Id = All.Count, Def = gd, Value = gd.Value, Z = rd.Z };
                    Build(g, parent);
                    row.Gates.Add(g);
                    All.Add(g);
                }
                Rows.Add(row);
            }
        }

        void Build(Gate g, Transform parent)
        {
            float w = g.Width;
            var root = new GameObject($"Gate_{g.Id}").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(g.CenterX, 0f, g.Z);
            g.Root = root;

            var postColor = new Color(0.92f, 0.95f, 1f);
            Shapes.Solid(root, MeshFactory.Cylinder, new Vector3(-w * 0.5f + 0.16f, 1.5f, 0f), new Vector3(0.3f, 3f, 0.3f), postColor);
            Shapes.Solid(root, MeshFactory.Cylinder, new Vector3(w * 0.5f - 0.16f, 1.5f, 0f), new Vector3(0.3f, 3f, 0.3f), postColor);
            g.TopBar = Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, 3.0f, 0f), new Vector3(w - 0.1f, 0.22f, 0.24f), GoodFrame);
            g.Panel = Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, 1.5f, 0f), new Vector3(w - 0.32f, 2.8f, 0.08f), GoodGlass,
                null, Materials.Transparent);
            g.Label = Shapes.Text(root, "", new Vector3(0f, 1.55f, -0.15f), 1.15f, Color.white);
            Refresh(g);
        }

        void Refresh(Gate g)
        {
            string text = GateMath.Label(g.Def.Op, g.Value, g.Def.Weapon);
            Shapes.SetText(g.Label, text);
            FitLabel(g.Label, Baniantree.Lang.T(text), g.Width - 0.6f);
            bool power = GateMath.IsPowerUp(g.Def.Op);
            Materials.SetColor(g.Panel, power ? PowerGlass : g.Beneficial ? GoodGlass : BadGlass);
            Materials.SetColor(g.TopBar, power ? PowerFrame : g.Beneficial ? GoodFrame : BadFrame);
        }

        /// <summary>Scales the label so its longest line fits inside the gate (bold glyph ≈ 0.62 x height).</summary>
        static void FitLabel(TextMesh label, string text, float width)
        {
            float longest = 0f, run = 0f;
            int lines = 1;
            foreach (char c in text)
            {
                if (c == '\n') { lines++; longest = Mathf.Max(longest, run); run = 0f; }
                else run += c > 0x2e80 ? 1.7f : 1f; // Chinese, Japanese and Korean letters are wider
            }
            longest = Mathf.Max(longest, run);
            float height = Mathf.Min(1.15f, width / Mathf.Max(1f, longest * 0.62f), 2.2f / lines);
            label.characterSize = height / 9.6f;
            if (label.transform.childCount > 0)
            {
                var shadow = label.transform.GetChild(0);
                shadow.GetComponent<TextMesh>().characterSize = label.characterSize;
                shadow.localPosition = new Vector3(height * 0.06f, -height * 0.06f, 0.02f);
            }
        }

        public void Tick(float dt, Army army)
        {
            foreach (var row in Rows)
            {
                if (row.Done || army.Center.z < row.Z) continue;
                row.Done = true;
                var chosen = Choose(row, army.Center.x);
                if (chosen != null) Apply(chosen, army);
            }

            foreach (var g in All)
            {
                if (g.Bump > 0f)
                {
                    g.Bump = Mathf.Max(0f, g.Bump - dt * 6f);
                    g.Root.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(g.Bump * Mathf.PI));
                }
                if (g.Vanish > 0f)
                {
                    g.Vanish = Mathf.Max(0f, g.Vanish - dt * 4f);
                    g.Root.localScale = new Vector3(1f + (1f - g.Vanish) * 0.4f, g.Vanish, 1f);
                    if (g.Vanish <= 0f) g.Root.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>The gate containing x, or the nearest one if x is within 0.6 m of a gate edge.</summary>
        static Gate Choose(GateRow row, float x)
        {
            Gate best = null;
            float bestGap = 0.6f;
            foreach (var g in row.Gates)
            {
                if (x >= g.Def.XMin && x <= g.Def.XMax) return g;
                float gap = x < g.Def.XMin ? g.Def.XMin - x : x - g.Def.XMax;
                if (gap < bestGap) { bestGap = gap; best = g; }
            }
            return best;
        }

        void Apply(Gate g, Army army)
        {
            g.Used = true;
            g.Vanish = 1f;
            Passed++;

            int delta = 0;
            var op = g.Def.Op;
            var at = new Vector3(g.CenterX, 0f, g.Z);
            switch (op)
            {
                case GateOp.Add:
                case GateOp.Subtract:
                case GateOp.Multiply:
                case GateOp.Divide:
                {
                    int before = army.Count;
                    int after = GateMath.ApplyCount(before, op, g.Value);
                    if (after > before) army.Add(after - before, new Vector3(army.Center.x, 0f, g.Z));
                    else if (after < before) army.KillRandom(before - after);
                    delta = after - before;
                    break;
                }
                case GateOp.Firepower:
                    army.DamageMultiplier *= 1f + g.Value / 100f;
                    break;
                case GateOp.Weapon:
                    army.Weapon = g.Def.Weapon;
                    break;
                case GateOp.WeaponLevel:
                    army.WeaponLevel = Mathf.Min(GameConfig.WeaponMaxLevel + 5, army.WeaponLevel + Mathf.Max(1, Mathf.RoundToInt(g.Value)));
                    break;
                case GateOp.Speed:
                    army.SpeedBoostTime = Mathf.Max(army.SpeedBoostTime, g.Value);
                    break;
                case GateOp.Health:
                    army.Shield += Mathf.CeilToInt(army.Count * Mathf.Max(0.1f, g.Value));
                    break;
            }
            Applied?.Invoke(g, delta, at);
        }

        // ------------------------------------------------------------------ shootable gates

        /// <summary>Adds shootable gates ahead of the army whose span overlaps the army's width.</summary>
        public void OfferTargets(TargetList list, Army army, float range)
        {
            float left = army.Center.x - army.Radius - 0.5f, right = army.Center.x + army.Radius + 0.5f;
            foreach (var g in All)
            {
                if (!g.Def.Shootable || g.Used || g.Value >= g.Def.ShootCap) continue;
                float dz = g.Z - army.Center.z;
                if (dz < 2f || dz > range) continue;
                if (g.Def.XMax < left || g.Def.XMin > right) continue;
                list.Offer(new TargetRef(TargetKind.Gate, g.Id), AimPoint(g, army.Center.x), dz);
            }
        }

        static Vector3 AimPoint(Gate g, float armyX) =>
            new Vector3(Mathf.Clamp(armyX, g.Def.XMin + 0.6f, g.Def.XMax - 0.6f), 1.5f, g.Z);

        public bool TryGetPosition(int id, out Vector3 pos, out float radius)
        {
            pos = default;
            radius = 0.8f;
            if (id < 0 || id >= All.Count) return false;
            var g = All[id];
            if (g.Used || !g.Def.Shootable) return false;
            pos = new Vector3(g.CenterX, 1.5f, g.Z);
            radius = g.Width * 0.5f;
            return true;
        }

        public void Hit(int id)
        {
            if (id < 0 || id >= All.Count) return;
            var g = All[id];
            if (g.Used || !g.Def.Shootable || g.Value >= g.Def.ShootCap) return;
            g.Value = Mathf.Min(g.Def.ShootCap, g.Value + 1f);
            g.Bump = 1f;
            Refresh(g);
        }

        /// <summary>Hits every shootable gate within a radius (rocket splash).</summary>
        public void HitInRadius(Vector3 p, float radius)
        {
            foreach (var g in All)
            {
                if (!g.Def.Shootable || g.Used) continue;
                if (Mathf.Abs(g.Z - p.z) > radius) continue;
                float dx = p.x < g.Def.XMin ? g.Def.XMin - p.x : p.x > g.Def.XMax ? p.x - g.Def.XMax : 0f;
                if (dx <= radius) Hit(g.Id);
            }
        }
    }
}
