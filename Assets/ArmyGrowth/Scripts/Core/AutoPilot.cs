using System;
using System.IO;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Development smoke-test driver, active only with command-line flags (never in a normal launch):
    ///   -ag-level N        start at level N (unlocks up to N)
    ///   -ag-autoplay       play automatically: picks the best gate, dodges walls/saws and boss marks,
    ///                      and moves on to the next level after each result
    ///   -ag-levels K       stop after K levels (default 1)
    ///   -ag-shots DIR      save a screenshot every 3 s and at each result into DIR
    ///   -ag-coins N        start the test profile with N coins (e.g. to test buying a revive)
    ///   -ag-shot-scale N   capture screenshots at N x the window size (store art: 540x960 x2 = 1080x1920)
    ///   -ag-quit           quit when done
    ///   -ag-slot NAME      use a separate save folder NAME (persistence tests)
    ///   -ag-ads            exercise ad flows: x3 coins after wins, revive after defeats
    ///   -ag-noads          ads report "no fill" (simulates being offline)
    ///   -ag-between        go through the interstitial pacing between levels
    /// Used to verify builds end to end (QA, performance capture, store screenshots).
    /// </summary>
    public sealed class AutoPilot
    {
        public bool Active { get; private set; }

        readonly string shotDir;
        readonly int levelsToPlay;
        readonly bool quitWhenDone;
        int levelsPlayed, shotIndex;
        float shotTimer, stateTimer;
        GameState lastState;
        float dodgeX;
        float dodgeTimer;

        public int StartLevel { get; }
        public string SaveSlot { get; private set; }
        /// <summary>-ag-noads: ads report "no fill" (simulates being offline).</summary>
        public bool NoAds { get; private set; }
        public bool UseAds { get; private set; }
        /// <summary>-ag-raw: keep a fresh profile (no assumed upgrades) to test hard defeats.</summary>
        public bool Raw { get; private set; }
        /// <summary>-ag-between: move on through the interstitial pacing (like tapping NEXT LEVEL).</summary>
        public bool Between { get; private set; }
        /// <summary>-ag-perf: record performance counters and log a summary per level.</summary>
        public bool Perf { get; private set; }
        int shotScale = 1;
        /// <summary>-ag-coins N: coins granted to the test profile at start.</summary>
        public int StartCoins { get; private set; }
        bool adActionTaken;

        public AutoPilot(string[] args)
        {
            StartLevel = 0;
            levelsToPlay = 1;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-ag-level": if (i + 1 < args.Length && int.TryParse(args[i + 1], out int l)) StartLevel = l; break;
                    case "-ag-autoplay": Active = true; break;
                    case "-ag-levels": if (i + 1 < args.Length && int.TryParse(args[i + 1], out int k)) levelsToPlay = Mathf.Max(1, k); break;
                    case "-ag-shots": if (i + 1 < args.Length) shotDir = args[i + 1]; break;
                    case "-ag-quit": quitWhenDone = true; break;
                    case "-ag-slot": if (i + 1 < args.Length) SaveSlot = args[i + 1]; break;
                    case "-ag-noads": NoAds = true; break;
                    case "-ag-ads": UseAds = true; break;
                    case "-ag-raw": Raw = true; break;
                    case "-ag-between": Between = true; break;
                    case "-ag-perf": Perf = true; break;
                    case "-ag-coins": if (i + 1 < args.Length && int.TryParse(args[i + 1], out int coins)) StartCoins = Mathf.Max(0, coins); break;
                    case "-ag-shot-scale": if (i + 1 < args.Length && int.TryParse(args[i + 1], out int sc)) shotScale = Mathf.Clamp(sc, 1, 4); break;
                }
            }
            if (!string.IsNullOrEmpty(shotDir))
            {
                // Absolute: ScreenCapture resolves relative paths differently from System.IO.
                shotDir = Path.GetFullPath(shotDir);
                Directory.CreateDirectory(shotDir);
            }
            // Keep simulating when the window isn't focused (automated runs launch in the background).
            if (Active || shotDir != null) Application.runInBackground = true;
        }

        public static AutoPilot FromCommandLine()
        {
            try { return new AutoPilot(Environment.GetCommandLineArgs()); }
            catch { return new AutoPilot(new string[0]); }
        }

        /// <summary>Extra steering (metres this frame) and UI actions. Returns the steer delta to use.</summary>
        public float Tick(GameManager gm, float dt, float playerSteer)
        {
            if (!Active && shotDir == null) return playerSteer;

            if (gm.State.Current != lastState) { lastState = gm.State.Current; stateTimer = 0f; adActionTaken = false; }
            if (Active && gm.Ui.Ads.Visible) { gm.Ui.Ads.CloseIfFinished(); return 0f; }
            stateTimer += dt;
            Screenshots(gm, dt);
            if (!Active) return playerSteer;

            switch (gm.State.Current)
            {
                case GameState.Menu:
                    if (stateTimer > 1.5f) gm.Play();
                    return 0f;
                case GameState.Result:
                    if (UseAds && !adActionTaken && stateTimer > 1.5f)
                    {
                        adActionTaken = true;
                        if (gm.LastResult.Won) gm.TripleCoinsWithAd(extra => Debug.Log($"[AutoPilot] x3 bonus +{extra}, coins now {gm.Profile.coins}"));
                        else if (gm.CanRevive) { Debug.Log("[AutoPilot] reviving"); gm.Revive(); }
                        return 0f;
                    }
                    if (stateTimer > 3f)
                    {
                        levelsPlayed++;
                        Debug.Log($"[AutoPilot] level {gm.LastResult.Level} {(gm.LastResult.Won ? "WON" : "LOST")} stars {gm.LastResult.Stars} " +
                                  $"x{gm.LastResult.Multiplier} coins {gm.LastResult.Coins} army {gm.LastResult.ArmyLeft}/{gm.LastResult.PeakArmy} kills {gm.LastResult.Kills} fps {1f / Mathf.Max(0.001f, Time.smoothDeltaTime):0}");
                        if (levelsPlayed >= levelsToPlay)
                        {
                            Active = false;
                            if (quitWhenDone) gm.QuitApp();
                            return 0f;
                        }
                        bool next = gm.LastResult.Won && gm.LastResult.Level < LevelCatalog.Count;
                        if (UseAds || Between) gm.Money.BetweenLevels(gm.LastResult.Level, next ? (Action)gm.NextLevel : gm.Restart);
                        else if (next) gm.NextLevel();
                        else gm.Restart();
                    }
                    return 0f;
                case GameState.Playing:
                    return Steer(gm.Runner, dt);
                default:
                    return 0f;
            }
        }

        float Steer(LevelRunner r, float dt)
        {
            var army = r.Army;
            float target = army.Center.x;

            // 1. Best gate in the next undone row.
            foreach (var row in r.Gates.Rows)
            {
                if (row.Done) continue;
                if (row.Z - army.Center.z > 30f) break;
                float best = float.MinValue;
                foreach (var g in row.Gates)
                {
                    float v = GateMath.ChangesCount(g.Def.Op) ? GateMath.ApplyCount(army.Count, g.Def.Op, g.Value) : army.Count * PowerValue(g, army);
                    if (v > best) { best = v; target = g.CenterX; }
                }
                break;
            }

            // 2. Avoid walls and saws just ahead.
            foreach (var o in r.Obstacles.All)
            {
                if (!o.Alive || o.Type == ObstacleType.Barrel) continue;
                float dz = o.Pos.z - army.Center.z;
                if (dz < -1f || dz > 10f) continue;
                if (Mathf.Abs(target - o.Pos.x) < o.HalfWidth + army.Radius)
                    target = o.Pos.x > 0f ? -GameConfig.RoadHalfWidth + army.Radius : GameConfig.RoadHalfWidth - army.Radius;
            }

            // 3. In the boss fight, sidestep periodically (and across the road for sweeps).
            if (r.InBossFight)
            {
                dodgeTimer -= dt;
                if (dodgeTimer <= 0f)
                {
                    dodgeX = army.Center.x > 0f ? -3f : 3f;
                    dodgeTimer = 1.6f;
                }
                target = dodgeX;
            }

            return Mathf.Clamp(target - army.TargetX, -12f * dt, 12f * dt);
        }

        static float PowerValue(Gate g, Army army)
        {
            switch (g.Def.Op)
            {
                case GateOp.Weapon: return (int)g.Def.Weapon > (int)army.Weapon ? 1.35f : 1.0f;
                case GateOp.Firepower: return 1f + g.Value / 100f;
                case GateOp.Health: return 1.25f;
                case GateOp.WeaponLevel: return 1.2f;
                default: return 1.05f;
            }
        }

        /// <summary>
        /// Gives a fresh test profile the purchases the level generator assumes a player has by level n,
        /// so automated runs of late levels are representative.
        /// </summary>
        public static void ApplyExpectedUpgrades(PlayerProfile p, int n)
        {
            p.EnsureSize(LevelCatalog.Count);
            p.upgrades[(int)UpgradeType.StartSoldiers] = Mathf.Min(8, Mathf.RoundToInt(n * 0.3f));
            p.upgrades[(int)UpgradeType.Firepower] = Mathf.Min(15, n / 3);
            p.upgrades[(int)UpgradeType.FireRate] = Mathf.Min(10, n / 4);
            p.weaponLevels[0] = Mathf.Min(GameConfig.WeaponMaxLevel, 1 + n / 5);
            p.tutorialSteps = PlayerProfile.AllTutorialSteps;
        }

        void Screenshots(GameManager gm, float dt)
        {
            if (shotDir == null) return;
            shotTimer += dt;
            bool resultMoment = gm.State.Current == GameState.Result && stateTimer > 1.2f && stateTimer - dt <= 1.2f;
            if (shotTimer < 3f && !resultMoment) return;
            shotTimer = 0f;
            var r = gm.Runner;
            string tag = r != null ? $"L{r.Def.Number:00}_{gm.State.Current}" : gm.State.Current.ToString();
            ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, $"{shotIndex++:000}_{tag}.png"), shotScale);
        }
    }
}
