# Army Growth: Crowd Shooter and Battle Runner

An original portrait 3D crowd runner and shooter for Android, built in Unity 6 with C#. You steer a squad down a battlefield, grow it through gates, collect stranded soldiers, gun down enemy waves and defeat bosses.

Every mesh, material, UI element and sound is generated in code. The project has no third-party art and no copied branding. See [Docs/DEPENDENCIES_AND_LICENSES.md](Docs/DEPENDENCIES_AND_LICENSES.md).

## Status

Development runs in ten phases. Each phase ends with run, test and fix.

| Phase | Scope | State |
|---|---|---|
| 1 | Project setup and architecture | Done, tested |
| 2 | Core gameplay: army, formations, steering, gates, shooting | Done, tested |
| 3 | Interactions: enemies, contact combat, obstacles, bosses | Done, tested |
| 4 | UI/UX: splash, onboarding, menu, level select, HUD, pause, results | Done, tested |
| 5 | 50 levels, 6 biomes, runway bonus, shop, daily rewards, achievements | Done, tested |
| 6 | 23 synthesised SFX, 2 music loops, haptics, particle effects, settings | Done, tested |
| 7 | Crash-safe local save, autosave, reset, fully offline | Done, tested |
| 8 | Rewarded ×3 / revive / daily ×2, paced interstitials, Remove Ads, premium skins (test providers; SDK swap documented) | Done, tested |
| 9 | Profiling, hitch/GC fixes, device quality tiers, battery frame cap | Done, tested ([report](Docs/PERFORMANCE.md)) |
| 10 | Ads off (coin revive), icon and splash, release signing, store listing and screenshots, privacy policy, APK + AAB | Done, tested (awaiting your upload key) |

## Champions

Five commander cards (Drill Sergeant, Gunsmith, Marksman, Quartermaster, Field Marshal), each earned by a milestone such as completing 5 levels or defeating 3 bosses, never bought. Level them up with coins (up to level 3) and pick one to lead your squad in **Shop → Champs**; its boost is added to your upgrades.

## Seasons

A free, offline season runs every calendar month (**Menu → SEASON**). The month picks one of twelve themes (Snow Ridge, Ember Forge, Spring Offensive, Desert Storm, Emerald Canopy, Monsoon Front, Neon Nights, Sunscorch Canyon, Steel Harvest, Harvest Moon, Festival of Lights, Winter Siege), so every player sees the same season with no server.

- **Look:** each theme re-colours an existing biome (sky, fog, ground, road, rails and roadside props). No new art.
- **10 season levels** built by the campaign generator with a seed from the month, plus the theme's featured-weapon gate, two rule twists (Horde, Ironclad, Blitz, Fortified, Bounty, Barrage, Overdrive, Whiteout) and themed bosses on levels 5 and 10. Season stars stay in the season; campaign unlocks are untouched.
- **Free pass, 30 tiers.** Season XP comes from every battle (+50 a win, +10 a star, +30 a boss, +15 a loss; season levels +120 a win, +20 a star) and from 3 daily and 3 weekly missions. Rewards are coins, an existing skin (tier 10, coins if already owned), the month's recolour skin (tier 20) and the season's gold badge (tier 30). There is no paid track and no ads.
- **Reset:** the pass resets when the month changes; the finished season goes into the **Record** tab, and its unclaimed rewards can be claimed for 3 more days. Moving the device clock backwards never resets or re-opens anything.

## Arena (online, asynchronous)

**Menu → ARENA** (the red chip under the season banner). No real-time server: everything goes through the Firebase Realtime Database REST API with an anonymous guest per install. The campaign and seasons still work fully offline; practice raids work offline too.

- **Your base:** a 5 × 10 grid in front of your HQ built from the game's own pieces: walls, turrets (lob shells at marked spots), mines, guard squads, red gates (−N, ÷2, ÷3) and free lure gates (+N, ×2). 40 points to spend, at most 3 walls/turrets per row so there is always a way through. Saving publishes a new version online.
- **Raids:** RAID finds real players' bases near your trophies. Drag to steer your crowd through the base, dodge the red circles and destroy the HQ. Stars: 50% destroyed, HQ down, 100%. Wins pay trophies and coins (in-game coins only, nothing is taken from the defender); each base version can be raided once per raider.
- **Defense log:** every raid on your base, with a replay. Replays are re-simulated on your phone and must reproduce the raider's claimed result exactly; only verified raids cost you trophies. Each defense pays 25 coins (40 if your base held).
- **Ranked league:** Bronze, Silver, Gold, Crystal, Master, Champion, Legend by trophies. The league is monthly (UTC month, same month ids as the seasons): trophies above 400 are halved when a month starts, and the league you ended the month in pays coins (plus an existing coin skin from Gold up, coins if owned). Top 100 of every league this month.
- **City clash:** pick your city from a fixed list of Indian and world cities (no location permission; change once a week). A city's weekly score is the sum of the trophies its members win in raids (Monday to Sunday, UTC); the CITY tab shows the ranking and "your city is #N".

The raid simulation is integer-only with a fixed 30 Hz step and a seeded RNG, so a replay is the same bit for bit on every device. Data layout, rules, costs and anti-cheat limits: [Docs/ARCHITECTURE.md § Arena](Docs/ARCHITECTURE.md#arena-online).

## Requirements

- Unity Hub plus **Unity 6 (6000.x LTS)** with **Android Build Support** (OpenJDK, Android SDK and NDK modules ticked)
- A free Unity ID (Personal licence)

## Open and run

1. In Unity Hub, choose **Add → Add project from disk**, pick this folder and open it with Unity 6.
2. Run the menu command **Army Growth → 1. Setup Project**. It sets portrait orientation, IL2CPP/ARM64, the package id `com.baniantreee.armygrowth`, the classic input manager, materials and the main scene.
3. Open `Assets/ArmyGrowth/Scenes/Main.unity` and press **Play**.

## Build

```bash
./build_apk.sh      # → Builds/Android/ArmyGrowth.apk
./run_tests.sh      # EditMode tests → Builds/test-results.xml
sh scripts/rules/test-rules.sh   # Arena database rules on the emulator (Node 20+, Java 21)
./build_aab.sh      # Play Store bundle → Builds/Android/ArmyGrowth.aab (see Docs/RELEASE.md for signing)
```

Development helpers:

- **Army Growth → Export Sound Effects (WAV)** writes all sounds and music to `Exports/Audio/`.
- `ProjectSetup.BuildMacCommandLine` builds a portrait macOS player for play-testing. Run it with `-ag-level N -ag-autoplay -ag-levels K -ag-shots DIR -ag-quit` to autoplay levels and save screenshots (see `AutoPilot.cs`). Season flags: `-ag-season K` (autoplay season level K), `-ag-date YYYY-MM-DD` (preview another month), `-ag-open season:TAB`, `-ag-season-xp N`, `-ag-quit-after S`. Arena flags: `-ag-emulator HOST` (local Firebase emulators), `-ag-raid` / `-ag-raid-practice` (autoplay a raid), `-ag-replay` (newest defense replay), `-ag-open arena:TAB` / `-ag-open base`, `-ag-board N`, `-ag-city ID`.

You can also use the in-editor commands **Army Growth → 2. Build Android APK** and **3. Build Android App Bundle (Play Store)**.

## Layout

```
Assets/ArmyGrowth/
  Scripts/            runtime code (assembly ArmyGrowth.Runtime)
    Core/             bootstrap, GameManager, state machine, config, materials
    Rendering/        procedural meshes, instancing, soldier rig, world text
    Gameplay/         army, formations, input, camera, gates, targeting, projectiles, level runner
    Level/            level data, 50-level generator, biomes, track builder, test tracks
    UI/               theme, UI kit, screens (splash, menu, levels, HUD, pause, result, dialog, tutorial)
    Meta/             player profile, scoring, shop rules, daily rewards, achievements, champions, seasons
    Audio/            sound synthesiser, audio manager, haptics, event-to-sound mapping
    FX/               instanced particle effects
  Resources/Shaders/  3 custom instanced shaders
  Resources/Materials/ generated by Setup Project
  Editor/             project setup + build tooling (ArmyGrowth.Editor)
  Tests/Editor/       NUnit EditMode tests (ArmyGrowth.Tests)
  Scenes/             Main.unity (generated, intentionally empty)
Docs/                 architecture, dependencies and licences, testing
```
