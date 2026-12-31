using System;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Composition root. Owns the camera, input, profile, UI, state machine and the active
    /// LevelRunner, and exposes the player-facing actions the UI calls (Play, Pause, Restart...).
    /// Later phases add save, audio, ads and store services here. Nothing else is a singleton.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public const float SplashSeconds = 1.8f;
        const float ResultDelayWin = 1.4f;
        const float ResultDelayLose = 1.0f;

        public Camera Cam { get; private set; }
        public CameraRig Rig { get; private set; }
        public TouchInput Touch { get; } = new TouchInput();
        public GameStateMachine State { get; } = new GameStateMachine();
        public PlayerProfile Profile { get; private set; } = new PlayerProfile();
        public SaveSystem Saves { get; private set; }
        public LoadResult LastLoad { get; private set; }

        const float AutosaveDelay = 0.75f;
        float saveTimer = -1f;
        public UIRoot Ui { get; private set; }
        public LevelRunner Runner { get; private set; }
        public LevelResult LastResult { get; private set; }
        /// <summary>Season XP and missions from the last recorded result (shown on the result screen).</summary>
        public SeasonGain LastSeasonGain { get; private set; }
        public MonetizationService Money { get; private set; }
        public PerfProbe Perf { get; private set; }
        /// <summary>A defeat waiting for the player's choice (revive, retry or menu) before it is recorded.</summary>
        bool pendingLoss;
        /// <summary>The victory x3 bonus may be claimed once per result.</summary>
        public bool BonusClaimed { get; private set; }
        public AutoPilot Pilot { get; private set; }
        public AudioManager Audio { get; private set; }
        /// <summary>Online Arena: raids, ranked league, city clash (Firebase REST; see Online/).</summary>
        public ArenaService Arena { get; private set; }
        /// <summary>The raid or replay being played (null otherwise). While set, it replaces the level on screen.</summary>
        public RaidRunner Raid { get; private set; }
        public enum RaidSaveState { None, Saving, Saved, Failed }
        public RaidSaveState RaidSave { get; private set; }
        public ArenaService.CommitResult LastCommit { get; private set; }
        RaidParams raidParams;

        float resultTimer = -1f;

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            DontDestroyOnLoad(gameObject);

            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait;
            Input.multiTouchEnabled = false;

            var boot = System.Diagnostics.Stopwatch.StartNew();
            Materials.Init();
            Pilot = AutoPilot.FromCommandLine();
            Perf = new PerfProbe(Pilot.Perf);
            long tStart = boot.ElapsedMilliseconds;
            // Automated test runs use their own save slot so they never touch the player's progress.
            string saveDir = !string.IsNullOrEmpty(Pilot.SaveSlot)
                ? System.IO.Path.Combine(Application.persistentDataPath, Pilot.SaveSlot)
                : Pilot.Testing
                    ? System.IO.Path.Combine(Application.persistentDataPath, "autopilot")
                    : Application.persistentDataPath;
            Saves = new SaveSystem(saveDir);
            LastLoad = Saves.Load(out var loaded, LevelCatalog.Count);
            Profile = loaded;
            if (Pilot.ClockOffset != TimeSpan.Zero)
            {
                var offset = Pilot.ClockOffset;
                Seasons.Clock = () => DateTime.Now + offset;
            }
            Seasons.Refresh(Profile, Seasons.Clock());
            Profile.arena.RollTo(League.SeasonId(DateTime.UtcNow + Pilot.ClockOffset), out _);
            if (Pilot.SeasonXp > 0) Profile.season.xp = Pilot.SeasonXp;
            if (Pilot.SeasonOp > 0)
            {
                // Test runs of a later season level: open the levels before it.
                for (int i = 0; i < Pilot.SeasonOp - 1; i++) Profile.season.opStars[i] = Mathf.Max(1, Profile.season.opStars[i]);
                if (Pilot.Active && !Pilot.Raw) AutoPilot.ApplyExpectedUpgrades(Profile, Seasons.OpBaseLevel(Pilot.SeasonOp));
            }
            Debug.Log($"[ArmyGrowth] Save: {LastLoad} ({Saves.MainPath}) {Saves.LastError}");
            if (Pilot.StartLevel > 0)
            {
                Profile.unlockedLevel = Mathf.Clamp(Pilot.StartLevel, 1, LevelCatalog.Count);
                Profile.currentLevel = Profile.unlockedLevel;
                if (Pilot.Active && !Pilot.Raw) AutoPilot.ApplyExpectedUpgrades(Profile, Profile.currentLevel);
                if (Pilot.StartCoins > 0) Profile.coins = Pilot.StartCoins;
            }
            long tSave = boot.ElapsedMilliseconds;
            Audio = gameObject.AddComponent<AudioManager>();
            Audio.Init();
            UIKit.PlaySound = s => Audio.Play(s, 1f, 0.02f);
            ApplySettings();
            Cam = CreateCamera();
            Rig = new CameraRig(Cam);
            long tPre = boot.ElapsedMilliseconds;
            Ui = new UIRoot(this);
            long tUi = boot.ElapsedMilliseconds;
            var testAds = new TestAdsService(() => Ui.Ads) { Available = !Pilot.NoAds };
            var testStore = new TestStoreService(System.IO.Path.Combine(saveDir, "test_store_ledger.json"), () => Ui);
            Money = new MonetizationService(testAds, testStore, () => Profile, OnPurchaseGranted, GameConfig.AdsEnabled);
            State.Changed += (from, to) => Debug.Log($"[ArmyGrowth] State {from} -> {to}");
            State.Changed += Ui.OnStateChanged;
            State.Changed += OnStateChangedAudio;
            UnityHttp.Verbose = Pilot.EmulatorHost != null;
            var onlineCfg = Pilot.EmulatorHost != null ? OnlineConfig.Local(Pilot.EmulatorHost) : OnlineConfig.Live;
            Arena = new ArenaService(onlineCfg, new UnityHttp(), System.IO.Path.Combine(saveDir, onlineCfg.Emulator ? "arena_guest_emulator.json" : "arena_guest.json"), () => Profile);
            Arena.Changed += () => { if (State.Current == GameState.Menu && Raid == null) Ui.Menu.Refresh(); };
            // Connect once the menu is up (not during automated offline runs): trophies and the defense dot.
            bool arenaStarted = false;
            State.Changed += (from, to) =>
            {
                if (to != GameState.Menu || arenaStarted || (Pilot.Testing && Pilot.EmulatorHost == null)) return;
                arenaStarted = true;
                Arena.Connect(err => { if (err == null) Arena.LoadDefenses((l, e) => { }); });
            };

            LoadLevel(Profile.currentLevel);
            State.TrySet(GameState.Splash);
            Debug.Log($"[ArmyGrowth] Boot {boot.ElapsedMilliseconds} ms (materials {tStart}, save {tSave - tStart}, audio+settings+camera {tPre - tSave}, ui {tUi - tPre}, level {boot.ElapsedMilliseconds - tUi})");
            if (LastLoad == LoadResult.RecoveredFromBackup)
                Ui.Toast.Show("Your last save was damaged. Progress restored from backup.", 4f);
            else if (LastLoad == LoadResult.CorruptReset)
                Ui.Toast.Show("Save data couldn't be read, so a new game was started.", 4f);
        }

        // ------------------------------------------------------------------ saving

        /// <summary>Requests a save shortly (coalesces bursts of changes into one write).</summary>
        public void MarkDirty()
        {
            if (saveTimer < 0f) saveTimer = AutosaveDelay;
        }

        /// <summary>Writes the profile now (app backgrounded / quitting / result screen).</summary>
        public void SaveNow()
        {
            saveTimer = -1f;
            if (Saves == null) return;
            if (!Saves.Save(Profile)) Debug.LogWarning("[ArmyGrowth] " + Saves.LastError);
        }

        /// <summary>Settings → Reset progress: wipes the save and starts over (settings are kept).</summary>
        public void ResetProgress()
        {
            var keep = Profile;
            Saves.DeleteAll();
            Profile = new PlayerProfile { soundOn = keep.soundOn, musicOn = keep.musicOn, vibrationOn = keep.vibrationOn };
            Profile.EnsureSize(LevelCatalog.Count);
            SaveNow();
            LoadLevel(Profile.currentLevel);
        }

        Camera CreateCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.8f, 0.95f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = DeviceQuality.SceneryDistance + 70f;
            DontDestroyOnLoad(cam.gameObject);
            return cam;
        }

        /// <summary>Builds level <paramref name="number"/> in the Ready phase (army idling at the start line).</summary>
        void LoadLevel(int number) => LoadDef(LevelCatalog.Create(number));

        /// <summary>Builds season level <paramref name="op"/> of the live season in the Ready phase.</summary>
        void LoadSeasonLevel(int op) => LoadDef(Seasons.CreateLevel(Seasons.Current(Profile, Seasons.Clock()).id, op));

        void LoadDef(LevelDef def)
        {
            Runner?.Dispose();
            Runner = null;
            if (Raid != null) return; // the raid owns the screen; the menu preview is rebuilt when it ends
            Runner = new LevelRunner(def, Cam, Progression.LoadoutFor(Profile));
            // Collect the previous level's garbage now, inside the load, instead of mid-run.
            System.GC.Collect();
            Cam.backgroundColor = Runner.Palette.Sky;
            Runner.Ended += OnRunEnded;
            Runner.ShakeRequested += Rig.Shake;
            GameFeedback.Attach(Runner, Audio);
            Rig.Interest = null;
            Rig.Snap(Runner.Army.Center, Runner.Army.Radius);
            resultTimer = -1f;
        }

        // ------------------------------------------------------------------ frame loop

        void Update()
        {
            Perf.WorkStart();
            Perf.Section("input");
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            State.Tick(dt);
            UnityHttp.Pump();
            Touch.Tick();

            if (Input.GetKeyDown(KeyCode.Escape)) HandleBack();
            Perf.Section("autopilot");
            float steer = Pilot.Tick(this, dt, Touch.SteerDelta);
            Perf.Section("runner");

            if (Raid != null) Raid.Tick(dt, steer);
            else switch (State.Current)
            {
                case GameState.Splash:
                    Runner.TickIdle(dt);
                    if (State.TimeInState >= SplashSeconds) State.TrySet(GameState.Menu);
                    break;
                case GameState.Menu:
                case GameState.Result:
                    Runner.TickIdle(dt);
                    break;
                case GameState.Playing:
                    Ui.Tutorial.Run(dt, Runner, steer, Profile);
                    Runner.Tick(dt * Ui.Tutorial.TimeScale, steer);
                    if (resultTimer >= 0f)
                    {
                        resultTimer -= dt;
                        if (resultTimer < 0f) State.TrySet(GameState.Result);
                    }
                    break;
            }
            Perf.Section("ui");
            Ui.Tick(dt);
            Perf.Section("save");

            if (saveTimer >= 0f)
            {
                saveTimer -= dt;
                if (saveTimer < 0f) SaveNow();
            }
        }

        void LateUpdate()
        {
            Perf.Section("render");
            if (Raid != null)
            {
                Rig.Interest = Raid.CrowdPosition.z > RaidSim.HqLine / 1000f - 30f ? Raid.HqPosition : (Vector3?)null;
                Rig.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.05f), Raid.CrowdPosition, Raid.CrowdRadius);
                Raid.Render();
                Perf.Section(null);
                Perf.WorkStop();
                return;
            }
            if (Runner == null) return;
            Rig.Interest = Runner.CameraInterest;
            if (State.Current != GameState.Paused) Rig.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.05f), Runner.Army.Center, Runner.Army.Radius);
            Runner.Render();
            Perf.Section(null);
            Perf.WorkStop();
            if (State.Current == GameState.Playing) Perf.Sample(Runner);
        }

        void OnRunEnded(RunPhase phase)
        {
            Perf.End(Runner.Def.Number);
            bool won = phase == RunPhase.Finished;
            BonusClaimed = false;
            if (won)
            {
                pendingLoss = false;
                Profile.gatesPassed += Runner.Gates.Passed;
                LastResult = Record(Scoring.Compute(Runner, true));
                foreach (var c in Champions.NewlyEarned(Profile))
                    Ui.Toast.Show($"New champion: {Champions.All[c].Name}! Equip it in the shop.", 3.5f);
                SaveNow(); // rewards are banked the moment the level ends
            }
            else
            {
                // Held until the player leaves the defeat screen, so a revive followed by a win
                // doesn't count kills and coins twice.
                LastResult = Scoring.Compute(Runner, false);
                pendingLoss = true;
            }
            Debug.Log($"[ArmyGrowth] {Runner.Def.Name}: {(won ? "WIN" : "LOSS")} stars {LastResult.Stars} coins {LastResult.Coins}, " +
                      $"army {LastResult.ArmyLeft}/{LastResult.PeakArmy}, kills {LastResult.Kills}, {LastResult.Seconds:0.0}s");
            // Let the celebration / last hit play out before the result panel slides in.
            resultTimer = won ? ResultDelayWin : ResultDelayLose;
        }

        /// <summary>Records a held defeat (called when the player moves on without reviving).</summary>
        void CommitPendingLoss()
        {
            if (!pendingLoss) return;
            pendingLoss = false;
            Profile.gatesPassed += Runner.Gates.Passed;
            LastResult = Record(LastResult);
            SaveNow();
        }

        /// <summary>Banks a result in the campaign profile and the season (XP, missions, season stars).</summary>
        LevelResult Record(LevelResult r)
        {
            r = Profile.Apply(r, LevelCatalog.Count);
            var gain = Seasons.RecordResult(Profile, ref r, Seasons.Clock());
            LastSeasonGain = gain;
            if (gain.MissionsCompleted > 0)
                Ui.Toast.Show(gain.MissionsCompleted == 1 ? $"Mission complete! +{gain.MissionXp} season XP" : $"{gain.MissionsCompleted} missions complete! +{gain.MissionXp} season XP", 3f);
            else if (gain.TierAfter > gain.TierBefore)
                Ui.Toast.Show($"Season tier {gain.TierAfter} reached! Claim it in Season.", 3f);
            return r;
        }

        public bool CanRevive => State.Current == GameState.Result && Runner != null && Runner.CanRevive;

        public int ReviveCost => GameConfig.ReviveCost(Runner != null ? Runner.Def.Number : 1);

        public bool InSeasonLevel => Runner != null && Runner.Def.IsSeason;

        /// <summary>Defeat screen → pay coins → back into the same level (used while ads are off).</summary>
        public void ReviveWithCoins()
        {
            if (!CanRevive) return;
            int cost = ReviveCost;
            if (Profile.coins < cost) { Ui.Toast.Show($"You need {cost} coins to revive"); return; }
            Profile.coins -= cost;
            if (!Runner.Revive()) { Profile.coins += cost; return; }
            pendingLoss = false;
            resultTimer = -1f;
            SaveNow();
            State.TrySet(GameState.Playing);
            Audio.Play(Sfx.PowerUp);
        }

        /// <summary>Revive by whichever route is available: a rewarded ad if ads are on, otherwise coins.</summary>
        public void Revive()
        {
            if (Money.RewardedReady) ReviveWithAd();
            else ReviveWithCoins();
        }

        /// <summary>Defeat screen → rewarded ad → back into the same level.</summary>
        public void ReviveWithAd()
        {
            if (!CanRevive) return;
            Money.Rewarded(Placements.Revive, () =>
            {
                if (!Runner.Revive()) return;
                pendingLoss = false;
                resultTimer = -1f;
                State.TrySet(GameState.Playing);
                Audio.Play(Sfx.PowerUp);
            }, () => Ui.Toast.Show("No video available right now. Try again later."));
        }

        /// <summary>Victory screen → rewarded ad → level coins x3 (adds two more times the reward).</summary>
        public void TripleCoinsWithAd(Action<int> granted)
        {
            if (BonusClaimed || !LastResult.Won) return;
            Money.Rewarded(Placements.VictoryTriple, () =>
            {
                if (BonusClaimed) return;
                BonusClaimed = true;
                int extra = LastResult.Coins * 2;
                Profile.coins += extra;
                Profile.coinsEarned += extra;
                SaveNow();
                Audio.Play(Sfx.Coin, 1f, 0f);
                granted?.Invoke(extra);
            }, () => Ui.Toast.Show("No video available right now. Try again later."));
        }

        void OnPurchaseGranted()
        {
            SaveNow();
            Audio.Play(Sfx.Star, 1f, 0f);
            if (State.Current == GameState.Menu) LoadLevel(Profile.currentLevel); // preview shows a new skin at once
        }

        // ------------------------------------------------------------------ player actions (called by UI)

        public void Play()
        {
            if (!State.TrySet(GameState.Playing)) return;
            Runner.Begin();
            Perf.Begin();
        }

        public void PauseGame()
        {
            if (resultTimer < 0f) State.TrySet(GameState.Paused);
        }

        public void ResumeGame() => State.TrySet(GameState.Playing);

        /// <summary>Starts season level <paramref name="op"/> of the live season (from the season screen).</summary>
        public void PlaySeasonLevel(int op)
        {
            var s = Seasons.Current(Profile, Seasons.Clock());
            if (!Seasons.IsOpUnlocked(s, op) || State.Current != GameState.Menu) return;
            LoadSeasonLevel(op);
            if (State.TrySet(GameState.Playing)) { Runner.Begin(); Perf.Begin(); }
        }

        /// <summary>Result screen of the last season level → menu with the season screen open.</summary>
        public void OpenSeasonHub()
        {
            ReturnToMenu();
            Ui.Season.Show();
        }

        /// <summary>Replays the current level from the start (from pause or the result screen).</summary>
        public void Restart()
        {
            CommitPendingLoss();
            if (Runner.Def.IsSeason)
            {
                int op = Runner.Def.SeasonLevel;
                // The month may have changed mid-run: replay only if that level is open in the live season.
                if (!Seasons.IsOpUnlocked(Seasons.Current(Profile, Seasons.Clock()), op)) { ReturnToMenu(); return; }
                LoadSeasonLevel(op);
            }
            else LoadLevel(Runner.Def.Number);
            if (State.TrySet(GameState.Playing) || State.Current == GameState.Playing) { Runner.Begin(); Perf.Begin(); }
        }

        public void NextLevel()
        {
            CommitPendingLoss();
            if (Runner.Def.IsSeason)
            {
                int op = Runner.Def.SeasonLevel + 1;
                if (op > Seasons.OpCount || !Seasons.IsOpUnlocked(Seasons.Current(Profile, Seasons.Clock()), op)) { OpenSeasonHub(); return; }
                LoadSeasonLevel(op);
                if (State.TrySet(GameState.Playing)) { Runner.Begin(); Perf.Begin(); }
                return;
            }
            int next = Mathf.Min(Runner.Def.Number + 1, LevelCatalog.Count);
            if (!Profile.IsUnlocked(next)) { ReturnToMenu(); return; }
            Profile.currentLevel = next;
            LoadLevel(next);
            if (State.TrySet(GameState.Playing)) { Runner.Begin(); Perf.Begin(); }
        }

        public void ReturnToMenu()
        {
            CommitPendingLoss();
            LoadLevel(Profile.currentLevel);
            State.TrySet(GameState.Menu);
        }

        /// <summary>Level select: switches the menu preview to another unlocked level.</summary>
        public void SelectLevel(int number)
        {
            if (!Profile.IsUnlocked(number)) return;
            Profile.currentLevel = number;
            MarkDirty();
            LoadLevel(number);
        }

        /// <summary>Pushes the profile's sound / music / vibration toggles to the services.</summary>
        public void ApplySettings()
        {
            Audio.SfxEnabled = Profile.soundOn;
            Audio.MusicEnabled = Profile.musicOn;
            Haptics.Enabled = Profile.vibrationOn;
            DeviceQuality.Apply(Profile.graphics);
            if (Cam != null) Cam.farClipPlane = DeviceQuality.SceneryDistance + 70f;
            if (Profile.musicOn) Audio.PlayMusic(State.Current == GameState.Playing || State.Current == GameState.Paused ? MusicTrack.Battle : MusicTrack.Menu);
        }

        void OnStateChangedAudio(GameState from, GameState to)
        {
            DeviceQuality.SetFrameRate(to == GameState.Playing);
            switch (to)
            {
                case GameState.Menu: Audio.PlayMusic(MusicTrack.Menu); break;
                case GameState.Playing: Audio.PlayMusic(MusicTrack.Battle); break;
                case GameState.Result:
                    Audio.Play(LastResult.Won ? Sfx.Victory : Sfx.Defeat, 1f, 0f);
                    Audio.PlayMusic(MusicTrack.Menu);
                    break;
            }
        }

        /// <summary>Called after any purchase or reward claim. Phase 7 persists the profile here.</summary>
        public void OnProfileChanged()
        {
            Audio.Play(Sfx.Coin, 1f, 0f);
            MarkDirty();
            // The menu preview should reflect the new skin / formation / weapon immediately.
            if (State.Current == GameState.Menu) LoadLevel(Profile.currentLevel);
        }

        /// <summary>Called when a setting changes. Phase 7 persists the profile here.</summary>
        public void OnSettingsChanged() => MarkDirty();

        /// <summary>Graphics tier changed: rebuild the menu preview so soldier cap and scenery distance apply.</summary>
        public void OnGraphicsChanged()
        {
            if (State.Current == GameState.Menu) LoadLevel(Profile.currentLevel);
        }

        // ------------------------------------------------------------------ Arena raids

        /// <summary>Starts a raid on <paramref name="target"/> (a player's base or a practice base) from the menu.</summary>
        public void StartRaid(BaseInfo target)
        {
            if (State.Current != GameState.Menu || Raid != null || target == null || !BaseRules.IsValid(target.Layout)) return;
            var loadout = Progression.LoadoutFor(Profile);
            int seed = unchecked(Environment.TickCount * 31 + (target.Uid ?? "").GetHashCode());
            raidParams = RaidParams.FromLoadout(loadout, seed);
            BeginRaid(new RaidRunner(target, raidParams, loadout.Look, Cam));
        }

        /// <summary>Plays a stored raid on your base (defense log); the raiders wear orange.</summary>
        public void StartReplay(RaidRecord rec)
        {
            if (State.Current != GameState.Menu || Raid != null || rec == null) return;
            var orange = HumanoidLook.Make(new Color(0.9f, 0.5f, 0.15f), new Color(0.92f, 0.86f, 0.78f), new Color(0.75f, 0.4f, 0.12f), new Color(0.9f, 0.5f, 0.15f));
            BeginRaid(new RaidRunner(rec, orange, Cam));
        }

        void BeginRaid(RaidRunner r)
        {
            // The menu preview level goes away while the raid owns the screen (LeaveRaid rebuilds it).
            Runner?.Dispose();
            Runner = null;
            Raid = r;
            RaidSave = RaidSaveState.None;
            Raid.Finished += OnRaidFinished;
            Ui.HideForRaid();
            Ui.RaidHud.ShowFor(Raid);
            Rig.Interest = null;
            Rig.Snap(Raid.CrowdPosition, Raid.CrowdRadius);
            Audio.PlayMusic(MusicTrack.Battle);
            DeviceQuality.SetFrameRate(true);
            Debug.Log($"[ArmyGrowth] Raid start: {(r.IsReplay ? "replay " + r.Record.Id + (r.Verified ? " (verified)" : " (NOT verified)") : r.Target.Name)} troops {r.Sim.Params.Troops} dps {r.Sim.Params.Dps}");
        }

        void OnRaidFinished(RaidOutcome o)
        {
            Debug.Log($"[ArmyGrowth] Raid end: stars {o.Stars} {o.Destruction}% hq {o.HqDestroyed} survivors {o.Survivors} ticks {o.Ticks} hash {o.Hash:x8}");
            Audio.Play(o.Won ? Sfx.Victory : Sfx.Defeat, 1f, 0f);
            if (Raid.IsReplay || Raid.Practice) return;
            if (o.Won) Profile.arena.raidsWon++; else Profile.arena.raidsLost++;
            CommitRaid();
        }

        /// <summary>Saves the finished live raid online (again after a failure). Loot is paid once it is saved.</summary>
        public void CommitRaid()
        {
            var r = Raid;
            if (r == null || r.IsReplay || r.Practice || !r.Ended || RaidSave == RaidSaveState.Saving || RaidSave == RaidSaveState.Saved) return;
            RaidSave = RaidSaveState.Saving;
            Ui.RaidHud.ShowResult();
            void Commit()
            {
                Arena.CommitRaid(r.Target, raidParams, r.Inputs, r.Outcome, (err, res) =>
                {
                    if (Raid != r) return;
                    if (err != null) { RaidSave = RaidSaveState.Failed; Ui.RaidHud.ShowResult(); return; }
                    LastCommit = res;
                    RaidSave = RaidSaveState.Saved;
                    Debug.Log($"[ArmyGrowth] Raid saved: {res.RaidId} trophies {res.Delta:+0;-0} -> {res.NewTrophies} loot {res.Loot} city +{res.CityGain}");
                    if (res.Loot > 0) { Profile.coins += res.Loot; Profile.coinsEarned += res.Loot; Audio.Play(Sfx.Coin, 1f, 0f); }
                    SaveNow();
                    Ui.Arena.Invalidate();
                    Ui.RaidHud.ShowResult();
                });
            }
            if (Arena.Ready) Commit();
            else Arena.Connect(e => { if (e != null) { RaidSave = RaidSaveState.Failed; Ui.RaidHud.ShowResult(); } else Commit(); });
        }

        /// <summary>Result card → back to the Arena (menu underneath, preview level rebuilt).</summary>
        public void LeaveRaid()
        {
            if (Raid == null) return;
            bool replay = Raid.IsReplay;
            Raid.Dispose();
            Raid = null;
            Ui.RaidHud.Hide();
            LoadLevel(Profile.currentLevel);
            Audio.PlayMusic(MusicTrack.Menu);
            DeviceQuality.SetFrameRate(false);
            SaveNow();
            Ui.Menu.Show();
            Ui.Arena.Show(replay ? ArenaScreen.Tab.Defense : ArenaScreen.Tab.Raid);
        }

        public void QuitApp()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Android back button / Escape. The top-most screen gets first refusal.</summary>
        public void HandleBack()
        {
            if (Ui.Back()) return;
            switch (State.Current)
            {
                case GameState.Playing: PauseGame(); break;
                case GameState.Menu: Ui.ConfirmQuit(); break;
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            if (State.Current == GameState.Playing) PauseGame();
            SaveNow();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) SaveNow();
        }

        void OnApplicationQuit()
        {
            CommitPendingLoss();
            SaveNow();
        }
    }
}
