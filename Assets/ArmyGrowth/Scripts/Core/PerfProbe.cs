using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Development-only performance recorder (enabled with -ag-perf). Samples Unity profiler counters
    /// every frame while a level is played and logs one summary line per level:
    /// CPU main-thread time (avg / p95 / max), managed allocations per frame, draw calls / batches,
    /// and peak soldier, enemy, particle and projectile counts. Counters are only available in
    /// development builds; missing ones are reported as n/a.
    /// </summary>
    public sealed class PerfProbe
    {
        ProfilerRecorder mainThread, gcAlloc, drawCalls, batches, setPass;
        readonly List<float> mainMs = new List<float>(8192);
        readonly List<float> frameMs = new List<float>(8192);
        long gcTotal, gcMax;
        int gcFrames, maxDraws, maxBatches, maxSetPass, peakSoldiers, peakEnemies, peakParticles, peakShots;
        bool recording;
        readonly List<float> gameMs = new List<float>(8192);
        readonly List<string> spikes = new List<string>();
        // Per-section managed allocation totals (bytes) for attribution.
        readonly Dictionary<string, long> sectionBytes = new Dictionary<string, long>();
        string openSection;
        long openBytes;
        readonly System.Diagnostics.Stopwatch frameWork = new System.Diagnostics.Stopwatch();

        public bool Enabled { get; }

        public PerfProbe(bool enabled)
        {
            Enabled = enabled;
            if (!enabled) return;
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        }

        public void Begin()
        {
            if (!Enabled) return;
            mainMs.Clear();
            frameMs.Clear();
            gameMs.Clear();
            spikes.Clear();
            sectionBytes.Clear();
            gcTotal = gcMax = 0;
            gcFrames = maxDraws = maxBatches = maxSetPass = peakSoldiers = peakEnemies = peakParticles = peakShots = 0;
            recording = true;
        }

        /// <summary>Starts/stops timing the game's own code this frame (Update + LateUpdate).</summary>
        public void WorkStart() { if (Enabled) frameWork.Start(); }
        public void WorkStop() { if (Enabled) frameWork.Stop(); }

        /// <summary>Attributes managed allocations to a named section (call Section(null) to close).</summary>
        public void Section(string name)
        {
            if (!Enabled || !recording) return;
            long now = System.GC.GetAllocatedBytesForCurrentThread();
            if (openSection != null)
            {
                sectionBytes.TryGetValue(openSection, out long b);
                sectionBytes[openSection] = b + (now - openBytes);
            }
            openSection = name;
            openBytes = now;
        }

        public void Sample(LevelRunner r)
        {
            if (!Enabled || !recording || r == null) return;
            float ms = Time.unscaledDeltaTime * 1000f;
            frameMs.Add(ms);
            gameMs.Add((float)frameWork.Elapsed.TotalMilliseconds);
            frameWork.Reset();
            if (ms > 50f && spikes.Count < 12) spikes.Add($"{ms:0}ms@{r.Elapsed:0.0}s/{r.Phase}");
            if (mainThread.Valid && mainThread.LastValue > 0) mainMs.Add(mainThread.LastValue * 1e-6f);
            if (gcAlloc.Valid)
            {
                long g = gcAlloc.LastValue;
                gcTotal += g;
                gcMax = System.Math.Max(gcMax, g);
                if (g > 0) gcFrames++;
            }
            if (drawCalls.Valid) maxDraws = Mathf.Max(maxDraws, (int)drawCalls.LastValue);
            if (batches.Valid) maxBatches = Mathf.Max(maxBatches, (int)batches.LastValue);
            if (setPass.Valid) maxSetPass = Mathf.Max(maxSetPass, (int)setPass.LastValue);
            peakSoldiers = Mathf.Max(peakSoldiers, r.Army.VisibleCount);
            peakEnemies = Mathf.Max(peakEnemies, r.Enemies.AliveCount);
            peakParticles = Mathf.Max(peakParticles, r.Fx.Alive);
            peakShots = Mathf.Max(peakShots, r.Projectiles.ActiveCount);
        }

        public string End(int level)
        {
            if (!Enabled || !recording) return "";
            recording = false;
            int n = frameMs.Count;
            string main = mainMs.Count > 0 ? $"{Avg(mainMs):0.00}/{Pct(mainMs, 0.95f):0.00}/{Pct(mainMs, 1f):0.00}ms" : "n/a";
            var sb = new System.Text.StringBuilder();
            foreach (var kv in sectionBytes) if (kv.Value > 0) sb.Append($" {kv.Key}={kv.Value / Mathf.Max(1, n)}B/f");
            string line =
                $"[Perf] level {level} frames {n} fps {(n > 0 ? 1000f / Avg(frameMs) : 0f):0.0} frame p99 {Pct(frameMs, 0.99f):0.0}ms | " +
                $"game avg/p95/max {Avg(gameMs):0.00}/{Pct(gameMs, 0.95f):0.00}/{Pct(gameMs, 1f):0.00}ms | main avg/p95/max {main} | GC {(n > 0 ? gcTotal / n : 0)}B/frame avg, max {gcMax}B, {gcFrames} frames alloc | " +
                $"draws {maxDraws} batches {maxBatches} setpass {maxSetPass} | peak soldiers {peakSoldiers} enemies {peakEnemies} " +
                $"particles {peakParticles} shots {peakShots} | mem {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)}MB" +
                $" | spikes [{string.Join(", ", spikes)}] | alloc by section:{sb}";
            Debug.Log(line);
            return line;
        }

        static float Avg(List<float> v)
        {
            if (v.Count == 0) return 0f;
            double s = 0;
            foreach (var x in v) s += x;
            return (float)(s / v.Count);
        }

        static float Pct(List<float> v, float p)
        {
            if (v.Count == 0) return 0f;
            var copy = new List<float>(v);
            copy.Sort();
            return copy[Mathf.Clamp(Mathf.CeilToInt(p * copy.Count) - 1, 0, copy.Count - 1)];
        }

        public void Dispose()
        {
            mainThread.Dispose();
            gcAlloc.Dispose();
            drawCalls.Dispose();
            batches.Dispose();
            setPass.Dispose();
        }
    }
}
