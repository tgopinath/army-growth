using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>Groups of stranded grey soldiers waving for help. Touch them and they join the army.</summary>
    public sealed class RecruitSystem
    {
        const int MaxDrawnPerGroup = 30;

        sealed class Group
        {
            public Vector3 Pos;
            public int Count;
            public bool Taken;
            public TextMesh Label;
            public float Radius;
            public Vector3[] Offsets;
            public float[] Phases;
        }

        readonly List<Group> groups = new List<Group>();
        readonly HumanoidLook look = HumanoidLook.Neutral;

        /// <summary>(count, position): a group joined the army.</summary>
        public event Action<int, Vector3> Joined;

        public RecruitSystem(IEnumerable<RecruitDef> defs, Transform parent, int seed)
        {
            var rng = new System.Random(seed);
            foreach (var d in defs)
            {
                int drawn = Mathf.Min(d.Count, MaxDrawnPerGroup);
                var slots = new List<Vector3>();
                Formations.Compute(FormationType.Blob, drawn, GameConfig.SoldierSpacing * 1.1f, slots);
                var g = new Group
                {
                    Pos = new Vector3(d.X, 0f, d.Z),
                    Count = d.Count,
                    Offsets = slots.ToArray(),
                    Phases = new float[drawn]
                };
                float r = 0f;
                foreach (var s in slots) r = Mathf.Max(r, s.magnitude);
                g.Radius = r + 0.5f;
                for (int i = 0; i < drawn; i++) g.Phases[i] = (float)rng.NextDouble() * 6.28f;
                g.Label = Shapes.Text(parent, "+" + d.Count, g.Pos + new Vector3(0f, 2.2f + g.Radius * 0.2f, 0f), 0.7f,
                    new Color(0.85f, 0.9f, 1f));
                groups.Add(g);
            }
        }

        public void Tick(float dt, Army army, Camera cam)
        {
            foreach (var g in groups)
            {
                if (g.Taken) continue;
                for (int i = 0; i < g.Phases.Length; i++) g.Phases[i] += dt * 3f;
                if (cam != null) g.Label.transform.rotation = cam.transform.rotation;

                if (army.Count <= 0) continue;
                float dz = g.Pos.z - army.Center.z;
                float dx = Mathf.Abs(g.Pos.x - army.Center.x);
                if (dz < army.Radius * 0.6f + g.Radius && dz > -army.Radius - g.Radius && dx < army.Radius + g.Radius - 0.2f)
                {
                    g.Taken = true;
                    g.Label.gameObject.SetActive(false);
                    army.Add(g.Count, g.Pos);
                    Joined?.Invoke(g.Count, g.Pos);
                }
            }
        }

        public void Draw(HumanoidRenderer renderer)
        {
            foreach (var g in groups)
            {
                if (g.Taken) continue;
                for (int i = 0; i < g.Offsets.Length; i++)
                {
                    // Waving: a little hop out of phase across the group.
                    float hop = Mathf.Max(0f, Mathf.Sin(g.Phases[i])) * 0.12f;
                    renderer.Draw(g.Pos + g.Offsets[i], 180f, 1f, g.Phases[i], 0f, look, 0f, hop);
                }
            }
        }
    }
}
