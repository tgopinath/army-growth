using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Static roadside props (trees, buildings, tanks...) stored as instance records in 30 m chunks
    /// along the road. Each frame only the chunks near the camera are drawn, all with GPU
    /// instancing: a few hundred props cost a handful of draw calls and no GameObjects.
    /// </summary>
    public sealed class SceneryRenderer
    {
        const float ChunkSize = 30f;
        const float DrawBehind = 30f;
        /// <summary>How far ahead of the camera props are drawn (device quality tier).</summary>
        readonly float drawAhead = DeviceQuality.SceneryDistance;

        struct Item
        {
            public int Batch;
            public Matrix4x4 Matrix;
            public Color Color;
        }

        readonly List<Item>[] chunks;
        readonly float zStart;
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<InstancedBatch> batches = new List<InstancedBatch>();

        public int Count { get; private set; }

        /// <summary>Season look: every prop colour added afterwards is pulled toward <see cref="Tint"/>.</summary>
        public Color Tint = Color.white;
        public float TintAmount;

        public SceneryRenderer(float zStart, float zEnd)
        {
            this.zStart = zStart;
            int n = Mathf.Max(1, Mathf.CeilToInt((zEnd - zStart) / ChunkSize) + 1);
            chunks = new List<Item>[n];
            for (int i = 0; i < n; i++) chunks[i] = new List<Item>();
        }

        public void Add(Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Color color)
        {
            int c = Mathf.Clamp(Mathf.FloorToInt((pos.z - zStart) / ChunkSize), 0, chunks.Length - 1);
            if (TintAmount > 0f) color = Color.Lerp(color, color * Tint * 1.15f, TintAmount);
            chunks[c].Add(new Item { Batch = BatchFor(mesh), Matrix = Matrix4x4.TRS(pos, rot, scale), Color = color });
            Count++;
        }

        public void Add(Mesh mesh, Vector3 pos, float yaw, Vector3 scale, Color color) =>
            Add(mesh, pos, Quaternion.Euler(0f, yaw, 0f), scale, color);

        int BatchFor(Mesh mesh)
        {
            int i = meshes.IndexOf(mesh);
            if (i >= 0) return i;
            meshes.Add(mesh);
            batches.Add(new InstancedBatch(mesh, Materials.Lit));
            return meshes.Count - 1;
        }

        public void Draw(float cameraZ)
        {
            int a = Mathf.Max(0, Mathf.FloorToInt((cameraZ - DrawBehind - zStart) / ChunkSize));
            int b = Mathf.Min(chunks.Length - 1, Mathf.FloorToInt((cameraZ + drawAhead - zStart) / ChunkSize));
            for (int c = a; c <= b; c++)
            {
                var list = chunks[c];
                for (int i = 0; i < list.Count; i++)
                {
                    var it = list[i];
                    batches[it.Batch].Add(it.Matrix, it.Color);
                }
            }
            for (int i = 0; i < batches.Count; i++) batches[i].Flush();
        }
    }
}
