# Architecture

## Principles

1. **Code-built world.** `Bootstrap` creates the `GameManager` after the first scene loads, and everything else is created from code. Scenes stay empty, so there are no merge conflicts and no broken references.
2. **One composition root.** `GameManager` owns every service. Systems get their dependencies passed in, and only `GameManager.I` is global.
3. **Data, not GameObjects, for crowds.** Soldiers, enemies, bullets and particles are plain structs in arrays. They are drawn with `Graphics.DrawMeshInstanced` in batches of up to 1023, with no per-unit `GameObject`, `Rigidbody` or `Collider`. Collisions are distance checks limited to the band of the road near the army. GameObjects are used only for the few large things: gates, walls, bosses and the road.
4. **Config-driven balance.** All tuning lives in `GameConfig` (weapons, enemies, costs, curves). Levels are generated deterministically from a seed, so all 50 levels are the same on every device.
5. **Mobile-first rendering.** Three custom shaders do flat-shaded vertex lighting from global uniforms, with distance fog done in the shader. There are no real-time shadows: units get cheap instanced blob shadows. Gamma colour space, 60 fps target.
6. **Testable logic.** Rules such as the state machine, gate maths, level generation, economy and the daily-reward calendar live in pure C# classes. They are covered by EditMode tests that run headless.

## Runtime flow

```
Bootstrap ─▶ GameManager.Awake
              ├─ Materials.Init (shared instanced materials + global light/fog)
              ├─ Camera
              └─ GameStateMachine: Boot ▶ Splash ▶ Menu ▶ Playing ⇄ Paused ▶ Result ▶ Menu
```

The Android back button (`KeyCode.Escape`) works in every state: Playing pauses, Paused resumes, Result returns to the menu and Menu asks to quit.

## Phase 2: core loop

```
GameManager.Update
  TouchInput.Tick                 drag delta → metres
  LevelRunner.Tick(dt, steer)
    Army.Tick                     centre eases to TargetX, moves forward; soldiers ease to formation slots
    GateSystem.Tick               crossing a row's z applies the gate the army centre is in
    TargetList (rebuilt)          nearest 24 targets ahead (Phase 2: shootable gates)
    Army.Fire                     count × rate shots/s, capped to N visible projectiles (damage conserved)
    ProjectileSystem.Tick         homing struct pool, distance hits → ICombatWorld.Damage / Splash / DamageLine
GameManager.LateUpdate
  CameraRig.Tick                  portrait-safe FOV, zooms out as the army grows
  LevelRunner.Render              HumanoidRenderer (≈9 instances per soldier) + projectile trails
```

Army size: `Count` is the real number (up to 9,999). At most 320 soldiers are simulated and drawn. When a visible soldier dies and hidden reserves remain, a reserve soldier takes over that slot.

## Phase 3: combat and interactions

| System | Model |
|---|---|
| EnemyManager | Struct pool of 600. Enemies sleep until the army is within 26 m, then run at a personal slot around the army. Contact means the enemy is within reach of the nearest soldier: it kills `ContactKills` soldiers (the shield absorbs first) and dies. Heavies lob shells from 4–22 m. Enemies left 14 m behind despawn without reward. |
| Damage | `ArmouredDamage = dmg × (1 − armour × (1 − weaponPierce))`. Rockets ignore armour; rifles barely dent it. |
| ObstacleSystem | Walls absorb one soldier per HP and can be shot down. Saws sweep sideways and kill on touch. Barrels explode (3.5 m) when shot or touched, damaging enemies and soldiers, and chain-react. |
| RecruitSystem | Grey stranded soldiers wave at you and join on contact. |
| Hostile fire | Arcing shells fly to a fixed ground point, so every hit can be dodged. |
| Telegraphs | Every damaging boss move shows a filling red circle or rectangle first, then resolves through a callback. |
| Boss | Movement per type (Brute follows, Mech strafes, Tank tracks and rocks, Warlord hops) plus a cycling attack pattern. It enrages at 40% health. The Warlord raises a shield at 50% until its summoned guards die. |
| Level end | Horde levels: the army holds at the finish line until every enemy is dead. Boss levels: the army holds at the arena line and the boss activates. |

Targeting priority each frame: enemies → boss → walls/barrels → shootable gates.

## Phase 4: UI

The UI is built in code with uGUI on one overlay canvas: 1080×1920 reference, match 0.35, and a safe-area container on every screen.

| Screen | Shown in state | Back button |
|---|---|---|
| Splash (gradient, emblem, wordmark, loading bar) | Splash | – |
| Menu (coins, stars, PLAY, LEVELS) over the live level preview | Menu | Quit dialog |
| Level select (3-column grid: stars, lock, BOSS tag) | from Menu | Close |
| HUD (pause, progress, coins, boss bar, weapon card, shield/speed badges, army bubble) | Playing | Pause |
| Pause (resume, restart, menu) | Paused | Resume |
| Result (victory/defeat, animated stars, coin count-up, stats, tip) | Result | Menu |
| Tutorial overlay (steer → gates → combat, slow motion while a tip shows, never blocks touches) | Playing, first runs | – |
| Dialog, Toast | any | Cancel |

`Theme` owns the palette, type scale and procedural sprites (rounded 9-slice, circle, ring, star, gradients). `PlayerProfile` holds coins, stars, unlocks and tutorial steps; it is `[Serializable]` so Phase 7 persists it unchanged. `Scoring` is the pure reward rule: stars come from the share of peak army kept (75% → 3, 40% → 2).

Screens only exist when their feature works. The shop, daily rewards and achievements arrive with progression (Phase 5). Revive and ×3-reward buttons arrive with ads (Phase 8). Sound and haptics settings arrive with audio (Phase 6).

## Phase 5: levels and progression

**LevelLibrary** generates all 50 levels from the level number, so they are identical on every device and there are no level files to ship. The generator walks the road placing beats and simulates the army size a reasonable player would have. Enemy counts and boss health are then sized against that estimate. Rules:

- Difficulty `d = (n−1)/49`. Length runs from 170 to 360 m. Waves are 60% → 95% of the expected army; the final horde is 90% → 125%; boss health is about 18–36 s of expected army damage.
- At least half of all beats are gate rows. Level 1 is a fixed teaching sequence.
- New threats: runners from level 4, heavies from 7, armoured from 12, obstacles from 2, shootable gates from 3. Weapons appear on gates from their introduction level (shotgun 3, machine gun 6, rockets 10, laser 18).
- Biomes: Military Base 1–8, Desert 9–16, City 17–25, Snow 26–33, Jungle 34–42, Industrial 43–50. A boss every 5th level (Brute → Mech → Tank cycle), with the Warlord at 50.

**Biomes** supply a palette (sky, fog, ground, road, lighting) and procedural props. Props are stored by **SceneryRenderer** in 30 m chunks, and only chunks near the camera are drawn, all instanced.

**Victory runway:** after the final battle or boss, the army marches over ×2…×6 tiles. Entering tile k leaves `RunwayStep × (k+1)` soldiers behind as an honour guard. The furthest tile reached multiplies the level coins, as does the Bounty upgrade.

**Progression:** all shop rules live in `Progression` and every purchase goes through it.

| Item | What you get | Price |
|---|---|---|
| Upgrades | Reinforcements (+1 starting soldier), Firepower (+8%), Fire Rate (+6%), Bounty (+10% coins) | up to level 30 each |
| Weapons | Unlock, upgrade to level 10, equip the starting weapon | per weapon |
| Skins | 6 colour sets | 0 – 3,500 coins |
| Formations | Swarm, Phalanx, Wedge, Battle Line | 0 – 1,500 coins |

`Loadout` turns the profile into the army a level starts with. `DailyRewards` runs a 7-day local-calendar streak (100 → 1,500 coins) that resets after a missed day. `Achievements` holds 19 goals computed from profile stats, each claimed once for coins.

`Seasons` runs the free monthly season. The season id is the local calendar month (`yyyy-MM`), which picks one of 12 `SeasonTheme`s and seeds `LevelLibrary.Generate(n, salt)` for 10 season levels; the theme then sets `LevelDef.PaletteOverride`, the prop tint, rule twists, the featured-weapon gate and the bosses. `SeasonState` (pass XP, claimed tiers, season-level stars), `SeasonMissions` and `SeasonRecord[]` live in the profile. `Seasons.Refresh(profile, now)` handles month rollover (archive, 3-day claim window for the previous season), the window's expiry and mission refresh; `Seasons.RecordResult` adds XP and mission progress after `PlayerProfile.Apply`. `SeasonScreen` shows the pass, missions, levels and record.

## Phase 6: audio and effects

**SfxSynth** synthesises 23 effects and 2 music loops at startup from oscillators, filtered noise and envelopes. They are pure float arrays, so they are tested and can be exported to WAV.

| Sound group | How it's made |
|---|---|
| Gunshots (one per weapon) | Noise crack plus a body thump |
| Rocket | Rising whoosh |
| Laser | Downward sweep |
| Explosions | Low-passed rumble plus a sub-bass drop |
| Pops, chimes and arpeggios | Gates, recruits, coins, stars |
| Boss | Detuned-saw roar; two-beep telegraph warning |
| Victory / defeat | Short fanfares |

Music is an 8-bar I–vi–IV–V loop: Battle at 128 BPM, Menu at 96 BPM.

**AudioManager** owns 14 pooled voices and a cross-fading music pair. Each sound has its own volume, pitch jitter and **SoundThrottle**, a retrigger limit so hundreds of guns don't turn into noise.

**Haptics** sends 12/28/60 ms Android vibrator pulses, rate-limited.

**GameFeedback** maps level events to sound and haptics. **Effects** is a 2,400-particle struct pool drawn with instancing: muzzle glows, impact sparks, explosions (flash, fireball, shock ring, bouncing debris), enemy and soldier deaths, gate bursts, sparkles, runway confetti and boss death blasts. `Effects.Density` lets Phase 9 scale particle counts per device tier.

The Settings screen toggles sound, music and vibration (stored on the profile).

## Phase 7: save/load and offline

**SaveSystem** stores the profile as JSON in `Application.persistentDataPath/armygrowth_save.json`, inside an envelope with `{version, savedAtUtc, checksum, profile}`.

- **Atomic writes:** write `.tmp` and flush it, copy the current save to `.bak`, then move the temp file over the main save. A crash at any point leaves a valid save.
- **Load order:** main → backup → fresh. A file that fails its FNV-1a checksum (truncated or damaged) is moved aside as `.corrupt`, and the player sees a toast.
- **Versions:** a save from a newer game version is never overwritten. `Migrate()` is where future format upgrades go.
- **When it saves:** a debounced autosave (0.75 s after purchases, claims, settings changes, level selection and tutorial steps); immediately when a level ends; and on app pause, focus loss and quit.
- **Reset progress:** in Settings, behind a confirm dialog. It wipes all save files but keeps the player's settings.

**Offline:** there are no network APIs in the game code. The manifest only lists the packages the game uses, and Unity cloud services are disabled in Setup Project. Daily rewards use the local calendar, with yyyy-MM-dd comparisons so winding the clock back can't re-claim a reward. Automated runs (`-ag-*`) use a separate save folder.

## Phase 8: monetisation

See [MONETIZATION.md](MONETIZATION.md). `IAdsService` and `IStoreService` have working test implementations: a labelled countdown ad overlay and a confirm-dialog store with its own ledger. `MonetizationService` handles placements, pacing (`AdPolicy`) and entitlements (`Entitlements`).

A defeat is held as `pendingLoss` until the player leaves the defeat screen. That way a revive followed by a win records coins and kills exactly once.

## Phase 9: performance

See [PERFORMANCE.md](PERFORMANCE.md): measurements, fixes and the `DeviceQuality` tiers.

## Arena (online)

Code: `Scripts/Online/` (pure rules and the REST client) and `Scripts/UI/ArenaScreens.cs` (Arena hub, base editor, raid HUD). `GameManager` owns one `ArenaService`; while a raid or replay plays, `GameManager.Raid` (a `RaidRunner`) replaces the level on screen and the state machine stays in Menu.

### Deterministic raids

| Piece | Model |
|---|---|
| `BaseRules` | Layout string `1:` + 4 characters per piece (kind letter `WTMGSDPX`, column 0–4, row 0–9, value 1–6), canonical row/column order, max 122 characters. Budget 40 points, ≤ 30 pieces, ≤ 4 turrets, ≤ 3 lure gates, ≤ 3 walls/turrets per row, one piece per cell. Checked before publishing and again by every raider on a downloaded base. |
| `RaidSim` | Integer only: millimetres, ticks (30 Hz), thousandths of a hit point; `DetRng` xorshift32 for turret timing and shell scatter; `ISqrt` for distances (a `Math.Sqrt` guess corrected with integer maths). The crowd runs at 6.3 m/s, steers to an input target (250 mm units), halts at walls/turrets in its lane until it shoots them down, passes gates in its lane once, triggers mines, fights guard squads one for one and shoots the nearest target in a fixed priority. Turrets aim shells where the crowd will be (dodge sideways). 90 s limit. Stars: ≥ 50% destruction, HQ destroyed, 100%. |
| `RaidInputs` | Steering stored as changes only: one character per value and one or two for the tick gap (≤ 3,000 characters; a typical raid is 50–300). |
| `RaidRunner` / `RaidView` | Runs as many fixed steps as real time allows (never more than 8 per frame, a long hitch doesn't fast-forward), records inputs, and draws the sim read-only: biome road and props, the campaign's gate visuals, walls/turrets/HQ with health bars, guards and soldiers through `HumanoidRenderer`, shells with pulsing landing marks, the shared `Effects`. |

Determinism review of the existing level code (why raids use their own simulation): `LevelRunner` is stepped with the frame's `deltaTime` (and the tutorial's slow motion), `Army.RenderCap` makes the number of *simulated* soldiers depend on the device's quality tier, and the movement/AI use `Mathf.Exp/Sin/Cos/Atan2` and float maths whose last bits can differ between CPUs and between Mono (editor) and IL2CPP (phones). That is fine for single-player levels but a recorded raid would not replay the same on the defender's phone. `RaidSim` has none of these (a reflection test fails if a float field is ever added to its state), and a pinned golden hash catches accidental rule changes that would break stored replays. Only `RaidParams.FromLoadout` uses floats, once on the raider's phone, and stores the resulting integers in the raid record.

### Transport and cost

Realtime Database REST (instance `gopinath-apps-default-rtdb`) with an anonymous Identity Toolkit guest, via `UnityWebRequest`; no SDK. Firestore was ruled out because its free plan has a 50k reads/day quota shared by many apps and every leaderboard row is a billed read; RTDB bills by downloaded bytes and its rules can check a multi-path write as a whole (raid + log + rating + rate stamp). Nothing polls: data is read when a screen is opened, boards are cached 5 minutes.

Approximate bytes per action: base search 40 bases × ~170 B ≈ 7 KB; raid commit ≈ 1–2 KB up; defense log 30 × ~110 B ≈ 3 KB, each replay ≈ 0.7 KB; league top 100 ≈ 7 KB; city ranking ≈ 2 KB. An active player (5 raids, 2 boards, defenses) is ≈ 60 KB/day, so the free 10 GB/month download covers roughly 5,000 daily players. Storage grows by ≈ 1.2 KB per raid (1 GB ≈ 800k raids); old months' `ag_raids`/`ag_def` can be deleted by an admin script when needed (no Cloud Functions on this project).

### Data layout (all under `ag_*`)

| Path | Written by | Content |
|---|---|---|
| `ag_meta/season/{yyyy-MM}` | admin (deploy) | `{a, b}` UTC start/end ms of each league month (rules can't compute calendar months) |
| `ag_players/{uid}` | owner | `{n, c, w}` generated call sign, city id, week of the last city change |
| `ag_bases/{uid}` | owner | `{v, l, t, s, n, c, ts}` version, layout, trophies mirror (for matchmaking, indexed), month |
| `ag_rating/{month}/{uid}` | owner, only via raids | `{t, n, c, lr, p}` trophies (indexed for the top 100), last applied raid, carried-over month |
| `ag_raids/{attacker}_{defender}_{version}` | raider, once | the full raid: stars, %, HQ, trophy deltas, both trophy counts, loot, layout, replay, end tick, seed/troops/dps, state hash; readable by the two players only |
| `ag_def/{defender}/{raidId}` | raider, once | log entry (indexed by `ts`); the defender may delete entries |
| `ag_dapplied/{uid}/{raidId}` | defender, once | `true` (trophies applied) or `false` (replay didn't match) |
| `ag_rl/{uid}` | owner | `{t, d, n}` last raid time, UTC day, raids that day |
| `ag_city/{week}/{city}` | members' raids | `{s, lr}` weekly score and the last raid that added to it |
| `ag_cityc/{raidId}` | raider, once | marks a raid as counted for its city |

### Rules (`scripts/rules/gen-block.mjs` → `firebase/ag.rules.jsonc`)

Owner-only writes everywhere; formats and sizes capped (layout regex, replay ≤ 3,000 characters of a fixed alphabet, call-sign and city-id patterns, `$other` refused). A base version moves only by +1 and only with a changed layout. A raid record is write-once, its id is `attacker_defender_version` (one result per raider and base version), and it must match the defender's live base (version, layout, trophies) and the raider's current rating, carry the server time, a live month and the current UTC week, have stars consistent with destruction/HQ, trophy and loot values inside the league formula's bounds, and arrive in the same write as the defender's log entry, the raider's rating update and the rate stamp (one raid per 20 s, 60 per UTC day). Trophies change only through a raid record (+dt for the raider in that write; the recorded ddt for the defender once, with the `ag_dapplied` mark). A new month's rating starts at ≤ 400 or ≤ half the carry-over above 400. A city score grows only by a member's winning raid, once (`ag_cityc`).

### Anti-cheat limits (no Cloud Functions)

- The rules can't run the simulation, so a modified client can claim any result inside the bounds above. Defenders' phones replay every raid and refuse trophy losses that don't reproduce (marked `false`), but the raider's own gain is not rolled back automatically; a server job (or a Cloud Function on a paid plan) that re-simulates `ag_raids` would close this.
- A modified client can skip applying its own defense losses (ratings are owner-written).
- Quitting the app mid-raid leaves no record, so a losing raid can be abandoned (it costs the raider nothing but time; rate limits still apply to saved raids).
- Coins and loot are local (the save is on the phone), as for the rest of the game.
- City scores rely on the same raid records, so they inherit these limits; changing city is limited to once a week.
- The month table (`ag_meta`) must be extended before 2031.

### Deploying (not done; needs the owner)

1. `node scripts/rules/merge-rules.mjs` (reads the live shared rules with the signed-in Firebase CLI, swaps in only the ARMY GROWTH block, checks no other app changed; writes `firebase/.build/database.rules.merged.json`, git-ignored), run `sh scripts/rules/test-rules.sh`, re-read live, then deploy with the `database:set` command it prints.
2. Seed the month table: `node scripts/rules/season-table.mjs > firebase/.build/ag_meta_season.json` and `npx -y firebase-tools@15 database:update /ag_meta/season firebase/.build/ag_meta_season.json --project gopinath-apps --instance gopinath-apps-default-rtdb`.
3. Anonymous sign-in must be enabled in the project, and the web API key must accept calls from the Android app (no Android-app key restriction that excludes it).
4. Ship a new APK/AAB (it now asks for the INTERNET permission).

## Planned modules (by phase)

| Module | Folder | Phase |
|---|---|---|
| MeshFactory (low-poly primitives), InstancedBatch, HumanoidRenderer | Rendering | 2 |
| Army, Formations, TouchInput, CameraRig, Gates, Projectiles, Targeting | Gameplay | 2 |
| Enemies (4 types), contact combat, Obstacles (walls, saws, barrels), Bosses (4) | Gameplay | 3 |
| UIFactory, UIManager: splash, onboarding, menu, level select, HUD, pause, victory, defeat, shop, daily, achievements, settings | UI | 4 |
| LevelDef, LevelLibrary (50 levels), Biomes and environment props | Level | 5 |
| SfxSynth, AudioManager, Haptics, Effects (particles, beams, telegraphs, floating text) | Audio, FX | 6 |
| SaveSystem (atomic JSON file) | Core | 7 |
| IAdsService, IStoreService + test implementations, ad pacing | Meta | 8 |

## Shared quality standard

This app follows the shared standard set for the four-game portfolio: a premium splash screen, an attractive icon, smooth onboarding, consistent typography, high-quality SFX, daily rewards, achievements, rewarded ads and Google Play-ready builds.
