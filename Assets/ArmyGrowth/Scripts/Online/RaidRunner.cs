using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Plays one raid: steps the deterministic <see cref="RaidSim"/> at a fixed 30 Hz (frame time only decides
    /// how many steps run, never what they do), records the steering for the replay, and drives the 3D view.
    /// In replay mode the steering comes from the stored inputs instead.
    /// </summary>
    public sealed class RaidRunner : IDisposable
    {
        public const float StepSeconds = 1f / RaidSim.TickHz;
        const int MaxStepsPerFrame = 8;

        public readonly BaseInfo Target;
        public readonly RaidRecord Record;          // replay only
        public readonly RaidSim Sim;
        public readonly List<BasePiece> Pieces;
        public readonly RaidInputs Inputs;          // recorded (live) or loaded (replay)
        public bool IsReplay => Record != null;
        public bool Practice => Target != null && Target.Practice;
        /// <summary>Replay only: the stored result was reproduced exactly.</summary>
        public bool Verified { get; }
        public float Speed = 1f;
        public bool Ended { get; private set; }
        public RaidOutcome Outcome { get; private set; }
        public float SteerX => steerX;

        public event Action<RaidOutcome> Finished;

        readonly RaidView view;
        readonly int endTick;
        float acc, steerX, startDelay = 0.8f;

        /// <summary>A live raid on <paramref name="target"/>.</summary>
        public RaidRunner(BaseInfo target, RaidParams p, HumanoidLook look, Camera cam)
        {
            Target = target;
            BaseRules.TryDecode(target.Layout, out Pieces);
            Sim = new RaidSim(Pieces, p);
            Inputs = new RaidInputs();
            view = new RaidView(Sim, look, cam, BiomeFor(target.Uid));
        }

        /// <summary>A replay of a stored raid (defense log). Verifies it before playing.</summary>
        public RaidRunner(RaidRecord rec, HumanoidLook look, Camera cam)
        {
            Record = rec;
            Target = new BaseInfo { Uid = rec.Defender, Name = rec.DefenderName, Layout = rec.Layout, Version = rec.Version, Trophies = rec.DefenderTrophies };
            BaseRules.TryDecode(rec.Layout, out Pieces);
            RaidInputs.TryDecode(rec.Inputs, out var inputs);
            Inputs = inputs;
            endTick = rec.EndTick;
            Verified = rec.Verify(out _);
            Sim = new RaidSim(Pieces, rec.Params);
            view = new RaidView(Sim, look, cam, BiomeFor(rec.Defender));
        }

        public static Biome BiomeFor(string uid)
        {
            uint h = 2166136261u;
            foreach (char c in uid ?? "") { h ^= c; h *= 16777619u; }
            return (Biome)(h % 6);
        }

        public Vector3 CrowdPosition => view.CrowdPos;
        public float CrowdRadius => view.CrowdRadius;
        public Vector3 HqPosition => new Vector3(0f, 0f, RaidSim.HqZ / 1000f);

        /// <summary>Advances by real time. <paramref name="steer"/> is sideways metres dragged this frame (live raids).</summary>
        public void Tick(float dt, float steer)
        {
            if (!Ended)
            {
                if (!IsReplay) steerX = Mathf.Clamp(steerX + steer, -4f, 4f);
                if (startDelay > 0f) startDelay -= dt;
                else
                {
                    acc += dt * Speed;
                    int steps = 0;
                    while (acc >= StepSeconds && !Sim.Finished && steps++ < MaxStepsPerFrame * Mathf.CeilToInt(Speed))
                    {
                        acc -= StepSeconds;
                        int input;
                        if (IsReplay) input = Inputs.At(Sim.Tick);
                        else
                        {
                            input = Mathf.RoundToInt(steerX * 1000f / RaidSim.LaneQ);
                            Inputs.Record(Sim.Tick, input);
                        }
                        view.BeforeStep();
                        Sim.Step(input);
                        view.AfterStep();
                        if (IsReplay && endTick > 0 && Sim.Tick >= endTick && !Sim.Finished) Sim.Retreat();
                    }
                    if (acc > StepSeconds * 2f) acc = StepSeconds; // a long hitch never fast-forwards the raid
                }
                if (Sim.Finished) Finish();
            }
            view.Tick(dt, Mathf.Clamp01(acc / StepSeconds));
        }

        /// <summary>Live raid: give up now. The raid counts as it stands (destruction so far).</summary>
        public void Retreat()
        {
            if (Ended || IsReplay) return;
            Sim.Retreat();
            Finish();
        }

        void Finish()
        {
            if (Ended) return;
            Ended = true;
            Outcome = Sim.Outcome();
            view.OnEnded(Outcome);
            Finished?.Invoke(Outcome);
        }

        public void Render() => view.Render();

        public void Dispose() => view.Dispose();
    }

    /// <summary>
    /// Draws a raid from the simulation state: road and scenery of a biome, the base pieces (walls, turrets,
    /// mines, guards, gates, HQ), the crowd, shells with their landing marks, and effects. Read-only: it never
    /// changes the simulation. Positions are interpolated between the 30 Hz steps.
    /// </summary>
    public sealed class RaidView : IDisposable
    {
        const int MaxDrawn = 150;
        static readonly Color WallColor = new Color(0.58f, 0.52f, 0.46f);
        static readonly Color TurretColor = new Color(0.36f, 0.38f, 0.44f);
        static readonly Color EnemyRed = new Color(0.9f, 0.2f, 0.22f);

        readonly RaidSim sim;
        readonly Camera cam;
        readonly Transform root;
        readonly SceneryRenderer scenery;
        readonly HumanoidRenderer humans = new HumanoidRenderer();
        readonly Effects fx;
        readonly FloatingText popups;
        readonly GateSystem gates;
        readonly Dictionary<int, Gate> gateFor = new Dictionary<int, Gate>();
        readonly Dictionary<int, Transform> mineFor = new Dictionary<int, Transform>();
        readonly List<Transform> structureRoots = new List<Transform>();
        readonly List<Transform> hpFills = new List<Transform>();
        readonly List<Transform> turretHeads = new List<Transform>();
        readonly float[] sink;
        readonly InstancedBatch shellBatch = new InstancedBatch(MeshFactory.Sphere, Materials.Lit);
        readonly InstancedBatch markBatch = new InstancedBatch(MeshFactory.Disc, Materials.Transparent);
        readonly InstancedBatch ringBatch = new InstancedBatch(MeshFactory.Ring, Materials.Transparent);
        readonly HumanoidLook look, enemyLook;
        readonly List<Vector3> slots = new List<Vector3>();
        readonly List<Vector3> soldiers = new List<Vector3>();
        readonly List<float> phases = new List<float>();
        readonly Vector2[] guardPrev, guardCur;
        Vector2 prev, cur;
        float alpha, time, shotTimer, celebrate;
        bool won;

        public Vector3 CrowdPos => new Vector3(Mathf.Lerp(prev.x, cur.x, alpha), 0f, Mathf.Lerp(prev.y, cur.y, alpha));
        public float CrowdRadius => sim.Radius / 1000f;
        public BiomePalette Palette { get; }

        public RaidView(RaidSim sim, HumanoidLook look, Camera cam, Biome biome)
        {
            this.sim = sim;
            this.cam = cam;
            this.look = look;
            var e = GameConfig.Enemy(EnemyType.Basic);
            enemyLook = HumanoidLook.Make(e.Helmet, e.Body, e.Legs, e.Accent);
            root = new GameObject("Raid").transform;
            scenery = new SceneryRenderer(-40f, 170f);
            fx = new Effects(sim.Params.Seed) { Density = DeviceQuality.FxDensity };
            popups = new FloatingText(root);
            Palette = Biomes.Palette(biome);
            BuildRoad(biome);

            // Gates reuse the campaign's gate visuals (one 2 m panel per cell); the sim decides what they do.
            var rows = new List<GateRowDef>();
            var order = new List<int>();
            for (int i = 0; i < sim.Pieces.Count; i++)
            {
                var p = sim.Pieces[i];
                float x = RaidSim.ColX(p.Col) / 1000f, z = RaidSim.RowZ(p.Row) / 1000f;
                switch (p.Kind)
                {
                    case PieceKind.Minus: case PieceKind.Divide: case PieceKind.Plus: case PieceKind.Times:
                    {
                        var op = p.Kind == PieceKind.Minus ? GateOp.Subtract : p.Kind == PieceKind.Divide ? GateOp.Divide : p.Kind == PieceKind.Plus ? GateOp.Add : GateOp.Multiply;
                        float v = p.Kind == PieceKind.Minus || p.Kind == PieceKind.Plus ? BaseRules.GateAmount(p) : p.Value;
                        rows.Add(new GateRowDef(z, new GateDef { Op = op, Value = v, XMin = x - 0.98f, XMax = x + 0.98f }));
                        order.Add(i);
                        break;
                    }
                    case PieceKind.Mine:
                    {
                        var m = new GameObject("Mine").transform;
                        m.SetParent(root, false);
                        m.localPosition = new Vector3(x, 0f, z);
                        Shapes.Solid(m, MeshFactory.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.9f, 0.08f, 0.9f), new Color(0.25f, 0.26f, 0.22f));
                        Shapes.Solid(m, MeshFactory.Sphere, new Vector3(0f, 0.2f, 0f), new Vector3(0.22f, 0.22f, 0.22f), EnemyRed);
                        mineFor[i] = m;
                        break;
                    }
                }
            }
            gates = new GateSystem(rows, root);
            for (int i = 0; i < order.Count; i++) gateFor[order[i]] = gates.All[i];

            foreach (var s in sim.Structures) BuildStructure(s);
            sink = new float[sim.Structures.Count];

            guardPrev = new Vector2[sim.Guards.Count];
            guardCur = new Vector2[sim.Guards.Count];
            for (int i = 0; i < sim.Guards.Count; i++) guardPrev[i] = guardCur[i] = new Vector2(sim.Guards[i].X / 1000f, sim.Guards[i].Z / 1000f);
            prev = cur = new Vector2(sim.X / 1000f, sim.Z / 1000f);
            SyncSoldiers(true);
        }

        void BuildRoad(Biome biome)
        {
            var pal = Palette;
            Biomes.ApplyLighting(pal);
            if (cam != null) cam.backgroundColor = pal.Sky;
            float start = -30f, end = 160f, mid = (start + end) * 0.5f, span = end - start, hw = GameConfig.RoadHalfWidth;
            Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, -0.6f, mid), new Vector3(220f, 1f, span + 260f), pal.Ground, name: "Ground");
            Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, -0.06f, mid), new Vector3(hw * 2f + 0.4f, 0.1f, span), pal.Road, name: "Road");
            for (int s = -1; s <= 1; s += 2)
            {
                Shapes.Solid(root, MeshFactory.Box, new Vector3(s * (hw + 0.35f), 0.08f, mid), new Vector3(0.5f, 0.3f, span), pal.Curb, name: "Curb");
                Shapes.Solid(root, MeshFactory.Box, new Vector3(s * (hw + 0.35f), 0.75f, mid), new Vector3(0.14f, 0.14f, span), pal.Rail, name: "Rail");
            }
            // Base area: lane lines between the five columns and a tinted apron.
            float z0 = RaidSim.RowZ(0) / 1000f - 6f, z1 = RaidSim.HqZ / 1000f + 4f;
            Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, -0.03f, (z0 + z1) * 0.5f), new Vector3(hw * 2f, 0.05f, z1 - z0),
                Color.Lerp(pal.Road, EnemyRed, 0.12f), name: "BaseApron");
            for (int c = 1; c < BaseRules.Cols; c++)
            {
                float x = (RaidSim.ColX(c) - 1000) / 1000f;
                for (float z = z0; z < z1; z += 3f)
                    scenery.Add(MeshFactory.Box, new Vector3(x, 0.005f, z + 0.75f), 0f, new Vector3(0.08f, 0.02f, 1.5f), pal.Line);
            }
            Shapes.Solid(root, MeshFactory.Box, new Vector3(0f, 0.005f, z0), new Vector3(hw * 2f, 0.02f, 0.4f), EnemyRed, name: "BaseLine");
            Biomes.Decorate(biome, scenery, start, end, new System.Random(sim.Params.Seed ^ 0x5bd1e995));
        }

        void BuildStructure(RaidSim.Structure s)
        {
            var t = new GameObject(s.IsHq ? "HQ" : s.Kind.ToString()).transform;
            t.SetParent(root, false);
            t.localPosition = new Vector3(s.X / 1000f, 0f, s.Z / 1000f);
            float barY;
            Transform head = null;
            if (s.IsHq)
            {
                Shapes.Solid(t, MeshFactory.Box, new Vector3(0f, 1.6f, 0f), new Vector3(6.4f, 3.2f, 4.2f), new Color(0.42f, 0.38f, 0.34f));
                Shapes.Solid(t, MeshFactory.Box, new Vector3(0f, 3.35f, 0f), new Vector3(6.8f, 0.3f, 4.6f), new Color(0.3f, 0.27f, 0.25f));
                Shapes.Solid(t, MeshFactory.Box, new Vector3(0f, 1.0f, -2.12f), new Vector3(1.6f, 2f, 0.1f), new Color(0.15f, 0.13f, 0.12f));
                Shapes.Solid(t, MeshFactory.Cylinder, new Vector3(2.6f, 4.8f, 0f), new Vector3(0.12f, 3f, 0.12f), new Color(0.85f, 0.85f, 0.88f));
                Shapes.Solid(t, MeshFactory.Box, new Vector3(3.3f, 5.7f, 0f), new Vector3(1.4f, 0.9f, 0.05f), EnemyRed);
                Shapes.Text(t, "HQ", new Vector3(0f, 1.9f, -2.2f), 1.3f, Color.white);
                barY = 4.4f;
            }
            else if (s.Kind == PieceKind.Wall)
            {
                float h = 1.0f + 0.35f * s.Level;
                Shapes.Solid(t, MeshFactory.Box, new Vector3(0f, h * 0.5f, 0f), new Vector3(1.9f, h, 0.9f), Color.Lerp(WallColor, new Color(0.35f, 0.33f, 0.32f), (s.Level - 1) * 0.4f));
                for (int k = -1; k <= 1; k += 2)
                    Shapes.Solid(t, MeshFactory.Box, new Vector3(k * 0.6f, h + 0.15f, 0f), new Vector3(0.45f, 0.3f, 0.9f), WallColor);
                barY = h + 0.9f;
            }
            else
            {
                Shapes.Solid(t, MeshFactory.Cylinder, new Vector3(0f, 0.5f, 0f), new Vector3(1.6f, 1f, 1.6f), TurretColor);
                head = new GameObject("Head").transform;
                head.SetParent(t, false);
                head.localPosition = new Vector3(0f, 1.3f, 0f);
                Shapes.Solid(head, MeshFactory.Box, Vector3.zero, new Vector3(1.1f, 0.7f, 1.1f), Color.Lerp(TurretColor, EnemyRed, 0.35f + 0.2f * s.Level));
                Shapes.Solid(head, MeshFactory.Cylinder, new Vector3(0f, 0.1f, -0.9f), new Vector3(0.24f, 0.6f, 0.24f), new Color(0.2f, 0.2f, 0.24f), Quaternion.Euler(90f, 0f, 0f));
                barY = 2.3f;
            }
            Shapes.Solid(t, MeshFactory.Box, new Vector3(0f, barY, 0f), new Vector3(1.6f, 0.18f, 0.06f), new Color(0f, 0f, 0f, 0.6f));
            var fill = Shapes.Solid(t, MeshFactory.Box, new Vector3(0f, barY, -0.04f), new Vector3(1.5f, 0.12f, 0.05f), new Color(1f, 0.35f, 0.3f)).transform;
            structureRoots.Add(t);
            hpFills.Add(fill);
            turretHeads.Add(head);
        }

        // ------------------------------------------------------------------ stepping

        public void BeforeStep()
        {
            prev = new Vector2(sim.X / 1000f, sim.Z / 1000f);
            for (int i = 0; i < guardCur.Length; i++) guardPrev[i] = new Vector2(sim.Guards[i].X / 1000f, sim.Guards[i].Z / 1000f);
        }

        public void AfterStep()
        {
            cur = new Vector2(sim.X / 1000f, sim.Z / 1000f);
            for (int i = 0; i < guardCur.Length; i++) guardCur[i] = new Vector2(sim.Guards[i].X / 1000f, sim.Guards[i].Z / 1000f);
            foreach (var e in sim.Events)
            {
                var at = new Vector3(e.X / 1000f, 0f, e.Z / 1000f);
                switch (e.Kind)
                {
                    case RaidEventKind.Gate:
                        if (gateFor.TryGetValue(e.Index, out var g)) g.Root.gameObject.SetActive(false);
                        fx.GateBurst(at + Vector3.up, e.Amount >= 0 ? Theme.Cyan : Theme.Danger, 2f);
                        popups.Show(CrowdPos + Vector3.up * 3f, e.Amount >= 0 ? "+" + e.Amount : e.Amount.ToString(), e.Amount >= 0 ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.4f, 0.4f), 1.3f);
                        UIKit.PlaySound?.Invoke(e.Amount >= 0 ? Sfx.GateGood : Sfx.GateBad);
                        break;
                    case RaidEventKind.Mine:
                        if (mineFor.TryGetValue(e.Index, out var m)) m.gameObject.SetActive(false);
                        fx.Explosion(at, 2.4f);
                        GameManager.I?.Rig.Shake(0.4f);
                        UIKit.PlaySound?.Invoke(Sfx.Explosion);
                        break;
                    case RaidEventKind.ShellLanded:
                        fx.Explosion(at, 1.8f);
                        if (e.Amount < 0) popups.Show(at + Vector3.up * 2f, e.Amount.ToString(), new Color(1f, 0.4f, 0.4f), 1f);
                        UIKit.PlaySound?.Invoke(Sfx.Explosion);
                        break;
                    case RaidEventKind.ShellFired:
                        fx.Muzzle(at + Vector3.up * 1.4f, new Color(1f, 0.6f, 0.3f));
                        break;
                    case RaidEventKind.Destroyed:
                        fx.Explosion(at + Vector3.up, e.Index < 0 ? 4.5f : 2.5f);
                        GameManager.I?.Rig.Shake(e.Index < 0 ? 0.8f : 0.35f);
                        UIKit.PlaySound?.Invoke(Sfx.BigExplosion);
                        break;
                    case RaidEventKind.Clash:
                        if ((sim.Tick & 3) == 0) fx.EnemyDeath(at, enemyLook.Body, enemyLook.Helmet, 1f);
                        break;
                }
            }
        }

        public void OnEnded(RaidOutcome o)
        {
            won = o.Won;
            if (won) fx.Confetti(CrowdPos + Vector3.forward * 3f, 70);
        }

        public void Tick(float dt, float a)
        {
            alpha = a;
            time += dt;
            if (won) celebrate += dt;
            SyncSoldiers(false);
            var center = CrowdPos;
            for (int i = 0; i < soldiers.Count; i++)
            {
                soldiers[i] = Vector3.Lerp(soldiers[i], center + slots[i], 1f - Mathf.Exp(-10f * dt));
                phases[i] += dt * (sim.Halted || sim.Finished ? 2f : 11f);
            }

            // Shooting effects: muzzle glows in the crowd and sparks on the target.
            shotTimer -= dt;
            if (!sim.Finished && sim.Count > 0 && sim.TargetIndex != -1 && shotTimer <= 0f)
            {
                shotTimer = 0.07f;
                var tp = TargetPoint(sim.TargetIndex);
                if (soldiers.Count > 0)
                {
                    var s = soldiers[(int)(time * 997f) % soldiers.Count];
                    fx.Muzzle(s + new Vector3(0.08f, 0.88f, 0.75f), Theme.Gold);
                }
                fx.Impact(tp + new Vector3(Mathf.Sin(time * 37f) * 0.5f, 0f, 0f), Theme.Gold);
                UIKit.PlaySound?.Invoke(Sfx.Rifle);
            }

            for (int i = 0; i < sim.Structures.Count; i++)
            {
                var s = sim.Structures[i];
                var t = structureRoots[i];
                float frac = s.MaxHp > 0 ? Mathf.Clamp01(s.Hp / (float)s.MaxHp) : 0f;
                hpFills[i].localScale = new Vector3(1.5f * frac, 0.12f, 0.05f);
                hpFills[i].localPosition = new Vector3(-0.75f * (1f - frac), hpFills[i].localPosition.y, -0.04f);
                if (!s.Alive)
                {
                    sink[i] = Mathf.Min(1f, sink[i] + dt * 1.6f);
                    t.localPosition = new Vector3(s.X / 1000f, -sink[i] * 3.5f, s.Z / 1000f);
                    if (sink[i] >= 1f && t.gameObject.activeSelf) t.gameObject.SetActive(false);
                }
                if (turretHeads[i] != null && s.Alive)
                {
                    var d = center - t.position;
                    turretHeads[i].rotation = Quaternion.Euler(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 180f, 0f);
                }
            }
            popups.Tick(dt, cam);
            fx.Tick(dt);
        }

        Vector3 TargetPoint(int index)
        {
            if (index <= -2)
            {
                int g = -2 - index;
                if (g < guardCur.Length) return new Vector3(guardCur[g].x, 0.9f, guardCur[g].y);
            }
            else if (index >= 0 && index < sim.Structures.Count)
            {
                var s = sim.Structures[index];
                return new Vector3(s.X / 1000f, s.IsHq ? 2f : 1f, s.Z / 1000f - (s.IsHq ? 2.2f : 0.5f));
            }
            return CrowdPos + Vector3.forward * 6f;
        }

        void SyncSoldiers(bool snap)
        {
            int want = Mathf.Min(sim.Count, MaxDrawn);
            if (want != slots.Count) Formations.Compute(FormationType.Blob, want, 0.62f, slots);
            var center = CrowdPos;
            while (soldiers.Count > want)
            {
                int last = soldiers.Count - 1;
                if (!snap) fx.SoldierDeath(soldiers[last], look.Helmet);
                soldiers.RemoveAt(last);
                phases.RemoveAt(last);
            }
            while (soldiers.Count < want)
            {
                soldiers.Add(snap ? center + slots[soldiers.Count] : center);
                phases.Add(soldiers.Count * 1.7f);
            }
        }

        // ------------------------------------------------------------------ drawing

        public void Render()
        {
            scenery.Draw(cam != null ? cam.transform.position.z : CrowdPos.z);
            bool running = !sim.Halted && !sim.Finished;
            for (int i = 0; i < soldiers.Count; i++)
            {
                float hop = celebrate > 0f ? Mathf.Abs(Mathf.Sin(celebrate * 7f + i)) * 0.5f : 0f;
                humans.Draw(soldiers[i], 0f, 1f, phases[i], running ? 1f : 0.2f, look, 0f, hop);
            }
            var center = CrowdPos;
            for (int g = 0; g < sim.Guards.Count; g++)
            {
                var gd = sim.Guards[g];
                if (!gd.Alive) continue;
                var gp = Vector2.Lerp(guardPrev[g], guardCur[g], alpha);
                var gpos = new Vector3(gp.x, 0f, gp.y);
                var d = center - gpos;
                float yaw = gd.Triggered ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 180f;
                int n = Mathf.Min(gd.Count, 30);
                for (int k = 0; k < n; k++)
                {
                    float ang = k * 2.39996f, r = 0.55f * Mathf.Sqrt(k + 0.5f);
                    humans.Draw(gpos + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r), yaw, 1f, time * 9f + k, gd.Triggered ? 1f : 0.1f, enemyLook);
                }
            }
            humans.Flush();

            // Shells arc from the turret to their landing point, which is marked on the ground first.
            foreach (var sh in sim.Shells)
            {
                float t = Mathf.Clamp01((sim.Tick - (sh.Land - RaidSim.ShellFlight) + alpha) / RaidSim.ShellFlight);
                var from = new Vector3(sh.FromX / 1000f, 2f, sh.FromZ / 1000f);
                var to = new Vector3(sh.X / 1000f, 0f, sh.Z / 1000f);
                var p = Vector3.Lerp(from, to, t) + Vector3.up * (7f * t * (1f - t));
                shellBatch.Add(Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * 0.45f), new Color(0.2f, 0.2f, 0.22f));
                float r = RaidSim.ShellRadius / 1000f * 2f;
                float pulse = 0.35f + 0.25f * Mathf.Abs(Mathf.Sin(time * 12f));
                markBatch.Add(Matrix4x4.TRS(to + Vector3.up * 0.04f, Quaternion.identity, new Vector3(r * t, 1f, r * t)), new Color(1f, 0.15f, 0.1f, pulse));
                ringBatch.Add(Matrix4x4.TRS(to + Vector3.up * 0.05f, Quaternion.identity, new Vector3(r, 1f, r)), new Color(1f, 0.2f, 0.15f, 0.8f));
            }
            markBatch.Flush();
            ringBatch.Flush();
            shellBatch.Flush();
            fx.Draw();
        }

        public void Dispose()
        {
            fx.Clear();
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
