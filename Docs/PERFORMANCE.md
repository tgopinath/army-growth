# Performance

## Budget

The target is 60 fps on mid-range Android phones. The game's own CPU work (simulation, rendering submission and UI) should stay under about 4 ms per frame, leaving most of a 16.7 ms frame for the GPU and the engine.

## How it is measured

Dev builds accept `-ag-perf`, which logs one line per level with:

- frame time (avg and p99)
- **game-code CPU time** (avg / p95 / max of `GameManager.Update` + `LateUpdate`)
- managed allocations per frame
- draw calls and SetPass calls
- peak soldiers, enemies, particles and projectiles
- spikes over 50 ms, with their time and phase

Example:

```bash
"Builds/Mac/ArmyGrowth.app/Contents/MacOS/Army Growth" -ag-slot perf -ag-level 47 -ag-autoplay -ag-perf -ag-levels 2 -ag-quit -logFile perf.log
```

`Phase9PerformanceTests.HeavySimulationStep_StaysWithinBudget` also runs 320 soldiers against 300 enemies in contact for 300 frames. It must stay under 4 ms per frame; it measures **0.55 ms**.

## Results (macOS dev build, Apple M1 Pro, Mono)

| | Before Phase 9 | After |
|---|---|---|
| Game-code CPU, avg / p95 | – | 0.55–0.72 / 0.95–1.3 ms |
| Managed allocation per frame | 466–897 B | 78–89 B (event-driven only: pop-ups, wall HP labels) |
| Worst hitch (battle-music synthesis on the first Play) | 717–817 ms | removed (synthesis on a worker thread, streamed clip) |
| Garbage collection after a level change | 195 ms, 1.3 s into play | moved into the load |
| Boot (Awake) | 0.84–1.2 s, audio synthesis blocking | 0.75–0.8 s, audio on a worker thread |
| Draw calls | 114–140 | 114–140 |
| fps | 58–59 | 58.5–59.2 |

The remaining 50–180 ms one-off spikes appear the first time a code path runs (the same timestamps on different levels, and far fewer in a session's second level). That's the Mono JIT used by this Mac test build. Android builds use IL2CPP, which compiles ahead of time, so they don't have this. Re-measure on a device once the Android module is installed.

## What was changed

- **HUD:** labels rebuild only when their value changes (no per-frame strings or text-mesh rebuilds).
- **Audio:** all SFX and music are synthesised on worker threads, and clips are created as samples become ready. Music is a streamed clip (no 16-second `SetData` on the main thread). The music pump no longer allocates per frame (`Enum.GetValues` removed).
- **Level transitions:** `GC.Collect()` runs inside the level load, and incremental GC is enabled (`PlayerSettings.gcIncremental`).
- **Frame cap:** 60 fps while playing, 30 fps on menu, result and pause screens (battery and heat).

## Device quality tiers (`DeviceQuality`)

Detected from RAM, CPU cores and GPU memory, or chosen in Settings → Graphics (Auto / Low / Medium / High).

| | Low | Medium | High |
|---|---|---|---|
| Detected when | under 3.5 GB RAM, 4 or fewer cores, or under 1 GB GPU memory | otherwise | 7 GB+ RAM and 8+ cores (desktop is always High) |
| Soldiers drawn (real count unchanged) | 160 | 240 | 320 |
| Particle density | 45% | 75% | 100% |
| Scenery and fog distance | 120 m | 155 m | 190 m |
| MSAA | off | 2× | 2× |
| Render resolution | 70% | 85% | 100% |

## Already efficient by design (Phases 2–6)

- **No per-unit GameObjects or physics:** soldiers, enemies, bullets and particles are struct pools drawn with GPU instancing, about 9 instances per soldier in roughly 5 draw calls.
- **Scenery:** instanced and drawn only in 30 m chunks near the camera.
- **Shaders:** custom vertex-lit, with fog computed in the shader and no real-time shadows (blob shadows).
- **Projectiles:** visible bullets are capped per weapon; damage is merged rather than spawning more objects.
