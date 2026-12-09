# Dependencies and licences

## Engine and packages

| Dependency | Version | Licence | Use |
|---|---|---|---|
| Unity Editor | 6000.6.12f1 | Unity Personal / Pro terms | Engine |
| com.unity.ugui | 2.6.0 | Unity Companion License | UI |
| com.unity.test-framework | 1.8.0 | Unity Companion License | EditMode tests (editor only) |
| Built-in modules imageconversion, screencapture | 1.0.0 | Unity terms | Screenshots for the dev autopilot |
| Built-in modules (audio, androidjni, imgui, jsonserialize, ui, uielements) | 1.0.0 | Unity terms | Engine modules |

## Art, audio and fonts

| Asset | Source | Licence |
|---|---|---|
| All 3D meshes (soldiers, enemies, bosses, props, gates) | Generated in code (`MeshFactory`, Phase 2) | Original, owned by the project |
| Shaders `ArmyGrowth/*` | Written for this project | Original |
| Sound effects (23) and music loops (2) | Synthesised at runtime by `SfxSynth`; exportable to WAV | Original, owned by the project |
| UI sprites (rounded panels, icons) | Generated in code | Original |
| UI font | Unity built-in `LegacyRuntime.ttf` | Ships with Unity; covered by the Unity licence |

**Optional font upgrade.** A rounded, heavy display face such as *Lilita One* or *Baloo 2* (both SIL Open Font License, Google Fonts) would make the UI feel more premium. To switch, drop the .ttf into `Assets/ArmyGrowth/Fonts/`, point `Theme.Font` at it, and add the OFL notice here.

No third-party art is used right now. If CC0 packs from Kenney, Quaternius or Poly Pizza are added later, list each one here with its URL, author and licence (CC0 / CC-BY plus the attribution text).

## Third-party SDKs (planned, Phase 8)

Ads and in-app purchases sit behind `IAdsService` and `IStoreService`. The test implementations need no SDK. Adding Unity LevelPlay or Google AdMob, and Unity IAP, will be listed here with their versions and privacy and consent requirements.

## Network and privacy

The game is fully offline. It contains no networking code, no analytics, no crash reporting and no account system. Unity cloud services are disabled in Setup Project, and the analytics, purchasing and services packages Unity adds by default have been removed from `Packages/manifest.json`. All data stays in a local JSON file on the device. Ads and purchases currently use built-in test providers with no network access. Adding a production ad or billing SDK (see MONETIZATION.md) will add that SDK's licence and data-collection disclosures here.
