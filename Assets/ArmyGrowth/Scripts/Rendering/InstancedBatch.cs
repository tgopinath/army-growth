using UnityEngine;
using UnityEngine.Rendering;

namespace ArmyGrowth
{
    /// <summary>
    /// Collects matrices + colours for one mesh/material pair and draws them with GPU instancing,
    /// 1023 per call. Call Add during the frame and Flush once at the end.
    /// </summary>
    public sealed class InstancedBatch
    {
        public const int Max = 1023;

        readonly Mesh mesh;
        readonly Material material;
        readonly Matrix4x4[] matrices = new Matrix4x4[Max];
        readonly Vector4[] colors = new Vector4[Max];
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        int count;

        public InstancedBatch(Mesh mesh, Material material)
        {
            this.mesh = mesh;
            this.material = material;
        }

        public void Add(in Matrix4x4 m, Color c)
        {
            if (count == Max) Flush();
            matrices[count] = m;
            colors[count] = c;
            count++;
        }

        public void Flush()
        {
            if (count == 0) return;
            block.SetVectorArray(Materials.ColorId, colors);
            Graphics.DrawMeshInstanced(mesh, 0, material, matrices, count, block, ShadowCastingMode.Off, false, 0);
            count = 0;
        }
    }
}
