# Monetisation

> **Current shipping configuration: ads are OFF** (`GameConfig.AdsEnabled = false`), by the owner's decision. No rewarded or interstitial ads are shown, and the shop doesn't offer Remove Ads. Revive costs coins (`15 + 4 × level`, always less than a win pays). The ad code below stays in the project, dormant. Turn it on only with the owner's explicit go-ahead.

All monetisation goes through two interfaces, so the game code never touches an ad or store SDK directly.

| Interface | Test implementation (current) | Production options |
|---|---|---|
| `IAdsService` | `TestAdsService` → `AdOverlay`: a full-screen "TEST AD" with a countdown | Google AdMob (Google Mobile Ads Unity plugin) **or** Unity LevelPlay (ironSource) |
| `IStoreService` | `TestStoreService`: a confirm dialog ("no money is charged") plus a local ledger for Restore | Google Play Billing via Unity IAP (`com.unity.purchasing`) |

`MonetizationService` sits on top of both. It handles placements, pacing and entitlements, and is unit tested with fakes.

## Placements

| Placement | Where | Type | Reward |
|---|---|---|---|
| `victory_x3` | Victory screen, "×3 COINS · WATCH AD" | Rewarded (optional) | +2× the level's coins (once per result) |
| `revive` | Defeat screen, "REVIVE · WATCH AD" | Rewarded (optional) | Army returns with 30% of peak (min 10) + full shield, nearby enemies cleared, same level resumes (boss fights included). Once per attempt |
| `daily_x2` | Daily reward, "CLAIM ×2 · WATCH AD" | Rewarded (optional) | Today's reward ×2 |
| `between_levels` | Tapping NEXT LEVEL / RETRY / REPLAY | Interstitial | – |

Rewarded videos only pay out when watched to the end. Closing early forfeits the reward, and the player is told why.

**Interstitial pacing** (`AdPolicy`): never before level 4, at most every 2nd level, at least 90 s since any ad (including rewarded), and never with Remove Ads. MAIN MENU never shows one. When no ad is ready (offline, no fill), the game simply continues and the rewarded buttons are hidden.

## Products (non-consumable)

| Id | Unlocks | Test price |
|---|---|---|
| `armygrowth.remove_ads` | No interstitials (rewarded stays optional) | $2.99 |
| `armygrowth.skin_gold_elite` | Gold Elite skin | $1.99 |
| `armygrowth.skin_neon_cyber` | Neon Cyber skin | $1.99 |

Find them under Shop → PREMIUM (Remove Ads, Restore Purchases) and Shop → SKINS (premium skins). Grants are idempotent and saved immediately.

## Going live: what you need to provide

1. **Ad network account:** AdMob or LevelPlay, with an Android app ID and ad-unit IDs for one rewarded and one interstitial unit.
2. **Google Play Console:** the app created, the three product ids above set up as in-app products, and a licence test account.
3. **Consent:** a UMP (User Messaging Platform) consent form for GDPR/UK regions, shown before the first ad request. Plus the Data safety form in Play Console: ads SDKs collect a device ID.

Then:

- Write `AdMobAdsService : IAdsService` (about 120 lines: load, show and reload, mapping `OnUserEarnedReward` to `done(true)`).
- Write `PlayStoreService : IStoreService` (Unity IAP `IDetailedStoreListener`: localised prices, purchase, restore).
- Swap them in where `GameManager` constructs `TestAdsService` / `TestStoreService`. No other code changes.

Adding an ad SDK changes the game from offline-only to "ads need a connection". Gameplay stays fully offline.

## Testing flags (dev builds)

- `-ag-ads`: the autopilot takes ×3 after wins and revive after defeats.
- `-ag-between`: routes "next level" through the interstitial pacing.
- `-ag-noads`: every ad reports "no fill" (simulates being offline).
