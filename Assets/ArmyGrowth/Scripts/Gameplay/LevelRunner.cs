using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    public enum RunPhase { Ready = 0, Running = 1, BossFight = 2, Runway = 5, Finished = 3, Failed = 4 }

    /// <summary>
    /// Owns one level instance and the order its systems update in. Created fresh per attempt and
    /// disposed afterwards, so no state leaks between runs. Acts as the hub every system talks to:
    /// bullets (ICombatWorld), enemies (IEnemyHost) and the boss (IBossHost).
    /// </summary>
    public sealed class LevelRunner : ICombatWorld, IEnemyHost, IBossHost, IDisposable
    {
        const float BoostMultiplier = 1.45f;
        const float WaveSpawnDistance = 70f;
        const float BossDistance = 17f;

        public readonly LevelDef Def;
        public Army Army { get; }
        public GateSystem Gates { get; }
        public EnemyManager Enemies { get; }
        public ObstacleSystem Obstacles { get; }
        public RecruitSystem Recruits { get; }
        public ProjectileSystem Projectiles { get; }
        public Telegraphs Telegraphs { get; } = new Telegraphs();
        public Boss Boss { get; }

        public RunPhase Phase { get; private set; } = RunPhase.Ready;
        public float Elapsed { get; private set; }
        public int Kills { get; private set; }
        public float KillCoins { get; private set; }
        public float Progress => Mathf.Clamp01(Army.Center.z / Def.Length);
        public int MinionsAlive => Enemies.MinionsAlive;
        public Loadout Loadout { get; }
        public BiomePalette Palette { get; }
        /// <summary>Coin multiplier reached on the victory runway (1 until a tile is reached).</summary>
        public int RunwayMultiplier { get; private set; } = 1;
        /// <summary>Soldiers who stayed behind on runway tiles.</summary>
        public int RunwayGuards { get; private set; }
        public bool OnRunway => Phase == RunPhase.Runway;
        /// <summary>True after a defeat if the one revive for this attempt hasn't been used.</summary>
        public bool CanRevive => Phase == RunPhase.Failed && !revived;
        public bool Revived => revived;
        public bool InBossFight => Phase == RunPhase.BossFight;

        /// <summary>The camera should also frame this point (the boss during the fight).</summary>
        public Vector3? CameraInterest => Phase == RunPhase.BossFight && Boss != null && Boss.Alive ? Boss.Pos : (Vector3?)null;

        public event Action<RunPhase> Ended;
        public event Action<float> ShakeRequested;
        /// <summary>(position, radius) for every explosion: rockets, barrels, boss attacks, enemy shells.</summary>
        public event Action<Vector3, float> Explosion;
        public event Action<Vector3, EnemyType> EnemyDied;
        /// <summary>Raised when the army reaches a victory-runway tile (new multiplier).</summary>
        public event Action<int> RunwayTileReached;

        /// <summary>Particle effects for this level (drawn in Render).</summary>
        public Effects Fx { get; }

        readonly Transform root;
        readonly Camera cam;
        readonly TargetList targets = new TargetList();
        readonly HumanoidRenderer humans = new HumanoidRenderer();
        readonly FloatingText popups;
        readonly List<WaveDef> pendingWaves = new List<WaveDef>();
        readonly System.Random rng;
        readonly SceneryRenderer scenery;
        readonly System.Collections.Generic.List<Vector3> guards = new System.Collections.Generic.List<Vector3>();
        int runwayTile;
        bool revived;
        RunPhase phaseBeforeEnd = RunPhase.Running;
        float runwayDoneTimer = -1f;
        int nextWave;
        float celebrate;

        public LevelRunner(LevelDef def, Camera cam) : this(def, cam, Loadout.Default) { }

        public LevelRunner(LevelDef def, Camera cam, Loadout loadout)
        {
            Def = def;
            this.cam = cam;
            rng = new System.Random(def.Number * 977 + 3);
            root = new GameObject($"Level_{def.Number}").transform;

            Loadout = loadout;
            Fx = new Effects(def.Number * 53 + 9) { Density = DeviceQuality.FxDensity };
            scenery = new SceneryRenderer(-40f, Runway.End(def) + 60f);
            Palette = TrackBuilder.Build(def, root, scenery);
            Gates = new GateSystem(def.GateRows, root);
            Gates.Applied += OnGateApplied;
            Obstacles = new ObstacleSystem(def.Obstacles, root);
            Obstacles.BarrelExploded += OnBarrelExploded;
            Obstacles.WallBroken += (p, c) => Explosion?.Invoke(p, 1.2f);
            Recruits = new RecruitSystem(def.Recruits, root, def.Number * 13 + 1);
            Recruits.Joined += (n, p) => popups.Show(p + Vector3.up * 3f, "+" + n, new Color(0.45f, 1f, 0.55f), 1.2f);
            Enemies = new EnemyManager(this, def.Number * 101 + 5, GameConfig.EnemyHpMultiplier(def.Number));
            Army = new Army(new Vector3(0f, 0f, 2f), Mathf.Max(def.StartSoldiers, loadout.StartSoldiers), loadout.Formation, loadout.Look,
                loadout.Weapon, loadout.WeaponLevel, def.Number * 31 + 7)
            {
                DamageMultiplier = loadout.DamageMultiplier,
                FireRateMultiplier = loadout.FireRateMultiplier
            };
            Projectiles = new ProjectileSystem(this);
            popups = new FloatingText(root);

            WireEffects();

            pendingWaves.AddRange(def.Waves);
            if (def.FinalHorde != null && !def.HasBoss) pendingWaves.Add(def.FinalHorde);
            pendingWaves.Sort((a, b) => a.Z.CompareTo(b.Z));

            if (def.HasBoss)
            {
                Boss = new Boss(def.Boss, def.Length + BossDistance, root, this, def.Number * 7 + 11);
            }
        }

        /// <summary>Hooks every gameplay event to its visual effect.</summary>
        void WireEffects()
        {
            Army.Fired += (p, w) => Fx.Muzzle(p, GameConfig.Weapon(w).Color);
            Army.SoldierDied += p => Fx.SoldierDeath(p, Army.Look.Helmet);
            Projectiles.Impact += (p, splash, c) => { if (splash <= 0f) Fx.Impact(p, c); };
            Explosion += (p, r) => Fx.Explosion(p, r);
            EnemyDied += (p, t) =>
            {
                var s = GameConfig.Enemy(t);
                Fx.EnemyDeath(p, s.Body, s.Helmet, s.Scale);
            };
            Gates.Applied += (g, delta, at) =>
                Fx.GateBurst(at, GateMath.IsPowerUp(g.Def.Op) ? Theme.Gold : g.Beneficial ? Theme.Cyan : Theme.Danger, g.Width);
            Recruits.Joined += (n, p) => Fx.Sparkle(p, Theme.Cyan, 14);
            RunwayTileReached += m => Fx.Sparkle(Army.Center, Theme.Gold, 16, Army.Radius + 1f);
        }

        public void Begin()
        {
            if (Phase != RunPhase.Ready) return;
            Phase = RunPhase.Running;
            Army.Running = true;
        }

        // ------------------------------------------------------------------ simulation

        /// <summary>Main simulation step while playing. <paramref name="steer"/> is sideways metres this frame.</summary>
        public void Tick(float dt, float steer)
        {
            if (Phase == RunPhase.Runway) { TickRunway(dt); return; }
            if (Phase != RunPhase.Running && Phase != RunPhase.BossFight) { TickIdle(dt); return; }
            Elapsed += dt;

            // Movement: run until the finish / arena line, then hold there.
            Army.TargetX += steer;
            float speed = GameConfig.ArmySpeed * (Army.SpeedBoostTime > 0f ? BoostMultiplier : 1f);
            bool atLine = false;
            if (Army.Center.z + speed * dt >= Def.Length)
            {
                speed = Mathf.Max(0f, (Def.Length - Army.Center.z) / dt);
                atLine = true;
            }
            Army.Running = speed > 0.1f;
            Army.Tick(dt, speed);

            SpawnWaves();
            Gates.Tick(dt, Army);
            Recruits.Tick(dt, Army, cam);
            Obstacles.Tick(dt, Army);
            Enemies.Tick(dt, Army);

            if (Boss != null)
            {
                if (atLine && !Boss.Active)
                {
                    Boss.Activate();
                    Phase = RunPhase.BossFight;
                }
                Boss.Tick(dt);
            }

            BuildTargets();
            Army.Fire(dt, targets, Projectiles);
            Projectiles.Tick(dt);
            Telegraphs.Tick(dt);

            if (Army.IsDefeated) End(RunPhase.Failed);
            else if (Boss == null && atLine && nextWave >= pendingWaves.Count && Enemies.AliveCount == 0) BeginRunway();
            // Boss levels finish from BossDefeated().

            TickPresentation(dt);
        }

        /// <summary>Menu preview / result screen: the army idles (or celebrates) in place.</summary>
        public void TickIdle(float dt)
        {
            Army.Tick(dt, 0f);
            Projectiles.Tick(dt);
            if (Phase == RunPhase.Finished) celebrate += dt;
            TickPresentation(dt);
        }

        void SpawnWaves()
        {
            while (nextWave < pendingWaves.Count && pendingWaves[nextWave].Z < Army.Center.z + WaveSpawnDistance)
                Enemies.SpawnWave(pendingWaves[nextWave++], false);
        }

        void BuildTargets()
        {
            targets.Clear();
            float range = GameConfig.Weapon(Army.Weapon).Range;
            Enemies.OfferTargets(targets, Army.Center, range + Army.Radius * 0.5f);
            if (targets.Count == 0 && Boss != null && Boss.Active && Boss.Alive)
                targets.Offer(new TargetRef(TargetKind.Boss, 0), Boss.AimPoint, Vector3.Distance(Army.Center, Boss.Pos));
            if (targets.Count == 0) Obstacles.OfferTargets(targets, Army, range);
            if (targets.Count == 0) Gates.OfferTargets(targets, Army, range);
        }

        // ------------------------------------------------------------------ victory runway

        void BeginRunway()
        {
            Phase = RunPhase.Runway;
            Army.Running = true;
            Telegraphs.Clear();
            runwayTile = 0;
            RunwayMultiplier = 1;
        }

        /// <summary>
        /// After the final battle the army marches over the x2..x6 tiles. Entering tile k leaves
        /// RunwayStep x (k+1) soldiers behind as an honour guard; the march stops when the army can't pay.
        /// </summary>
        void TickRunway(float dt)
        {
            Elapsed += dt;
            Army.TargetX = Mathf.MoveTowards(Army.TargetX, 0f, dt * 6f);
            float speed = runwayDoneTimer >= 0f ? 0f : GameConfig.ArmySpeed;

            if (runwayDoneTimer < 0f)
            {
                if (runwayTile < Runway.Tiles)
                {
                    float tileZ = Runway.TileZ(Def, runwayTile);
                    if (Army.Center.z + speed * dt >= tileZ)
                    {
                        int cost = Runway.Cost(Def, runwayTile);
                        if (Army.Count > cost)
                        {
                            PlaceGuards(cost, tileZ);
                            Army.SetCount(Army.Count - cost, Army.Center);
                            RunwayMultiplier = Runway.Multiplier(runwayTile);
                            popups.Show(Army.Center + new Vector3(0f, 3f, 1f), "\u00D7" + RunwayMultiplier, Theme.Gold, 1.6f);
                            RunwayTileReached?.Invoke(RunwayMultiplier);
                            runwayTile++;
                        }
                        else StopRunway();
                    }
                }
                else if (Army.Center.z >= Runway.End(Def) - 1f) StopRunway();
            }
            if (runwayDoneTimer >= 0f)
            {
                speed = 0f;
                runwayDoneTimer += dt;
                celebrate += dt;
                if (runwayDoneTimer > 0.4f) End(RunPhase.Finished);
            }

            Army.Running = speed > 0.1f;
            Army.Tick(dt, speed);
            Projectiles.Tick(dt);
            TickPresentation(dt);
        }

        void StopRunway()
        {
            runwayDoneTimer = 0f;
            Army.Running = false;
            Fx.Confetti(Army.Center + Vector3.forward * 2f, 70);
        }

        void PlaceGuards(int count, float tileZ)
        {
            RunwayGuards += count;
            for (int i = 0; i < count && guards.Count < 400; i++)
            {
                int col = i % 11, row = i / 11;
                guards.Add(new Vector3(-4.5f + col * 0.9f, 0f, tileZ + 1f + row * 0.85f));
            }
        }

        /// <summary>
        /// Second chance after a defeat (rewarded ad): the army returns with 30% of its peak (at least
        /// 10) plus a full shield, nearby enemies and incoming fire are cleared, and play resumes where it
        /// stopped (including a boss fight). One revive per attempt.
        /// </summary>
        public bool Revive()
        {
            if (!CanRevive) return false;
            revived = true;
            int n = Mathf.Max(10, Mathf.RoundToInt(Army.Peak * 0.3f));
            Army.SetCount(n, Army.Center);
            Army.Shield += n;
            Enemies.ClearRadius(Army.Center, 16f);
            Projectiles.Clear();
            Telegraphs.Clear();
            Fx.Sparkle(Army.Center, Theme.Cyan, 30, 2.5f);
            Fx.Shockwave(Army.Center, 6f, new Color(0.4f, 0.9f, 1f, 0.8f));
            Phase = phaseBeforeEnd == RunPhase.BossFight ? RunPhase.BossFight : RunPhase.Running;
            Army.Running = Phase == RunPhase.Running;
            return true;
        }

        void End(RunPhase result)
        {
            if (Phase != RunPhase.Running && Phase != RunPhase.BossFight && Phase != RunPhase.Runway) return;
            phaseBeforeEnd = Phase;
            Phase = result;
            Army.Running = false;
            Telegraphs.Clear();
            Ended?.Invoke(result);
        }

        // Army size and boss health are shown by the HUD; the world only shows pop-ups and particles.
        void TickPresentation(float dt)
        {
            popups.Tick(dt, cam);
            Fx.Tick(dt);
        }

        void OnGateApplied(Gate g, int delta, Vector3 at)
        {
            var pos = new Vector3(Army.Center.x, 3f, at.z + 1f);
            if (GateMath.ChangesCount(g.Def.Op))
            {
                if (delta == 0) return;
                popups.Show(pos, delta > 0 ? "+" + delta : delta.ToString(),
                    delta > 0 ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.4f, 0.4f), 1.3f);
            }
            else
            {
                popups.Show(pos, GateMath.Label(g.Def.Op, g.Value, g.Def.Weapon).Replace("\n", " "), new Color(1f, 0.85f, 0.3f), 0.9f);
            }
        }

        void OnBarrelExploded(Vector3 at, float radius)
        {
            Army.KillInRadius(at, radius, 999);
            Enemies.DamageInRadius(at, radius, ObstacleSystem.ExplosionDamage, 1f);
            Explosion?.Invoke(at, radius);
            ShakeRequested?.Invoke(0.5f);
        }

        // ------------------------------------------------------------------ rendering

        public void Render()
        {
            scenery.Draw(cam != null ? cam.transform.position.z : Army.Center.z);
            for (int i = 0; i < guards.Count; i++)
                humans.Draw(guards[i], 180f, 1f, i * 0.7f, 0f, Army.Look, 0f, Mathf.Abs(Mathf.Sin(celebrate * 6f + i)) * 0.35f);
            Recruits.Draw(humans);
            Enemies.Draw(humans);
            Army.Draw(humans, celebrate);
            humans.Flush();
            Telegraphs.Draw();
            Projectiles.Draw();
            Fx.Draw();
        }

        public void Dispose()
        {
            Projectiles.Clear();
            Telegraphs.Clear();
            Fx.Clear();
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }

        // ------------------------------------------------------------------ ICombatWorld

        public bool TryGetTarget(in TargetRef t, out Vector3 pos, out float radius)
        {
            switch (t.Kind)
            {
                case TargetKind.Enemy: return Enemies.TryGetPosition(t.Id, t.Serial, out pos, out radius);
                case TargetKind.Obstacle: return Obstacles.TryGetPosition(t.Id, out pos, out radius);
                case TargetKind.Gate: return Gates.TryGetPosition(t.Id, out pos, out radius);
                case TargetKind.Boss:
                    if (Boss != null && Boss.Alive && Boss.Active)
                    {
                        pos = Boss.AimPoint;
                        radius = Boss.HitRadius;
                        return true;
                    }
                    break;
            }
            pos = default;
            radius = 0f;
            return false;
        }

        public void Damage(in TargetRef t, float damage, float armourPierce, Vector3 at)
        {
            switch (t.Kind)
            {
                case TargetKind.Enemy: Enemies.Damage(t.Id, t.Serial, damage, armourPierce); break;
                case TargetKind.Obstacle: Obstacles.Damage(t.Id, damage); break;
                case TargetKind.Gate: Gates.Hit(t.Id); break;
                case TargetKind.Boss: Boss?.Damage(damage, armourPierce); break;
            }
        }

        public void Splash(Vector3 at, float radius, float damage, float armourPierce)
        {
            Enemies.DamageInRadius(at, radius, damage, armourPierce);
            Obstacles.DamageInRadius(at, radius, damage);
            Gates.HitInRadius(at, radius);
            if (Boss != null && Boss.Alive && Boss.Active)
            {
                float dx = at.x - Boss.Pos.x, dz = at.z - Boss.Pos.z;
                float reach = radius + Boss.HitRadius;
                if (dx * dx + dz * dz <= reach * reach) Boss.Damage(damage, armourPierce);
            }
            Explosion?.Invoke(at, radius);
        }

        public void DamageLine(Vector3 from, Vector3 to, float damage, int pierce, float armourPierce)
        {
            Enemies.DamageLine(from, to, damage, pierce, armourPierce);
        }

        public void HostileImpact(Vector3 at, float radius, int kills)
        {
            if (Phase != RunPhase.Running && Phase != RunPhase.BossFight) return;
            Army.KillInRadius(at, radius, kills);
            Explosion?.Invoke(at, radius);
            if (radius > 1f) ShakeRequested?.Invoke(0.25f);
        }

        // ------------------------------------------------------------------ IEnemyHost

        public void EnemyFire(Vector3 from, Vector3 to)
        {
            Projectiles.FireHostile(from, to, 0.9f, 1.5f, 0.75f, 1, new Color(1f, 0.55f, 0.2f), 0.28f);
        }

        public void EnemyKilled(EnemyType type, Vector3 pos, bool rewarded)
        {
            if (!rewarded) return;
            Kills++;
            KillCoins += GameConfig.Enemy(type).Coins;
            EnemyDied?.Invoke(pos, type);
        }

        // ------------------------------------------------------------------ IBossHost

        public void BossSummon(EnemyType type, int count, Vector3 around)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.39996f, r = 0.8f * Mathf.Sqrt(i + 0.5f);
                var p = around + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r * 0.6f);
                p.x = Mathf.Clamp(p.x, -GameConfig.RoadHalfWidth + 0.5f, GameConfig.RoadHalfWidth - 0.5f);
                Enemies.Spawn(type, p, true, true);
            }
        }

        public void BossProjectile(Vector3 from, Vector3 to, float duration, float arc, float radius)
        {
            Projectiles.FireHostile(from, to, duration, arc, radius, 9999, new Color(1f, 0.35f, 0.15f), 0.55f);
        }

        public void BossDeathBlast(Vector3 at) => Explosion?.Invoke(at, 2.5f);

        public void BossBlast(Vector3 at, float radius)
        {
            Fx.Shockwave(at, radius, new Color(1f, 0.4f, 0.3f, 0.8f));
            Army.KillInRadius(at, radius, 9999);
            Explosion?.Invoke(at, radius);
        }

        public void BossRectBlast(float xMin, float xMax, float zMin, float zMax)
        {
            Army.KillInRect(xMin, xMax, zMin, zMax, 9999);
            Explosion?.Invoke(new Vector3((xMin + xMax) * 0.5f, 0f, (zMin + zMax) * 0.5f), Mathf.Max(xMax - xMin, zMax - zMin) * 0.5f);
        }

        public void BossShake(float amount) => ShakeRequested?.Invoke(amount);

        public void BossDefeated(Boss boss)
        {
            Enemies.ClearRadius(Army.Center, 999f);
            BeginRunway();
        }
    }
}
