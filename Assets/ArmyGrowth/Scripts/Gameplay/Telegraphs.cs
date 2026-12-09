using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Ground warnings for boss attacks: a red circle or rectangle that fills up, then runs a
    /// callback when time is up. Every damaging boss move goes through here, so the player always
    /// gets a readable, dodgeable warning.
    /// </summary>
    public sealed class Telegraphs
    {
        sealed class Mark
        {
            public bool IsRect;
            public Vector3 Center;
            public Vector2 Size; // circle: (radius, radius); rect: (width x, depth z)
            public float Time, Duration;
            public Action Done;
        }

        static readonly Color Edge = new Color(1f, 0.15f, 0.12f, 0.75f);
        static readonly Color Fill = new Color(1f, 0.2f, 0.15f, 0.22f);
        static readonly Color Grow = new Color(1f, 0.35f, 0.2f, 0.38f);

        readonly List<Mark> marks = new List<Mark>();
        readonly List<Mark> finished = new List<Mark>();
        readonly InstancedBatch discs = new InstancedBatch(MeshFactory.Disc, Materials.Transparent);
        readonly InstancedBatch rings = new InstancedBatch(MeshFactory.Ring, Materials.Transparent);
        readonly InstancedBatch rects = new InstancedBatch(MeshFactory.Box, Materials.Transparent);

        public int Count => marks.Count;

        public void Circle(Vector3 center, float radius, float duration, Action done)
        {
            marks.Add(new Mark { Center = new Vector3(center.x, 0f, center.z), Size = new Vector2(radius, radius), Duration = duration, Done = done });
        }

        public void Rect(Vector3 center, Vector2 size, float duration, Action done)
        {
            marks.Add(new Mark { IsRect = true, Center = new Vector3(center.x, 0f, center.z), Size = size, Duration = duration, Done = done });
        }

        public void Tick(float dt)
        {
            finished.Clear();
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                m.Time += dt;
                if (m.Time < m.Duration) continue;
                marks.RemoveAt(i);
                finished.Add(m);
            }
            // Callbacks run after the list is updated, so they may safely add new marks.
            for (int i = 0; i < finished.Count; i++) finished[i].Done?.Invoke();
        }

        public void Draw()
        {
            foreach (var m in marks)
            {
                float t = Mathf.Clamp01(m.Time / m.Duration);
                float pulse = 0.85f + 0.15f * Mathf.Sin(m.Time * 18f);
                if (m.IsRect)
                {
                    var c = new Vector3(m.Center.x, 0.04f, m.Center.z);
                    rects.Add(Matrix4x4.TRS(c, Quaternion.identity, new Vector3(m.Size.x, 0.02f, m.Size.y)), Fill);
                    rects.Add(Matrix4x4.TRS(c + Vector3.up * 0.01f, Quaternion.identity, new Vector3(m.Size.x, 0.02f, m.Size.y * t)), Grow);
                    var edge = new Color(Edge.r, Edge.g, Edge.b, Edge.a * pulse);
                    float hx = m.Size.x * 0.5f, hz = m.Size.y * 0.5f;
                    rects.Add(Matrix4x4.TRS(c + new Vector3(0f, 0.02f, -hz), Quaternion.identity, new Vector3(m.Size.x, 0.03f, 0.16f)), edge);
                    rects.Add(Matrix4x4.TRS(c + new Vector3(0f, 0.02f, hz), Quaternion.identity, new Vector3(m.Size.x, 0.03f, 0.16f)), edge);
                    rects.Add(Matrix4x4.TRS(c + new Vector3(-hx, 0.02f, 0f), Quaternion.identity, new Vector3(0.16f, 0.03f, m.Size.y)), edge);
                    rects.Add(Matrix4x4.TRS(c + new Vector3(hx, 0.02f, 0f), Quaternion.identity, new Vector3(0.16f, 0.03f, m.Size.y)), edge);
                }
                else
                {
                    float d = m.Size.x * 2f;
                    var c = new Vector3(m.Center.x, 0.05f, m.Center.z);
                    discs.Add(Matrix4x4.TRS(c, Quaternion.identity, new Vector3(d, 1f, d)), Fill);
                    discs.Add(Matrix4x4.TRS(c + Vector3.up * 0.01f, Quaternion.identity, new Vector3(d * t, 1f, d * t)), Grow);
                    rings.Add(Matrix4x4.TRS(c + Vector3.up * 0.02f, Quaternion.identity, new Vector3(d, 1f, d)),
                        new Color(Edge.r, Edge.g, Edge.b, Edge.a * pulse));
                }
            }
            discs.Flush();
            rects.Flush();
            rings.Flush();
        }

        public void Clear() => marks.Clear();
    }
}
