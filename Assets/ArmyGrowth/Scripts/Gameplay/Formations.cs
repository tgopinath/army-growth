using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Slot offsets around the army centre. Pure maths, no physics: soldiers ease toward their slot,
    /// so changing the count or formation flows smoothly.
    /// </summary>
    public static class Formations
    {
        const float GoldenAngle = 2.39996323f;

        public static string Name(FormationType t)
        {
            switch (t)
            {
                case FormationType.Phalanx: return "Phalanx";
                case FormationType.Wedge: return "Wedge";
                case FormationType.Line: return "Battle Line";
                default: return "Swarm";
            }
        }

        /// <summary>Fills <paramref name="result"/> with <paramref name="count"/> offsets centred on (0,0,0).</summary>
        public static void Compute(FormationType type, int count, float spacing, List<Vector3> result)
        {
            result.Clear();
            if (count <= 0) return;

            switch (type)
            {
                case FormationType.Phalanx:
                {
                    int cols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(count) * 0.9f));
                    for (int i = 0; i < count; i++)
                        result.Add(new Vector3((i % cols - (cols - 1) * 0.5f) * spacing, 0f, -(i / cols) * spacing));
                    break;
                }
                case FormationType.Wedge:
                {
                    for (int i = 0; i < count; i++)
                    {
                        int row = (int)((Mathf.Sqrt(8f * i + 1f) - 1f) * 0.5f);
                        int pos = i - row * (row + 1) / 2;
                        result.Add(new Vector3((pos - row * 0.5f) * spacing, 0f, -row * spacing * 0.85f));
                    }
                    break;
                }
                case FormationType.Line:
                {
                    int cols = Mathf.Min(count, 14);
                    for (int i = 0; i < count; i++)
                        result.Add(new Vector3((i % cols - (cols - 1) * 0.5f) * spacing, 0f, -(i / cols) * spacing));
                    break;
                }
                default: // Blob: sunflower spiral, the densest round pack
                {
                    for (int i = 0; i < count; i++)
                    {
                        float r = spacing * 0.58f * Mathf.Sqrt(i + 0.5f);
                        float a = i * GoldenAngle;
                        result.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                    }
                    break;
                }
            }

            // Recentre so the army centre is the formation's centroid.
            Vector3 c = Vector3.zero;
            for (int i = 0; i < result.Count; i++) c += result[i];
            c /= result.Count;
            for (int i = 0; i < result.Count; i++) result[i] -= c;
        }
    }
}
