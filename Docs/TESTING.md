# Testing

## Automated (EditMode, headless)

```bash
./run_tests.sh   # results → Builds/test-results.xml
```

| Suite | Covers |
|---|---|
| Phase1CoreTests | State machine flow and illegal transitions, weapon/enemy tables, cost curves |
| Phase9PerformanceTests | Device classification table, tier budgets ordered, low tier draws fewer soldiers without changing the real count, graphics setting persists, heavy simulation step under 4 ms/frame |
| Phase8MonetizationTests | Interstitial policy table; pacing in sequence; Remove Ads stops interstitials; rewarded pays only when completed and never shows without fill; daily ×2; purchases grant entitlements, declines grant nothing, grants are idempotent, restore re-grants only missing items; premium skins can't be bought with coins |
| Phase7SaveTests | Fresh launch; full round trip; backup rotation; truncated and edited files recover from backup; both files broken → fresh without throwing; newer-version saves never overwritten; reset; old saves upgraded; checksum; clock-rollback guard |
| Phase6AudioFxTests | Every SFX audible, unclipped, click-free and short; deterministic synthesis; music loops are exact bar lengths; WAV header; throttle; particle pool recycling, expiry and density scaling; settings defaults and persistence |
| Phase5ProgressionTests | 50 levels: biome order, boss cadence and types, determinism, well-formedness of every level (gates, road bounds, enemy-type introduction, weapon gating), rising difficulty; runway maths; coin multipliers; upgrades, weapons, skins, formations; old-save migration; daily streak/reset/wrap/calendar; achievements |
| Phase4UiTests | Star thresholds, coin rules, profile unlock/best-stars/loss/clamp/JSON round trip, tutorial flags, level catalog, number formatting, theme sprites |
| Phase3CombatTests | Armour formula, enemy death and stale-handle safety, aggro, contact trades (basic −1, heavy −3), despawn without reward, heavy fire, shield absorption, laser pierce, wave placement, telegraph timing and chaining, boss pattern variety, track coverage |
| Phase2GameplayTests | Gate maths (all ops, clamping, labels, good/bad), formations (slot count, centring, spacing), target list ordering and pick bias, test track coverage |

## Manual: Phase 2 checklist (editor Play or device)

The test track is "Gate Gauntlet". Tap to start, then drag left and right to steer.

| # | Check | Expected |
|---|---|---|
| 1 | Launch | Army of 5 blue soldiers idles at the start line; the camera shows the full road width |
| 2 | Tap | Army runs forward with leg swing and bob |
| 3 | Drag | Army slides smoothly; it can't leave the road; soldiers squeeze against the rails |
| 4 | Row 1 (+10 / ×2) | Count label and crowd update instantly; new soldiers pop in; green "+N" pop-up |
| 5 | Row 2 (left −8, shootable) | Soldiers fire at it; each hit raises the number and wobbles the gate; it turns blue at 0 or more |
| 6 | Row 3 (Shotgun / +50% power) | Weapon gate is gold; afterwards pellets fan out |
| 7 | Rows 5, 7, 9 | Machine gun (dense fast tracers), rockets (glowing heads, splash hits both gates in row 8), laser (instant beam) |
| 8 | Speed boost | Run speed is visibly faster for 5 s |
| 9 | +Shield | Label shows "N  +S" |
| 10 | Red gates (−5, ÷2, −15) | Soldiers vanish, red pop-up; the formation re-flows without popping |
| 11 | Finish | Army stops and celebrates (hops); state goes to Result; tap returns to a fresh start |
| 12 | Back button | Pauses (frozen); pressing again resumes; from Result it goes to the start |
| 13 | Army reaches 0 | Run ends as Failed (Result state) |
| 14 | Performance | 60 fps with 300+ soldiers firing the machine gun (Profiler: about 10 batches for units) |

## Manual: Phase 3 checklist

Tracks cycle on a win (Gate Gauntlet → Combat Range → 4 boss arenas) and restart on a loss.

| # | Check | Expected |
|---|---|---|
| 1 | Combat Range, first wave | Red grunts idle facing you, then charge when about 26 m away. Each one that reaches the crowd removes one soldier |
| 2 | Hit feedback | Enemies flash white when hit; heavies and armoured take visibly longer to drop |
| 3 | Runners wave | Orange runners close the gap fast |
| 4 | Recruits | Grey soldiers wave. Touching them adds "+8" and they turn blue |
| 5 | Wall | Steering into it drains soldiers and the HP number drops. Shooting it lowers HP and it breaks at 0 |
| 6 | Saw | Blade spins and slides; soldiers it touches vanish |
| 7 | Barrels | Shooting them blows up the wave behind them; both barrels chain |
| 8 | Heavies | Orange shells arc in and remove a soldier where they land |
| 9 | Armoured + rockets | Rockets clear armoured units much faster than the rifle |
| 10 | Final horde | Army stops at the finish line and fights; the win triggers when the last enemy dies |
| 11 | Brute | Red circle under the army, then a slam kills everyone inside; rocks are thrown at marked spots; grunts are summoned |
| 12 | Iron Strider | Half-road red rectangle: move to the other half. Missile barrage hits marked circles |
| 13 | Siege Crusher | Lane-charge rectangle and lunge; armoured units summoned; turret tracks the army |
| 14 | The Warlord | At 50% a cyan shield appears and armoured guards spawn; the shield drops once they're dead |
| 15 | Enrage | Below 40% the label shows ENRAGED; attacks come faster with shorter warnings |
| 16 | Boss defeat | Boss tilts and sinks with shakes; win |

## Manual: Phase 4 checklist

| # | Check | Expected |
|---|---|---|
| 1 | Launch | Gradient splash: emblem pops in, wordmark, gold loading bar fills, then cross-fades to the menu |
| 2 | Menu | Live level preview behind; coins (top right), stars (top left); pulsing PLAY; "LEVEL 1 · GATE GAUNTLET"; hint text on first launch |
| 3 | Notch / punch-hole phone | Nothing sits under the cut-out or gesture bar |
| 4 | LEVELS | Grid shows level 1 open, others locked (padlock); tapping a locked one shows a toast; BOSS tags on 3–6 |
| 5 | First run | "‹ DRAG TO STEER ›" hand animation until you drag; then slow motion with the "BLUE gates" tip before the first gate |
| 6 | Level 2 | Combat tip appears when the first wave is near; never repeats once seen |
| 7 | HUD | Progress bar fills; blue army bubble follows the crowd and pops when the number changes; weapon card shows name, LV and pips and pops on weapon gates; SHIELD / SPEED badges appear when active |
| 8 | Boss | Boss panel slides in at the arena: red bar, turns orange when ENRAGED, cyan when SHIELDED |
| 9 | Pause button / back button | Pause panel; RESUME, RESTART and MAIN MENU all work; back resumes |
| 10 | Win | After the celebration: VICTORY banner, stars pop one by one, coins count up; NEXT LEVEL goes straight into the next level; REPLAY restarts |
| 11 | Lose | DEFEATED, % reached, a tip; RETRY and MAIN MENU work |
| 12 | Unlocks | Winning level 1 unlocks level 2 in the grid; stars show; the menu coin total increases |
| 13 | Back on menu | "Leave the battlefield?" dialog; STAY closes it; QUIT exits |
| 14 | Touch safety | Dragging over the HUD (except the pause button) still steers |

## Manual: Phase 5 checklist

| # | Check | Expected |
|---|---|---|
| 1 | Level 1 | Gates, then grey recruits, then gates, a small wave, then the final horde. Military-base props (tents, crates, sandbags, watchtowers, trucks) |
| 2 | Runway | After the horde, the army marches over ×2…×6 tiles. Soldiers stay behind on each tile and celebrate. A gold "×N" pop-up appears. The result shows "×N BONUS" and coins are multiplied |
| 3 | Level select | 50 levels; BOSS tags on 5, 10…50; the menu label shows the biome |
| 4 | Biomes | Desert (dunes, cacti, ruins, warm fog), City (buildings with windows, cars, lamps, dark road with yellow lines), Snow (pines with snowcaps, cabins, ice spikes), Jungle (palms, bushes, river strips), Industrial (tanks, chimneys, containers, cranes, pipes) |
| 5 | Boss levels | The army stops at "BOSS ARENA"; after the boss falls it walks through the arena to the finish arch and runway |
| 6 | Shop: Upgrades | Buying Reinforcements adds a soldier to the menu preview immediately. Firepower, Fire Rate and Bounty prices rise. MAX at level 30. "Not enough coins" toast when short |
| 7 | Shop: Weapons | Locked weapons show a price; buying equips them (the menu preview soldiers carry it). Upgrading shows LV n. EQUIP / EQUIPPED toggles |
| 8 | Shop: Skins / Squad | Buying or equipping instantly recolours the preview army or changes its formation |
| 9 | Daily | Day 1 highlighted → CLAIM adds 100. Then "CLAIMED" and a live countdown to midnight. The red dot on the menu disappears |
| 10 | Awards | Progress bars fill (kills, gates, army size). Completed ones show a gold coin button; claiming adds coins and switches to DONE |
| 11 | Menu dots | SHOP dot when an upgrade is affordable; DAILY dot when unclaimed; AWARDS dot when something is claimable |
| 12 | Performance | City and Industrial levels stay at 60 fps (Frame Debugger: scenery drawn in a few instanced batches) |

## Manual: Phase 6 checklist

| # | Check | Expected |
|---|---|---|
| 1 | Launch | Soft menu loop starts on the splash; tapping any button clicks |
| 2 | Play | Music cross-fades to the faster battle loop |
| 3 | Shooting | Each weapon has its own sound (rifle crack, shotgun boom, machine-gun rattle, rocket whoosh, laser zap). A 300-soldier army stays a controlled rattle, not noise. Small muzzle glows and impact sparks |
| 4 | Gates | Rising chime (good), falling buzz (bad), sweep (power-up), cyan/red/gold spark burst through the gate, short vibration |
| 5 | Kills | Enemies burst into cubes in their colours with a pop; lost soldiers poof white/blue with a softer pop and a light buzz |
| 6 | Explosions | Rockets, barrels, enemy shells, boss attacks: fireball, shock ring, bouncing debris, boom; big ones shake the camera and vibrate |
| 7 | Boss | Two-beep warning on telegraphed attacks; roar on summons and shields; collapse with a chain of explosions |
| 8 | Runway | Gold sparkles and a ping per tile; confetti rain at the end |
| 9 | Results | Victory fanfare or defeat jingle; a ping per star; a coin sound when claiming and buying |
| 10 | Settings | Each toggle takes effect immediately (music stops and restarts; vibration stops) |
| 11 | Export | Army Growth → Export Sound Effects writes 25 WAVs to `Exports/Audio` |

## Manual: Phase 7 checklist

| # | Check | Expected |
|---|---|---|
| 1 | Win a level, buy an upgrade, change a setting, force-close the app (swipe away) | Relaunch: same coins, unlocks, stars, upgrade and setting |
| 2 | Kill the app during a level | Relaunch: back at the menu with everything earned before that level |
| 3 | Airplane mode | Everything works: levels, shop, daily, awards |
| 4 | Set the device date back a day after claiming the daily reward | Claim stays disabled |
| 5 | Settings → RESET PROGRESS → CANCEL / RESET | Cancel: nothing changes. Reset: back to level 1 with 0 coins; sound and vibration settings kept |
| 6 | Corrupt the save (dev: truncate `armygrowth_save.json`) | Toast: "Progress restored from backup" |

Verified on the macOS build: play 2 levels → quit → relaunch logs `Save: Loaded` and continues from level 4 with the same coins.

## Manual: Phase 8 checklist

| # | Check | Expected |
|---|---|---|
| 1 | Win | Gold "×3 COINS · WATCH AD" → TEST AD with a 5 s countdown → CLAIM REWARD → coin total animates to ×3; the button disappears |
| 2 | Close a rewarded ad early | "CLOSE (NO REWARD)": nothing granted, still on the result screen |
| 3 | Lose | "REVIVE · WATCH AD" → back in the level with a shield bubble count and nearby enemies gone (boss fights resume). After a second loss, no revive button |
| 4 | Daily | "CLAIM ×N · WATCH AD" pays double |
| 5 | From level 4: NEXT LEVEL twice in a row (≥ 90 s apart, no rewarded ad in between) | Skippable TEST AD break (SKIP after 1.5 s), then the level starts |
| 6 | Shop → PREMIUM → Remove Ads | Test purchase dialog → BUY → "OWNED"; no more breaks; rewarded buttons still offered |
| 7 | Shop → SKINS → Gold Elite / Neon Cyber | Price button → test purchase → skin equipped on the menu army |
| 8 | Settings → Reset progress, then Shop → PREMIUM → Restore | "Restored N purchase(s)"; Remove Ads and skins return |
| 9 | Dev flag `-ag-noads` | No rewarded buttons; NEXT LEVEL continues straight away |

Verified on the macOS build with the autopilot:
- ×3 on 3 wins: the saved coins equal 3 × the level coins.
- Revive resumes a boss fight, and the loss after it is recorded once.
- Lose → revive → lose → retry → win flow works.

## Manual: Phase 9 checklist (on a device)

| # | Check | Expected |
|---|---|---|
| 1 | Settings → GRAPHICS | Cycles AUTO (detected tier) → LOW → MEDIUM → HIGH. The menu preview rebuilds; Low shows fewer drawn soldiers, nearer fog and a softer resolution |
| 2 | Late level with 300+ army (e.g. 47) | Steady 60 fps; no stutter when the battle music starts |
| 3 | NEXT LEVEL repeatedly | Short load, no hitch a second into the next level |
| 4 | Leave the app on the menu for 5 minutes | Device stays cool (menu runs at 30 fps) |
| 5 | Lose, revive, lose again | The defeat panel has no empty gap where the revive button was |
